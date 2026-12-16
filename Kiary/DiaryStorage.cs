using Android.Content;
using Android.Database.Sqlite;
using System.Text.Json;
using Environment = Android.OS.Environment;

namespace Kiary;

internal static class DiaryStorage
{
    public static bool IsStorageError(Exception ex) => ex is IOException or UnauthorizedAccessException
        or JsonException or SQLiteException or Java.IO.IOException;

    public static DiaryStore Open(Context context, string currentLanguage)
    {
        var preferences = context.GetSharedPreferences("diary-storage", FileCreationMode.Private)!;
        var directory = preferences.GetString("directory", null);
        var volume = preferences.GetString("volume", null);
        if (directory == null)
        {
            var volumes = context.GetExternalFilesDirs(null)
                ?? throw new IOException("Android konnte die verfügbaren Speicherorte nicht ermitteln.");
            var external = volumes.FirstOrDefault(file => file != null && Environment.InvokeIsExternalStorageRemovable(file)
                && Environment.GetExternalStorageState(file) == Environment.MediaMounted);
            if (external != null)
            {
                try
                {
                    volume = external.AbsolutePath;
                    directory = Path.Combine(volume, "diary");
                    Directory.CreateDirectory(directory);
                    var probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N"));
                    using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                    File.Delete(probe);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Android.Util.Log.Warn("Kiary", "SD-Karte nicht beschreibbar: " + ex);
                    directory = null;
                    volume = null;
                }
            }
            if (directory == null)
            {
                directory = Path.Combine(context.FilesDir!.AbsolutePath, "diary");
                Directory.CreateDirectory(directory);
            }
            if (!preferences.Edit()!.PutString("directory", directory)!.PutString("volume", volume)!
                .PutString("migrationLanguage", currentLanguage)!.Commit())
                throw new IOException("Speicherort konnte nicht gespeichert werden.");
        }

        void EnsureAvailable()
        {
            if (volume != null && Environment.GetExternalStorageState(new Java.IO.File(volume)) != Environment.MediaMounted)
                throw new IOException("Die SD-Karte ist nicht verfügbar.");
            if (!Directory.Exists(directory))
                throw new IOException("Das Tagebuchverzeichnis ist nicht verfügbar: " + directory);
        }

        var store = new DiaryStore(directory, EnsureAvailable);
        EnsureAvailable();
        if (!preferences.GetBoolean("migrationComplete", false))
        {
            if (context.GetDatabasePath("diary.db")!.Exists())
            {
                using var legacy = new DiaryDatabase(context);
                store.Import(legacy.GetAllEntries(), preferences.GetString("migrationLanguage", currentLanguage)!);
            }
            if (!preferences.Edit()!.PutBoolean("migrationComplete", true)!.Commit())
                throw new IOException("Migration konnte nicht abgeschlossen werden.");
        }
        return store;
    }
}
