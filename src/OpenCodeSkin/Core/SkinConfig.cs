using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace OpenCodeSkin.Core;

public enum SkinMode
{
    Dark,
    Light,
}

public sealed class SkinConfig : INotifyPropertyChanged
{
    private string _name = "Mon thème";
    private SkinMode _mode = SkinMode.Dark;
    private string _bg = "#0f1017";
    private string _panel = "#171923";
    private string _text = "#d8dae8";
    private string _accent = "#7aa2f7";
    private string _border = "#ffffff24";
    private string _sans = "Segoe UI";
    private string _mono = "Cascadia Code";
    private double _fontSize = 14;
    private double _radius = 8;
    private string _syntax = "auto";
    private string _extraCss = "";

    // ---- fond d'écran / diaporama ----
    private bool _wallpaperEnabled;
    private bool _wallpaperSlideshow = true;
    private bool _wallpaperShuffle;
    private List<string> _wallpapers = new();
    private int _wallpaperIndex;
    private int _wallpaperIntervalSec = 60;
    private string _wallpaperTransition = "fade";
    private int _wallpaperTransitionMs = 900;
    private bool _wallpaperKenBurns;
    private double _wallpaperDim = 0.45;
    private double _wallpaperPanelOpacity = 0.88;
    private double _wallpaperBlur;
    private bool _chanEnabled = true;
    private string _chanCharacter = ChanCharacters.Auto;
    private bool _autoEnableInjection = true;
    private bool _autoStart = true;

    // ---- télécommande locale (téléphone sur le réseau local) ----
    private bool _remoteEnabled;
    private int _remotePort = 8787;
    private string _remotePin = "";

    // ---- icône d'OpenCode Desktop ----
    private bool _openCodeIconEnabled;
    private string _openCodeIconName = "";

    // ---- installation d'OpenCode (classique ou portable) ----
    private string _openCodePath = "";

    public string Name { get => _name; set => Set(ref _name, value); }
    public SkinMode Mode { get => _mode; set => Set(ref _mode, value); }

    /// <summary>Fond principal (la couleur autour et derrière les panneaux).</summary>
    public string Bg { get => _bg; set => Set(ref _bg, value); }

    /// <summary>Couleur des panneaux / zones de contenu.</summary>
    public string Panel { get => _panel; set => Set(ref _panel, value); }

    public string Text { get => _text; set => Set(ref _text, value); }
    public string Accent { get => _accent; set => Set(ref _accent, value); }

    /// <summary>Bordure (hex ou hex+alpha). Vide = dérivée automatiquement.</summary>
    public string Border { get => _border; set => Set(ref _border, value); }

    public string Sans { get => _sans; set => Set(ref _sans, value); }
    public string Mono { get => _mono; set => Set(ref _mono, value); }
    public double FontSize { get => _fontSize; set => Set(ref _fontSize, value); }
    public double Radius { get => _radius; set => Set(ref _radius, value); }
    public string Syntax { get => _syntax; set => Set(ref _syntax, value); }
    public string ExtraCss { get => _extraCss; set => Set(ref _extraCss, value); }

    // ---- fond d'écran / diaporama ----

    public bool WallpaperEnabled { get => _wallpaperEnabled; set => Set(ref _wallpaperEnabled, value); }

    public bool WallpaperSlideshow { get => _wallpaperSlideshow; set => Set(ref _wallpaperSlideshow, value); }

    public bool WallpaperShuffle { get => _wallpaperShuffle; set => Set(ref _wallpaperShuffle, value); }

    /// <summary>Chemins absolus des images du diaporama.</summary>
    public List<string> Wallpapers
    {
        get => _wallpapers;
        set => Set(ref _wallpapers, value ?? new List<string>());
    }

    public int WallpaperIndex { get => _wallpaperIndex; set => Set(ref _wallpaperIndex, value); }

    /// <summary>Durée d'affichage de chaque image, en secondes.</summary>
    public int WallpaperIntervalSec { get => _wallpaperIntervalSec; set => Set(ref _wallpaperIntervalSec, value); }

    /// <summary>Effet de passage d'une image à l'autre (voir <see cref="WallpaperTransitions"/>).</summary>
    public string WallpaperTransition
    {
        get => _wallpaperTransition;
        set => Set(ref _wallpaperTransition, WallpaperTransitions.Normalize(value));
    }

    /// <summary>Durée de l'effet de transition, en millisecondes.</summary>
    public int WallpaperTransitionMs
    {
        get => _wallpaperTransitionMs;
        set => Set(ref _wallpaperTransitionMs, Math.Clamp(value, 150, 8000));
    }

    /// <summary>Zoom très lent sur l'image affichée (effet Ken Burns).</summary>
    public bool WallpaperKenBurns { get => _wallpaperKenBurns; set => Set(ref _wallpaperKenBurns, value); }

    /// <summary>Voile de lisibilité posé sur l'image (0 = aucun, 0.9 = très sombre).</summary>
    public double WallpaperDim { get => _wallpaperDim; set => Set(ref _wallpaperDim, value); }

