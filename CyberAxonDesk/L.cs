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
    public static readonly string StartScreen = T("ALL'ACCENSIONE MOSTRA", "ON CONNECT SHOW");
    public static readonly string StartScreenHint = T("Ogni volta che il D3 si collega o si riaccende.", "Every time the D3 connects or powers back on.");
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
