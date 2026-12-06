using System.Globalization;

namespace CyberAxonDesk;

/// <summary>
/// Every user-visible string, as T(Italian, English). Priority: --lang=it|en on the command line, then the language
/// chosen in the app (settings.json), then Windows' display language; anything else falls back to English.
/// Strings are resolved once at startup, so changing language restarts the app.
/// </summary>
public static class L
{
    // Must stay first: static fields initialise in textual order.
    static readonly int Lang = Detect();

    // Then the translation for languages other than Italian and English (Lang/<code>.json, embedded), keyed by the English text.
    static readonly IReadOnlyDictionary<string, string>? Table = LoadTable(AppSettings.Languages[Lang]);

    static int Detect()
    {
        var forced = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))?[7..];
        var chosen = AppSettings.Load().Language;
        var code = forced ?? (chosen.Length > 0 ? chosen : SystemCode(CultureInfo.CurrentUICulture));
        int index = Array.FindIndex(AppSettings.Languages, l => l.Equals(code, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 1 : index;
    }

    /// <summary>The app's code for a Windows display language: two letters, except Chinese, which has two scripts.</summary>
    public static string SystemCode(CultureInfo culture)
    {
        if (culture.TwoLetterISOLanguageName != "zh") return culture.TwoLetterISOLanguageName;
        bool traditional = culture.Name.Contains("Hant", StringComparison.OrdinalIgnoreCase) || culture.Name is "zh-TW" or "zh-HK" or "zh-MO";
        return traditional ? "zh-Hant" : "zh-Hans";
    }

    /// <summary>Lang/xx.json, embedded in the exe: { "English text": "translation" }. Missing entries stay in English.</summary>
    public static IReadOnlyDictionary<string, string>? LoadTable(string code)
    {
        if (code is "it" or "en") return null;
        using var stream = typeof(L).Assembly.GetManifestResourceStream($"Lang.{code}.json");
        return stream == null ? null : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
    }

    public static string Code => AppSettings.Languages[Lang];
    static string T(string it, string en) => Lang == 0 ? it : Lang == 1 ? en : Table?.GetValueOrDefault(en) ?? en;
    public static string Ietf => Code switch { "it" => "it-IT", "en" => "en-US", "zh-Hans" => "zh-CN", "zh-Hant" => "zh-TW", "pt" => "pt-BR", "ar" => "ar-SA", "ja" => "ja-JP", "ko" => "ko-KR", var c => c };
    /// <summary>Arabic is written right to left: the windows mirror their layout.</summary>
    public static bool RightToLeft => Code == "ar";

    /// <summary>Each language's own name, as the language menu shows it.</summary>
    public static string NativeName(string code) => code switch
    {
        "it" => "Italiano", "en" => "English", "de" => "Deutsch", "es" => "Español", "fr" => "Français", "pt" => "Português",
        "pl" => "Polski", "ru" => "Русский", "ja" => "日本語", "ko" => "한국어", "zh-Hans" => "简体中文", "zh-Hant" => "繁體中文", "ar" => "العربية",
        _ => code,
    };
    /// <summary>Fills a string's {0}…, with numbers and dates written as in the app's language (not Windows').</summary>
    public static string F(string format, params object[] args) => string.Format(Culture, format, args);

    /// <summary>The app's language as a culture, for numbers ("1.5 s" in English, "1,5 s" in Italian).</summary>
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Ietf);

    // ---- window ----------------------------------------------------------------------------------
    public static readonly string Minimize = T("Riduci a icona", "Minimize");
    public static readonly string Maximize = T("Ingrandisci", "Maximize");
    public static readonly string CloseToTray = T("Chiudi (resta attiva nell'area di notifica)", "Close (keeps running in the notification area)");
    public static readonly string LanguageTitle = T("Lingua", "Language");
    public static readonly string SystemLanguage = T("Lingua di sistema", "System language");

    // Settings window
    public static readonly string SettingsTitle = T("Impostazioni", "Settings");
    public static readonly string Close = T("Chiudi", "Close");
    public static readonly string CloseAndQuit = T("Chiudi ed esci", "Close and exit");
    public static readonly string RestartNow = T("Riavvia ora", "Restart now");
    public static readonly string StartAndClose = T("Avvio e chiusura", "Start and close");
    public static readonly string CloseToTrayTitle = T("Chiudendo la finestra resta attiva", "Keep running when the window closes");
    public static readonly string CloseToTrayHint = T("Resta nell'area di notifica e i tasti del D3 continuano a funzionare. Disattivato: chiudere la finestra chiude l'app (lo schermo del D3 resta acceso).",
                                                      "It stays in the notification area and the D3's keys keep working. Off: closing the window exits the app (the D3's screen stays on).");
    public static readonly string UpdatesTitle = T("Aggiornamenti", "Updates");
    public static readonly string CheckAtStart = T("Controlla gli aggiornamenti all'avvio", "Check for updates at start");
    public static readonly string CheckAtStartHint = T("Al massimo una volta al giorno chiede a GitHub se c'è una versione nuova e te lo dice: non scarica né installa nulla da sola. Non invia dati personali.",
                                                       "At most once a day it asks GitHub whether a new version is out and tells you: it downloads and installs nothing by itself. No personal data is sent.");
    public static readonly string CheckNow = T("Controlla ora", "Check now");
    public static readonly string Checking = T("Controllo in corso…", "Checking…");
    public static readonly string OpenDownloadPage = T("Apri la pagina di download", "Open the download page");
    public static readonly string UpdateAvailable = T("È disponibile CyberAxon Desk {0}. «Scarica e installa» la scarica da GitHub, controlla che sia il file pubblicato (SHA-256) e la installa: impostazioni e tasti restano, l'app si riapre da sola.",
                                                      "CyberAxon Desk {0} is out. \"Download and install\" gets it from GitHub, checks it is the published file (SHA-256) and installs it: settings and keys stay, the app reopens by itself.");
    public static readonly string UpdateAvailablePageOnly = T("È disponibile CyberAxon Desk {0}. Scarica l'installer dalla pagina e avvialo: mantiene impostazioni e tasti.",
                                                              "CyberAxon Desk {0} is out. Download the installer from the page and run it: it keeps your settings and keys.");
    public static readonly string DownloadAndInstall = T("Scarica e installa ({0:0.0} MB)", "Download and install ({0:0.0} MB)");
    public static readonly string WhatsNew = T("Novità", "What's new");
    public static readonly string Downloading = T("Download della versione {0}…", "Downloading version {0}…");
    public static readonly string Installing = T("Verificata. Avvio dell'installazione: l'app si chiude e si riapre al termine.", "Verified. Starting the installer: the app closes and reopens when it is done.");
    public static readonly string UpdateFailed = T("Aggiornamento non riuscito: {0}", "Update failed: {0}");
    public static readonly string UpToDate = T("Hai l'ultima versione ({0}). Ultimo controllo: {1}.", "You have the latest version ({0}). Last checked: {1}.");
    public static readonly string UpdateCheckFailed = T("Controllo non riuscito: GitHub non raggiungibile. Riprova più tardi.", "Check failed: GitHub could not be reached. Try again later.");
    public static readonly string UpdateBalloon = T("È disponibile la versione {0}. Clicca per scaricarla e installarla dalle Impostazioni.",
                                                    "Version {0} is out. Click to download and install it from Settings.");
    public static readonly string DataAndLog = T("Dati e log", "Data and log");
    public static readonly string OpenDataFolder = T("Apri la cartella dei dati", "Open the data folder");
    public static readonly string LogHint = T("Il log registra cosa fanno l'app e il D3, senza password né testi scritti: allegalo alle segnalazioni dei problemi.",
                                              "The log records what the app and the D3 do, with no passwords or typed text: attach it to bug reports.");
    public static readonly string ExportKeys = T("Esporta i tasti…", "Export keys…");
    public static readonly string ImportKeys = T("Importa i tasti…", "Import keys…");
    public static readonly string BackupHint = T("Un file .zip con tutte le pagine e le icone personalizzate, per un backup o per un altro PC. Le password salvate nei tasti vanno reinserite su un altro account o PC.",
                                                 "A .zip with every page and custom icon, as a backup or for another PC. Passwords saved in keys must be entered again on another account or PC.");
    public static readonly string BackupFilter = T("Tasti di CyberAxon Desk (*.zip)|*.zip", "CyberAxon Desk keys (*.zip)|*.zip");
    public static readonly string KeysExported = T("Tasti esportati.", "Keys exported.");
    public static readonly string ImportConfirm = T("Il file contiene {0} pagine di tasti. Sostituiscono quelle attuali (che vengono prima salvate in CyberAxonData\\backups) e l'app si riavvia. Continuare?",
                                                    "The file holds {0} key pages. They replace the current ones (saved first in CyberAxonData\\backups) and the app restarts. Continue?");
    public static readonly string ErrNotABackup = T("non è un file di tasti di CyberAxon Desk", "not a CyberAxon Desk keys file");
    public static readonly string ErrBackup = T("Operazione non riuscita: {0}", "That did not work: {0}");
    public static readonly string AboutTitle = T("Informazioni", "About");
    public static readonly string AboutText = T("App non ufficiale e open source (licenza MIT) per il RayCue CyberAxon D3. Non affiliata a RayCue né a Mirabox.",
                                                "Unofficial, open-source app (MIT licence) for the RayCue CyberAxon D3. Not affiliated with RayCue or Mirabox.");
    public static readonly string ReportProblem = T("Segnala un problema", "Report a problem");
    public static readonly string ReleaseNotes = T("Novità delle versioni", "Release notes");
    public static readonly string VersionLine = T("CyberAxon Desk {0}", "CyberAxon Desk {0}");

    // ---- device ----------------------------------------------------------------------------------
    public static readonly string Connected = T("Collegato", "Connected");
    public static readonly string ConnectedExperimental = T(
        "Collegato · modello sperimentale {0}, non testato: segnala cosa funziona",
        "Connected · experimental model {0}, untested: please report what works");
    public static readonly string Searching = T("In attesa del dispositivo…", "Waiting for the device…");
    public static readonly string ConnectHint = T("Collega il CyberAxon D3 con il cavo USB-C dati.", "Connect the CyberAxon D3 with its USB-C data cable.");
    public static readonly string ScreenShows = T("Sullo schermo: {0}", "On screen: {0}");
    public static readonly string Orientation = T("ORIENTAMENTO", "ORIENTATION");
    public static readonly string PortsLeft = T("Schermo a sinistra", "Screen on the left");
    public static readonly string PortsRight = T("Schermo a destra", "Screen on the right");
    public static readonly string OrientationSaved = T("Orientamento salvato nel D3.", "Orientation saved in the D3.");
    public static readonly string BrightnessTitle = T("LUMINOSITÀ DELLO SCHERMO", "SCREEN BRIGHTNESS");
    public static readonly string BrightnessHint = T("I LED si accendono e spengono solo con il tasto del D3: il PC non li comanda.",
        "The LEDs are switched only with the D3's button: the PC cannot control them.");
    public static readonly string StartScreen = T("ALL'AVVIO DELL'APP MOSTRA", "WHEN THE APP STARTS SHOW");
    public static readonly string StartScreenHint = T("All'avvio dell'app, di solito con il PC. Dopo blocco, sospensione o riaccensione del D3 torna l'ultima schermata.",
                                                      "When the app starts, usually with the PC. After a lock, sleep or the D3 powering back on, the last screen comes back.");
    public static readonly string StartWithWindows = T("Avvia con Windows", "Start with Windows");
    public static readonly string StartWithWindowsHint = T("Parte nell'area di notifica, senza finestra.", "Starts in the notification area, without a window.");
    public static readonly string RayCueRunning = T(
        "L'app RayCue è aperta: due app insieme si contendono il D3. Chiudila e toglila dall'avvio automatico di Windows.",
        "The RayCue app is open: two apps at once fight over the D3. Close it and remove it from Windows startup.");
    public static readonly string CloseRayCue = T("Chiudi l'app RayCue", "Close the RayCue app");
    public static readonly string RayCueElevated = T(
        "L'app RayCue è avviata come amministratore: chiudila dalla sua icona nell'area di notifica.",
        "The RayCue app runs as administrator: close it from its notification-area icon.");

    // ---- tabs ------------------------------------------------------------------------------------
    public static readonly string KeysTab = T("Tasti", "Keys");
    public static readonly string ScreensaversTab = T("Salvaschermi", "Screensavers");
    public static readonly string Screensaver = T("Salvaschermo", "Screensaver");
    public static readonly string TabFollowsDevice = T("Lo schermo del D3 segue la scheda aperta", "The D3's screen follows the open tab");

    // ---- keys ------------------------------------------------------------------------------------
    public static readonly string Page = T("Pagina", "Page");
    public static readonly string AddPage = T("Nuova pagina", "New page");
    public static readonly string RemovePage = T("Elimina pagina", "Delete page");
    public static readonly string ConfirmRemovePage = T("Eliminare la pagina {0} con i suoi tasti?", "Delete page {0} and its keys?");
    public static readonly string KeyN = T("Tasto {0}", "Key {0}");
    public static readonly string KeyOnPage = T("Tasto {0} · pagina {1}", "Key {0} · page {1}");
    public static readonly string SelectKeyHint = T("Seleziona un tasto per modificarlo.", "Select a key to edit it.");
    public static readonly string EmptyKeyHint = T("Tasto vuoto: trascinaci un'azione dall'elenco a destra, o fai doppio clic su un'azione.",
        "Empty key: drag an action onto it from the list on the right, or double-click an action.");
    public static readonly string ChangeIcon = T("Cambia icona", "Change icon");
    public static readonly string DefaultIcon = T("Icona standard", "Standard icon");
    public static readonly string ClearKey = T("Svuota tasto", "Clear key");
    public static readonly string KeyLabel = T("Testo sul tasto", "Text on the key");
    public static readonly string KeyLabelPlaceholder = T("Facoltativo: compare sotto l'icona", "Optional: shown under the icon");
    public static readonly string PressShortcut = T("premi la combinazione", "press the combination");
    public static readonly string Browse = T("Sfoglia…", "Browse…");
    public static readonly string Steps = T("Azioni in sequenza", "Actions in sequence");
    public static readonly string States = T("Stati", "States");
    public static readonly string MultiHint = T("Alla pressione le azioni partono una dopo l'altra. Usa «Attendi» per una pausa.",
        "On press the actions run one after the other. Use \"Wait\" for a pause.");
    public static readonly string ToggleHint = T("Ogni pressione esegue lo stato successivo: 1, 2, 1, 2…", "Each press runs the next state: 1, 2, 1, 2…");
    public static readonly string AddStep = T("Aggiungi azione", "Add action");
    public static readonly string AddState = T("Aggiungi stato", "Add state");
    public static readonly string StateN = T("Stato {0}", "State {0}");
    public static readonly string MoveUp = T("Sposta su", "Move up");
    public static readonly string MoveDown = T("Sposta giù", "Move down");
    public static readonly string Remove = T("Rimuovi", "Remove");
    public static readonly string DelayOnlyInMulti = T("«Attendi» si usa solo dentro una multi-azione.", "\"Wait\" is only used inside a multi-action.");
    public static readonly string Actions = T("Azioni", "Actions");
    public static readonly string ActionsHint = T("Trascina un'azione su un tasto, oppure seleziona il tasto e fai doppio clic sull'azione.",
        "Drag an action onto a key, or select the key and double-click the action.");
    public static readonly string SearchActions = T("Cerca un'azione", "Search actions");
    public static readonly string DragOrDoubleClick = T("Trascina su un tasto o fai doppio clic", "Drag onto a key or double-click");
    public static readonly string MicMuted = T("Microfono disattivato", "Microphone muted");
    public static readonly string MicOn = T("Microfono attivo", "Microphone on");
    public static readonly string NoMicrophone = T("Nessun microfono trovato", "No microphone found");

    // ---- screensavers ----------------------------------------------------------------------------
    public static readonly string ScreensaversIntro = T(
        "Il D3 conserva tre salvaschermi nella sua memoria: sul dispositivo si passa dall'uno all'altro con uno swipe. Va bene qualsiasi immagine: viene ritagliata a 320 × 240 e girata per te.",
        "The D3 keeps three screensavers in its memory: on the device you move between them with a swipe. Any picture will do: it is cropped to 320 × 240 and turned for you.");
    public static readonly string ScreensaverN = T("Salvaschermo {0}", "Screensaver {0}");
    public static readonly string SaverUnknown = T("Nessuna anteprima: il D3 non permette di rileggere le immagini che ha in memoria", "No preview: the D3 cannot send back the pictures in its memory");
    public static readonly string Gallery = T("GALLERIA", "GALLERY");
    public static readonly string SaverGalleryHint = T("Clicca un'immagine per inviarla al salvaschermo {0} (selezionato)", "Click a picture to send it to screensaver {0} (selected)");
    public static readonly string GifGalleryHint = T("Clicca una GIF per inviarla al D3", "Click a GIF to send it to the D3");
    public static readonly string GallerySendTip = T("Clicca per inviare · tasto destro per rimuovere dalla galleria", "Click to send · right-click to remove from the gallery");
    public static readonly string RemoveFromGallery = T("Rimuovi dalla galleria", "Remove from the gallery");
    public static readonly string AddPictures = T("Aggiungi immagini", "Add pictures");
    public static readonly string AddGifs = T("Aggiungi GIF", "Add GIFs");
    public static readonly string WaitUpload = T("Attendi la fine dell'invio in corso.", "Wait for the current upload to finish.");
    public static readonly string SaverDone = T("Salvaschermo {0} aggiornato.", "Screensaver {0} updated.");

    // ---- GIF -------------------------------------------------------------------------------------
    public static readonly string GifIntro = T(
        "Una sola animazione, salvata nel D3. Va bene qualsiasi GIF, anche ottimizzata o di un'altra misura: viene adattata a 320 × 240 mantenendo la sua velocità.",
        "One animation, stored in the D3. Any GIF will do, optimised or of another size: it is fitted to 320 × 240 and keeps its speed.");
    public static readonly string CurrentGif = T("ANIMAZIONE ATTUALE", "CURRENT ANIMATION");
    public static readonly string GifUnknown = T("Nessuna anteprima: il D3 non permette di rileggere l'animazione che ha in memoria.", "No preview: the D3 cannot send back the animation in its memory.");
    public static readonly string GifInfoLine = T("{0} fotogrammi · {1:0.0} s per ciclo", "{0} frames · {1:0.0} s per loop");
    public static readonly string DropGif = T("Trascina qui una GIF", "Drop a GIF here");
    public static readonly string Converting = T("Conversione…", "Converting…");
    public static readonly string Sending = T("Invio: {0} fotogrammi, {1:0.0} s, {2} KB…", "Sending: {0} frames, {1:0.0} s, {2} KB…");
    public static readonly string GifRestarting = T("Ricevuta. Il D3 si riavvia qualche secondo per caricarla.", "Received. The D3 restarts for a few seconds to load it.");
    public static readonly string GifDone = T("GIF aggiornata.", "GIF updated.");
    public static readonly string GifNotes = T(
        "Durante l'invio non scollegare il D3. Dopo la ricezione il dispositivo si riavvia da solo e torna sulla GIF.",
        "Do not unplug the D3 while sending. After receiving it the device restarts by itself and comes back on the GIF.");

    // ---- files -----------------------------------------------------------------------------------
    public static readonly string ImageFilter = T("Immagini|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|Tutti i file|*.*", "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|All files|*.*");
    public static readonly string GifFilter = T("GIF animate|*.gif|Immagini|*.png;*.jpg;*.jpeg;*.bmp;*.webp", "Animated GIFs|*.gif|Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.webp");
    public static readonly string ProgramFilter = T("Programmi e collegamenti|*.exe;*.lnk;*.bat;*.cmd|Tutti i file|*.*", "Programs and shortcuts|*.exe;*.lnk;*.bat;*.cmd|All files|*.*");
    public static readonly string SoundFilter = T("Audio|*.mp3;*.wav;*.wma;*.m4a|Tutti i file|*.*", "Audio|*.mp3;*.wav;*.wma;*.m4a|All files|*.*");

    // ---- tray ------------------------------------------------------------------------------------
    public static readonly string TrayOpen = T("Apri CyberAxon Desk", "Open CyberAxon Desk");
    public static readonly string TrayShowSaver = T("Mostra il salvaschermo", "Show the screensaver");
    public static readonly string TrayShowKeys = T("Mostra i tasti", "Show the keys");
    public static readonly string TrayShowGif = T("Mostra la GIF", "Show the GIF");
    public static readonly string TrayExit = T("Esci", "Exit");
    public static readonly string TrayOpenLogs = T("Apri la cartella dei log", "Open the log folder");
    public static readonly string UnexpectedError = T("Errore imprevisto: {0}\n\nL'app continua a funzionare. Il dettaglio è nel log (icona nell'area di notifica → Apri la cartella dei log).",
                                                      "Unexpected error: {0}\n\nThe app keeps running. The details are in the log (notification-area icon → Open the log folder).");
    public static readonly string TrayHint = T("CyberAxon Desk resta attiva qui: i tasti del D3 continuano a funzionare.",
        "CyberAxon Desk keeps running here: the D3's keys keep working.");

    // ---- action catalogue --------------------------------------------------------------------------
    public static readonly string CatAudio = T("Audio e multimedia", "Audio and media");
    public static readonly string CatFlow = T("Flusso operativo", "Workflow");
    public static readonly string ActPageNext = T("Pagina successiva", "Next page");
    public static readonly string ActPagePrev = T("Pagina precedente", "Previous page");
    public static readonly string ActPageGo = T("Vai a pagina", "Go to page");
    public static readonly string ActShowScreensaver = T("Mostra salvaschermo", "Show screensaver");
    public static readonly string ActShowGif = T("Mostra GIF", "Show GIF");
    public static readonly string ActPlayPause = T("Riproduci / pausa", "Play / pause");
    public static readonly string ActNext = T("Traccia successiva", "Next track");
    public static readonly string ActPrev = T("Traccia precedente", "Previous track");
    public static readonly string ActStop = T("Interrompi", "Stop");
    public static readonly string ActVolumeUp = T("Alza il volume", "Volume up");
    public static readonly string ActVolumeDown = T("Abbassa il volume", "Volume down");
    public static readonly string ActMute = T("Disattiva audio", "Mute");
    public static readonly string ActMic = T("Microfono on/off", "Microphone on/off");
    public static readonly string ActPlaySound = T("Riproduci un suono", "Play a sound");
    public static readonly string ActOpen = T("Apri programma o file", "Open program or file");
    public static readonly string ActWebsite = T("Apri sito web", "Open website");
    public static readonly string ActHotkey = T("Scorciatoia da tastiera", "Keyboard shortcut");
    public static readonly string ActText = T("Scrivi testo", "Type text");
    public static readonly string ActDesktop = T("Mostra desktop", "Show desktop");
    public static readonly string ActLock = T("Blocca il PC", "Lock the PC");
    public static readonly string ActScreenshot = T("Cattura schermo", "Screenshot");
    public static readonly string ActTaskManager = T("Gestione attività", "Task Manager");
    public static readonly string ActExplorer = T("Esplora file", "File Explorer");
    public static readonly string ActCalculator = T("Calcolatrice", "Calculator");
    public static readonly string ActSettings = T("Impostazioni di Windows", "Windows Settings");
    public static readonly string ActMulti = T("Multi-azione", "Multi-action");
    public static readonly string ActToggle = T("Interruttore (alterna 2 azioni)", "Toggle (alternates 2 actions)");
    public static readonly string ActDelay = T("Attendi", "Wait");
    public static readonly string ParamPage = T("Numero di pagina", "Page number");
    public static readonly string ParamSound = T("File audio", "Audio file");
    public static readonly string ParamProgram = T("Programma, file o cartella", "Program, file or folder");
    public static readonly string ParamUrl = T("Indirizzo", "Address");
    public static readonly string ParamShortcut = T("Combinazione", "Combination");
    public static readonly string ParamText = T("Testo", "Text");
    public static readonly string ParamDelay = T("Millisecondi", "Milliseconds");

    // Long press, live keys, folders (Back), more OBS
    public static readonly string LongPressTitle = T("Pressione lunga", "Long press");
    public static readonly string LongPressHint = T("Tenendo premuto il tasto sul D3 per {0:0.0} s parte questa azione invece di quella normale (il tempo si cambia nelle Impostazioni).",
                                                    "Holding the key on the D3 for {0:0.0} s runs this action instead of the normal one (the time is set in Settings).");
    public static readonly string AddLongPress = T("Aggiungi un'azione", "Add an action");
    public static readonly string ActPageBack = T("Indietro (pagina precedente)", "Back (previous page)");
    public static readonly string CatLive = T("Tasti dinamici", "Live keys");
    public static readonly string ActClock = T("Orologio", "Clock");
    public static readonly string ParamClockFormat = T("Mostra", "Show");
    public static readonly string ClockTime = T("Ora e giorno", "Time and day");
    public static readonly string ClockSeconds = T("Ora con i secondi", "Time with seconds");
    public static readonly string ClockDate = T("Data", "Date");
    public static readonly string ActStopwatch = T("Cronometro", "Stopwatch");
    public static readonly string ActTimer = T("Timer", "Timer");
    public static readonly string ParamMinutes = T("Minuti", "Minutes");
    public static readonly string ActPageNumber = T("Numero di pagina", "Page number");
    public static readonly string LiveHint = T("Tocca per avviare o fermare; tieni premuto per azzerare.", "Tap to start or stop; hold to reset.");
    public static readonly string TimerDone = T("Timer di {0} minuti scaduto", "{0}-minute timer finished");
    public static readonly string ActObsSource = T("Mostra/nascondi sorgente", "Show/hide source");
    public static readonly string ParamObsSource = T("Nome della sorgente", "Source name");
    public static readonly string ActObsFilter = T("Filtro on/off", "Filter on/off");
    public static readonly string ParamObsFilter = T("Nome del filtro", "Filter name");
    public static readonly string ActObsMedia = T("Controllo multimediale", "Media control");
    public static readonly string ParamObsMediaSource = T("Sorgente multimediale", "Media source");
    public static readonly string ParamObsMediaAction = T("Azione", "Action");
    public static readonly string MediaPlayPause = T("Riproduci / pausa", "Play / pause");
    public static readonly string MediaRestart = T("Ricomincia", "Restart");
    public static readonly string MediaStop = T("Ferma", "Stop");
    public static readonly string ActObsStudioMode = T("Modalità studio on/off", "Studio mode on/off");
    public static readonly string ActObsTransition = T("Transizione (modalità studio)", "Transition (studio mode)");
    public static readonly string ActObsScreenshot = T("Screenshot di OBS", "OBS screenshot");
    public static readonly string ActObsReplayToggle = T("Buffer replay on/off", "Replay buffer on/off");
    public static readonly string ActObsChapter = T("Segna un capitolo", "Add a chapter marker");
    public static readonly string ActObsCollection = T("Cambia raccolta di scene", "Switch scene collection");
    public static readonly string ParamObsCollection = T("Nome della raccolta", "Collection name");
    public static readonly string ActObsProfile = T("Cambia profilo", "Switch profile");
    public static readonly string ParamObsProfile = T("Nome del profilo", "Profile name");
    public static readonly string PageAppHint = T("Programma della pagina: questa pagina compare da sola mentre il programma è in primo piano",
                                                  "Page's program: this page comes up by itself while the program is in front");
    public static readonly string PageAppNone = T("Nessun programma", "No program");
    public static readonly string PageAppChoose = T("Scegli il programma…", "Choose the program…");
    public static readonly string PageAppRemove = T("Scollega il programma", "Unlink the program");
    public static readonly string PageAppSet = T("La pagina {0} comparirà quando {1} è in primo piano.", "Page {0} will come up when {1} is in front.");
    public static readonly string ExeFilter = T("Programmi (*.exe)|*.exe", "Programs (*.exe)|*.exe");
    public static readonly string DarkWhenLockedTitle = T("Schermo del D3 spento con il PC bloccato", "D3 screen off while the PC is locked");
    public static readonly string DarkWhenLockedHint = T("Quando blocchi il PC o va in sospensione lo schermo del D3 si spegne, e si riaccende allo sblocco con la tua luminosità.",
                                                         "When you lock the PC or it goes to sleep the D3's screen goes dark, and comes back at your brightness when you unlock.");
    public static readonly string EnterAssigns = T("Invio: mette l'azione sul tasto selezionato", "Enter: puts the action on the selected key");
    public static readonly string SelectKeyFirst = T("Prima seleziona un tasto nella griglia.", "Select a key in the grid first.");
    public static readonly string ErrNoFilter = T("nessun filtro impostato", "no filter set");
    public static readonly string ErrNoName = T("nessun nome impostato", "no name set");

    // Toolbox (the official app's "Cassetta degli attrezzi"), sound devices, OBS Studio, Discord
    public static readonly string CatToolbox = T("Windows e strumenti", "Windows and tools");
    public static readonly string Collapse = T("Comprimi", "Collapse");
    public static readonly string Expand = T("Espandi", "Expand");
    public static readonly string Yes = T("Sì", "Yes");
    public static readonly string No = T("No", "No");
    public static readonly string ActClose = T("Chiudi programma", "Close program");
    public static readonly string ParamProgramToClose = T("Programma da chiudere", "Program to close");
    public static readonly string CloseHint = T("Vuoto: chiude la finestra in primo piano (come Alt+F4). Il programma viene chiuso come con la sua X, senza forzarlo.",
                                                "Empty: closes the window in front (like Alt+F4). The program is closed as with its own X, never forced.");
    public static readonly string ActHotkeySwitch = T("Alterna due scorciatoie", "Alternate two shortcuts");
    public static readonly string ParamShortcutFirst = T("Prima combinazione", "First combination");
    public static readonly string ParamShortcutSecond = T("Seconda combinazione", "Second combination");
    public static readonly string ActMouse = T("Evento del mouse", "Mouse event");
    public static readonly string ParamMouseEvent = T("Evento", "Event");
    public static readonly string MouseLeft = T("Clic sinistro", "Left click");
    public static readonly string MouseDouble = T("Doppio clic", "Double click");
    public static readonly string MouseRight = T("Clic destro", "Right click");
    public static readonly string MouseMiddle = T("Clic centrale", "Middle click");
    public static readonly string MouseWheelUp = T("Rotellina su", "Wheel up");
    public static readonly string MouseWheelDown = T("Rotellina giù", "Wheel down");
    public static readonly string ActPassword = T("Scrivi password", "Type password");
    public static readonly string ParamPassword = T("Password", "Password");
    public static readonly string PasswordHint = T("Salvata cifrata da Windows: solo il tuo account su questo PC può leggerla.",
                                                   "Saved encrypted by Windows: only your account on this PC can read it.");
    public static readonly string ParamPressEnter = T("Premi Invio dopo", "Press Enter afterwards");
    public static readonly string ErrNoPassword = T("nessuna password impostata", "no password set");
    public static readonly string PasswordUnreadable = T("password salvata non leggibile su questo account: reinseriscila", "the saved password cannot be read on this account: enter it again");
    public static readonly string ErrNotRunning = T("{0} non è in esecuzione", "{0} is not running");
    public static readonly string ErrNoShortcut = T("nessuna combinazione impostata", "no combination set");

    public static readonly string ActAudioOutput = T("Imposta uscita audio", "Set audio output");
    public static readonly string ActAudioOutputNext = T("Uscita audio successiva", "Next audio output");
    public static readonly string ActAudioInput = T("Imposta ingresso audio", "Set audio input");
    public static readonly string ParamOutputDevice = T("Dispositivo di uscita", "Output device");
    public static readonly string ParamInputDevice = T("Dispositivo di ingresso", "Input device");
    public static readonly string ChooseDevice = T("Scegli un dispositivo…", "Choose a device…");
    public static readonly string DeviceDisconnected = T("{0} (non collegato)", "{0} (not connected)");
    public static readonly string ErrNoDeviceChosen = T("nessun dispositivo scelto", "no device chosen");
    public static readonly string ErrDeviceMissing = T("{0} non è collegato", "{0} is not connected");
    public static readonly string ErrNoOutputs = T("nessuna uscita audio attiva", "no active audio output");

    public static readonly string ActObsRecord = T("Avvia/ferma registrazione", "Start/stop recording");
    public static readonly string ActObsRecordPause = T("Pausa registrazione", "Pause recording");
    public static readonly string ActObsStream = T("Avvia/ferma diretta", "Start/stop streaming");
    public static readonly string ActObsVirtualCam = T("Camera virtuale on/off", "Virtual camera on/off");
    public static readonly string ActObsReplay = T("Salva replay", "Save replay");
    public static readonly string ActObsScene = T("Cambia scena", "Switch scene");
    public static readonly string ParamObsScene = T("Nome della scena", "Scene name");
    public static readonly string ActObsMute = T("Audio sorgente on/off", "Source audio on/off");
    public static readonly string ParamObsInput = T("Nome della sorgente audio", "Audio source name");
    public static readonly string ObsInputHint = T("Come appare nel Mixer audio di OBS, es. «Mic/Aux» o «Audio desktop».", "As shown in OBS's Audio Mixer, e.g. \"Mic/Aux\" or \"Desktop Audio\".");
    public static readonly string ErrNoScene = T("nessuna scena impostata", "no scene set");
    public static readonly string ErrNoInput = T("nessuna sorgente impostata", "no source set");
    public static readonly string ObsConnectionTitle = T("Connessione a OBS", "OBS connection");
    public static readonly string ObsConnectionHint = T("Vale per tutti i tasti OBS. In OBS: Strumenti → Impostazioni server WebSocket → attiva il server; copia qui porta e password.",
                                                        "Shared by every OBS key. In OBS: Tools → WebSocket Server Settings → enable the server; copy its port and password here.");
    public static readonly string ObsAddress = T("Indirizzo", "Address");
    public static readonly string ObsPort = T("Porta", "Port");
    public static readonly string ObsPassword = T("Password del server", "Server password");
    public static readonly string ObsTest = T("Prova connessione", "Test connection");
    public static readonly string ObsConnected = T("Collegato a OBS {0}", "Connected to OBS {0}");
    public static readonly string ObsUnreachable = T("OBS non risponde: è aperto, con il server WebSocket attivo?", "OBS does not answer: is it open, with its WebSocket server enabled?");
    public static readonly string ObsNeedsPassword = T("OBS chiede una password: inseriscila nella connessione a OBS", "OBS asks for a password: enter it in the OBS connection");
    public static readonly string ObsWrongPassword = T("OBS ha rifiutato la password", "OBS refused the password");
    public static readonly string ObsRequestFailed = T("OBS ha rifiutato la richiesta (codice {0})", "OBS refused the request (code {0})");

    public static readonly string ActDiscordMute = T("Microfono Discord on/off", "Discord mute on/off");
    public static readonly string ActDiscordDeafen = T("Audio Discord on/off", "Discord deafen on/off");
    public static readonly string ParamDiscordKeybind = T("Scorciatoia impostata in Discord", "Keybind set in Discord");
    public static readonly string DiscordMuteHint = T("In Discord: Impostazioni utente → Tasti di scelta rapida → Aggiungi → «Attiva/disattiva microfono», con la stessa combinazione.",
                                                      "In Discord: User Settings → Keybinds → Add a Keybind → \"Toggle Mute\", with the same combination.");
    public static readonly string DiscordDeafenHint = T("In Discord: Impostazioni utente → Tasti di scelta rapida → Aggiungi → «Attiva/disattiva audio», con la stessa combinazione.",
                                                        "In Discord: User Settings → Keybinds → Add a Keybind → \"Toggle Deafen\", with the same combination.");

    // ---- more actions (0.9.5) ------------------------------------------------------------------------
    public static readonly string ActBrightnessUp = T("Luminosità +", "Brightness +");
    public static readonly string ActBrightnessDown = T("Luminosità −", "Brightness −");
    public static readonly string ActWorldClock = T("Ora nel mondo", "World time");
    public static readonly string ParamZone = T("Città", "City");
    public static readonly string ActCountdown = T("Conto alla rovescia a una data", "Countdown to a date");
    public static readonly string ParamCountdownDate = T("Data", "Date");
    public static readonly string CountdownHint = T("Per esempio 2027-01-01 oppure 2027-01-01 18:30. Il tasto mostra i giorni che mancano, poi le ore.",
                                                    "For example 2027-01-01 or 2027-01-01 18:30. The key shows the days left, then the hours.");
    public static readonly string Days = T("GIORNI", "DAYS");
    public static readonly string OneDay = T("GIORNO", "DAY");
    public static readonly string CountdownOver = T("FATTO", "DONE");
    public static readonly string NoDate = T("DATA?", "DATE?");
    public static readonly string ActStopSounds = T("Ferma i suoni", "Stop sounds");
    public static readonly string ActAppVolumeUp = T("Volume di un programma +", "Program volume +");
    public static readonly string ActAppVolumeDown = T("Volume di un programma −", "Program volume −");
    public static readonly string ActAppMute = T("Muto di un programma", "Program mute");
    public static readonly string ParamAppProgram = T("Programma", "Program");
    public static readonly string AppVolumeHint = T("Il programma, o solo il suo nome (Spotify). Cambia il suo volume nel mixer di Windows, mentre suona.",
                                                    "The program, or just its name (Spotify). Changes its volume in the Windows mixer, while it plays.");
    public static readonly string AppVolumeLevel = T("{0}: volume {1} %", "{0}: volume {1} %");
    public static readonly string AppMuted = T("{0}: muto", "{0}: muted");
    public static readonly string AppUnmuted = T("{0}: audio attivo", "{0}: sound on");
    public static readonly string ErrAppSilent = T("{0} non sta riproducendo audio", "{0} is not playing any sound");
    public static readonly string ErrNoProgram = T("nessun programma indicato", "no program set");
    public static readonly string ActDiscordPtt = T("Discord push-to-talk", "Discord push-to-talk");
    public static readonly string DiscordPttHint = T("Parli finché tieni il dito sul tasto. In Discord: Voce e video → Modalità di input «Push to Talk», e in Tasti di scelta rapida «Push to Talk» con la stessa combinazione.",
                                                     "You talk while your finger rests on the key. In Discord: Voice & Video → Input Mode \"Push to Talk\", and in Keybinds \"Push to Talk\" with the same combination.");
    public static readonly string CityRome = T("Roma", "Rome"), CityLondon = T("Londra", "London"), CityMoscow = T("Mosca", "Moscow"),
                                  CityDelhi = T("Nuova Delhi", "New Delhi"), CityBeijing = T("Pechino", "Beijing"), CitySaoPaulo = T("San Paolo", "São Paulo");
    public static readonly string KeyCopy = T("Copia", "Copy"), KeyCut = T("Taglia", "Cut"), KeyPaste = T("Incolla", "Paste");
    public static readonly string DeleteKeyName = T("Canc", "Del");
    public static readonly string PageDuplicate = T("Duplica la pagina", "Duplicate page"), PageMoveLeft = T("Sposta a sinistra", "Move left"),
                                  PageMoveRight = T("Sposta a destra", "Move right");
    public static readonly string PageDuplicated = T("Pagina {0} duplicata come pagina {1}", "Page {0} duplicated as page {1}");
    public static readonly string OpenShortcutTitle = T("Scorciatoia per aprire l'app", "Shortcut to open the app");
    public static readonly string OpenShortcutHint = T("Funziona in ogni programma. Clicca il riquadro e premi una combinazione con Ctrl, Alt o Win; Canc la toglie.",
                                                       "Works in every program. Click the box and press a combination with Ctrl, Alt or Win; Delete removes it.");
    public static readonly string OpenShortcutNone = T("nessuna", "none");
    public static readonly string OpenShortcutSet = T("Scorciatoia impostata: {0}", "Shortcut set: {0}");
    public static readonly string OpenShortcutTaken = T("{0} è già usata da un altro programma, oppure non è valida: scegline un'altra.",
                                                        "{0} is already used by another program, or is not valid: choose another.");
    public static readonly string ResetSettings = T("Ripristina le impostazioni", "Reset settings");
    public static readonly string ResetConfirm = T("Le impostazioni dell'app tornano come al primo avvio: lingua, luminosità, schermata all'avvio, OBS, scorciatoia, aggiornamenti. I tasti, le immagini e l'avvio con Windows restano. L'app si riavvia.",
                                                   "The app's settings go back to how they were at first start: language, brightness, start screen, OBS, shortcut, updates. Keys, pictures and starting with Windows stay. The app restarts.");
    public static readonly string WhatsNewIn = T("Novità della versione {0}", "What's new in version {0}");

    /// <summary>What a version changed (WhatsNewWindow shows every version since the one last opened). Empty for versions without notes.</summary>
    public static IReadOnlyList<string> NotesFor(Version v) => v.ToString(3) switch
    {
        "1.0.0" =>
        [
            T("Prima versione stabile: tutto quello delle versioni di prova, rivisto e ripulito. Il numero di versione ora è nelle Impostazioni → Informazioni.",
              "First stable version: everything from the test versions, reviewed and tidied up. The version number is now in Settings → About."),
            T("Le azioni di OBS e Discord sono ancora in prova e in qualche caso potrebbero non funzionare: segnalalo da Impostazioni → Segnala un problema.",
              "The OBS and Discord actions are still being tested and may not work in every case: report it from Settings → Report a problem."),
        ],
        "0.9.8" =>
        [
            T("Discord: push-to-mute, rilevamento vocale, modalità streamer, overlay e un tasto che apre un canale o una chat.",
              "Discord: push-to-mute, voice activity, streamer mode, overlay and a key that opens a channel or chat."),
            T("Profili completi: più insiemi di pagine (Lavoro, Gioco…), da cambiare dalla finestra o con un tasto.",
              "Full profiles: several sets of pages (Work, Games…), switched from the window or with a key."),
            T("Luminosità di notte a orari, e durata della pressione lunga da scegliere nelle Impostazioni.",
              "Night brightness on a schedule, and the long-press time to choose in Settings."),
            T("Temi: scuro, chiaro (non bianco) e vetro scuro o chiaro, sfocato come il guscio trasparente del D3 (Windows 11).",
              "Themes: dark, light (not white) and dark or light glass, blurred like the D3's clear case (Windows 11)."),
        ],
        "0.9.7" =>
        [
            T("Lo schermo del D3 può spegnersi dopo alcuni minuti senza usare il PC, e si riaccende al primo uso o al primo tocco.",
              "The D3's screen can turn off after some minutes without using the PC, and comes back at the first use or touch."),
            T("OBS: un tasto sceglie la transizione; sorgenti, filtri, audio, studio mode, camera virtuale e replay mostrano sul tasto se sono attivi.",
              "OBS: a key chooses the transition; sources, filters, sound, studio mode, virtual camera and replay buffer show on their key whether they are on."),
            T("Nuovo tasto «In riproduzione»: titolo e copertina di ciò che suona su Windows; un tocco mette in pausa o riprende.",
              "New \"Now playing\" key: title and cover of what plays in Windows; a tap pauses or resumes it."),
        ],
        "0.9.6" =>
        [
            T("Aspetto dei tasti: colore del tasto, colore di icona e testo, testo piccolo, normale o grande.",
              "Key look: key colour, icon and text colour, small, normal or large text."),
            T("Una libreria di icone pronte, oltre alle immagini tue (Cambia icona → Icona dalla libreria).",
              "A library of ready-made icons, besides your own pictures (Change icon → Icon from the library)."),
            T("Nuovi tasti che si aggiornano da soli: uso di CPU e RAM e temperatura, note con promemoria, meteo di una città.",
              "New keys that update themselves: CPU and RAM use and temperature, notes with reminders, the weather in a city."),
            T("Il tasto del microfono diventa rosso quando il microfono è disattivato, anche se lo disattivi da un altro programma.",
              "The microphone key turns red when the microphone is muted, also when another program mutes it."),
            T("Altre lingue: tedesco, spagnolo, francese, portoghese, polacco, russo, giapponese, coreano, cinese e arabo.",
              "More languages: German, Spanish, French, Portuguese, Polish, Russian, Japanese, Korean, Chinese and Arabic."),
        ],
        _ => [],
    };

    /// <summary>The versions that have notes, oldest first.</summary>
    public static readonly string[] NotedVersions = ["0.9.6", "0.9.7", "0.9.8", "1.0.0"];

    /// <summary>
    /// The notes of every version after <paramref name="lastSeen"/> up to <paramref name="current"/>, newest first:
    /// someone coming from 0.9.5 sees what 0.9.6 and 0.9.7 brought too (they were never published on their own).
    /// </summary>
    public static List<string> NotesSince(string lastSeen, Version current)
    {
        var from = Version.TryParse(lastSeen, out var seen) ? seen : new Version(0, 0, 0);
        return NotedVersions.Select(Version.Parse).Where(v => v > from && v <= current).OrderDescending().SelectMany(NotesFor).ToList();
    }

    // ---- key look and icon library (0.9.6) -------------------------------------------------------------
    public static readonly string KeyLook = T("Aspetto", "Look");
    public static readonly string LookBackground = T("Colore del tasto", "Key colour");
    public static readonly string LookInk = T("Colore di icona e testo", "Icon and text colour");
    public static readonly string LookTextSize = T("Dimensione del testo", "Text size");
    public static readonly string LookDefault = T("Predefinito", "Default");
    public static readonly string SizeSmall = T("Piccolo", "Small"), SizeNormal = T("Normale", "Normal"), SizeLarge = T("Grande", "Large");
    public static readonly string IconFromLibrary = T("Icona dalla libreria…", "Icon from the library…");
    public static readonly string IconFromFile = T("Immagine da un file…", "Picture from a file…");
    public static readonly string IconsMedia = T("Media e audio", "Media and sound"), IconsPeople = T("Persone e messaggi", "People and messages"),
                                  IconsComputer = T("Computer", "Computer"), IconsFiles = T("File e web", "Files and web"),
                                  IconsTime = T("Tempo e luoghi", "Time and places"), IconsSymbols = T("Simboli", "Symbols");
    // ---- more live keys (0.9.6) ------------------------------------------------------------------------
    public static readonly string ActSystem = T("CPU, RAM e temperatura", "CPU, RAM and temperature");
    public static readonly string ParamSystemShow = T("Mostra", "Show");
    public static readonly string SystemCpu = T("Uso della CPU", "CPU use"), SystemRam = T("Uso della RAM", "RAM use"), SystemTemp = T("Temperatura", "Temperature");
    public static readonly string SystemTempShort = T("TEMP", "TEMP");
    public static readonly string SystemHint = T("La temperatura è quella che Windows riceve dalla scheda madre: su alcuni PC è fissa o manca, e il tasto mostra «--». Rosso da 90 in su.",
                                                 "The temperature is the one Windows gets from the motherboard: on some PCs it is fixed or missing, and the key shows \"--\". Red from 90 up.");
    public static readonly string ActNote = T("Nota o promemoria", "Note or reminder");
    public static readonly string ParamNoteText = T("Testo", "Text");
    public static readonly string ParamNoteTime = T("Promemoria (facoltativo)", "Reminder (optional)");
    public static readonly string NoteTimeHint = T("18:30 per ogni giorno, oppure 2027-01-01 18:30 per una volta sola. All'ora giusta il tasto diventa rosso e suona; un tocco lo spegne.",
                                                   "18:30 for every day, or 2027-01-01 18:30 for once. At that time the key turns red and rings; a tap stops it.");
    public static readonly string ReminderDue = T("Promemoria: {0}", "Reminder: {0}");
    public static readonly string ActWeather = T("Meteo", "Weather");
    public static readonly string ParamCity = T("Città", "City");
    public static readonly string ParamUnits = T("Unità", "Units");
    public static readonly string WeatherHint = T("Dati di Open-Meteo, aggiornati ogni 15 minuti: viene inviato solo il nome della città. Scrivi la città come etichetta del tasto se ne usi più d'una.",
                                                  "Data from Open-Meteo, updated every 15 minutes: only the city's name is sent. Put the city in the key's label if you use more than one.");
    public static readonly string WeatherClear = T("Sereno", "Clear"), WeatherPartly = T("Variabile", "Partly cloudy"), WeatherCloudy = T("Nuvoloso", "Cloudy"),
                                  WeatherFog = T("Nebbia", "Fog"), WeatherRain = T("Pioggia", "Rain"), WeatherSnow = T("Neve", "Snow"), WeatherStorm = T("Temporale", "Storm");
    public static readonly string NoCityShort = T("CITTÀ?", "CITY?");
    public static readonly string ErrNoCity = T("nessuna città indicata", "no city set");
    public static readonly string ErrCityNotFound = T("città «{0}» non trovata", "city \"{0}\" not found");
    public static readonly string ErrWeather = T("risposta del servizio meteo non valida", "the weather service gave no usable answer");
    public static readonly string MicMutedShort = T("MUTO", "MUTED");
    // ---- 0.9.7 ----------------------------------------------------------------------------------------
    public static readonly string DarkIdleTitle = T("Spegni lo schermo del D3 se il PC non viene usato", "Turn the D3's screen off when the PC is not in use");
    public static readonly string DarkIdleHint = T("Dopo questi minuti senza mouse né tastiera lo schermo del D3 si spegne. Si riaccende appena usi il PC o tocchi il D3: quel tocco serve solo a riaccenderlo.",
                                                   "After these minutes without mouse or keyboard the D3's screen turns off. It comes back as soon as you use the PC or touch the D3: that touch only wakes it.");
    public static readonly string Never = T("Mai", "Never");
    public static readonly string AfterMinutes = T("Dopo {0} minuti", "After {0} minutes");
    public static readonly string ActObsSetTransition = T("Scegli la transizione", "Choose the transition");
    public static readonly string ParamObsTransition = T("Nome della transizione", "Transition name");
    public static readonly string ObsTransitionHint = T("Come nell'elenco delle transizioni di OBS, per esempio «Dissolvenza» o «Taglio». Le scene cambieranno con quella.",
                                                        "As in OBS's list of transitions, for example \"Fade\" or \"Cut\". Scenes will change with it.");
    public static readonly string ObsStateHint = T("Il tasto diventa verde quando è attivo in OBS (rosso se l'audio è disattivato), mentre OBS è aperto.",
                                                   "The key turns green while it is on in OBS (red when the sound is off), while OBS is open.");
    public static readonly string ActNowPlaying = T("In riproduzione", "Now playing");
    public static readonly string NowPlayingHint = T("Titolo e copertina di ciò che suona su Windows (Spotify, browser, lettori). Un tocco mette in pausa o riprende.",
                                                     "Title and cover of what is playing in Windows (Spotify, browsers, players). A tap pauses or resumes it.");
    public static readonly string ActDiscordPtm = T("Discord push-to-mute", "Discord push-to-mute");
    public static readonly string DiscordPtmHint = T("Il microfono resta muto finché tieni il dito sul tasto. In Discord: Impostazioni utente → Tasti di scelta rapida → Aggiungi → «Push to Mute», con la stessa combinazione.",
                                                     "The microphone stays muted while your finger rests on the key. In Discord: User Settings → Keybinds → Add a Keybind → \"Push to Mute\", with the same combination.");
    public static readonly string ActDiscordVoiceActivity = T("Discord rilevamento vocale on/off", "Discord voice activity on/off");
    public static readonly string DiscordVoiceActivityHint = T("Passa tra rilevamento vocale e push-to-talk. In Discord: Tasti di scelta rapida → Aggiungi → l'azione che attiva o disattiva la modalità rilevamento vocale, con la stessa combinazione.",
                                                               "Switches between voice activity and push-to-talk. In Discord: Keybinds → Add a Keybind → the action that toggles voice activity mode, with the same combination.");
    public static readonly string ActDiscordStreamer = T("Discord modalità streamer on/off", "Discord streamer mode on/off");
    public static readonly string DiscordStreamerHint = T("In Discord: Tasti di scelta rapida → Aggiungi → «Attiva/disattiva modalità streamer», con la stessa combinazione.",
                                                          "In Discord: Keybinds → Add a Keybind → \"Toggle Streamer Mode\", with the same combination.");
    public static readonly string ActDiscordOverlay = T("Discord overlay on/off", "Discord overlay on/off");
    public static readonly string DiscordOverlayHint = T("Mostra o nasconde l'overlay di Discord nei giochi. In Discord: Tasti di scelta rapida → Aggiungi → «Attiva/disattiva overlay», con la stessa combinazione.",
                                                         "Shows or hides Discord's in-game overlay. In Discord: Keybinds → Add a Keybind → \"Toggle Overlay\", with the same combination.");
    public static readonly string ActDiscordOverlayLock = T("Discord blocca/sblocca overlay", "Discord overlay lock");
    public static readonly string DiscordOverlayLockHint = T("Blocca o sblocca l'overlay per cliccarci sopra. In Discord: Tasti di scelta rapida → Aggiungi → «Attiva/disattiva blocco overlay», con la stessa combinazione.",
                                                             "Locks or unlocks the overlay to click on it. In Discord: Keybinds → Add a Keybind → \"Toggle Overlay Lock\", with the same combination.");
    public static readonly string ActDiscordChannel = T("Discord apri canale o chat", "Discord open a channel or chat");
    public static readonly string ParamDiscordLink = T("Link del canale", "Channel link");
    public static readonly string DiscordChannelHint = T("In Discord: tasto destro sul canale o sulla chat → «Copia link», poi incollalo qui. Si apre nell'app di Discord.",
                                                         "In Discord: right-click the channel or chat → \"Copy Link\", then paste it here. It opens in the Discord app.");
    public static readonly string ErrDiscordLink = T("non è un link di un canale Discord", "not a Discord channel link");
    public static readonly string KeysSection = T("Tasti", "Keys");
    public static readonly string LongPressTime = T("Durata della pressione lunga", "Long-press time");
    public static readonly string LongPressTimeHint = T("Quanto tenere il dito su un tasto del D3 perché parta la sua azione di pressione lunga. Più breve è più rapido, ma i tocchi lenti possono diventare pressioni lunghe.",
                                                        "How long to keep a finger on a D3 key for its long-press action. Shorter is quicker, but slow taps may become long presses.");
    public static readonly string Seconds = T("{0:0.0} s", "{0:0.0} s");
    public static readonly string NightTitle = T("Luminosità di notte", "Night brightness");
    public static readonly string NightHint = T("Nelle ore indicate il D3 usa una luminosità più bassa, poi torna a quella normale. In quelle ore lo slider e i tasti della luminosità cambiano quella notturna.",
                                                "In these hours the D3 uses a lower brightness, then goes back to the normal one. Meanwhile the slider and the brightness keys change the night level.");
    public static readonly string NightFromLabel = T("Dalle", "From"), NightToLabel = T("alle", "to");
    public static readonly string NightLevel = T("Luminosità", "Brightness");
    public static readonly string NightShort = T("notte", "night");
    public static readonly string ErrTime = T("Scrivi un'ora come 22:00.", "Enter a time like 22:00.");
    public static readonly string MainProfile = T("Principale", "Main");
    public static readonly string ProfileLabel = T("Profilo", "Profile");
    public static readonly string ProfileHint = T("Ogni profilo ha le sue pagine di tasti (per esempio Lavoro e Gioco). Si cambia da qui o con un tasto.",
                                                  "Each profile has its own key pages (for example Work and Games). Switch here or with a key.");
    public static readonly string NewProfile = T("Nuovo profilo…", "New profile…");
    public static readonly string DuplicateProfile = T("Duplica questo profilo…", "Duplicate this profile…");
    public static readonly string RenameProfile = T("Rinomina…", "Rename…");
    public static readonly string DeleteProfile = T("Elimina questo profilo", "Delete this profile");
    public static readonly string ConfirmDeleteProfile = T("Eliminare il profilo «{0}» con tutte le sue pagine?", "Delete the profile \"{0}\" and all its pages?");
    public static readonly string ProfileName = T("Nome del profilo", "Profile name");
    public static readonly string ProfileSwitched = T("Profilo: {0}", "Profile: {0}");
    public static readonly string ActProfileSwitch = T("Passa a un profilo", "Switch to a profile");
    public static readonly string ActProfileNext = T("Profilo successivo", "Next profile");
    public static readonly string ErrNoProfile = T("nessun profilo scelto", "no profile chosen");
    public static readonly string Ok = T("OK", "OK"), Cancel = T("Annulla", "Cancel");
    public static readonly string ThemeTitle = T("Tema", "Theme");
    public static readonly string ThemeDark = T("Scuro", "Dark"), ThemeLight = T("Chiaro", "Light"),
                                  ThemeGlassDark = T("Vetro scuro", "Dark glass"), ThemeGlassLight = T("Vetro chiaro", "Light glass");
    public static readonly string ThemeHint = T("Vetro: dietro i pannelli si intravede, sfocato, ciò che c'è sotto la finestra, come nel guscio trasparente del D3.",
                                                "Glass: behind the panels you see, blurred, what is under the window, like the D3's clear case.");
    public static readonly string NeedsWindows11 = T("serve Windows 11", "needs Windows 11");
    public static readonly string AppliesAfterRestart = T("La modifica vale al riavvio dell'app.", "The change applies when the app restarts.");
    public static readonly string TestingNotice = T("OBS e Discord sono ancora in prova: alcune azioni potrebbero non funzionare in ogni caso. Se qualcosa non va, segnalalo (Impostazioni → Segnala un problema).",
                                                    "OBS and Discord are still being tested: some actions may not work in every case. If something goes wrong, please report it (Settings → Report a problem).");
    public static readonly string ActCarousel = T("Carosello", "Carousel");
    public static readonly string CarouselHint = T("Ogni pressione esegue lo stato successivo, in giro: 1, 2, 3, 1…", "Each press runs the next state, round and round: 1, 2, 3, 1…");

    // ---- errors ----------------------------------------------------------------------------------
    public static readonly string ErrDeviceBusy = T("Il D3 è collegato ma un altro programma lo sta usando in esclusiva.", "The D3 is connected but another program holds it exclusively.");
    public static readonly string ErrDisconnected = T("Il D3 non è collegato.", "The D3 is not connected.");
    public static readonly string ErrNoAck = T("Il D3 non ha confermato la ricezione. Riprova; se lo schermo resta bloccato, spegnilo e riaccendilo dal tasto.",
        "The D3 did not confirm receipt. Try again; if the screen stays stuck, turn it off and on with its button.");
    public static readonly string ErrUpload = T("Invio non riuscito: {0}", "Sending failed: {0}");
    public static readonly string ErrImage = T("Immagine non leggibile: {0}", "Picture cannot be read: {0}");
    public static readonly string ErrNotAnimation = T("Il file non contiene immagini.", "The file holds no pictures.");
    public static readonly string ErrTooManyFrames = T("La GIF ha {0} fotogrammi: il massimo è {1}.", "The GIF has {0} frames: the most is {1}.");
    public static readonly string ErrGifTooLarge = T("La GIF è troppo lunga per la memoria del D3: accorciala.", "The GIF is too long for the D3's memory: shorten it.");
    public static readonly string ErrSave = T("Impostazioni non salvate: {0}", "Settings not saved: {0}");
    public static readonly string ErrAction = T("«{0}» non riuscita: {1}", "\"{0}\" failed: {1}");
    public static readonly string ErrNothingToOpen = T("nessun programma o file indicato", "no program or file set");
    public static readonly string ErrBadUrl = T("indirizzo web non valido", "not a valid web address");
    public static readonly string ErrNumber = T("Scrivi un numero intero.", "Enter a whole number.");
}