    /// <summary>Opacité des panneaux au-dessus du fond d'écran (0.2 à 1).</summary>
    public double WallpaperPanelOpacity { get => _wallpaperPanelOpacity; set => Set(ref _wallpaperPanelOpacity, value); }

    /// <summary>Flou du fond d'écran en pixels.</summary>
    public double WallpaperBlur { get => _wallpaperBlur; set => Set(ref _wallpaperBlur, value); }

    // ---- personnage de la barre de saisie ----

    /// <summary>Affiche un personnage animé dans la barre de saisie d'OpenCode.</summary>
    public bool ChanEnabled { get => _chanEnabled; set => Set(ref _chanEnabled, value); }

    /// <summary>Personnage affiché (voir <see cref="ChanCharacters"/>).</summary>
    public string ChanCharacter
    {
        get => _chanCharacter;
        set => Set(ref _chanCharacter, ChanCharacters.Normalize(value));
    }

    /// <summary>Prépare automatiquement OpenCode (patch app.asar) quand il est fermé.</summary>
    public bool AutoEnableInjection { get => _autoEnableInjection; set => Set(ref _autoEnableInjection, value); }

    /// <summary>Ajoute l'injecteur au démarrage de Windows (injection permanente).</summary>
    public bool AutoStart { get => _autoStart; set => Set(ref _autoStart, value); }

    // ---- télécommande locale ----

    /// <summary>Active le serveur de télécommande sur le réseau local.</summary>
    public bool RemoteEnabled { get => _remoteEnabled; set => Set(ref _remoteEnabled, value); }

    /// <summary>Port d'écoute préféré (le suivant libre est utilisé si besoin).</summary>
    public int RemotePort
    {
        get => _remotePort;
        set => Set(ref _remotePort, Math.Clamp(value, 1024, 65000));
    }

    /// <summary>Code PIN à 6 chiffres exigé sur le téléphone.</summary>
    public string RemotePin { get => _remotePin; set => Set(ref _remotePin, value ?? ""); }

    // ---- icône d'OpenCode Desktop ----

    /// <summary>Remplace l'icône d'OpenCode Desktop (raccourcis, fenêtres, ressources).</summary>
    public bool OpenCodeIconEnabled { get => _openCodeIconEnabled; set => Set(ref _openCodeIconEnabled, value); }

    /// <summary>Nom du fichier choisi pour l'icône d'OpenCode (affiché dans les réglages).</summary>
    public string OpenCodeIconName { get => _openCodeIconName; set => Set(ref _openCodeIconName, value ?? ""); }

    /// <summary>
    /// Dossier d'OpenCode choisi manuellement (installation classique ou
    /// portable). Vide = détection automatique.
    /// </summary>
    public string OpenCodePath { get => _openCodePath; set => Set(ref _openCodePath, value ?? ""); }

    [JsonIgnore]
    public bool HasWallpapers => Wallpapers.Count > 0;

    [JsonIgnore]
    public bool IsDark => Mode == SkinMode.Dark;

    [JsonIgnore]
    public Rgb BgColor => Rgb.FromHexOr(Bg, new Rgb(15, 16, 23));

    [JsonIgnore]
    public Rgb PanelColor => Rgb.FromHexOr(Panel, Rgb.Mix(BgColor, Rgb.White, 0.05));

    [JsonIgnore]
    public Rgb TextColor => Rgb.FromHexOr(Text, new Rgb(216, 218, 232));

    [JsonIgnore]
    public Rgb AccentColor => Rgb.FromHexOr(Accent, new Rgb(122, 162, 247));

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action? Changed;

