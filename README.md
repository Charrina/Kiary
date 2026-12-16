<div align="center">

<img src="Kiary/Resources/kiary-appicon-1024.png" alt="Kiary App-Symbol" width="160">

# Kiary

**Dein zweisprachiges Tagebuch – mit KI-Unterstützung für bessere Texte.**

Schreibe jeden Tag in deiner Sprache und lerne eine weitere Sprache mit direkten Rückmeldungen zu Grammatik, Wortwahl und Alternativen.

[Starten](#-schnellstart) · [Funktionen](#-funktionen) · [Datenschutz](#-datenschutz) · [Für Entwickler](#-für-entwickler)

</div>

## 📱 Vorschau

<p align="center">
  <img src="docs/screenshots/diary.png" alt="Kiary Tagebuchansicht" width="260">
  &nbsp;&nbsp;
  <img src="docs/screenshots/details.png" alt="Kiary KI-Details" width="260">
  &nbsp;&nbsp;
  <img src="docs/screenshots/settings.png" alt="Kiary Einstellungen" width="260">
</p>

*Illustrative App-Darstellungen – die Gestaltung folgt der Android-Oberfläche von Kiary.*

## ✨ Funktionen

- **Tagebuch für mehrere Sprachen:** Schreibe jeden Tag in deiner Systemsprache und deiner ausgewählten Zielsprache.
- **Einfacher Tageswechsel:** Mit den Pfeilen oder der Kalenderauswahl springst du zu jedem Datum.
- **Spracherkennung:** Sprich deine Einträge direkt in Androids Spracheingabe.
- **KI-Rückmeldung auf Knopfdruck:** Erhalte einen allgemeinen Status und eine kurze, verständliche Bewertung.
- **Ausführliche Details:** Grammatik, Wortbedeutungen und eine verbesserte vollständige Übersetzung werden auf Wunsch eingeblendet.
- **KI-Anbieter frei wählbar:** OpenAI, Anthropic, Google Gemini oder Ollama.
- **Lokale Speicherung:** Einträge werden automatisch beim Schreiben gespeichert.
- **Mehrere Lernsprachen:** Favoriten helfen beim schnellen Wechsel zwischen Sprachen.

## 🚀 Schnellstart

### 1. Kiary installieren

Über Visual Studio oder eine APK installieren. Für eine eigene Android-APK siehe [Android-APK veröffentlichen](#android-apk-veröffentlichen).

### 2. Lernsprache wählen

1. Tippe auf die **Flagge** oben in der Tagebuchansicht.
2. Wähle deine **Lernsprache**.
3. Suche bei Bedarf über das Lupen-/Schriftfeld oder verwende Favoriten.

### 3. KI-Anbieter einrichten

1. Öffne die **Einstellungen** über die Flagge.
2. Wähle unter **KI-Anbieter** OpenAI, Anthropic, Google Gemini oder Ollama.
3. Bei einem Cloud-Anbieter deinen API-Schlüssel eintragen.
4. Bei Ollama Serveradresse und Modellname eintragen.

Der API-Schlüssel wird in den privaten Android-Einstellungen der App gespeichert.

### 4. Eintrag schreiben

1. Tippe auf **＋**, um einen neuen Eintrag anzulegen.
2. Trage einen Text in deiner Systemsprache ein und optional eine Übersetzung in deiner Zielsprache.
3. Tippe optional auf das Mikrofon neben einem Feld.
4. Tippe auf **Senden**. Mit einer Übersetzung erhältst du eine Bewertung; ohne Übersetzung erstellt die KI interessante Vokabeln samt Übersetzung, notwendige Grammatik und eine Beispielübersetzung.
5. Öffne **Details**, wenn du die ausführliche Rückmeldung oder Lernhilfe sehen möchtest.

Die KI soll Übersetzungen sachlich und streng auf Grammatik, Wortwahl und Bedeutung prüfen. Korrekte Alternativen und optionale Stilverbesserungen werden von echten Fehlern unterschieden. Die fünf Statusstufen reichen von vollständig korrekt bis stark fehlerhaft; es wird keine Punktzahl angezeigt. Ist das Feld der Lernsprache leer, erstellt die KI stattdessen eine Lernhilfe. Die Zuverlässigkeit hängt vom gewählten Modell ab: Auch KI-Bewertungen können Fehler übersehen oder falsche Hinweise geben.

Einträge werden beim Schreiben lokal gespeichert. Das Papierkorb-Symbol löscht den jeweiligen Eintrag sofort ohne Rückfrage.

## 🔒 Datenschutz

- Tagebuchtexte werden lokal als Monatsdateien gespeichert.
- Es erfolgt keine automatische Synchronisierung oder Android-Cloud-Sicherung.
- Texte werden nur nach deinem bewussten Tippen auf **Senden** an den gewählten KI-Anbieter übertragen.
- Für Cloud-Anbieter gelten zusätzlich dessen Datenschutz- und Nutzungsbedingungen.
- API-Schlüssel und App-Einstellungen liegen in den privaten Android-Einstellungen der App.

Die Daten werden nicht zusätzlich verschlüsselt. Sichere wichtige Inhalte deshalb separat und verwende für Cloud-KI keine personenbezogenen oder vertraulichen Informationen.

## 💾 Speicherort

Einträge werden als JSON pro Monat gespeichert:

```text
JJJJ-MM.json
JJJJ-MM-TT / Sprachcode / Einträge
```

Ist eine beschreibbare SD-Karte verfügbar, verwendet Kiary deren app-spezifisches Verzeichnis:

```text
Android/data/com.companyname.Kiary/files/diary
```

Andernfalls wird der private interne App-Speicher verwendet:

```text
files/diary
```

Der Speicherort wird einmalig festgelegt. Eine spätere SD-Karte wird nicht automatisch eingebunden und bestehende Daten werden nicht verschoben.

Beim ersten Start nach einer Migration werden vorhandene SQLite-Einträge einmalig der damals gewählten Lernsprache zugeordnet und in die Monatsdateien übernommen. Die alte Datenbank wird danach nicht mehr aktualisiert.

## 🛠 Für Entwickler

### Voraussetzungen

- Visual Studio mit .NET-Android-Workload
- Android-SDK, API 36
- Android-Gerät oder Emulator ab API 24 (Android 7.0)

### Projekt starten

Öffne `Kiary.slnx` und starte das Projekt `Kiary` auf einem Gerät oder Emulator.

In Debug-Builds zeigt das Dokument-Symbol neben **＋** den JSON-Inhalt der zuletzt gesendeten KI-Anfrage und die HTTP-Antwort. Über **Kopieren** lassen sich beide in die Zwischenablage übernehmen. Die Daten bleiben ansonsten nur bis zum Beenden des App-Prozesses im Arbeitsspeicher; API-Schlüssel und HTTP-Header werden nicht angezeigt. Kopierte Inhalte können Tagebuchtexte enthalten und über die Zwischenablage auch außerhalb der App verfügbar sein.

Alternativ über die Kommandozeile:

```powershell
dotnet build Kiary\Kiary.csproj
```

### Android-APK veröffentlichen

```powershell
dotnet publish Kiary\Kiary.csproj -c Release -f net10.0-android -p:AndroidPackageFormats=apk
```

Die veröffentlichte APK befindet sich unter:

```text
Kiary\bin\Release\net10.0-android\publish\com.companyname.Kiary-Signed.apk
```

Ohne eigene Signaturkonfiguration verwendet die APK den lokalen Android-Debugschlüssel. Für eine dauerhafte Verteilung wird ein eigener, sicher aufbewahrter Signaturschlüssel empfohlen. Updates müssen mit einem zur bestehenden Installation passenden Schlüssel signiert sein.
