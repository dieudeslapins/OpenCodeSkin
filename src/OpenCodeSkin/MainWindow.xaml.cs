using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using OpenCodeSkin.Core;
using OpenCodeSkin.Ui;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace OpenCodeSkin;

public partial class MainWindow : Window
{
    private const int PreferredDebugPort = 9333;
    private const int HotkeyId = 0x0C51;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VkO = 0x4F;
    private const int WmHotkey = 0x0312;

    private readonly SkinConfig _config = new();
    private int _debugPort;
    private readonly DispatcherTimer _applyTimer;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _watchTimer;
    private readonly DispatcherTimer _heartbeatTimer;
    private readonly DispatcherTimer _wallpaperTimer;
    private readonly Dictionary<string, ColorRow> _colorRows = new();
    private readonly SemaphoreSlim _pushLock = new(1, 1);
    private readonly SemaphoreSlim _wallpaperLock = new(1, 1);

    private OpenCodeApp? _app;
    private CdpClient? _client;
    private bool _busy;
    private bool _ready;
    private bool _watchBusy;
    private bool _heartbeatBusy;
    private bool _autoPatchBusy;
    private bool _injectionEnabled;
    private DateTime? _unattachedSince;
    private bool _cdpHintShown;
    private DateTime _lastAutoPatchAttempt = DateTime.MinValue;
    private DateTime _lastUpdateBlockAttempt = DateTime.MinValue;
    private DateTime _lastPortCheck = DateTime.MinValue;

    private string? _wallpaperDataUri;
    private string? _wallpaperVideoPath;
    private string? _wallpaperVideoUrl;
    private string? _wallVideoKey;
    private string? _wallpaperPreparedPath;
    private string? _wallpaperError;
    private string? _appliedWallpaperUri;
    private double? _appliedWallDim;
    private double? _appliedWallBlur;
    private bool? _appliedWallKenBurns;
    private bool _wallApplied;
    private string? _chanKey;
    private string? _menuFixKey;
    private string? _favoritesKey;
    private readonly Dictionary<string, ImageSource?> _thumbCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(Border Tile, int Index)> _wallpaperTiles = new();
    private int _wallpaperTileCount = -1;

    private bool _forceExit;
    private bool _trayHintShown;
    private WinForms.NotifyIcon? _tray;
    private HwndSource? _hwndSource;
    private uint _showSettingsMessage;
    private bool _hotkeyRegistered;

    private static string ConfigPath => AppPaths.ConfigPath;

    public MainWindow()
    {
        InitializeComponent();
        WireSettingsTabs();
        _debugPort = OpenCodeApp.ResolveDebugPort(PreferredDebugPort);

        // Listes déroulantes en accordéon : ouvrir un volet referme les autres,
        // et aucune ne reste ouverte quand la fenêtre passe en arrière-plan.
        foreach (var combo in FindComboBoxes(this)) combo.DropDownOpened += OnComboBoxDropDownOpened;
        Deactivated += (_, _) => CloseComboBoxes(this, null);

        _applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _applyTimer.Tick += async (_, _) =>
        {
            _applyTimer.Stop();
            await RecomputeAsync();
        };

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveConfig();
        };

        // Garde la peau connectée quand OpenCode est lancé depuis son raccourci habituel.
        _watchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _watchTimer.Tick += async (_, _) => await WatchOpenCodeAsync();

        // Réinjecte le thème s'il disparaît (rechargement de la page, navigation…).
        _heartbeatTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _heartbeatTimer.Tick += async (_, _) => await HeartbeatAsync();

        _wallpaperTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _wallpaperTimer.Tick += (_, _) => AdvanceWallpaper();

        _config.Changed += () =>
        {
            _applyTimer.Stop();
            _applyTimer.Start();
            _saveTimer.Stop();
            _saveTimer.Start();
        };