    public void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDark)));
        Changed?.Invoke();
    }

    public void NotifyAll()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        Changed?.Invoke();
    }

    public SkinConfig Clone() => new()
    {
        Name = Name, Mode = Mode, Bg = Bg, Panel = Panel, Text = Text, Accent = Accent,
        Border = Border, Sans = Sans, Mono = Mono, FontSize = FontSize, Radius = Radius,
        Syntax = Syntax, ExtraCss = ExtraCss,
        WallpaperEnabled = WallpaperEnabled, WallpaperSlideshow = WallpaperSlideshow,
        WallpaperShuffle = WallpaperShuffle, Wallpapers = new List<string>(Wallpapers),
        WallpaperIndex = WallpaperIndex, WallpaperIntervalSec = WallpaperIntervalSec,
        WallpaperTransition = WallpaperTransition, WallpaperTransitionMs = WallpaperTransitionMs,
        WallpaperKenBurns = WallpaperKenBurns,
        WallpaperDim = WallpaperDim, WallpaperPanelOpacity = WallpaperPanelOpacity,
        WallpaperBlur = WallpaperBlur, AutoEnableInjection = AutoEnableInjection,
        AutoStart = AutoStart,
        RemoteEnabled = RemoteEnabled, RemotePort = RemotePort, RemotePin = RemotePin,
        OpenCodeIconEnabled = OpenCodeIconEnabled, OpenCodeIconName = OpenCodeIconName,
        OpenCodePath = OpenCodePath,
        ChanEnabled = ChanEnabled, ChanCharacter = ChanCharacter,
    };

    public void CopyFrom(SkinConfig other)
    {
        _name = other.Name;
        _mode = other.Mode;
        _bg = other.Bg;
        _panel = other.Panel;
        _text = other.Text;
        _accent = other.Accent;
        _border = other.Border;
        _sans = other.Sans;
        _mono = other.Mono;
        _fontSize = other.FontSize;
        _radius = other.Radius;
        _syntax = other.Syntax;
        _extraCss = other.ExtraCss;
        _wallpaperEnabled = other.WallpaperEnabled;
        _wallpaperSlideshow = other.WallpaperSlideshow;
        _wallpaperShuffle = other.WallpaperShuffle;
        _wallpapers = new List<string>(other.Wallpapers);
        _wallpaperIndex = other.WallpaperIndex;
        _wallpaperIntervalSec = other.WallpaperIntervalSec;
        _wallpaperTransition = other.WallpaperTransition;
        _wallpaperTransitionMs = other.WallpaperTransitionMs;
        _wallpaperKenBurns = other.WallpaperKenBurns;
        _wallpaperDim = other.WallpaperDim;
        _wallpaperPanelOpacity = other.WallpaperPanelOpacity;
        _wallpaperBlur = other.WallpaperBlur;
        _chanEnabled = other.ChanEnabled;
        _chanCharacter = other.ChanCharacter;
        _autoEnableInjection = other.AutoEnableInjection;
        _autoStart = other.AutoStart;
        _remoteEnabled = other.RemoteEnabled;
        _remotePort = other.RemotePort;
        _remotePin = other.RemotePin;
        _openCodeIconEnabled = other.OpenCodeIconEnabled;
        _openCodeIconName = other.OpenCodeIconName;
        _openCodePath = other.OpenCodePath;
        NotifyAll();
    }
}

public sealed record SkinPreset(string Name, string Bg, string Panel, string Text, string Accent, SkinMode Mode);

/// <summary>Effets disponibles lors du changement d'image du diaporama.</summary>
public static class WallpaperTransitions
{
    public const string Fade = "fade";
    public const string FadeBlack = "fadeBlack";
    public const string Zoom = "zoom";
    public const string Slide = "slide";
    public const string Cut = "cut";
    public const string Random = "random";

    public static readonly (string Value, string Label)[] All =
    {
        (Fade, "Fondu enchaîné"),
        (FadeBlack, "Fondu au noir"),
        (Zoom, "Zoom avant"),
        (Slide, "Glissement latéral"),
        (Cut, "Coupe franche"),
        (Random, "Aléatoire à chaque image"),
    };

    public static string Normalize(string? value)
        => Array.Exists(All, t => string.Equals(t.Value, value, StringComparison.Ordinal))
            ? value!
            : Fade;

    /// <summary>Choisit l'effet réel à appliquer (« aléatoire » exclu).</summary>
    public static string Pick(string value, Random rng)
    {
        var normalized = Normalize(value);
        if (normalized != Random) return normalized;
        // La coupe franche n'est jamais tirée : « aléatoire » doit toujours
        // produire une transition animée.
        var pool = new[] { Fade, FadeBlack, Zoom, Slide };
        return pool[rng.Next(pool.Length)];
    }

    public static string Label(string value)
    {
        var normalized = Normalize(value);
        foreach (var (v, label) in All)
        {
            if (v == normalized) return label;
        }
        return All[0].Label;
    }
}

public static class Presets
{
    public static readonly SkinPreset[] All =
    {
        new("Nuit",       "#0f1017", "#171923", "#d8dae8", "#7aa2f7", SkinMode.Dark),
        new("Amoled",     "#000000", "#0a0a0a", "#e6e6e6", "#ff8c00", SkinMode.Dark),
        new("Nord",       "#22262e", "#2b303a", "#e5e9f0", "#88c0d0", SkinMode.Dark),
        new("Dracula",    "#1d1f2b", "#262938", "#f8f8f2", "#bd93f9", SkinMode.Dark),
        new("Tokyo",      "#16161e", "#1f2030", "#c0caf5", "#7aa2f7", SkinMode.Dark),
        new("Matrix",     "#050805", "#0b120b", "#9bff9b", "#22ff66", SkinMode.Dark),
        new("Rose Pine",  "#191724", "#1f1d2e", "#e0def4", "#ebbcba", SkinMode.Dark),
        new("Gruvbox",    "#1d2021", "#282828", "#ebdbb2", "#fabd2f", SkinMode.Dark),
        new("Clair",      "#f4f5f8", "#ffffff", "#1b1d24", "#2563eb", SkinMode.Light),
        new("Papier",     "#f6f1e7", "#fffdf7", "#2b2620", "#b45309", SkinMode.Light),
        new("Brume",      "#eef1f6", "#ffffff", "#20232b", "#0ea5e9", SkinMode.Light),
    };
}
