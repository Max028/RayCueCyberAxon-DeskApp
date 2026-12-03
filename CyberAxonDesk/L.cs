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

    static int Detect()
    {
        var forced = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))?[7..];
        var chosen = AppSettings.Load().Language;
        var code = (forced ?? (chosen.Length > 0 ? chosen : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)).ToLowerInvariant();
        int index = Array.IndexOf(AppSettings.Languages, code);
        return index < 0 ? 1 : index;
    }

    public static string Code => AppSettings.Languages[Lang];
    static string T(string it, string en) => Lang == 0 ? it : en;
    public static readonly string Ietf = T("it-IT", "en-US");
    public static string F(string format, params object[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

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
    public static readonly string LanguageAfterRestart = T("La nuova lingua si applica al riavvio dell'app.", "The new language applies when the app restarts.");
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
    public static readonly string UpdateAvailable = T("È disponibile CyberAxon Desk beta {0}. «Scarica e installa» la scarica da GitHub, controlla che sia il file pubblicato (SHA-256) e la installa: impostazioni e tasti restano, l'app si riapre da sola.",
                                                      "CyberAxon Desk beta {0} is out. \"Download and install\" gets it from GitHub, checks it is the published file (SHA-256) and installs it: settings and keys stay, the app reopens by itself.");
    public static readonly string UpdateAvailablePageOnly = T("È disponibile CyberAxon Desk beta {0}. Scarica l'installer dalla pagina e avvialo: mantiene impostazioni e tasti.",
                                                              "CyberAxon Desk beta {0} is out. Download the installer from the page and run it: it keeps your settings and keys.");
    public static readonly string DownloadAndInstall = T("Scarica e installa ({0:0.0} MB)", "Download and install ({0:0.0} MB)");
    public static readonly string WhatsNew = T("Novità", "What's new");
    public static readonly string Downloading = T("Download della beta {0}…", "Downloading beta {0}…");
    public static readonly string Installing = T("Verificata. Avvio dell'installazione: l'app si chiude e si riapre al termine.", "Verified. Starting the installer: the app closes and reopens when it is done.");
    public static readonly string UpdateFailed = T("Aggiornamento non riuscito: {0}", "Update failed: {0}");
    public static readonly string UpToDate = T("Hai l'ultima versione (beta {0}). Ultimo controllo: {1}.", "You have the latest version (beta {0}). Last checked: {1}.");
    public static readonly string UpdateCheckFailed = T("Controllo non riuscito: GitHub non raggiungibile. Riprova più tardi.", "Check failed: GitHub could not be reached. Try again later.");
    public static readonly string UpdateBalloon = T("È disponibile la beta {0}. Clicca per scaricarla e installarla dalle Impostazioni.",
                                                    "Beta {0} is out. Click to download and install it from Settings.");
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
    public static readonly string VersionLine = T("CyberAxon Desk beta {0}", "CyberAxon Desk beta {0}");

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
    public static readonly string Replace = T("Sostituisci…", "Replace…");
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
    public static readonly string ReplaceGif = T("Sostituisci GIF…", "Replace GIF…");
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
    public static readonly string LongPressHint = T("Tenendo premuto il tasto sul D3 per mezzo secondo parte questa azione invece di quella normale.",
                                                    "Holding the key on the D3 for half a second runs this action instead of the normal one.");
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

    /// <summary>What a version changed, shown once after the update (WhatsNewWindow). Empty for versions without notes.</summary>
    public static IReadOnlyList<string> NotesFor(Version v) => v.ToString(3) switch
    {
        "0.9.5" =>
        [
            T("Impostazioni: lingua, avvio con Windows, aggiornamenti da scaricare e installare con un clic, esportazione e importazione dei tasti, scorciatoia per aprire l'app, ripristino.",
              "Settings: language, start with Windows, updates downloaded and installed with one click, export and import of keys, a shortcut to open the app, reset."),
            T("Tasti che si aggiornano da soli: orologio, ora nel mondo, cronometro, timer, conto alla rovescia, numero di pagina, registrazione e diretta di OBS.",
              "Keys that update themselves: clock, world time, stopwatch, timer, countdown, page number, OBS recording and streaming."),
            T("Pressione prolungata con una seconda azione, e il volume che continua a cambiare finché tieni premuto.",
              "Long press with a second action, and volume that keeps changing while you hold the key."),
            T("Pagine come cartelle con «Indietro», una pagina per programma, pagine da duplicare e spostare; tasti da copiare, incollare e trascinare.",
              "Pages as folders with \"Back\", a page per program, pages to duplicate and move; keys to copy, paste and drag."),
            T("Nuove azioni: OBS (sorgenti, filtri, media, studio mode…), luminosità del D3, volume di un programma, ferma i suoni, Discord push-to-talk, carosello.",
              "New actions: OBS (sources, filters, media, studio mode…), D3 brightness, a program's volume, stop sounds, Discord push-to-talk, carousel."),
            T("Lo schermo del D3 si spegne quando blocchi il PC e si riaccende allo sblocco, dove l'avevi lasciato.",
              "The D3's screen turns off when you lock the PC and comes back on at unlock, where you left it."),
            T("Un registro per le segnalazioni di problemi (Impostazioni → Dati e registro).", "A log for problem reports (Settings → Data and log)."),
        ],
        _ => [],
    };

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