        SourceInitialized += (_, _) => RegisterWindowHooks();
        Loaded += async (_, _) => await InitializeAsync();
        Closing += (_, e) =>
        {
            if (_forceExit || _tray == null) return;
            e.Cancel = true;
            HideToTray(showHint: true);
        };
        if (Application.Current != null)
        {
            Application.Current.SessionEnding += (_, _) => _forceExit = true;
        }
        Closed += async (_, _) =>
        {
            _wallpaperTimer.Stop();
            _heartbeatTimer.Stop();
            _watchTimer.Stop();
            StopRemoteServer();
            _iconService.Dispose();
            UnregisterWindowHooks();
            DisposeTray();
            WallpaperMediaServer.Instance.Dispose();
            await DisposeClientAsync();
        };
    }

    // ------------------------------------------------------------------ startup

    private async Task InitializeAsync()
    {
        // Masquer la fenêtre avant tout travail lourd : en démarrage automatique,
        // aucune fenêtre noire ne doit apparaître.
        try
        {
            SetupTray();
            if (App.StartInBackground)
            {
                HideToTray(showHint: false);
                Opacity = 1;
            }
        }
        catch
        {
            // sans conséquence : l'application reste utilisable
        }

        await Task.Yield();

        try
        {
            LoadConfig();

            _app = OpenCodeApp.Detect(_config.OpenCodePath);
            _debugPort = OpenCodeApp.ResolveDebugPort(PreferredDebugPort, _app?.DebugPortRoot);
            UpdateVersionText();

            BuildPresets();
            BuildColorRows();
            PopulateFonts();
            BuildSyntaxCombo();
            PopulateWallpaperTransitions();
            PopulateChanCharacters();
            ApplyConfigToUi();
            WireWallpaperUi();
            WireRemoteUi();
            WireIconUi();

            // Lecture de l'index asar hors du thread d'interface : sur un
            // démarrage à froid, l'archive de 240 Mo peut être lente.
            if (_app != null) await Task.Run(() => _app.GetPatchState());

            _ready = true;
            RefreshPatchUi();
            StartRemoteIfEnabled();
            await ApplyIconOnStartupAsync();

            await PrepareWallpaperAsync(force: true);
            Preview.Palette = ThemeCss.Resolve(_config);
            RefreshWallpaperUi();
            RestartWallpaperTimer();

            await TryQuickAttachAsync();
            _watchTimer.Start();
            _heartbeatTimer.Start();

            await MaybeAutoEnableInjectionAsync();
            await MaybeCaptureAsync();
        }
        catch (Exception ex)
        {
            SetStatus(StatusKind.Warn, "Initialisation incomplète : " + ex.Message);
        }
    }

    private void ApplyConfigToUi()
    {
        FontSizeSlider.Value = _config.FontSize;
        RadiusSlider.Value = _config.Radius;
        ExtraCssBox.Text = _config.ExtraCss;
        FontSizeValue.Text = _config.FontSize.ToString("0") + " px";
        RadiusValue.Text = _config.Radius.ToString("0") + " px";

        WallpaperToggle.IsChecked = _config.WallpaperEnabled;
        SlideshowToggle.IsChecked = _config.WallpaperSlideshow;
        WallpaperShuffleToggle.IsChecked = _config.WallpaperShuffle;
        WallpaperIntervalSlider.Value = Math.Clamp(_config.WallpaperIntervalSec, 5, 600);
        WallpaperDimSlider.Value = Math.Clamp(_config.WallpaperDim * 100, 0, 90);
        WallpaperPanelSlider.Value = Math.Clamp(_config.WallpaperPanelOpacity * 100, 20, 100);
        WallpaperBlurSlider.Value = Math.Clamp(_config.WallpaperBlur, 0, 30);

        var transition = WallpaperTransitions.Normalize(_config.WallpaperTransition);
        for (var i = 0; i < WallpaperTransitionCombo.Items.Count; i++)
        {
            if (WallpaperTransitionCombo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string, transition, StringComparison.Ordinal))
            {
                WallpaperTransitionCombo.SelectedIndex = i;
                break;
            }
        }
        WallpaperTransitionSlider.Value = Math.Clamp(_config.WallpaperTransitionMs, 200, 4000);
        WallpaperKenBurnsToggle.IsChecked = _config.WallpaperKenBurns;
        ChanToggle.IsChecked = _config.ChanEnabled;
        var chan = ChanCharacters.Normalize(_config.ChanCharacter);
        for (var i = 0; i < ChanCharacterCombo.Items.Count; i++)
        {
            if (ChanCharacterCombo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string, chan, StringComparison.Ordinal))
            {
                ChanCharacterCombo.SelectedIndex = i;
                break;
            }
        }
        AutoEnableToggle.IsChecked = _config.AutoEnableInjection;
        AutoStartToggle.IsChecked = ShortcutManager.IsStartupEnabled;
        RemoteToggle.IsChecked = _config.RemoteEnabled;
        UpdateWallpaperLabels();
        UpdateChanHint();
        RefreshRemoteUi();
        RefreshIconUi();
        RefreshOpenCodePathUi();
    }

    private void UpdateVersionText()
    {
        var ownVersion = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?";
        var skinPortableTag = AppPaths.IsPortable ? " · portable" : "";
        if (_app == null)
        {
            VersionText.Text = "Injecteur " + ownVersion + skinPortableTag;
            return;
        }
        var appVersion = FileVersionInfo.GetVersionInfo(_app.ExePath).FileVersion ?? "?";
        VersionText.Text = "OpenCode " + appVersion + (_app.IsPortable ? " portable" : "") +
                           " · injecteur " + ownVersion + skinPortableTag;
    }

    private async void OpenCodePathChooseBtn_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new WinForms.OpenFileDialog
        {
            Title = "Choisir OpenCode (exécutable ou lanceur portable)",
            Filter = "OpenCode (OpenCode.exe, lanceur portable)|OpenCode.exe;*.exe|Tous les fichiers|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        if (_app != null && Directory.Exists(_app.RootDir)) dialog.InitialDirectory = _app.RootDir;
        if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
        await SelectOpenCodeAsync(dialog.FileName, manual: true);
    }

    private async void OpenCodePathAutoBtn_Click(object sender, RoutedEventArgs e)
    {
        await SelectOpenCodeAsync("", manual: false);
    }

    private async Task SelectOpenCodeAsync(string path, bool manual)
    {
        var detected = manual ? OpenCodeApp.FromPath(path) : OpenCodeApp.Detect();
        if (detected == null)
        {
            SetStatus(StatusKind.Warn, manual
                ? "Aucune installation d'OpenCode reconnue à cet emplacement."
                : "Aucune installation d'OpenCode détectée.");
            return;
        }

        var changed = _app == null ||
                      !string.Equals(_app.ExePath, detected.ExePath, StringComparison.OrdinalIgnoreCase);
        _config.OpenCodePath = manual ? detected.RootDir : "";
        _app = detected;
        if (changed)
        {
            await DisposeClientAsync();
            _injectionEnabled = false;
            _debugPort = OpenCodeApp.ResolveDebugPort(PreferredDebugPort, _app.DebugPortRoot);
            _lastAutoPatchAttempt = DateTime.MinValue;
            _lastUpdateBlockAttempt = DateTime.MinValue;
            _unattachedSince = null;
            _cdpHintShown = false;
        }

        SaveConfig();
        UpdateVersionText();
        RefreshOpenCodePathUi();
        RefreshPatchUi();
        RefreshIconUi();
        SetStatus(StatusKind.Ok, _app.IsPortable
            ? "Version portable d'OpenCode sélectionnée"
            : "Installation d'OpenCode sélectionnée");
        if (OpenCodeApp.IsRunning(_app.ExePath)) await TryQuickAttachAsync();
    }

    private void RefreshOpenCodePathUi()
    {
        if (OpenCodePathText == null) return;
        if (_app == null)
        {
            OpenCodePathText.Text = "Aucune installation d'OpenCode détectée.";
            OpenCodePathHint.Text =
                "Choisis le dossier ou le lanceur de la version portable (celui qui contient " +
                "app\\OpenCode.exe), ou l'installation classique.";
            return;
        }

        if (_app.IsPortable)
        {
            OpenCodePathText.Text = "Version portable : " + _app.RootDir;
            OpenCodePathHint.Text = "Profil portable utilisé : " + _app.UserDataRoot +
                                    " (sessions, réglages et port d'injection isolés).";
        }
        else
        {
            OpenCodePathText.Text = "Installation classique : " + _app.AppDir;
            OpenCodePathHint.Text =
                "Choisis le dossier ou le lanceur d'une version portable pour basculer dessus.";
        }
    }

    private void PopulateChanCharacters()
    {
        ChanCharacterCombo.Items.Clear();
        foreach (var (value, label) in ChanCharacters.All)
        {
            ChanCharacterCombo.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        }
    }

    private void UpdateChanHint()
    {
        ChanOptions.Visibility = _config.ChanEnabled ? Visibility.Visible : Visibility.Collapsed;
        var chan = ChanCharacters.Normalize(_config.ChanCharacter);
        ChanHint.Text = chan switch
        {
            ChanCharacters.Auto =>
                "Le personnage suit le modèle sélectionné dans OpenCode (DeepSeek, GLM, Big Pickel). " +
                "Survole-le puis clique sur × pour le retirer.",
            ChanCharacters.None =>
                "Aucun personnage ne sera affiché.",
            _ =>
                ChanCharacters.Label(chan) + " — il change d'animation quand OpenCode travaille. " +
                "Survole-le puis clique sur × pour le retirer.",
        };
    }

    private void PopulateWallpaperTransitions()
    {
        WallpaperTransitionCombo.Items.Clear();
        foreach (var (value, label) in WallpaperTransitions.All)
        {
            WallpaperTransitionCombo.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        }
    }

    private void WireWallpaperUi()
    {
        FontSizeSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.FontSize = Math.Round(FontSizeSlider.Value);
            FontSizeValue.Text = _config.FontSize.ToString("0") + " px";
        };
        RadiusSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.Radius = Math.Round(RadiusSlider.Value);
            RadiusValue.Text = _config.Radius.ToString("0") + " px";
        };
        ExtraCssBox.TextChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.ExtraCss = ExtraCssBox.Text;
        };

        WallpaperToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperEnabled = WallpaperToggle.IsChecked == true;
            RestartWallpaperTimer();
            RefreshWallpaperUi();
        };
        SlideshowToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperSlideshow = SlideshowToggle.IsChecked == true;
            RestartWallpaperTimer();
        };
        WallpaperShuffleToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperShuffle = WallpaperShuffleToggle.IsChecked == true;
            RestartWallpaperTimer();
        };
        WallpaperIntervalSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperIntervalSec = (int)Math.Round(WallpaperIntervalSlider.Value);
            UpdateWallpaperLabels();
            RestartWallpaperTimer();
        };
        WallpaperTransitionCombo.SelectionChanged += (_, _) =>
        {
            if (!_ready) return;
            if (WallpaperTransitionCombo.SelectedItem is ComboBoxItem item && item.Tag is string value)
            {
                _config.WallpaperTransition = WallpaperTransitions.Normalize(value);
                UpdateWallpaperLabels();
            }
        };
        WallpaperTransitionSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperTransitionMs = (int)Math.Round(WallpaperTransitionSlider.Value);
            UpdateWallpaperLabels();
        };
        WallpaperKenBurnsToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperKenBurns = WallpaperKenBurnsToggle.IsChecked == true;
        };
        ChanToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.ChanEnabled = ChanToggle.IsChecked == true;
            UpdateChanHint();
        };
        ChanCharacterCombo.SelectionChanged += (_, _) =>
        {
            if (!_ready) return;
            if (ChanCharacterCombo.SelectedItem is ComboBoxItem item && item.Tag is string value)
            {
                _config.ChanCharacter = ChanCharacters.Normalize(value);
                UpdateChanHint();
            }
        };
        WallpaperDimSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperDim = Math.Round(WallpaperDimSlider.Value) / 100.0;
            UpdateWallpaperLabels();
        };
        WallpaperPanelSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperPanelOpacity = Math.Round(WallpaperPanelSlider.Value) / 100.0;
            UpdateWallpaperLabels();
        };
        WallpaperBlurSlider.ValueChanged += (_, _) =>
        {
            if (!_ready) return;
            _config.WallpaperBlur = Math.Round(WallpaperBlurSlider.Value);
            UpdateWallpaperLabels();
        };
        AutoEnableToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.AutoEnableInjection = AutoEnableToggle.IsChecked == true;
        };
        AutoStartToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            var enabled = AutoStartToggle.IsChecked == true;
            _config.AutoStart = enabled;
            var ok = ShortcutManager.SetStartup(enabled, out var message);
            if (!ok) AutoStartToggle.IsChecked = ShortcutManager.IsStartupEnabled;
            SetStatus(ok ? StatusKind.Ok : StatusKind.Warn, message);
        };
    }

    /// <summary>
    /// Ajoute l'injecteur au démarrage de Windows dès que l'injection permanente
    /// est active, pour qu'un lancement « normal » d'OpenCode soit toujours stylé.
    /// Respecte le choix de l'utilisateur si la case a été décochée.
    /// </summary>
    private void MaybeInstallStartup()
    {
        if (_app == null || !_config.AutoStart || !_config.AutoEnableInjection) return;
        if (ShortcutManager.IsStartupEnabled) return;
        if (!ShortcutManager.SetStartup(true, out _)) return;
        if (AutoStartToggle.IsChecked != true) AutoStartToggle.IsChecked = true;
    }

    private void UpdateWallpaperLabels()
    {
        FontSizeValue.Text = _config.FontSize.ToString("0") + " px";
        RadiusValue.Text = _config.Radius.ToString("0") + " px";

        var seconds = Math.Max(5, _config.WallpaperIntervalSec);
        WallpaperIntervalValue.Text = seconds >= 60
            ? (seconds / 60) + " min" + (seconds % 60 > 0 ? " " + seconds % 60 + " s" : "")
            : seconds + " s";
        WallpaperDimValue.Text = Math.Round(_config.WallpaperDim * 100) + " %";
        WallpaperPanelValue.Text = Math.Round(_config.WallpaperPanelOpacity * 100) + " %";
        WallpaperBlurValue.Text = Math.Round(_config.WallpaperBlur) + " px";
        WallpaperTransitionValue.Text = _config.WallpaperTransitionMs + " ms";

        var count = _config.Wallpapers.Count;
        if (count == 0)
        {
            WallpaperHint.Text = "Aucun fond sélectionné.";
            return;
        }

        var videos = _config.Wallpapers.Count(WallpaperService.IsVideo);
        var images = count - videos;
        var parts = new List<string>(2);
        if (images > 0) parts.Add(images + " image" + (images > 1 ? "s" : ""));
        if (videos > 0) parts.Add(videos + " vidéo" + (videos > 1 ? "s" : ""));
        var summary = string.Join(" et ", parts);

        var index = Math.Clamp(_config.WallpaperIndex, 0, count - 1);
        var name = Path.GetFileName(_config.Wallpapers[index]);
        WallpaperHint.Text = _wallpaperError is null
            ? summary + " · " + name
            : summary + " · " + _wallpaperError;
    }

    private void RefreshWallpaperUi()
    {
        RebuildWallpaperStrip();
        UpdateWallpaperLabels();
    }

    private void RestartWallpaperTimer()
    {
        _wallpaperTimer.Stop();
        if (!_ready) return;
        if (!_config.WallpaperEnabled || !_config.WallpaperSlideshow || _config.Wallpapers.Count < 2) return;
        _wallpaperTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(_config.WallpaperIntervalSec, 5, 3600));
        _wallpaperTimer.Start();
    }

    private void AdvanceWallpaper()
    {
        if (!_config.WallpaperEnabled || !_config.WallpaperSlideshow || _config.Wallpapers.Count < 2)
        {
            _wallpaperTimer.Stop();
            return;
        }

        var count = _config.Wallpapers.Count;
        int next;
        if (_config.WallpaperShuffle)
        {
            if (count == 1) next = 0;
            else
            {
                do
                {
                    next = Random.Shared.Next(count);
                } while (next == _config.WallpaperIndex);
            }
        }
        else
        {
            next = (_config.WallpaperIndex + 1) % count;
        }

        _config.WallpaperIndex = next;
        RebuildWallpaperStrip();
        UpdateWallpaperLabels();
    }

    private async Task WatchOpenCodeAsync()
    {
        if (!_ready || _watchBusy || _busy || _forceExit || _app == null) return;

        var app = _app;
        var running = app != null && OpenCodeApp.IsRunning(app.ExePath);

        // Une mise à jour d'OpenCode remplace app.asar : on le répare même si
        // l'application est ouverte (le patch prendra effet au redémarrage).
        if (running && !_injectionEnabled && _config.AutoEnableInjection &&
            app!.GetPatchState() == PatchState.Untouched)
        {
            await AutoPatchAsync();
        }

        // OpenCode fermé : c'est le bon moment pour (re)préparer app.asar,
        // notamment après une mise à jour d'OpenCode qui l'a remplacé.
        if (!running)
        {
            _unattachedSince = null;
            _cdpHintShown = false;

            // Un ancien processus peut laisser un port « fantôme » en écoute :
            // on en choisit un autre pour que le prochain lancement normal soit
            // injectable sans intervention.
            EnsureUsableDebugPort();

            // L'updater d'OpenCode doit rester neutralisé, même si le mode
            // injection est déjà actif (réinstallation, mise à jour, réparation).
            await EnsureUpdateBlockAsync();

            if (_config.AutoEnableInjection && app!.GetPatchState() == PatchState.Untouched)
            {
                await AutoPatchAsync();
            }
            else if (_injectionEnabled && app!.GetPatchState() != PatchState.Patched)
            {
                RefreshPatchUi();
            }
            return;
        }

        if (_config.OpenCodeIconEnabled) ScheduleIconWindowRefresh();

        if (!_injectionEnabled) return;

        _watchBusy = true;
        try
        {
            // Fenêtre fermée puis rouverte (OpenCode reste dans la zone de
            // notification) : la page connectée peut avoir été remplacée.
            // On vérifie que c'est toujours la bonne cible, sinon on se rattache.
            if (_client != null)
            {
                if (await TargetStillCurrentAsync()) return;
                await DisposeClientAsync();
                _unattachedSince = null;
                _cdpHintShown = false;
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var client = await AttachAnyAsync(cts.Token);
            if (client != null)
            {
                _unattachedSince = null;
                _cdpHintShown = false;
                await AdoptClientAsync(client);
                return;
            }

            _unattachedSince ??= DateTime.UtcNow;
            if (DateTime.UtcNow - _unattachedSince.Value < TimeSpan.FromSeconds(10)) return;

            // Aucune fenêtre ouverte : OpenCode vit dans la zone de
            // notification. Inutile de demander un redémarrage.
            if (await IsWindowClosedAsync())
            {
                SetStatus(StatusKind.Idle, "OpenCode est réduit dans la zone de notification");
                return;
            }

            // On ne ferme jamais OpenCode de force : une session de travail
            // pourrait être perdue. Le port est déjà prêt pour le prochain
            // lancement, on invite simplement à rouvrir l'application.
            if (!_cdpHintShown)
            {
                _cdpHintShown = true;
                SetStatus(StatusKind.Warn,
                    "OpenCode est ouvert sans le canal d'injection — ferme-le puis rouvre-le");
                NotifyTray("OpenCode Skin",
                    "Ferme complètement OpenCode puis rouvre-le depuis son raccourci habituel : " +
                    "le thème s'appliquera automatiquement.");
            }
        }
        catch (OperationCanceledException)
        {
            // Une tentative courte est normale pendant le démarrage d'OpenCode.
        }
        catch (Exception ex)
        {
            SetStatus(StatusKind.Warn, "Surveillance OpenCode : " + ex.Message);
        }
        finally
        {
            _watchBusy = false;
        }
    }

    private IEnumerable<int> CandidateDebugPorts()
    {
        var seen = new HashSet<int>();
        if (seen.Add(_debugPort)) yield return _debugPort;

        var active = OpenCodeApp.ReadActiveDebugPort(_app?.DebugPortRoot);
        if (active > 0 && seen.Add(active)) yield return active;

        var saved = OpenCodeApp.SavedDebugPort();
        if (saved > 0 && seen.Add(saved)) yield return saved;
    }

    private async Task<CdpClient?> AttachAnyAsync(CancellationToken ct)
    {
        foreach (var port in CandidateDebugPorts())
        {
            if (ct.IsCancellationRequested) break;
            using var slice = CancellationTokenSource.CreateLinkedTokenSource(ct);
            slice.CancelAfter(TimeSpan.FromMilliseconds(1200));
            var client = await _app!.AttachAsync(port, _ => { }, slice.Token);
            if (client == null) continue;

            if (port != _debugPort)
            {
                _debugPort = port;
                OpenCodeApp.SetDebugEnvironment(port, _injectionEnabled);
            }
            return client;
        }
        return null;
    }

    /// <summary>
    /// Garde un port libre pour les lancements normaux d'OpenCode. Si le port
    /// courant est occupé par un socket fantôme (processus mort), on en publie
    /// un autre pour que le prochain lancement soit injectable.
    /// </summary>
    private void EnsureUsableDebugPort()
    {
        if (DateTime.UtcNow - _lastPortCheck < TimeSpan.FromSeconds(4)) return;
        _lastPortCheck = DateTime.UtcNow;

        if (OpenCodeApp.IsPortFree(_debugPort))
        {
            OpenCodeApp.SetDebugEnvironment(_debugPort, _injectionEnabled);
            return;
        }

        var port = OpenCodeApp.FindFreePort(PreferredDebugPort);
        if (port == _debugPort) return;

        _debugPort = port;
        OpenCodeApp.SetDebugEnvironment(port, _injectionEnabled);
        SetStatus(StatusKind.Ok, "Canal d'injection prêt (port " + port + ")");
    }

    /// <summary>
    /// Vrai si la page à laquelle on est connecté est toujours la dernière
    /// fenêtre ouverte. Quand OpenCode est fermé puis rouvert, une nouvelle
    /// cible CDP apparaît : il faut s'y rattacher, sinon le thème reste
    /// appliqué à l'ancienne page.
    /// </summary>
    private async Task<bool> TargetStillCurrentAsync()
    {
        var client = _client;
        if (client == null || _app == null) return false;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
            var targets = await _app.ListTargetsAsync(_debugPort, cts.Token);
            var pages = targets
                .Where(t => t.Type == "page" &&
                            !t.Url.StartsWith("devtools://", StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Aucune fenêtre : la connexion peut rester en place (mode tray).
            if (pages.Count == 0) return true;

            var last = pages.LastOrDefault(t => t.Url.Contains("index.html", StringComparison.OrdinalIgnoreCase))
                       ?? pages[^1];
            return string.Equals(last.WebSocketUrl, client.Endpoint, StringComparison.Ordinal);
        }
        catch
        {
            // Vérification impossible : on ne casse pas une connexion qui marche.
            return true;
        }
    }

    /// <summary>Vrai si le canal CDP répond mais qu'aucune fenêtre n'est ouverte.</summary>
    private async Task<bool> IsWindowClosedAsync()
    {
        if (_app == null) return false;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
            var targets = await _app.ListTargetsAsync(_debugPort, cts.Token);
            return !targets.Any(t => t.Type == "page");
        }
        catch
        {
            return false;
        }
    }

    private void NotifyTray(string title, string text)
    {
        if (_tray == null) return;
        _tray.BalloonTipTitle = title;
        _tray.BalloonTipText = text;
        _tray.ShowBalloonTip(4000);
    }

    private async Task AutoPatchAsync()
    {
        if (_autoPatchBusy || _app == null) return;
        if (DateTime.UtcNow - _lastAutoPatchAttempt < TimeSpan.FromSeconds(20)) return;
        _lastAutoPatchAttempt = DateTime.UtcNow;

        _autoPatchBusy = true;
        try
        {
            SetStatus(StatusKind.Work, "Préparation automatique d'OpenCode…");
            var ok = await _app.EnableInjectionAsync(
                msg => Dispatcher.Invoke(() => SetStatus(StatusKind.Work, msg)),
                CancellationToken.None,
                closeIfRunning: false);
            RefreshPatchUi();
            if (ok && _app != null && OpenCodeApp.IsRunning(_app.ExePath))
            {
                SetStatus(StatusKind.Ok, "Mode injection préparé — redémarre OpenCode pour l'appliquer");
            }
            else if (ok)
            {
                SetStatus(StatusKind.Ok, "Mode injection préparé — lance OpenCode");
            }
        }
        catch (Exception ex)
        {
            SetStatus(StatusKind.Warn, "Préparation impossible : " + ex.Message);
        }
        finally
        {
            _autoPatchBusy = false;
        }
    }

    /// <summary>
    /// Vérifie régulièrement que l'updater d'OpenCode reste neutralisé, y
    /// compris après une réinstallation ou une réparation. Ne tente l'écriture
    /// que lorsque OpenCode est fermé.
    /// </summary>
    private async Task EnsureUpdateBlockAsync()
    {
        if (_app == null || !_config.AutoEnableInjection || _autoPatchBusy || _busy || _forceExit) return;
        if (DateTime.UtcNow - _lastUpdateBlockAttempt < TimeSpan.FromSeconds(20)) return;
        _lastUpdateBlockAttempt = DateTime.UtcNow;

        if (_app.GetUpdateBlockState() is UpdateBlockState.Blocked or UpdateBlockState.NotApplicable)
        {
            // La suppression de l'installateur peut porter sur plusieurs
            // centaines de Mo : jamais sur le thread d'interface.
            if (!OpenCodeApp.IsRunning(_app.ExePath)) await Task.Run(_app.CleanUpdaterCache);
            return;
        }
        if (OpenCodeApp.IsRunning(_app.ExePath)) return;

        _autoPatchBusy = true;
        try
        {
            var ok = await _app.EnsureUpdateBlockAsync(
                msg => Dispatcher.Invoke(() => SetStatus(StatusKind.Work, msg)), CancellationToken.None);
            if (ok) SetStatus(StatusKind.Ok, "Mises à jour d'OpenCode bloquées");
        }
        catch (Exception ex)
        {
            SetStatus(StatusKind.Warn, "Blocage des mises à jour impossible : " + ex.Message);
        }
        finally
        {
            _autoPatchBusy = false;
        }
    }

    private async Task HeartbeatAsync()
    {
        if (!_ready || _busy || _heartbeatBusy || _forceExit || _client == null || !_injectionEnabled) return;
        if (WallpaperNeedsPrepare()) return;

        _heartbeatBusy = true;
        try
        {
            var wantWallpaper = _config.WallpaperEnabled &&
                                (_wallpaperDataUri != null || _wallpaperVideoUrl != null) ? "1" : "0";
            var chanKey = ComposerChan.Key(_config);
            var chanCheck = chanKey == "off"
                ? ""
                : " && (window.__ocxChan && window.__ocxChan.key===" +
                  JsonSerializer.Serialize(chanKey) + ")";
            var menuCheck = " && window.__ocxMenuFix && window.__ocxMenuFix.key===" +
                            JsonSerializer.Serialize(MenuFix.Key);
            var favCheck = " && window.__ocxFavorites && window.__ocxFavorites.key===" +
                           JsonSerializer.Serialize(Favorites.Key);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var state = await _client.EvaluateAsync(
                "(() => { const s=document.getElementById('ocx-style');" +
                " const w=document.getElementById('ocx-wall-style');" +
                " const v=document.getElementById('ocx-wall-video');" +
                " return s && document.documentElement.dataset.ocx==='1'" +
                " && document.documentElement.dataset.ocxWallpaper==='" + wantWallpaper + "'" +
                " && ('" + wantWallpaper + "'!=='1' || (!!w || !!v))" +
                chanCheck +
                menuCheck +
                favCheck +
                " && s.textContent.length>20 ? 'ok' : 'missing'; })()",
                cts.Token);

            if (!string.Equals(state, "ok", StringComparison.Ordinal))
            {
                _chanKey = null;
                _wallVideoKey = null;
                _menuFixKey = null;
                _favoritesKey = null;
                await PushAsync(ThemeCss.Resolve(_config));
                await PushWallVideoAsync();
                await PushChanAsync();
                await PushMenuFixAsync();
                await PushFavoritesAsync();
            }
        }
        catch
        {
            await DisposeClientAsync();
            SetStatus(StatusKind.Warn, "Connexion à OpenCode interrompue — reconnexion…");
        }
        finally
        {
            _heartbeatBusy = false;
        }
    }

    private bool WallpaperNeedsPrepare()
    {
        if (!_config.WallpaperEnabled || _config.Wallpapers.Count == 0) return false;
        var index = Math.Clamp(_config.WallpaperIndex, 0, _config.Wallpapers.Count - 1);
        return !string.Equals(_wallpaperPreparedPath, _config.Wallpapers[index], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Mode CLI caché utilisé pour rendre la fenêtre en PNG (--shot fichier.png).</summary>
    private async Task MaybeCaptureAsync()
    {
        var args = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(args, "--shot");
        if (index < 0 || index + 1 >= args.Length) return;

        await Task.Delay(900);
        try
        {
            var path = args[index + 1];
            var dpi = VisualTreeHelper.GetDpi(this);
            var w = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
            var h = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                Math.Max(w, 1), Math.Max(h, 1), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY,
                PixelFormats.Pbgra32);
            rtb.Render(this);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            await using var stream = File.Create(path);
            encoder.Save(stream);
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "shot-error.txt"), ex.ToString());
        }
        _forceExit = true;
        Application.Current.Shutdown();
    }

    private async Task MaybeAutoEnableInjectionAsync()
    {
        if (_app == null || !_config.AutoEnableInjection) return;
        if (_app.GetPatchState() != PatchState.Untouched) return;

        await AutoPatchAsync();
    }

    private void LoadConfig()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return;
            var loaded = JsonSerializer.Deserialize<SkinConfig>(File.ReadAllText(ConfigPath));
            if (loaded == null) return;

            loaded.WallpaperIntervalSec = Math.Clamp(loaded.WallpaperIntervalSec, 5, 3600);
            loaded.WallpaperTransition = WallpaperTransitions.Normalize(loaded.WallpaperTransition);
            loaded.WallpaperTransitionMs = Math.Clamp(loaded.WallpaperTransitionMs, 150, 8000);
            loaded.WallpaperDim = Math.Clamp(loaded.WallpaperDim, 0, 0.95);
            loaded.WallpaperPanelOpacity = Math.Clamp(loaded.WallpaperPanelOpacity, 0.2, 1.0);
            loaded.WallpaperBlur = Math.Clamp(loaded.WallpaperBlur, 0, 30);
            loaded.Wallpapers = loaded.Wallpapers
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            _config.CopyFrom(loaded);
        }
        catch
        {
            // configuration illisible : on repart des valeurs par défaut
        }
    }

    private void SaveConfig()
    {
        try
        {
            File.WriteAllText(ConfigPath,
                JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // ignore
        }
    }

    // ------------------------------------------------------------------ ui

    private void WireSettingsTabs()
    {
        foreach (var child in SettingsTabs.Children)
        {
            if (child is RadioButton tab) tab.Checked += SettingsTab_Checked;
        }
        ApplySettingsTab("appearance");
    }

    private void SettingsTab_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string key }) ApplySettingsTab(key);
    }

    private void ApplySettingsTab(string key)
    {
        if (AppearanceTab == null) return;
        CloseComboBoxes(this, null);
        AppearanceTab.Visibility = key == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        WallpaperTab.Visibility = key == "wallpaper" ? Visibility.Visible : Visibility.Collapsed;
        IconTab.Visibility = key == "icon" ? Visibility.Visible : Visibility.Collapsed;
        PhoneTab.Visibility = key == "phone" ? Visibility.Visible : Visibility.Collapsed;
        SystemTab.Visibility = key == "system" ? Visibility.Visible : Visibility.Collapsed;
        SettingsScroll.ScrollToTop();
    }

    private void BuildPresets()
    {
        PresetPanel.Children.Clear();
        foreach (var preset in Presets.All)
        {
            var btn = new Button
            {
                Content = preset.Name,
                Style = (Style)Application.Current.Resources["ChipButton"],
                ToolTip = preset.Bg + " · " + preset.Accent,
            };
            btn.Click += (_, _) => ApplyPreset(preset);
            PresetPanel.Children.Add(btn);
        }
    }

    private void ApplyPreset(SkinPreset preset)
    {
        _config.Bg = preset.Bg;
        _config.Panel = preset.Panel;
        _config.Text = preset.Text;
        _config.Accent = preset.Accent;
        _config.Mode = preset.Mode;
        _config.Border = "";
        _colorRows["Fond"].ColorHex = _config.Bg;
        _colorRows["Panneaux"].ColorHex = _config.Panel;
        _colorRows["Texte"].ColorHex = _config.Text;
        _colorRows["Accent"].ColorHex = _config.Accent;
        _colorRows["Bordures"].ColorHex = string.IsNullOrWhiteSpace(_config.Border) ? "#ffffff24" : _config.Border;
        _config.NotifyAll();
    }

    private void BuildColorRows()
    {
        AddRow("Fond", "Fond principal (fenêtre)", () => _config.Bg, v => _config.Bg = v);
        AddRow("Panneaux", "Panneaux et zones de contenu", () => _config.Panel, v => _config.Panel = v);
        AddRow("Texte", "Couleur du texte", () => _config.Text, v => _config.Text = v);
        AddRow("Accent", "Accent (boutons, liens, focus)", () => _config.Accent, v => _config.Accent = v);
        AddRow("Bordures", "Bordures (optionnel)", () => string.IsNullOrWhiteSpace(_config.Border) ? "#ffffff24" : _config.Border,
            v => _config.Border = v);
    }

    private void AddRow(string key, string label, Func<string> get, Action<string> set)
    {
        var row = new ColorRow(label, get());
        row.ColorEdited += (_, _) =>
        {
            set(row.ColorHex);
            _config.NotifyAll();
        };
        _colorRows[key] = row;
        ColorsPanel.Children.Add(row);
    }

    private void PopulateFonts()
    {
        var fonts = Fonts.SystemFontFamilies
            .Select(f => f.Source)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        foreach (var target in new[] { (SansCombo, _config.Sans), (MonoCombo, _config.Mono) })
        {
            var (combo, selected) = target;
            combo.Items.Clear();
            ComboBoxItem? chosen = null;
            foreach (var name in fonts)
            {
                var item = new ComboBoxItem
                {
                    Content = new TextBlock { Text = name, FontFamily = new FontFamily(name), FontSize = 12.5 },
                    Tag = name,
                };
                combo.Items.Add(item);
                if (string.Equals(name, selected, StringComparison.OrdinalIgnoreCase)) chosen = item;
            }
            combo.SelectedItem = chosen ?? combo.Items.Cast<ComboBoxItem>().FirstOrDefault(i =>
                string.Equals((string)i.Tag, "Segoe UI", StringComparison.OrdinalIgnoreCase));
            combo.SelectionChanged += (_, _) =>
            {
                if (!_ready) return;
                var item = combo.SelectedItem as ComboBoxItem;
                if (item?.Tag is not string fam) return;
                if (ReferenceEquals(combo, SansCombo)) _config.Sans = fam;
                else _config.Mono = fam;
            };
        }
    }

    private void BuildSyntaxCombo()
    {
        var options = new (string Label, string Value)[]
        {
            ("Automatique (dérivé de l'accent)", "auto"),
            ("GitHub", "github"),
            ("Nord", "nord"),
            ("Dracula", "dracula"),
            ("Tokyo Night", "tokyo"),
        };
        foreach (var (label, value) in options)
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            SyntaxCombo.Items.Add(item);
            if (value == _config.Syntax) SyntaxCombo.SelectedItem = item;
        }
        SyntaxCombo.SelectionChanged += (_, _) =>
        {
            if (!_ready) return;
            if (SyntaxCombo.SelectedItem is ComboBoxItem { Tag: string v }) _config.Syntax = v;
        };
    }

    // ------------------------------------------------------------------ wallpaper

    private void AddWallpaperBtn_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choisir des fonds d'écran",
            Filter = WallpaperService.FileFilter,
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == true)
        {
            AddWallpapers(dialog.FileNames);
        }
    }

    private void AddWallpapers(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(_config.Wallpapers, StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) continue;
            if (!WallpaperService.IsSupported(path)) continue;
            var full = Path.GetFullPath(path);
            if (!existing.Add(full)) continue;
            _config.Wallpapers.Add(full);
            added++;
        }
        if (added == 0)
        {
            UpdateWallpaperLabels();
            return;
        }

        if (_config.Wallpapers.Count == added) _config.WallpaperIndex = 0;
        _config.WallpaperEnabled = true;
        if (WallpaperToggle.IsChecked != true) WallpaperToggle.IsChecked = true;
        _config.NotifyAll();
        RefreshWallpaperUi();
        RestartWallpaperTimer();
    }

    private void RemoveWallpaperBtn_Click(object sender, RoutedEventArgs e)
    {
        RemoveWallpaperAt(_config.WallpaperIndex);
    }

    private void ClearWallpaperBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.Wallpapers.Clear();
        _config.WallpaperIndex = 0;
        _config.WallpaperEnabled = false;
        _wallpaperError = null;
        if (WallpaperToggle.IsChecked == true) WallpaperToggle.IsChecked = false;
        _config.NotifyAll();
        RefreshWallpaperUi();
        RestartWallpaperTimer();
    }

    private void RemoveWallpaperAt(int index)
    {
        if (_config.Wallpapers.Count == 0) return;
        var clamped = Math.Clamp(index, 0, _config.Wallpapers.Count - 1);
        _config.Wallpapers.RemoveAt(clamped);
        _config.WallpaperIndex = _config.Wallpapers.Count == 0
            ? 0
            : Math.Clamp(clamped, 0, _config.Wallpapers.Count - 1);

        if (_config.Wallpapers.Count == 0)
        {
            _config.WallpaperEnabled = false;
            _wallpaperError = null;
            if (WallpaperToggle.IsChecked == true) WallpaperToggle.IsChecked = false;
        }

        _config.NotifyAll();
        RefreshWallpaperUi();
        RestartWallpaperTimer();
    }

    private void SelectWallpaper(int index)
    {
        if (index < 0 || index >= _config.Wallpapers.Count) return;
        _config.WallpaperEnabled = true;
        _config.WallpaperIndex = index;
        if (WallpaperToggle.IsChecked != true) WallpaperToggle.IsChecked = true;
        _wallpaperError = null;
        _config.NotifyAll();
        RefreshWallpaperUi();
        RestartWallpaperTimer();
    }

    private void RebuildWallpaperStrip()
    {
        var count = _config.Wallpapers.Count;

        // Même nombre d'images : on rafraîchit seulement la sélection pour ne
        // pas reconstruire la galerie ni perdre la position de défilement
        // (le diaporama change d'image toutes les quelques secondes).
        if (count == _wallpaperTileCount && _wallpaperTiles.Count == count)
        {
            UpdateWallpaperSelection();
            return;
        }

        WallpaperStrip.Children.Clear();
        _wallpaperTiles.Clear();
        _wallpaperTileCount = count;

        for (var i = 0; i < count; i++)
        {
            var index = i;
            var path = _config.Wallpapers[i];

            var border = new Border
            {
                Width = 110,
                Height = 62,
                Margin = new Thickness(0, 0, 6, 6),
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x27, 0x2b, 0x39)),
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x14, 0x1b)),
                ClipToBounds = true,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = path,
            };

            var grid = new Grid();
            if (WallpaperService.IsVideo(path))
            {
                grid.Children.Add(new TextBlock
                {
                    Text = "▶",
                    FontSize = 20,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x7a, 0xa2, 0xf7)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                grid.Children.Add(new TextBlock
                {
                    Text = "vidéo",
                    FontSize = 9,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x7d, 0x82, 0x98)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 4),
                });
            }
            else
            {
                if (!_thumbCache.TryGetValue(path, out var preview))
                {
                    preview = WallpaperService.LoadThumbnail(path);
                    _thumbCache[path] = preview;
                }
                if (preview != null)
                {
                    grid.Children.Add(new Image { Source = preview, Stretch = Stretch.UniformToFill });
                }
                else
                {
                    grid.Children.Add(new TextBlock
                    {
                        Text = "?",
                        FontSize = 18,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x7d, 0x82, 0x98)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }
            }

            var close = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(0xcc, 0x0d, 0x0e, 0x13)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 3, 3, 0),
                Child = new TextBlock
                {
                    Text = "×",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xe7, 0xe9, 0xf3)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            close.MouseLeftButtonUp += (_, args) =>
            {
                args.Handled = true;
                RemoveWallpaperAt(index);
            };
            grid.Children.Add(close);

            border.Child = grid;
            border.MouseLeftButtonUp += (_, _) => SelectWallpaper(index);
            border.MouseEnter += (_, _) => ApplyWallpaperTileState(border, index, true);
            border.MouseLeave += (_, _) => ApplyWallpaperTileState(border, index, false);
            WallpaperStrip.Children.Add(border);
            _wallpaperTiles.Add((border, index));
        }

        UpdateWallpaperSelection();
    }

    private void UpdateWallpaperSelection()
    {
        foreach (var (tile, index) in _wallpaperTiles)
        {
            ApplyWallpaperTileState(tile, index, tile.IsMouseOver);
        }
    }

    private void ApplyWallpaperTileState(Border tile, int index, bool hovered)
    {
        var current = Math.Clamp(_config.WallpaperIndex, 0, Math.Max(0, _config.Wallpapers.Count - 1));
        var selected = index == current;
        tile.BorderThickness = new Thickness(selected ? 2 : 1);
        tile.BorderBrush = new SolidColorBrush(selected
            ? Color.FromRgb(0x7a, 0xa2, 0xf7)
            : Color.FromRgb(0x27, 0x2b, 0x39));
        tile.Opacity = selected || hovered ? 1 : 0.82;
    }

    private async Task PrepareWallpaperAsync(bool force = false)
    {
        await _wallpaperLock.WaitAsync();
        try
        {
            if (!_config.WallpaperEnabled || _config.Wallpapers.Count == 0)
            {
                _wallpaperDataUri = null;
                _wallpaperVideoPath = null;
                _wallpaperVideoUrl = null;
                _wallpaperPreparedPath = null;
                _wallpaperError = null;
                Preview.VideoPath = null;
                Preview.Wallpaper = null;
                return;
            }

            var index = Math.Clamp(_config.WallpaperIndex, 0, _config.Wallpapers.Count - 1);
            if (_config.WallpaperIndex != index) _config.WallpaperIndex = index;
            var path = _config.Wallpapers[index];
            var prepared = _wallpaperDataUri != null || _wallpaperVideoPath != null;
            if (!force && prepared &&
                string.Equals(_wallpaperPreparedPath, path, StringComparison.OrdinalIgnoreCase))
            {
                Preview.WallpaperDim = _config.WallpaperDim;
                Preview.WallpaperPanelOpacity = _config.WallpaperPanelOpacity;
                return;
            }

            var slide = await Task.Run(() => WallpaperService.Prepare(path));
            _wallpaperPreparedPath = path;
            _wallpaperDataUri = slide.DataUri;
            _wallpaperError = slide.Error;

            if (slide.VideoPath != null)
            {
                _wallpaperVideoPath = slide.VideoPath;
                try
                {
                    _wallpaperVideoUrl = WallpaperMediaServer.Instance.Register(slide.VideoPath);
                }
                catch (Exception ex)
                {
                    _wallpaperVideoUrl = null;
                    _wallpaperError = ex.Message;
                }
            }
            else
            {
                _wallpaperVideoPath = null;
                _wallpaperVideoUrl = null;
            }

            Preview.Transition = WallpaperTransitions.Pick(
                _config.WallpaperTransition,
                new Random(ThemeCss.StableHash(_wallpaperVideoUrl ?? slide.DataUri ?? path)));
            Preview.TransitionMs = _config.WallpaperTransitionMs;

            if (slide.VideoPath != null)
            {
                // L'image précédente reste affichée en poster derrière la vidéo
                // le temps que le premier plan soit décodé.
                Preview.VideoPath = slide.VideoPath;
            }
            else
            {
                Preview.VideoPath = null;
                Preview.Wallpaper = slide.Preview;
            }

            Preview.WallpaperDim = _config.WallpaperDim;
            Preview.WallpaperPanelOpacity = _config.WallpaperPanelOpacity;

            if (_wallpaperDataUri == null && _wallpaperVideoUrl == null)
            {
                SetStatus(StatusKind.Warn, "Fond d'écran : " + (slide.Error ?? "fichier illisible"));
            }
            UpdateWallpaperLabels();
        }
        finally
        {
            _wallpaperLock.Release();
        }
    }

    // ------------------------------------------------------------------ theme pipeline

    private async Task RecomputeAsync()
    {
        var palette = ThemeCss.Resolve(_config);
        _config.Mode = palette.IsDark ? SkinMode.Dark : SkinMode.Light;

        await PrepareWallpaperAsync();
        Preview.Palette = palette;
        Preview.WallpaperDim = _config.WallpaperDim;
        Preview.WallpaperPanelOpacity = _config.WallpaperPanelOpacity;

        if (_client == null) return;
        await PushAsync(palette);
        await PushWallVideoAsync();
        await PushChanAsync();
    }

    private async Task PushAsync(ResolvedPalette palette)
    {
        if (_client == null) return;
        await _pushLock.WaitAsync();
        try
        {
            if (_client == null) return;

            WallpaperRender? wallpaper = null;
            string? wallCss = null;
            var keepWall = false;
            var videoUrl = _config.WallpaperEnabled ? _wallpaperVideoUrl : null;
            if (_config.WallpaperEnabled && _wallpaperDataUri != null)
            {
                // La transition ne se joue que lorsque l'image change réellement.
                var changed = !string.Equals(_appliedWallpaperUri, _wallpaperDataUri, StringComparison.Ordinal);

                // Réglages visuels du fond : s'ils changent, on réécrit les couches
                // (sans animation). Sinon on ne touche à RIEN : un push pendant une
                // transition réécrivait le CSS et coupait l'animation au bout de
                // quelques millisecondes, quelle que soit la durée choisie.
                var visualChanged = changed
                    || _appliedWallDim != _config.WallpaperDim
                    || _appliedWallBlur != _config.WallpaperBlur
                    || _appliedWallKenBurns != _config.WallpaperKenBurns;

                wallpaper = new WallpaperRender(
                    _wallpaperDataUri,
                    changed ? _appliedWallpaperUri : null,
                    _config.WallpaperDim,
                    _config.WallpaperBlur,
                    _config.WallpaperPanelOpacity,
                    changed ? _config.WallpaperTransition : WallpaperTransitions.Cut,
                    _config.WallpaperTransitionMs,
                    _config.WallpaperKenBurns);

                if (visualChanged) wallCss = ThemeCss.BuildWallpaperCss(_config, wallpaper);
                else keepWall = true;
            }
            else if (videoUrl != null)
            {
                // La vidéo est peinte par sa propre couche : on laisse le style
                // des images intact, il sert de poster derrière la vidéo.
                keepWall = true;
            }
            else
            {
                // Fond désactivé : on ne retire le style que s'il existe déjà.
                keepWall = !_wallApplied;
            }

            var wallpaperActive = wallpaper is not null || videoUrl != null;
            var css = ThemeCss.BuildCss(_config, wallpaper, wallpaperActive);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            await _app!.ApplyAsync(_client, css, palette.Deep, wallCss, cts.Token, keepWall, wallpaperActive);
            if (wallpaper is not null)
            {
                _appliedWallpaperUri = _wallpaperDataUri;
                _appliedWallDim = _config.WallpaperDim;
                _appliedWallBlur = _config.WallpaperBlur;
                _appliedWallKenBurns = _config.WallpaperKenBurns;
            }
            else if (videoUrl == null)
            {
                _appliedWallpaperUri = null;
                _appliedWallDim = null;
                _appliedWallBlur = null;
                _appliedWallKenBurns = null;
            }
            _wallApplied = wallpaperActive;
            SetStatus(StatusKind.Ok, "Thème appliqué — " + _config.Name);
        }
        catch (Exception ex)
        {
            await DisposeClientAsync();
            SetStatus(StatusKind.Warn, "Connexion perdue (" + ex.Message + ")");
        }
        finally
        {
            _pushLock.Release();
        }
    }

    /// <summary>
    /// Installe (ou retire) la couche vidéo du fond d'écran. Le script n'est
    /// envoyé que lorsque la vidéo, l'effet ou les réglages changent.
    /// </summary>
    private async Task PushWallVideoAsync()
    {
        if (_client == null) return;
        await _pushLock.WaitAsync();
        string? key = null;
        try
        {
            if (_client == null) return;

            var url = _config.WallpaperEnabled ? _wallpaperVideoUrl : null;
            var effect = WallpaperTransitions.Pick(
                _config.WallpaperTransition,
                new Random(ThemeCss.StableHash(url ?? _wallpaperDataUri ?? string.Empty)));
            var scrim = ThemeCss.Resolve(_config).Deep.HexAlpha(Math.Clamp(_config.WallpaperDim, 0, 0.95));
            var blur = Math.Clamp(_config.WallpaperBlur, 0, 40);

            key = WallpaperVideo.Key(url, effect, _config.WallpaperTransitionMs, scrim, blur);
            if (string.Equals(key, _wallVideoKey, StringComparison.Ordinal)) return;

            var script = WallpaperVideo.BuildScript(
                url, effect, _config.WallpaperTransitionMs, scrim, blur);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var result = await _client.EvaluateAsync(script, cts.Token);
            _wallVideoKey = key;
            if (result is null)
            {
                SetStatus(StatusKind.Warn, "Vidéo de fond : le script a été refusé par OpenCode");
            }
        }
        catch (Exception ex)
        {
            // La vidéo est un bonus : une erreur ici ne doit pas couper le thème.
            if (key is not null) _wallVideoKey = key;
            SetStatus(StatusKind.Warn, "Vidéo de fond non appliquée (" + ex.Message + ")");
        }
        finally
        {
            _pushLock.Release();
        }
    }

    /// <summary>
    /// Installe (ou retire) le personnage de la barre de saisie. Le script
    /// embarque les GIF en data URI : il n'est envoyé que lorsque le personnage
    /// change, jamais à chaque heartbeat.
    /// </summary>
    private async Task PushChanAsync()
    {
        if (_client == null) return;
        await _pushLock.WaitAsync();
        string? key = null;
        try
        {
            if (_client == null) return;
            key = ComposerChan.Key(_config);
            if (string.Equals(key, _chanKey, StringComparison.Ordinal)) return;

            var script = ComposerChan.BuildScript(_config);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await _client.EvaluateAsync(script, cts.Token);
            _chanKey = key;
            if (result is null)
            {
                SetStatus(StatusKind.Warn, "Personnage : le script a été refusé par OpenCode");
            }
        }
        catch (Exception ex)
        {
            // Le personnage est un bonus : une erreur ici ne doit pas couper le thème.
            if (key is not null) _chanKey = key;
            SetStatus(StatusKind.Warn, "Personnage non appliqué (" + ex.Message + ")");
        }
        finally
        {
            _pushLock.Release();
        }
    }

    /// <summary>
    /// Installe (ou rafraîchit) le correctif des sous-menus du menu hamburger.
    /// Le script est idempotent : le renvoyer ne recrée rien.
    /// </summary>
    private async Task PushMenuFixAsync()
    {
        if (_client == null) return;
        await _pushLock.WaitAsync();
        try
        {
            if (_client == null) return;
            if (string.Equals(_menuFixKey, MenuFix.Key, StringComparison.Ordinal)) return;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var result = await _client.EvaluateAsync(MenuFix.Script, cts.Token);
            _menuFixKey = MenuFix.Key;
            if (result is null)
            {
                SetStatus(StatusKind.Warn, "Sous-menus : le correctif a été refusé par OpenCode");
            }
        }
        catch (Exception ex)
        {
            // Le correctif est un bonus : une erreur ici ne doit pas couper le thème.
            _menuFixKey = MenuFix.Key;
            SetStatus(StatusKind.Warn, "Sous-menus non corrigés (" + ex.Message + ")");
        }
        finally
        {
            _pushLock.Release();
        }
    }

    private async Task PushFavoritesAsync()
    {
        if (_client == null) return;
        await _pushLock.WaitAsync();
        try
        {
            if (_client == null) return;
            if (string.Equals(_favoritesKey, Favorites.Key, StringComparison.Ordinal)) return;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var result = await _client.EvaluateAsync(Favorites.Script, cts.Token);
            _favoritesKey = Favorites.Key;
            if (result is null)
            {
                SetStatus(StatusKind.Warn, "Favoris : le script a été refusé par OpenCode");
            }
        }
        catch (Exception ex)
        {
            // Les favoris sont un bonus : une erreur ici ne doit pas couper le thème.
            _favoritesKey = Favorites.Key;
            SetStatus(StatusKind.Warn, "Favoris non installés (" + ex.Message + ")");
        }
        finally
        {
            _pushLock.Release();
        }
    }

    private async Task<bool> TryQuickAttachAsync()
    {
        if (_app == null) return false;
        if (OpenCodeApp.IsRunning(_app.ExePath) == false)
        {
            SetStatus(StatusKind.Idle, "OpenCode n'est pas lancé");
            return false;
        }
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2.5));
            var client = await _app.AttachAsync(_debugPort, _ => { }, cts.Token);
            if (client == null) return false;
            await AdoptClientAsync(client);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task AdoptClientAsync(CdpClient client)
    {
        await DisposeClientAsync();
        _client = client;
        _appliedWallpaperUri = null;
        _appliedWallDim = null;
        _appliedWallBlur = null;
        _appliedWallKenBurns = null;
        _wallApplied = false;
        _chanKey = null;
        _wallVideoKey = null;
        _menuFixKey = null;
        _favoritesKey = null;
        _client.Disconnected += () =>
        {
            if (ReferenceEquals(_client, client)) _client = null;
            Dispatcher.Invoke(() => SetStatus(StatusKind.Warn, "OpenCode s'est fermé"));
        };
        await PrepareWallpaperAsync();
        await PushAsync(ThemeCss.Resolve(_config));
        await PushWallVideoAsync();
        await PushChanAsync();
        await PushMenuFixAsync();
        await PushFavoritesAsync();
        SetStatus(StatusKind.Ok, "Connecté — thème appliqué");
    }

    private async Task DisposeClientAsync()
    {
        var client = _client;
        if (client == null) return;
        _client = null;
        try { await client.DisposeAsync(); } catch { /* ignore */ }
    }

    private async Task EnsureConnectedAsync(bool launchIfNeeded)
    {
        if (_client != null) return;
        if (_app == null)
        {
            SetStatus(StatusKind.Warn, "OpenCode Desktop introuvable");
            return;
        }

        if (await TryQuickAttachAsync()) return;

        if (!launchIfNeeded)
        {
            SetStatus(StatusKind.Warn, "Lance OpenCode avec le bouton « Lancer OpenCode »");
            return;
        }

        if (OpenCodeApp.IsRunning(_app.ExePath))
        {
            var answer = MessageBox.Show(this,
                "OpenCode tourne déjà, mais sans le canal d'injection.\n\nLe fermer et le relancer avec l'injecteur ?",
                "OpenCode Skin", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            OpenCodeApp.CloseRunning(7000, _app.ExePath);
        }

        SetStatus(StatusKind.Work, "Lancement d'OpenCode…");
        var proc = _app.Launch(_debugPort, out var error);
        if (proc == null)
        {
            SetStatus(StatusKind.Warn, "Lancement impossible : " + error);
            return;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(80));
        var client = await _app.AttachAsync(_debugPort, m => SetStatus(StatusKind.Work, m), cts.Token);
        if (client == null)
        {
            SetStatus(StatusKind.Warn, "Impossible de se connecter à OpenCode");
            return;
        }
        await AdoptClientAsync(client);
    }

    // ------------------------------------------------------------------ actions

    private async void ApplyBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        ApplyBtn.IsEnabled = false;
        try
        {
            await EnsureConnectedAsync(launchIfNeeded: true);
            if (_client != null)
            {
                await PrepareWallpaperAsync();
                await PushAsync(ThemeCss.Resolve(_config));
                await PushWallVideoAsync();
                SaveConfig();
            }
        }
        finally
        {
            _busy = false;
            ApplyBtn.IsEnabled = true;
        }
    }

    private async void OpenBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        OpenBtn.IsEnabled = false;
        try
        {
            await EnsureConnectedAsync(launchIfNeeded: true);
        }
        finally
        {
            _busy = false;
            OpenBtn.IsEnabled = true;
        }
    }

    private async void PatchBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_app == null || _busy) return;
        _busy = true;
        PatchBtn.IsEnabled = false;
        try
        {
            PatchBannerText.Text = "Sauvegarde et patch de app.asar en cours…";
            var ok = await _app.EnableInjectionAsync(
                msg => Dispatcher.Invoke(() => PatchBannerText.Text = msg), CancellationToken.None);
            if (ok)
            {
                _config.AutoEnableInjection = true;
                if (AutoEnableToggle.IsChecked != true) AutoEnableToggle.IsChecked = true;
            }
            RefreshPatchUi();
            SetStatus(ok ? StatusKind.Ok : StatusKind.Warn,
                ok ? "Mode injection activé — lance OpenCode" : "Patch impossible");
        }
        finally
        {
            _busy = false;
            PatchBtn.IsEnabled = true;
        }
    }

    private async void ResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_iconBusy && (_config.OpenCodeIconEnabled || OpenCodeIconService.IsCustomized(_app?.ExePath)))
        {
            await RestoreOpenCodeIconAsync(updateConfig: false, userAsked: false);
        }
        _config.CopyFrom(new SkinConfig());
        _wallpaperError = null;
        PopulateFonts();
        ApplyConfigToUi();
        SyncRemoteServer();
        RefreshWallpaperUi();
        RestartWallpaperTimer();
        await RecomputeAsync();
        SaveConfig();
        SetStatus(StatusKind.Idle, "Réglages réinitialisés — thème par défaut");
    }

    private async void UnpatchBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_app == null || _busy) return;
        var answer = MessageBox.Show(this,
            "Cela ferme OpenCode et restaure app.asar d'origine.\n\nContinuer ?",
            "OpenCode Skin", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        _busy = true;
        UnpatchBtn.IsEnabled = false;
        try
        {
            await DisposeClientAsync();
            await _app.DisableInjectionAsync(m => SetStatus(StatusKind.Work, m), CancellationToken.None);
            _config.AutoEnableInjection = false;
            if (AutoEnableToggle.IsChecked == true) AutoEnableToggle.IsChecked = false;
            SaveConfig();
            RefreshPatchUi();
            SetStatus(StatusKind.Idle, "OpenCode restauré à l'identique");
        }
        finally
        {
            _busy = false;
            UnpatchBtn.IsEnabled = true;
        }
    }

    private void CreateShortcutBtn_Click(object sender, RoutedEventArgs e)
    {
        var ok = ShortcutManager.InstallSettingsShortcuts(out var message);
        SetStatus(ok ? StatusKind.Ok : StatusKind.Warn, message);
    }

    private void RefreshPatchUi()
    {
        if (_app == null)
        {
            PatchBanner.Visibility = Visibility.Visible;
            PatchBannerText.Text = "OpenCode Desktop est introuvable sur ce PC.";
            PatchBtn.Visibility = Visibility.Collapsed;
            SetStatus(StatusKind.Warn, "OpenCode Desktop introuvable");
            return;
        }

        var state = _app.GetPatchState();
        _injectionEnabled = state == PatchState.Patched;
        switch (state)
        {
            case PatchState.Patched:
                PatchBanner.Visibility = Visibility.Collapsed;
                UnpatchBtn.Visibility = Visibility.Visible;
                SetStatus(StatusKind.Idle, "Prêt — lance OpenCode pour appliquer");
                break;
            case PatchState.Untouched:
                PatchBanner.Visibility = Visibility.Visible;
                UnpatchBtn.Visibility = Visibility.Collapsed;
                PatchBannerText.Text =
                    "OpenCode doit être préparé pour accepter l'injection " +
                    "(sauvegarde automatique de app.asar, réversible).";
                PatchBtn.Visibility = Visibility.Visible;
                PatchBtn.Content = "Activer le mode injection";
                SetStatus(StatusKind.Warn, "Mode injection inactif");
                break;
            case PatchState.Unsupported:
                PatchBanner.Visibility = Visibility.Visible;
                UnpatchBtn.Visibility = Visibility.Collapsed;
                PatchBannerText.Text = "Version d'OpenCode non reconnue : le patch automatique n'est pas disponible.";
                PatchBtn.Visibility = Visibility.Collapsed;
                SetStatus(StatusKind.Warn, "Version non prise en charge");
                break;
            default:
                PatchBanner.Visibility = Visibility.Visible;
                PatchBannerText.Text = "Installation d'OpenCode incomplète.";
                PatchBtn.Visibility = Visibility.Collapsed;
                break;
        }

        // Rend les lancements « normaux » d'OpenCode injectables (variable lue
        // par OpenCode au démarrage) et garantit la présence au démarrage.
        OpenCodeApp.SetDebugEnvironment(_debugPort, _injectionEnabled);
        if (_injectionEnabled) MaybeInstallStartup();

        // L'updater d'OpenCode reste neutralisé (aucune mise à jour proposée).
        if (_config.AutoEnableInjection) _ = EnsureUpdateBlockAsync();
    }

    // ------------------------------------------------------------------ tray / hotkey

    private void SetupTray()
    {
        if (_tray != null) return;
        try
        {
            var icon = LoadTrayIcon();
            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Paramétrage", null, (_, _) => ShowSettings());
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Quitter", null, (_, _) =>
            {
                _forceExit = true;
                Close();
            });

            _tray = new WinForms.NotifyIcon
            {
                Icon = icon,
                Text = "OpenCode Skin — paramétrage",
                Visible = true,
                ContextMenuStrip = menu,
            };
            _tray.DoubleClick += (_, _) => ShowSettings();
        }
        catch
        {
            _tray = null;
        }
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        // L'icône embarquée contient toutes les tailles : on prend celle de la
        // zone de notification pour éviter le flou d'une réduction depuis 32 px.
        try
        {
            var resource = Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico"));
            if (resource?.Stream is { } stream)
            {
                using (stream)
                {
                    return new Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
                }
            }
        }
        catch
        {
            // on retombe sur l'icône de l'exécutable
        }

        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
            {
                var icon = Drawing.Icon.ExtractAssociatedIcon(exe);
                if (icon != null) return icon;
            }
        }
        catch
        {
            // icône système par défaut
        }
        return Drawing.SystemIcons.Application;
    }

    private void HideToTray(bool showHint)
    {
        ShowInTaskbar = false;
        Hide();
        if (showHint && !_trayHintShown && _tray != null)
        {
            _trayHintShown = true;
            _tray.BalloonTipTitle = "OpenCode Skin";
            _tray.BalloonTipText = "L'injection continue en arrière-plan. Double-clique sur l'icône pour le paramétrage.";
            _tray.ShowBalloonTip(2500);
        }
    }

    private void ShowSettings()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        // En démarrage automatique la fenêtre est créée hors écran : on la
        // recentre avant de l'afficher.
        if (Left < -10000 || Top < -10000)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
        }

        if (!IsVisible) Show();
        Activate();
        Topmost = true;
        Topmost = false;
    }

    private void RegisterWindowHooks()
    {
        _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
        if (_hwndSource == null) return;

        _hwndSource.AddHook(WndProc);
        _showSettingsMessage = RegisterWindowMessage(App.ShowSettingsMessageName);
        _hotkeyRegistered = RegisterHotKey(_hwndSource.Handle, HotkeyId, ModControl | ModAlt, VkO);
    }

    private void UnregisterWindowHooks()
    {
        if (_hwndSource == null) return;
        if (_hotkeyRegistered)
        {
            try { UnregisterHotKey(_hwndSource.Handle, HotkeyId); } catch { /* ignore */ }
            _hotkeyRegistered = false;
        }
        _hwndSource.RemoveHook(WndProc);
        _hwndSource = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            ShowSettings();
            handled = true;
            return IntPtr.Zero;
        }
        if (_showSettingsMessage != 0 && msg == (int)_showSettingsMessage)
        {
            ShowSettings();
            handled = true;
            return IntPtr.Zero;
        }
        return IntPtr.Zero;
    }

    private void DisposeTray()
    {
        if (_tray == null) return;
        try
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        catch
        {
            // ignore
        }
        _tray = null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // ------------------------------------------------------------------ status

    private enum StatusKind
    {
        Idle,
        Work,
        Ok,
        Warn,
    }

    private void SetStatus(StatusKind kind, string text)
    {
        StatusText.Text = text;
        StatusDot.Fill = new SolidColorBrush(kind switch
        {
            StatusKind.Ok => Color.FromRgb(0x4e, 0xc9, 0x7a),
            StatusKind.Warn => Color.FromRgb(0xe6, 0xa7, 0x3c),
            StatusKind.Work => Color.FromRgb(0x7a, 0xa2, 0xf7),
            _ => Color.FromRgb(0x5a, 0x60, 0x78),
        });
    }

    // ------------------------------------------------------------------ window chrome

    private void MinBtn_Click(object sender, RoutedEventArgs e) => HideToTray(showHint: false);

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    // ------------------------------------------------------------------ listes déroulantes

    /// <summary>
    /// Ouvre une liste déroulante en refermant les autres : sans cela, deux
    /// volets pouvaient rester ouverts et se superposer.
    /// </summary>
    private void OnComboBoxDropDownOpened(object? sender, EventArgs e)
    {
        if (sender is ComboBox opened) CloseComboBoxes(this, opened);
    }

    private static IEnumerable<ComboBox> FindComboBoxes(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is ComboBox combo) yield return combo;
            if (child is DependencyObject node)
            {
                foreach (var nested in FindComboBoxes(node)) yield return nested;
            }
        }
    }

    private static void CloseComboBoxes(DependencyObject root, ComboBox? keep)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ComboBox combo && !ReferenceEquals(combo, keep) && combo.IsDropDownOpen)
            {
                combo.IsDropDownOpen = false;
            }
            CloseComboBoxes(child, keep);
        }
    }
}
