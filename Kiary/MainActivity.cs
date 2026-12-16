using Android.Content;
using Android.Database.Sqlite;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using System.Globalization;
using System.Runtime.Versioning;
#if DEBUG
using System.Text;
using System.Text.Json;
#endif
using ColorStateList = Android.Content.Res.ColorStateList;

namespace Kiary;

[Activity(Label = "@string/app_name", MainLauncher = true, WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : Activity
{
    private DiaryStore? database;
    private LinearLayout? entriesContainer;
    private ScrollView? entriesScroll;
    private bool isConfiguring;
    private Action? closeActiveSelection;
    private Action<MotionEvent>? handleActiveSelectionTouch;
    private DateTime selectedDate = DateTime.Today;
    private EditText? microphoneTarget;
    private string? microphoneLanguageCode;
    private const int SpeechRecognitionRequestCode = 4101;
    private const int MicrophonePermissionRequestCode = 4102;
    private sealed record Language(string Code, string Name, string NativeName, string Flag);
    private sealed record LanguageRow(Language? Language, bool IsFavorite = false, bool IsDivider = false);
    private static readonly Lazy<Language[]> Languages = new(CreateLanguages);
    private static readonly string[] AiProviders = ["OpenAI", "Anthropic", "Google Gemini", "Ollama"];
    private const string DefaultOllamaUrl = "http://10.0.2.2:11434";
    private const string DefaultOllamaModel = "qwen3:4b";
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("de-DE");
    private readonly Color ink = Color.Rgb(41, 75, 112);
    private readonly Color accent = Color.Rgb(201, 223, 242);
    private readonly Color pageColor = Color.Rgb(245, 249, 253);

    private sealed class LanguageListAdapter(MainActivity activity, Action<string> removeFavorite, Action<Language> selectLanguage)
        : ArrayAdapter<string>(activity, Android.Resource.Layout.SimpleListItem1, new List<string>())
    {
        private readonly List<LanguageRow> rows = [];

        public Language? LanguageAt(int position) => rows[position].Language;

        public void SetRows(IEnumerable<LanguageRow> items)
        {
            rows.Clear();
            rows.AddRange(items);
            SetNotifyOnChange(false);
            Clear();
            foreach (var row in rows)
                Add(row.Language?.Code ?? string.Empty);
            NotifyDataSetChanged();
        }

        public override bool IsEnabled(int position) => rows[position].Language != null;

        public override View GetView(int position, View? convertView, ViewGroup? parent)
        {
            var row = rows[position];
            if (row.IsDivider)
            {
                var divider = new View(activity);
                divider.SetBackgroundColor(Color.Rgb(205, 220, 234));
                var dividerLayout = new LinearLayout(activity);
                dividerLayout.SetPadding(activity.Dp(4), activity.Dp(8), activity.Dp(4), activity.Dp(8));
                dividerLayout.AddView(divider, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, activity.Dp(1)));
                return dividerLayout;
            }

            var language = row.Language!;
            var layout = new LinearLayout(activity) { Orientation = Orientation.Horizontal };
            layout.SetGravity(GravityFlags.CenterVertical);
            layout.SetPadding(activity.Dp(4), 0, activity.Dp(4), 0);
            layout.SetMinimumHeight(activity.Dp(52));
            layout.Clickable = true;
            layout.Click += (_, _) => selectLanguage(language);
            if (row.IsFavorite)
            {
                var star = activity.Text("★", 18, true);
                star.Gravity = GravityFlags.Center;
                star.SetTextColor(Color.Rgb(226, 174, 50));
                star.ContentDescription = $"Favorit entfernen: {language.Name}";
                star.Clickable = true;
                star.Focusable = true;
                var starBackground = new GradientDrawable();
                starBackground.SetColor(activity.accent);
                starBackground.SetCornerRadius(activity.Dp(10));
                star.Background = new RippleDrawable(ColorStateList.ValueOf(Color.Rgb(164, 196, 224)), starBackground, null);
                star.Click += (_, _) => removeFavorite(language.Code);
                layout.AddView(star, new LinearLayout.LayoutParams(activity.Dp(40), activity.Dp(40)));
            }
            else
                layout.AddView(new View(activity), new LinearLayout.LayoutParams(activity.Dp(40), activity.Dp(40)));

            var flag = activity.Text(language.Flag, 22);
            flag.Gravity = GravityFlags.Center;
            flag.Clickable = true;
            flag.Click += (_, _) => selectLanguage(language);
            layout.AddView(flag, new LinearLayout.LayoutParams(activity.Dp(40), activity.Dp(40)));

            var name = activity.Text(language.Name == language.NativeName
                ? language.Name : $"{language.Name} · {language.NativeName} ({language.Code})", 16);
            name.SetSingleLine(true);
            name.SetPadding(activity.Dp(4), 0, 0, 0);
            name.Clickable = true;
            name.Click += (_, _) => selectLanguage(language);
            layout.AddView(name, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1));
            return layout;
        }
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ActionBar?.Hide();
        if (savedInstanceState != null)
            selectedDate = DateTime.FromBinary(savedInstanceState.GetLong("selectedDate", DateTime.Today.ToBinary())).Date;
        OpenDiary();
    }

    private void OpenDiary()
    {
        try
        {
            database = DiaryStorage.Open(this, LearningLanguage.Code);
            ShowEntries();
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            Android.Util.Log.Error("Kiary", ex.ToString());
            var dialog = new AlertDialog.Builder(this);
            dialog.SetTitle("Speicher nicht verfügbar");
            dialog.SetMessage("Das Tagebuch konnte nicht geöffnet werden. Prüfe insbesondere, ob die SD-Karte verfügbar ist.\n\n" + ex.Message);
            dialog.SetCancelable(false);
            dialog.SetPositiveButton("Erneut versuchen", (_, _) => OpenDiary());
            dialog.SetNegativeButton("Beenden", (_, _) => Finish());
            dialog.Show();
        }
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        outState.PutLong("selectedDate", selectedDate.ToBinary());
    }

    public override void OnBackPressed()
    {
        if (closeActiveSelection != null)
            closeActiveSelection();
        else if (isConfiguring)
            ShowEntries();
        else
            base.OnBackPressed();
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e?.ActionMasked == MotionEventActions.Down)
            handleActiveSelectionTouch?.Invoke(e);
        return base.DispatchTouchEvent(e);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Android.Content.PM.Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != MicrophonePermissionRequestCode)
            return;
        if (grantResults.Length > 0 && grantResults[0] == Android.Content.PM.Permission.Granted)
            StartSpeechRecognition(microphoneLanguageCode);
        else
        {
            microphoneTarget = null;
            microphoneLanguageCode = null;
            ShowMessage("Mikrofonzugriff benötigt", "Erlaube den Mikrofonzugriff, um Spracheingabe zu verwenden.");
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != SpeechRecognitionRequestCode)
            return;
        if (resultCode == Result.Ok && microphoneTarget != null)
        {
            var recognized = data?.GetStringArrayListExtra(Android.Speech.RecognizerIntent.ExtraResults)?.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(recognized))
            {
                var separator = string.IsNullOrWhiteSpace(microphoneTarget.Text) ? "" : " ";
                microphoneTarget.Append(separator + recognized);
            }
        }
        microphoneTarget = null;
        microphoneLanguageCode = null;
    }

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density + 0.5f);

    private LinearLayout Page()
    {
        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var padding = Dp(16);
        page.SetPadding(padding, padding, padding, padding);
        page.SetBackgroundColor(pageColor);
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
            page.SetOnApplyWindowInsetsListener(new PageInsetsListener(padding));
        return page;
    }

    [SupportedOSPlatform("android35.0")]
    private sealed class PageInsetsListener(int padding) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View? view, WindowInsets? insets)
        {
            ArgumentNullException.ThrowIfNull(view);
            ArgumentNullException.ThrowIfNull(insets);
            var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
            view.SetPadding(padding + bars.Left, padding + bars.Top, padding + bars.Right, padding + bars.Bottom);
            return insets;
        }
    }

    private Drawable RoundedBackground(Color color, bool interactive = false)
    {
        var shape = new GradientDrawable();
        shape.SetColor(color);
        shape.SetCornerRadius(Dp(12));
        shape.SetStroke(Dp(1), Color.Rgb(176, 204, 229));
        return interactive ? new RippleDrawable(ColorStateList.ValueOf(Color.Rgb(164, 196, 224)), shape, null) : shape;
    }

    private TextView Text(string text, int size, bool bold = false)
    {
        var view = new TextView(this) { Text = text, TextSize = size };
        view.SetTextColor(ink);
        if (bold) view.SetTypeface(null, TypefaceStyle.Bold);
        return view;
    }

    private ImageButton IconButton(int icon, string description, EventHandler handler)
    {
        var button = new ImageButton(this) { ContentDescription = description };
        button.SetImageResource(icon);
        button.SetPadding(Dp(12), Dp(12), Dp(12), Dp(12));
        button.Background = RoundedBackground(accent, true);
        button.Click += handler;
        return button;
    }

    private TextView NavigationItem(string text, int size, string description, EventHandler handler)
    {
        var view = Text(text, size, true);
        view.Gravity = GravityFlags.Center;
        view.Clickable = true;
        view.Focusable = true;
        view.ContentDescription = description;
        view.Click += handler;
        return view;
    }

    private static Language[] CreateLanguages()
    {
        var preferredRegions = new Dictionary<string, string>
        {
            ["en"] = "GB", ["fr"] = "FR", ["es"] = "ES", ["it"] = "IT", ["de"] = "DE"
        };
        return CultureInfo.GetCultures(CultureTypes.NeutralCultures)
            .Where(info => !string.IsNullOrEmpty(info.Name))
            .Select(info =>
            {
                string? region = preferredRegions.GetValueOrDefault(info.Name);
                if (region == null)
                {
                    try
                    {
                        var specific = CultureInfo.CreateSpecificCulture(info.Name);
                        if (!specific.IsNeutralCulture)
                            region = new RegionInfo(specific.Name).TwoLetterISORegionName;
                    }
                    catch (ArgumentException)
                    {
                        // Some languages have no corresponding regional culture.
                    }
                }
                var flag = region is { Length: 2 } && region.All(c => c >= 'A' && c <= 'Z')
                    ? string.Concat(region.Select(c => char.ConvertFromUtf32(0x1F1E6 + c - 'A')))
                    : "🌐";
                return new Language(info.Name, info.DisplayName, info.NativeName, flag);
            })
            .OrderBy(language => language.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(language => language.Code, StringComparer.Ordinal)
            .ToArray();
    }

    private Language LearningLanguage
    {
        get
        {
            var code = GetSharedPreferences("settings", FileCreationMode.Private)!.GetString("learningLanguage", "en");
            return Languages.Value.FirstOrDefault(language => language.Code == code)
                ?? new Language(code ?? "en", code ?? "en", code ?? "en", "🌐");
        }
    }

    private HashSet<string> FavoriteLanguageCodes()
    {
        var stored = GetSharedPreferences("settings", FileCreationMode.Private)!
            .GetStringSet("favoriteLanguages", new HashSet<string>());
        return new HashSet<string>(stored ?? new HashSet<string>(), StringComparer.Ordinal);
    }

    private void SaveFavoriteLanguageCodes(HashSet<string> favorites) =>
        GetSharedPreferences("settings", FileCreationMode.Private)!.Edit()!
            .PutStringSet("favoriteLanguages", favorites)!.Apply();

    private string SelectedAiProvider
    {
        get
        {
            var selected = GetSharedPreferences("settings", FileCreationMode.Private)!.GetString("aiProvider", AiProviders[0]);
            return AiProviders.FirstOrDefault(provider => provider == selected) ?? AiProviders[0];
        }
    }

    private static (string Symbol, Color Color) AiProviderIcon(string provider) => provider switch
    {
        "OpenAI" => ("∞", Color.Rgb(16, 163, 127)),
        "Anthropic" => ("✳", Color.Rgb(204, 119, 34)),
        "Google Gemini" => ("✦", Color.Rgb(66, 133, 244)),
        "Ollama" => ("🦙", Color.Rgb(41, 75, 112)),
        _ => ("✦", Color.Rgb(41, 75, 112))
    };

    private void ShowEntries()
    {
        closeActiveSelection = null;
        handleActiveSelectionTouch = null;
        isConfiguring = false;
        var page = Page();
        var header = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.AddView(IconButton(Resource.Drawable.chevron_left, "Zum Vortag", (_, _) =>
        {
            selectedDate = selectedDate.AddDays(-1);
            ShowEntries();
        }), new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var language = LearningLanguage;
        var flag = NavigationItem(language.Flag, 23, $"Lernsprache: {language.Name}. Einstellungen öffnen", (_, _) => ShowSettings());
        flag.Background = RoundedBackground(accent, true);
        var flagLayout = new LinearLayout.LayoutParams(Dp(48), Dp(48));
        flagLayout.LeftMargin = Dp(6);
        header.AddView(flag, flagLayout);
        var dateText = selectedDate.ToString("dddd, d. MMMM yyyy", culture);
        var dateLabel = NavigationItem(dateText, 15, $"{dateText}. Datum auswählen", (_, _) => ShowDatePicker());
        dateLabel.SetMaxLines(2);
        dateLabel.Background = RoundedBackground(Color.White, true);
        var dateLayout = new LinearLayout.LayoutParams(0, Dp(48), 1);
        dateLayout.LeftMargin = Dp(6);
        dateLayout.RightMargin = Dp(6);
        header.AddView(dateLabel, dateLayout);
        header.AddView(IconButton(Resource.Drawable.chevron_right, "Zum Folgetag", (_, _) =>
        {
            selectedDate = selectedDate.AddDays(1);
            ShowEntries();
        }), new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        page.AddView(header);

        var scroll = new ScrollView(this);
        entriesScroll = scroll;
        entriesContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        entriesContainer.SetPadding(0, Dp(16), 0, 0);
        scroll.AddView(entriesContainer);
        page.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1));

        SetContentView(page);
        LoadEntries();
    }

    private void LoadEntries()
    {
        var entries = entriesContainer!;
        entries.RemoveAllViews();
        try
        {
            var date = selectedDate;
            var language = LearningLanguage;
            var items = database!.GetEntries(date, language.Code);
            foreach (var entry in items)
            {
                if (entries.ChildCount > 0)
                {
                    var divider = new View(this);
                    divider.SetBackgroundColor(Color.Rgb(205, 218, 231));
                    var dividerLayout = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1));
                    dividerLayout.TopMargin = Dp(8);
                    dividerLayout.BottomMargin = Dp(8);
                    entries.AddView(divider, dividerLayout);
                }
                var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
                card.SetPadding(0, Dp(8), 0, Dp(8));
                var source = AddLanguageInputRow(card, SystemLanguage, "Text in Systemsprache", entry.Source, date, language.Code, entry.Id, true);
                var target = AddLanguageInputRow(card, language, "Text in Zielsprache", entry.Target, date, language.Code, entry.Id, false);
                var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                actions.SetGravity(GravityFlags.CenterVertical);
                var send = IconButton(Resource.Drawable.send, "Eintrag senden", (_, _) => { });
                actions.AddView(send, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
                var status = Text("", 14, true);
                status.Gravity = GravityFlags.Center;
                status.SetSingleLine(true);
                actions.AddView(status, new LinearLayout.LayoutParams(0, Dp(48), 1));
                actions.AddView(IconButton(Resource.Drawable.delete, "Eintrag löschen", (_, _) => DeleteEntry(date, language.Code, entry)),
                    new LinearLayout.LayoutParams(Dp(48), Dp(48)));
                card.AddView(actions);
                var summary = Text(entry.Summary, 14);
                summary.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                card.AddView(summary);
                var explanation = Text(entry.Explanation, 14);
                explanation.SetTextIsSelectable(true);
                explanation.Visibility = ViewStates.Gone;
                var explanationToggle = NavigationItem("⌄ Details", 14, "Ausführliche KI-Erklärung ein- oder ausklappen", (_, _) => { });
                explanationToggle.Visibility = string.IsNullOrWhiteSpace(entry.Explanation) ? ViewStates.Gone : ViewStates.Visible;
                explanationToggle.Click += (_, _) =>
                {
                    explanation.Visibility = explanation.Visibility == ViewStates.Visible ? ViewStates.Gone : ViewStates.Visible;
                    explanationToggle.Text = explanation.Visibility == ViewStates.Visible ? "⌃ Details" : "⌄ Details";
                };
                explanationToggle.Gravity = GravityFlags.Left | GravityFlags.CenterVertical;
                explanationToggle.SetPadding(Dp(8), Dp(8), Dp(8), Dp(8));
                card.AddView(explanationToggle);
                explanation.SetPadding(Dp(8), 0, Dp(8), Dp(8));
                card.AddView(explanation);
                UpdateEntryStatus(status, entry.Status);
                send.Click += async (_, _) => await SendEntry(date, language.Code, entry, source, target, status, summary, explanation, explanationToggle, send);
                var layout = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
                entries.AddView(card, layout);
            }
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            ShowError("Die Einträge konnten nicht geladen werden.", ex);
            return;
        }

        var addEntry = Text("＋", 16, true);
        addEntry.Gravity = GravityFlags.Center;
        addEntry.Clickable = true;
        addEntry.Focusable = true;
        addEntry.ContentDescription = "Neuen Eintrag erstellen";
        addEntry.Background = PillBackground(accent);
        addEntry.Click += (_, _) => CreateBlankEntry();
        var addRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        addRow.AddView(addEntry, new LinearLayout.LayoutParams(0, Dp(48), 1));
#if DEBUG
        var jsonLayout = new LinearLayout.LayoutParams(Dp(48), Dp(48));
        jsonLayout.LeftMargin = Dp(6);
        addRow.AddView(IconButton(Resource.Drawable.document, "Letzte KI-Anfrage und Antwort als JSON anzeigen", (_, _) => ShowLastAiExchange()), jsonLayout);
#endif
        var addLayout = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(48));
        addLayout.BottomMargin = Dp(12);
        entries.AddView(addRow, addLayout);
    }

    private EditText AddLanguageInputRow(LinearLayout card, Language language, string hint, string value, DateTime date, string learningLanguage, string entryId, bool isSource)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        var flag = Text(language.Flag, 22);
        flag.Gravity = GravityFlags.Center;
        flag.ContentDescription = language.Name;
        row.AddView(flag, new LinearLayout.LayoutParams(Dp(40), Dp(48)));
        var input = new EditText(this) { Hint = "✏️", ContentDescription = hint, Text = value };
        input.SetTextColor(ink);
        input.InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextFlagMultiLine | Android.Text.InputTypes.TextFlagCapSentences;
        input.SetMinLines(1);
        input.SetMaxLines(4);
        row.AddView(input, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        var microphone = new ImageButton(this) { ContentDescription = $"{hint} per Mikrofon eingeben" };
        microphone.SetImageResource(Resource.Drawable.microphone);
        microphone.SetBackgroundColor(Color.Transparent);
        microphone.SetPadding(Dp(10), Dp(12), Dp(10), Dp(12));
        microphone.Click += (_, _) => RequestSpeechInput(input, language.Code);
        row.AddView(microphone, new LinearLayout.LayoutParams(Dp(44), Dp(48)));
        var rowLayout = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        rowLayout.TopMargin = Dp(4);
        card.AddView(row, rowLayout);
        input.TextChanged += (_, _) =>
        {
            try
            {
                database!.UpdateText(date, learningLanguage, entryId, isSource ? input.Text ?? "" : null, isSource ? null : input.Text ?? "");
            }
            catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
            {
                ShowError("Der Eintrag konnte nicht gespeichert werden.", ex);
            }
        };
        return input;
    }

    private Language SystemLanguage
    {
        get
        {
            var locale = Resources.Configuration.Locales.Get(0);
            var culture = CultureInfo.GetCultureInfo(locale.ToLanguageTag());
            string flag = "🌐";
            try
            {
                var specific = culture.IsNeutralCulture ? CultureInfo.CreateSpecificCulture(culture.Name) : culture;
                var region = new RegionInfo(specific.Name).TwoLetterISORegionName;
                if (region.Length == 2 && region.All(c => c >= 'A' && c <= 'Z'))
                    flag = string.Concat(region.Select(c => char.ConvertFromUtf32(0x1F1E6 + c - 'A')));
            }
            catch (ArgumentException)
            {
            }
            return new Language(culture.Name, culture.DisplayName, culture.NativeName, flag);
        }
    }

    private void RequestSpeechInput(EditText target, string languageCode)
    {
        microphoneTarget = target;
        microphoneLanguageCode = languageCode;
        if (CheckSelfPermission(Android.Manifest.Permission.RecordAudio) != Android.Content.PM.Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.RecordAudio }, MicrophonePermissionRequestCode);
            return;
        }
        StartSpeechRecognition(languageCode);
    }

    private void StartSpeechRecognition(string? languageCode = null)
    {
        try
        {
            var intent = new Intent(Android.Speech.RecognizerIntent.ActionRecognizeSpeech);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguageModel, Android.Speech.RecognizerIntent.LanguageModelFreeForm);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguage, languageCode ?? SystemLanguage.Code);
            StartActivityForResult(intent, SpeechRecognitionRequestCode);
        }
        catch (ActivityNotFoundException ex)
        {
            microphoneTarget = null;
            microphoneLanguageCode = null;
            ShowError("Auf diesem Gerät ist keine Spracherkennung verfügbar.", ex);
        }
    }

    private void CreateBlankEntry()
    {
        try
        {
            database!.CreateDraft(selectedDate, LearningLanguage.Code);
            LoadEntries();
            var scroll = entriesScroll;
            scroll?.Post(() => scroll.FullScroll(FocusSearchDirection.Down));
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            ShowError("Der neue Eintrag konnte nicht erstellt werden.", ex);
        }
    }

    private async Task SendEntry(DateTime date, string language, Entry entry, EditText source, EditText target,
        TextView status, TextView summary, TextView explanation, TextView explanationToggle, ImageButton send)
    {
        if (string.IsNullOrWhiteSpace(source.Text))
        {
            source.Error = "Bitte zuerst einen Text in deiner Systemsprache eingeben.";
            source.RequestFocus();
            return;
        }

        send.Enabled = false;
        var provider = SelectedAiProvider;
        try
        {
            database!.UpdateResponse(date, language, entry.Id, 1, "Die Anfrage wird gesendet.", "");
            summary.Text = "Die Anfrage wird gesendet.";
            explanation.Text = "";
            explanationToggle.Visibility = ViewStates.Gone;
            UpdateEntryStatus(status, 1);

            database.UpdateResponse(date, language, entry.Id, 2, "Die Texte werden geprüft.", "");
            summary.Text = "Die Texte werden geprüft.";
            UpdateEntryStatus(status, 2);

            var review = await new AiProviderClient().ReviewAsync(provider, GetAiApiKey(provider),
                SystemLanguage.Name, LearningLanguage.Name, source.Text!.Trim(), target.Text!.Trim(),
                GetOllamaUrl().Trim(), GetOllamaModel().Trim());
            database.UpdateResponse(date, language, entry.Id, review.Status, review.Summary, review.Explanation);
            summary.Text = review.Summary;
            explanation.Text = review.Explanation;
            explanationToggle.Visibility = ViewStates.Visible;
            UpdateEntryStatus(status, review.Status);
        }
        catch (AiProviderException ex)
        {
            if (StoreAiFailure(date, language, entry, status, summary, explanation, explanationToggle, ex.Message))
                ShowMessage("KI-Anfrage fehlgeschlagen", ex.Message);
        }
        catch (HttpRequestException ex)
        {
            var message = "Der KI-Anbieter ist nicht erreichbar. Prüfe die Internetverbindung und versuche es erneut.";
            if (StoreAiFailure(date, language, entry, status, summary, explanation, explanationToggle, message))
                ShowMessage("KI-Anfrage fehlgeschlagen", message);
            Android.Util.Log.Error("Kiary", ex.ToString());
        }
        catch (TaskCanceledException ex)
        {
            var message = "Die Anfrage an den KI-Anbieter hat zu lange gedauert. Versuche es erneut.";
            if (StoreAiFailure(date, language, entry, status, summary, explanation, explanationToggle, message))
                ShowMessage("KI-Anfrage fehlgeschlagen", message);
            Android.Util.Log.Error("Kiary", ex.ToString());
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            ShowError("Die KI-Antwort konnte nicht gespeichert werden.", ex);
        }
        finally
        {
            send.Enabled = true;
        }
    }

    private bool StoreAiFailure(DateTime date, string language, Entry entry, TextView status, TextView summary,
        TextView explanation, TextView explanationToggle, string message)
    {
        try
        {
            database!.UpdateResponse(date, language, entry.Id, 8, message, "");
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            ShowError("Der Fehlerstatus konnte nicht gespeichert werden.", ex);
            return false;
        }
        summary.Text = message;
        explanation.Text = "";
        explanationToggle.Visibility = ViewStates.Gone;
        UpdateEntryStatus(status, 8);
        return true;
    }

    private string GetAiApiKey(string provider) => GetSharedPreferences("settings", FileCreationMode.Private)!
        .GetString($"aiApiKey:{provider}", "") ?? "";

    private void UpdateEntryStatus(TextView status, int state)
    {
        var (icon, label, color) = state switch
        {
            1 => ("◌", "Senden…", Color.Rgb(41, 75, 112)),
            2 => ("◌", "KI denkt…", Color.Rgb(41, 75, 112)),
            3 => ("★", "Korrekt", Color.Rgb(16, 163, 127)),
            4 => ("●", "Korrekt (Stil)", Color.Rgb(66, 133, 244)),
            5 => ("◐", "Kleine Fehler", Color.Rgb(204, 119, 34)),
            6 => ("△", "Fehlerhaft", Color.Rgb(204, 119, 34)),
            7 => ("×", "Stark fehlerhaft", Color.Rgb(190, 50, 50)),
            8 => ("⚠", "KI-Fehler", Color.Rgb(190, 50, 50)),
            9 => ("✦", "Lernhilfe bereit", Color.Rgb(66, 133, 244)),
            _ => ("○", "Bereit", ink)
        };
        status.Text = $"{icon}  {label}";
        status.SetTextColor(color);
        status.ContentDescription = label;
    }

    private void ShowDatePicker()
    {
        var dialog = new DatePickerDialog(this, (_, args) =>
        {
            selectedDate = args.Date.Date;
            ShowEntries();
        }, selectedDate.Year, selectedDate.Month - 1, selectedDate.Day);
        dialog.Show();
    }

    private void ShowSettings()
    {
        isConfiguring = true;
        var page = Page();
        var header = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.AddView(IconButton(Resource.Drawable.chevron_left, "Zurück zum Tagebuch", (_, _) => ShowEntries()),
            new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var heading = new ImageView(this) { ContentDescription = "Einstellungen" };
        heading.SetImageResource(Resource.Drawable.settings);
        heading.SetPadding(Dp(12), Dp(12), Dp(12), Dp(12));
        header.AddView(heading, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        page.AddView(header);

        bool keyboardWasVisible = false;
        var aiSelectionHeading = Text("🤖☁️", 18, true);
        aiSelectionHeading.SetPadding(0, Dp(16), 0, Dp(8));
        page.AddView(aiSelectionHeading);
        var providerRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        providerRow.SetGravity(GravityFlags.CenterVertical);
        var selectedProvider = Text("", 23, true);
        selectedProvider.Gravity = GravityFlags.Center;
        selectedProvider.ImportantForAccessibility = ImportantForAccessibility.No;
        providerRow.AddView(selectedProvider, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var providerSearch = new EditText(this) { Hint = SelectedAiProvider, ContentDescription = $"AI-Anbieter suchen, ausgewählt: {SelectedAiProvider}" };
        providerSearch.SetTextColor(ink);
        providerSearch.InputType = Android.Text.InputTypes.ClassText;
        providerSearch.SetSingleLine();
        providerRow.AddView(providerSearch, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        var providerList = new ListView(this) { ChoiceMode = ChoiceMode.Single, Visibility = ViewStates.Gone };
        var providerAdapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleListItemSingleChoice, new List<string>());
        providerList.Adapter = providerAdapter;
        var filteredProviders = new List<string>();
        void UpdateProviders()
        {
            var query = (providerSearch.Text ?? "").Trim();
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            filteredProviders.Clear();
            filteredProviders.AddRange(AiProviders.Where(provider => compare.IndexOf(provider, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));
            providerAdapter.SetNotifyOnChange(false);
            providerAdapter.Clear();
            foreach (var provider in filteredProviders)
                providerAdapter.Add(provider);
            var selectedIndex = filteredProviders.IndexOf(SelectedAiProvider);
            providerList.ClearChoices();
            if (selectedIndex >= 0)
                providerList.SetItemChecked(selectedIndex, true);
            providerAdapter.NotifyDataSetChanged();
        }
        void CloseProviderSearch()
        {
            closeActiveSelection = null;
            handleActiveSelectionTouch = null;
            keyboardWasVisible = false;
            providerList.Visibility = ViewStates.Gone;
            providerSearch.Text = "";
            page.RequestFocus();
            var keyboard = (Android.Views.InputMethods.InputMethodManager?)GetSystemService(InputMethodService);
            keyboard?.HideSoftInputFromWindow(providerSearch.WindowToken, 0);
        }
        TextView? changeProvider = null;
        void OpenProviderSearch()
        {
            if (closeActiveSelection != null && closeActiveSelection != CloseProviderSearch)
                closeActiveSelection();
            UpdateProviders();
            providerList.Visibility = ViewStates.Visible;
            closeActiveSelection = CloseProviderSearch;
            handleActiveSelectionTouch = e =>
            {
                if (ContainsTouch(providerSearch, e) || ContainsTouch(selectedProvider, e) || (changeProvider != null && ContainsTouch(changeProvider, e)))
                    return;
                if (ContainsTouch(providerList, e))
                {
                    var location = new int[2];
                    providerList.GetLocationOnScreen(location);
                    if (providerList.PointToPosition((int)e.RawX - location[0], (int)e.RawY - location[1]) != ListView.InvalidPosition)
                        return;
                }
                CloseProviderSearch();
            };
        }
        changeProvider = NavigationItem("🔄️", 20, "AI-Anbieter wechseln", (_, _) =>
        {
            if (closeActiveSelection == CloseProviderSearch)
            {
                CloseProviderSearch();
                return;
            }
            providerSearch.Text = "";
            providerSearch.RequestFocus();
            OpenProviderSearch();
            var keyboard = (Android.Views.InputMethods.InputMethodManager?)GetSystemService(InputMethodService);
            keyboard?.ShowSoftInput(providerSearch, Android.Views.InputMethods.ShowFlags.Implicit);
        });
        providerRow.AddView(changeProvider!, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        UpdateAiProviderIcon(selectedProvider, SelectedAiProvider);
        void UpdateProviderDescription()
        {
            providerSearch.Hint = SelectedAiProvider;
            providerSearch.ContentDescription = $"AI-Anbieter suchen, ausgewählt: {SelectedAiProvider}";
        }
        var apiKeyRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        apiKeyRow.SetGravity(GravityFlags.CenterVertical);
        var apiKeyIcon = Text("🔑", 22);
        apiKeyIcon.Gravity = GravityFlags.Center;
        apiKeyIcon.ImportantForAccessibility = ImportantForAccessibility.No;
        apiKeyRow.AddView(apiKeyIcon, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var apiKeyInput = new EditText(this)
        {
            Hint = "API-Schlüssel",
            InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextVariationPassword
        };
        apiKeyInput.SetTextColor(ink);
        apiKeyInput.SetSingleLine(true);
        apiKeyRow.AddView(apiKeyInput, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        bool updatingApiKey = false;
        apiKeyInput.TextChanged += (_, _) =>
        {
            if (updatingApiKey)
                return;
            var editor = GetSharedPreferences("settings", FileCreationMode.Private)!.Edit()!;
            var key = apiKeyInput.Text?.Trim() ?? "";
            if (key.Length == 0)
                editor.Remove($"aiApiKey:{SelectedAiProvider}");
            else
                editor.PutString($"aiApiKey:{SelectedAiProvider}", key);
            editor.Apply();
        };
        var ollamaSettings = new LinearLayout(this) { Orientation = Orientation.Vertical };
        void AddOllamaField(int iconResource, string description, string value, string preference, Android.Text.InputTypes inputType)
        {
            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            var icon = new ImageView(this) { ImportantForAccessibility = ImportantForAccessibility.No };
            icon.SetImageResource(iconResource);
            icon.SetPadding(Dp(12), Dp(12), Dp(12), Dp(12));
            row.AddView(icon, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
            var input = new EditText(this) { ContentDescription = description, Hint = description, InputType = inputType, Text = value };
            input.SetTextColor(ink);
            input.SetSingleLine(true);
            input.TextChanged += (_, _) => GetSharedPreferences("settings", FileCreationMode.Private)!.Edit()!
                .PutString(preference, input.Text ?? "")!.Apply();
            row.AddView(input, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
            ollamaSettings.AddView(row);
        }
        AddOllamaField(Resource.Drawable.url, "Ollama-Serveradresse", GetOllamaUrl(), "ollamaUrl",
            Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextVariationUri);
        AddOllamaField(Resource.Drawable.ai_model, "Ollama-Modellname", GetOllamaModel(), "ollamaModel",
            Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextFlagNoSuggestions);
        void UpdateProviderSettingsDescription()
        {
            var provider = SelectedAiProvider;
            var isOllama = provider == "Ollama";
            apiKeyRow.Visibility = isOllama ? ViewStates.Gone : ViewStates.Visible;
            ollamaSettings.Visibility = isOllama ? ViewStates.Visible : ViewStates.Gone;
            apiKeyInput.ContentDescription = $"API-Schlüssel für {provider}";
            updatingApiKey = true;
            apiKeyInput.Text = isOllama ? "" : GetAiApiKey(provider);
            updatingApiKey = false;
        }
        UpdateProviderSettingsDescription();
        providerSearch.FocusChange += (_, args) =>
        {
            if (args.HasFocus)
                OpenProviderSearch();
        };
        providerSearch.Click += (_, _) => OpenProviderSearch();
        providerSearch.TextChanged += (_, _) => UpdateProviders();
        providerList.ItemClick += (_, args) =>
        {
            var provider = filteredProviders[args.Position];
            GetSharedPreferences("settings", FileCreationMode.Private)!.Edit()!
                .PutString("aiProvider", provider)!.Apply();
            UpdateAiProviderIcon(selectedProvider, provider);
            UpdateProviderDescription();
            UpdateProviderSettingsDescription();
            CloseProviderSearch();
        };
        page.AddView(providerRow);
        page.AddView(providerList, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1));
        page.AddView(apiKeyRow);
        page.AddView(ollamaSettings);

        var languageHeading = Text("🌍💬", 18, true);
        languageHeading.SetPadding(0, Dp(16), 0, Dp(8));
        page.AddView(languageHeading);
        var searchRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        searchRow.SetGravity(GravityFlags.CenterVertical);
        var selectedFlag = Text(LearningLanguage.Flag, 23);
        selectedFlag.Gravity = GravityFlags.Center;
        selectedFlag.ImportantForAccessibility = ImportantForAccessibility.No;
        searchRow.AddView(selectedFlag, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var search = new EditText(this) { Hint = LearningLanguage.Name, ContentDescription = $"Sprache suchen, ausgewählt: {LearningLanguage.Name}" };
        search.SetTextColor(ink);
        search.InputType = Android.Text.InputTypes.ClassText;
        search.SetSingleLine();
        searchRow.AddView(search, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        var list = new ListView(this) { ChoiceMode = ChoiceMode.Single, Visibility = ViewStates.Gone };
        LanguageListAdapter? adapter = null;
        void SelectLanguage(Language language)
        {
            var favorites = FavoriteLanguageCodes();
            favorites.Add(language.Code);
            GetSharedPreferences("settings", FileCreationMode.Private)!.Edit()!
                .PutString("learningLanguage", language.Code)!
                .PutStringSet("favoriteLanguages", favorites)!.Apply();
            selectedFlag.Text = language.Flag;
            search.Hint = language.Name;
            search.ContentDescription = $"Sprache suchen, ausgewählt: {language.Name}";
            CloseSearch();
        }
        void RemoveFavorite(string code)
        {
            var favorites = FavoriteLanguageCodes();
            if (favorites.Remove(code))
                SaveFavoriteLanguageCodes(favorites);
            UpdateLanguages();
        }
        void UpdateLanguages()
        {
            var query = (search.Text ?? "").Trim();
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            bool Matches(string value) => compare.IndexOf(value, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
            var settings = GetSharedPreferences("settings", FileCreationMode.Private)!;
            var favorites = FavoriteLanguageCodes();
            if (!settings.GetBoolean("favoriteLanguagesInitialized", false))
            {
                favorites.Add(LearningLanguage.Code);
                settings.Edit()!.PutStringSet("favoriteLanguages", favorites)!
                    .PutBoolean("favoriteLanguagesInitialized", true)!.Apply();
            }

            var matching = Languages.Value
                .Where(language => Matches(language.Name) || Matches(language.NativeName) || Matches(language.Code))
                .ToArray();
            var favoriteLanguages = matching.Where(language => favorites.Contains(language.Code)).ToArray();
            var otherLanguages = matching.Where(language => !favorites.Contains(language.Code)).ToArray();
            var rows = new List<LanguageRow>();
            rows.AddRange(favoriteLanguages.Select(language => new LanguageRow(language, true)));
            if (favoriteLanguages.Length > 0 && otherLanguages.Length > 0)
                rows.Add(new LanguageRow(null, IsDivider: true));
            rows.AddRange(otherLanguages.Select(language => new LanguageRow(language)));

            adapter!.SetRows(rows);
            var selectedIndex = rows.FindIndex(row => row.Language?.Code == LearningLanguage.Code);
            list.ClearChoices();
            if (selectedIndex >= 0)
                list.SetItemChecked(selectedIndex, true);
        }
        adapter = new LanguageListAdapter(this, RemoveFavorite, SelectLanguage);
        list.Adapter = adapter;
        TextView? changeLanguage = null;
        void CloseSearch()
        {
            closeActiveSelection = null;
            handleActiveSelectionTouch = null;
            keyboardWasVisible = false;
            list.Visibility = ViewStates.Gone;
            search.Text = "";
            page.RequestFocus();
            var keyboard = (Android.Views.InputMethods.InputMethodManager?)GetSystemService(InputMethodService);
            keyboard?.HideSoftInputFromWindow(search.WindowToken, 0);
        }
        bool ContainsTouch(View view, MotionEvent e)
        {
            var location = new int[2];
            view.GetLocationOnScreen(location);
            return e.RawX >= location[0] && e.RawX < location[0] + view.Width
                && e.RawY >= location[1] && e.RawY < location[1] + view.Height;
        }
        void OpenSearch()
        {
            UpdateLanguages();
            list.Visibility = ViewStates.Visible;
            if (closeActiveSelection != null && closeActiveSelection != CloseSearch)
                closeActiveSelection();
            closeActiveSelection = CloseSearch;
            handleActiveSelectionTouch = e =>
            {
                if (ContainsTouch(search, e) || (changeLanguage != null && ContainsTouch(changeLanguage, e)))
                    return;
                if (ContainsTouch(list, e))
                {
                    var location = new int[2];
                    list.GetLocationOnScreen(location);
                    if (list.PointToPosition((int)e.RawX - location[0], (int)e.RawY - location[1]) != ListView.InvalidPosition)
                        return;
                }
                CloseSearch();
            };
        }
        changeLanguage = NavigationItem("🔄️", 20, "Sprache ändern", (_, _) =>
        {
            if (closeActiveSelection == CloseSearch)
            {
                CloseSearch();
                return;
            }
            search.Text = "";
            search.RequestFocus();
            OpenSearch();
            var keyboard = (Android.Views.InputMethods.InputMethodManager?)GetSystemService(InputMethodService);
            keyboard?.ShowSoftInput(search, Android.Views.InputMethods.ShowFlags.Implicit);
        });
        searchRow.AddView(changeLanguage, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var searchLayout = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        searchLayout.TopMargin = Dp(16);
        page.AddView(searchRow, searchLayout);
        search.FocusChange += (_, args) =>
        {
            if (args.HasFocus)
                OpenSearch();
        };
        search.Click += (_, _) => OpenSearch();
        search.TextChanged += (_, _) => UpdateLanguages();
        list.ItemClick += (_, args) =>
        {
            var language = adapter.LanguageAt(args.Position);
            if (language != null)
                SelectLanguage(language);
        };
        page.AddView(list, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1));
        page.FocusableInTouchMode = true;
        page.ViewTreeObserver!.GlobalLayout += (_, _) =>
        {
            if (closeActiveSelection == null)
                return;
            bool keyboardVisible;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
                keyboardVisible = page.RootWindowInsets?.IsVisible(WindowInsets.Type.Ime()) == true;
            else
            {
                using var visibleFrame = new Rect();
                page.GetWindowVisibleDisplayFrame(visibleFrame);
                var screenHeight = Math.Max(page.RootView!.Height, Resources!.DisplayMetrics!.HeightPixels);
                keyboardVisible = screenHeight - visibleFrame.Bottom > Dp(100);
            }
            if (keyboardWasVisible && !keyboardVisible)
                closeActiveSelection?.Invoke();
            else
                keyboardWasVisible = keyboardVisible;
        };
        SetContentView(page);
        page.RequestFocus();
    }

    private string GetOllamaUrl() => GetSharedPreferences("settings", FileCreationMode.Private)!
        .GetString("ollamaUrl", DefaultOllamaUrl) ?? DefaultOllamaUrl;

    private string GetOllamaModel() => GetSharedPreferences("settings", FileCreationMode.Private)!
        .GetString("ollamaModel", DefaultOllamaModel) ?? DefaultOllamaModel;

    private void UpdateAiProviderIcon(TextView icon, string provider)
    {
        var providerIcon = AiProviderIcon(provider);
        icon.Text = providerIcon.Symbol;
        icon.SetTextColor(providerIcon.Color);
        icon.ContentDescription = $"AI-Anbieter: {provider}. Anbieter wechseln";
    }

    private Drawable PillBackground(Color color)
    {
        var shape = new GradientDrawable();
        shape.SetColor(color);
        shape.SetCornerRadius(Dp(24));
        shape.SetStroke(Dp(1), Color.Rgb(176, 204, 229));
        return new RippleDrawable(ColorStateList.ValueOf(Color.Rgb(164, 196, 224)), shape, null);
    }

    private void ShowMessage(string title, string message)
    {
        new AlertDialog.Builder(this).SetTitle(title).SetMessage(message)
            .SetPositiveButton("OK", (_, _) => { }).Show();
    }

    #if DEBUG
    private void ShowLastAiExchange()
    {
        var exchange = AiProviderClient.LastExchange;
        if (exchange == null)
        {
            ShowMessage("KI-Anfrage und Antwort", "Es wurde noch keine KI-Anfrage gesendet.");
            return;
        }

        var response = exchange.Response == null
            ? "Noch keine Antwort erhalten oder die Übertragung ist fehlgeschlagen."
            : $"HTTP {exchange.StatusCode}\n{FormatJson(exchange.Response)}";
        var message = $"Anfrage (JSON):\n{FormatJson(exchange.Request)}\n\nAntwort:\n{response}";
        new AlertDialog.Builder(this).SetTitle("KI-Anfrage und Antwort").SetMessage(message)
            .SetPositiveButton("Kopieren", (_, _) =>
            {
                if (GetSystemService(ClipboardService) is not ClipboardManager clipboard)
                {
                    ShowMessage("Kopieren fehlgeschlagen", "Die Zwischenablage ist nicht verfügbar.");
                    return;
                }
                clipboard.PrimaryClip = ClipData.NewPlainText("KI-Anfrage und Antwort", message);
                if (!OperatingSystem.IsAndroidVersionAtLeast(33))
                    Toast.MakeText(this, "In die Zwischenablage kopiert", ToastLength.Short)?.Show();
            })
            .SetNegativeButton("Schließen", (_, _) => { }).Show();
    }

    private static string FormatJson(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                json.WriteTo(writer);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return text;
        }
    }
#endif

    private void DeleteEntry(DateTime date, string language, Entry entry)
    {
        try
        {
            database!.Delete(date, language, entry.Id);
            LoadEntries();
        }
        catch (Exception ex) when (DiaryStorage.IsStorageError(ex))
        {
            ShowError("Der Eintrag konnte nicht gelöscht werden.", ex);
        }
    }

    private void ShowError(string message, Exception ex)
    {
        Android.Util.Log.Error("Kiary", ex.ToString());
        new AlertDialog.Builder(this).SetTitle("Fehler").SetMessage(message + "\n\n" + ex.Message)
            .SetPositiveButton("OK", (_, _) => { }).Show();
    }
}

internal sealed class DiaryDatabase : SQLiteOpenHelper
{
    public DiaryDatabase(Context context) : base(context, "diary.db", null, 2) { }

    public override void OnCreate(SQLiteDatabase? db)
    {
        ArgumentNullException.ThrowIfNull(db);
        db.ExecSQL("CREATE TABLE entries (id INTEGER PRIMARY KEY AUTOINCREMENT, created_at INTEGER NOT NULL, title TEXT NOT NULL, body TEXT NOT NULL, source_text TEXT NOT NULL DEFAULT '', target_text TEXT NOT NULL DEFAULT '', status INTEGER NOT NULL DEFAULT 0, explanation TEXT NOT NULL DEFAULT '')");
    }

    public override void OnUpgrade(SQLiteDatabase? db, int oldVersion, int newVersion)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (oldVersion < 2)
        {
            db.ExecSQL("ALTER TABLE entries ADD COLUMN source_text TEXT NOT NULL DEFAULT ''");
            db.ExecSQL("ALTER TABLE entries ADD COLUMN target_text TEXT NOT NULL DEFAULT ''");
            db.ExecSQL("ALTER TABLE entries ADD COLUMN status INTEGER NOT NULL DEFAULT 0");
            db.ExecSQL("ALTER TABLE entries ADD COLUMN explanation TEXT NOT NULL DEFAULT ''");
            db.ExecSQL("UPDATE entries SET source_text = CASE WHEN title <> '' THEN title ELSE body END, target_text = CASE WHEN title <> '' THEN body ELSE '' END");
        }
    }

    public List<(DateTime Date, Entry Entry)> GetAllEntries()
    {
        var result = new List<(DateTime, Entry)>();
        using var cursor = ReadableDatabase!.RawQuery(
            "SELECT id, created_at, source_text, target_text, status, explanation FROM entries", null)!;
        while (cursor.MoveToNext())
        {
            var createdAt = cursor.GetLong(1);
            var date = DateTimeOffset.FromUnixTimeMilliseconds(createdAt).LocalDateTime.Date;
            result.Add((date, new Entry("legacy-" + cursor.GetLong(0).ToString(CultureInfo.InvariantCulture), createdAt,
                cursor.GetString(2)!, cursor.GetString(3)!, cursor.GetInt(4), cursor.GetString(5)!)));
        }
        return result;
    }
}