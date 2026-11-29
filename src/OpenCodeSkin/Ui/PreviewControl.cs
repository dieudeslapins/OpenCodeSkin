using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OpenCodeSkin.Core;

namespace OpenCodeSkin.Ui;

/// <summary>Draws a miniature OpenCode window using the resolved palette.</summary>
public sealed class PreviewControl : FrameworkElement
{
    private ResolvedPalette? _palette;
    private ImageSource? _wallpaper;
    private ImageSource? _previousWallpaper;
    private MediaPlayer? _videoPlayer;
    private string? _videoPath;
    private double _wallpaperDim = 0.45;
    private double _wallpaperPanelOpacity = 0.88;

    public PreviewControl()
    {
        Unloaded += (_, _) => CloseVideo();
    }

    public static readonly DependencyProperty TransitionProgressProperty =
        DependencyProperty.Register(nameof(TransitionProgress), typeof(double), typeof(PreviewControl),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Progression (0 → 1) de la transition en cours, animée par WPF.</summary>
    public double TransitionProgress
    {
        get => (double)GetValue(TransitionProgressProperty);
        set => SetValue(TransitionProgressProperty, value);
    }

    /// <summary>Effet de transition utilisé pour l'aperçu.</summary>
    public string Transition { get; set; } = WallpaperTransitions.Fade;

    /// <summary>Durée de la transition en millisecondes.</summary>
    public int TransitionMs { get; set; } = 900;

    public ResolvedPalette? Palette
    {
        get => _palette;
        set
        {
            _palette = value;
            InvalidateVisual();
        }
    }

    /// <summary>Image affichée derrière la fenêtre miniature.</summary>
    public ImageSource? Wallpaper
    {
        get => _wallpaper;
        set
        {
            if (ReferenceEquals(_wallpaper, value)) return;
            var previous = _wallpaper;
            _wallpaper = value;
            AnimateWallpaper(previous, value);
            InvalidateVisual();
        }
    }

    private void AnimateWallpaper(ImageSource? previous, ImageSource? next)
    {
        BeginAnimation(TransitionProgressProperty, null);

        if (previous == null || next == null || Transition == WallpaperTransitions.Cut)
        {
            _previousWallpaper = null;
            TransitionProgress = 1;
            return;
        }

        _previousWallpaper = previous;
        var duration = TimeSpan.FromMilliseconds(Math.Clamp(TransitionMs, 150, 8000));
        var anim = new DoubleAnimation(0, 1, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        };
        anim.Completed += (_, _) =>
        {
            _previousWallpaper = null;
            InvalidateVisual();
        };
        BeginAnimation(TransitionProgressProperty, anim);
    }

    /// <summary>Vidéo de fond d'écran lue dans l'aperçu (null pour une image).</summary>
    public string? VideoPath
    {
        get => _videoPath;
        set
        {
            if (string.Equals(_videoPath, value, StringComparison.OrdinalIgnoreCase)) return;
            _videoPath = value;
            CloseVideo();

            if (!string.IsNullOrWhiteSpace(value) && File.Exists(value))
            {
                try
                {
                    var player = new MediaPlayer { IsMuted = true, Volume = 0, ScrubbingEnabled = true };
                    player.MediaEnded += (_, _) =>
                    {
                        try
                        {
                            player.Position = TimeSpan.Zero;
                            player.Play();
                        }
                        catch
                        {
                            // média fermé entre-temps
                        }
                    };
                    player.MediaFailed += (_, _) =>
                    {
                        if (ReferenceEquals(_videoPlayer, player)) _videoPlayer = null;
                        try { player.Close(); } catch { }
                        InvalidateVisual();
                    };
                    player.Open(new Uri(value));
                    player.Play();
                    _videoPlayer = player;
                }
                catch
                {
                    _videoPlayer = null;
                }
            }

            InvalidateVisual();
        }
    }

    private void CloseVideo()
    {
        var player = _videoPlayer;
        _videoPlayer = null;
        if (player is null) return;
        try { player.Stop(); } catch { }
        try { player.Close(); } catch { }
    }

    private bool HasWallpaper => _wallpaper != null || _videoPlayer != null;

    public double WallpaperDim
    {
        get => _wallpaperDim;
        set
        {
            _wallpaperDim = value;
            InvalidateVisual();
        }
    }

    public double WallpaperPanelOpacity
    {
        get => _wallpaperPanelOpacity;
        set
        {
            _wallpaperPanelOpacity = value;
            InvalidateVisual();
        }
    }

    private double Dpi => VisualTreeHelper.GetDpi(this).PixelsPerDip;

    private static Brush B(Rgb c) => new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));

    private static Brush BA(Rgb c, byte a) => new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));

    /// <summary>Remplissage d'un panneau : translucide quand un fond d'écran est actif.</summary>
    private Brush Surf(Rgb c)
    {
        if (!HasWallpaper) return B(c);
        var a = (byte)Math.Round(Math.Clamp(_wallpaperPanelOpacity, 0.15, 1.0) * 255);
        return BA(c, a);
    }

    private static Pen P(Rgb c, double thickness = 1) =>
        new(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), thickness);

    protected override void OnRender(DrawingContext dc)
    {
        var p = _palette;
        if (p == null) return;

        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 40 || h < 40) return;

        dc.DrawRectangle(B(p.Deep), null, new Rect(0, 0, w, h));

        if (HasWallpaper)
        {
            // L'image (ou l'ancienne image, en poster) est peinte d'abord ; la
            // vidéo vient par-dessus quand le fond courant est une vidéo.
            if (_wallpaper != null) DrawWallpaperLayers(dc, w, h);

            if (_videoPlayer != null)
            {
                try
                {
                    dc.DrawVideo(_videoPlayer, new Rect(0, 0, w, h));
                }
                catch
                {
                    // Média pas encore prêt : le poster reste visible.
                }
            }

            var dim = Math.Clamp(_wallpaperDim, 0, 0.95);
            if (dim > 0.001)
                dc.DrawRectangle(BA(p.Deep, (byte)Math.Round(dim * 255)), null, new Rect(0, 0, w, h));
        }

        var sans = new FontFamily(string.IsNullOrWhiteSpace(p.Sans) ? "Segoe UI" : p.Sans);
        var mono = new FontFamily(string.IsNullOrWhiteSpace(p.Mono) ? "Consolas" : p.Mono);

        var top = 42.0;
        var sideW = Math.Min(210, Math.Max(150, w * 0.24));

        // ---- window top bar ----
        dc.DrawRectangle(Surf(p.Base), null, new Rect(0, 0, w, top));
        dc.DrawLine(P(p.BorderWeak), new Point(0, top), new Point(w, top));

        // menu glyph
        for (var i = 0; i < 3; i++)
            dc.DrawRoundedRectangle(B(p.Muted), null, new Rect(16, 16 + i * 5, 15, 1.6), 0.8, 0.8);

        DrawText(dc, "OpenCode", 12.5, p.Text, 44, 13, sans, FontWeights.SemiBold);
        DrawText(dc, "Pont IA pour Logitel Siemens", 11.5, p.Faint, 122, 14, sans);

        // window controls
        var cx = w - 24;
        dc.DrawEllipse(B(p.Faint), null, new Point(cx, 21), 2.4, 2.4);
        dc.DrawEllipse(B(p.Faint), null, new Point(cx - 14, 21), 2.4, 2.4);
        dc.DrawEllipse(B(p.Faint), null, new Point(cx - 28, 21), 2.4, 2.4);

        // ---- sidebar ----
        dc.DrawRectangle(Surf(p.Base), null, new Rect(0, top, sideW, h - top));
        dc.DrawLine(P(p.BorderWeak), new Point(sideW, top), new Point(sideW, h));

        DrawText(dc, "SESSIONS", 9, p.Faint, 16, top + 16, sans, FontWeights.SemiBold);

        var rows = new[]
        {
            ("Skin injector", true, p.Accent),
            ("Refonte du thème", false, p.Purple),
            ("Build & release", false, p.Green),
            ("Notes de veille", false, p.Yellow),
        };
        var ry = top + 36;
        foreach (var (label, active, dotColor) in rows)
        {
            var rowRect = new Rect(8, ry, sideW - 16, 30);
            if (active) dc.DrawRoundedRectangle(Surf(p.L2), null, rowRect, 7, 7);
            if (active) dc.DrawRoundedRectangle(B(p.Accent), null, new Rect(8, ry + 7, 2.5, 16), 1.2, 1.2);
            dc.DrawEllipse(B(dotColor), null, new Point(24, ry + 15), 3.2, 3.2);
            DrawText(dc, label, 11.5, active ? p.Text : p.Muted, 36, ry + 8, sans,
                active ? FontWeights.Medium : FontWeights.Normal);
            ry += 34;
        }

        // ---- main content ----
        var mx = sideW + 30;
        var mw = w - mx - 30;

        DrawText(dc, "Session", 13.5, p.TextStrong, mx, top + 20, sans, FontWeights.SemiBold);
        var chipW = 92.0;
        var chip = new Rect(mx + mw - chipW, top + 17, chipW, 22);
        dc.DrawRoundedRectangle(Surf(p.L1), P(p.BorderWeak), chip, 6, 6);
        DrawText(dc, "DeepSeek V4.1", 9.8, p.Muted, chip.X + 9, chip.Y + 6, sans);

        // user bubble
        var bubbleW = Math.Min(mw * 0.62, 300);
        var bubbleH = 46.0;
        var bubble = new Rect(mx + mw - bubbleW, top + 58, bubbleW, bubbleH);
        dc.DrawRoundedRectangle(Surf(p.AccentSoft), null, bubble, 10, 10);
        DrawText(dc, "Mets un thème violet avec une police", 11.2, p.Text, bubble.X + 13, bubble.Y + 9, sans);
        DrawText(dc, "plus ronde, fond très sombre.", 11.2, p.Text, bubble.X + 13, bubble.Y + 25, sans);

        // assistant text
        var ay = bubble.Bottom + 22;
        DrawText(dc, "Je génère le thème et je l'injecte dans OpenCode.", 11.6, p.Text, mx, ay, sans);
        DrawText(dc, "Les couleurs sont appliquées à chaud, sans redémarrage.", 11.6, p.Muted, mx, ay + 19, sans);

        // code block
        var codeY = ay + 46;
        var codeH = Math.Min(148, h - codeY - 120);
        if (codeH > 60)
        {
            var codeRect = new Rect(mx, codeY, mw, codeH);
            dc.DrawRoundedRectangle(Surf(p.L1), P(p.BorderWeak), codeRect, 9, 9);
            dc.DrawRoundedRectangle(Surf(p.L2), null, new Rect(mx, codeY, mw, 22), 9, 9);
            dc.DrawRectangle(Surf(p.L2), null, new Rect(mx, codeY + 12, mw, 10));
            DrawText(dc, "theme.ts", 9.6, p.Muted, mx + 12, codeY + 5, sans);

            var lines = new (string[] Text, Rgb[] Colors)[]
            {
                (new[] { "// thème généré par l'injecteur" }, new[] { p.SyntaxComment }),
                (new[] { "export ", "function ", "skin", "() {" }, new[] { p.SyntaxKeyword, p.SyntaxKeyword, p.SyntaxType, p.SyntaxPunctuation }),
                (new[] { "  const ", "accent", " = ", "\"#7aa2f7\"" }, new[] { p.SyntaxKeyword, p.SyntaxVariable, p.SyntaxOperator, p.SyntaxString }),
                (new[] { "  return ", "{ ", "mode", ": ", "\"dark\"", ", ", "radius", ": ", "8", " }" },
                    new[] { p.SyntaxKeyword, p.SyntaxPunctuation, p.SyntaxProperty, p.SyntaxOperator, p.SyntaxString, p.SyntaxPunctuation, p.SyntaxProperty, p.SyntaxOperator, p.SyntaxNumber, p.SyntaxPunctuation }),
                (new[] { "}" }, new[] { p.SyntaxPunctuation }),
            };

            var ly = codeY + 32;
            var lineNo = 1;
            foreach (var line in lines)
            {
                if (ly > codeRect.Bottom - 10) break;
                DrawText(dc, lineNo.ToString(), 9.4, p.Faint, mx + 14, ly, mono);
                var lx = mx + 40;
                for (var i = 0; i < line.Text.Length; i++)
                {
                    var color = i < line.Colors.Length ? line.Colors[i] : p.Text;
                    var ft = MakeText(line.Text[i], 10.2, color, mono);
                    dc.DrawText(ft, new Point(lx, ly));
                    lx += ft.WidthIncludingTrailingWhitespace;
                }
                ly += 17;
                lineNo++;
            }
        }

        // ---- composer ----
        var compH = 74.0;
        var compY = h - compH - 18;
        if (compY > codeY + 20)
        {
            var comp = new Rect(mx, compY, mw, compH);
            dc.DrawRoundedRectangle(Surf(p.L1), P(p.Border), comp, 11, 11);
            DrawText(dc, "Demandez n'importe quoi, / pour les commandes…", 11, p.Faint, comp.X + 15, comp.Y + 11, sans);

            var opts = new[] { "Build", "DeepSeek V4.1", "Max" };
            var ox = comp.X + 14;
            foreach (var o in opts)
            {
                var ft = MakeText(o, 9.6, p.Muted, sans);
                var ow = ft.Width + 18;
                dc.DrawRoundedRectangle(Surf(p.L2), null, new Rect(ox, comp.Bottom - 30, ow, 19), 5, 5);
                DrawText(dc, o, 9.6, p.Muted, ox + 9, comp.Bottom - 27, sans);
                ox += ow + 7;
            }

            var send = new Point(comp.Right - 26, comp.Bottom - 20);
            dc.DrawEllipse(B(p.Accent), null, send, 12, 12);
            var arrow = new StreamGeometry();
            using (var g = arrow.Open())
            {
                g.BeginFigure(new Point(send.X, send.Y - 5), false, false);
                g.LineTo(new Point(send.X, send.Y + 5), true, false);
                g.BeginFigure(new Point(send.X - 4, send.Y + 1), false, false);
                g.LineTo(new Point(send.X, send.Y - 5), true, false);
                g.LineTo(new Point(send.X + 4, send.Y + 1), true, false);
            }
            arrow.Freeze();
            dc.DrawGeometry(null, new Pen(B(p.OnAccent), 1.4), arrow);
        }
    }

    private void DrawWallpaperLayers(DrawingContext dc, double w, double h)
    {
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        try
        {
            DrawWallpaperLayersCore(dc, w, h);
        }
        finally
        {
            dc.Pop();
        }
    }

    private void DrawWallpaperLayersCore(DrawingContext dc, double w, double h)
    {
        var current = _wallpaper!;
        var previous = _previousWallpaper;
        var t = Math.Clamp(TransitionProgress, 0, 1);

        if (previous == null || t >= 0.999)
        {
            DrawWallpaperLayer(dc, current, 1, 1, 0, w, h);
            return;
        }

        switch (Transition)
        {
            case WallpaperTransitions.FadeBlack:
                DrawWallpaperLayer(dc, previous, Math.Max(0, 1 - 2 * t), 1, 0, w, h);
                DrawWallpaperLayer(dc, current, Math.Max(0, 2 * t - 1), 1, 0, w, h);
                break;

            case WallpaperTransitions.Zoom:
                DrawWallpaperLayer(dc, previous, 1, 1, 0, w, h);
                DrawWallpaperLayer(dc, current, t, 1.18 - 0.18 * t, 0, w, h);
                break;

            case WallpaperTransitions.Slide:
                DrawWallpaperLayer(dc, previous, 1, 1, 0, w, h);
                DrawWallpaperLayer(dc, current, 1, 1, (1 - t) * w, w, h);
                break;

            default: // fondu enchaîné
                DrawWallpaperLayer(dc, previous, 1 - t, 1, 0, w, h);
                DrawWallpaperLayer(dc, current, t, 1, 0, w, h);
                break;
        }
    }

    private static void DrawWallpaperLayer(DrawingContext dc, ImageSource source, double alpha,
        double scale, double offsetX, double w, double h)
    {
        if (alpha <= 0.001) return;

        dc.PushOpacity(alpha);
        var pops = 0;
        if (Math.Abs(offsetX) > 0.001)
        {
            dc.PushTransform(new TranslateTransform(offsetX, 0));
            pops++;
        }
        if (Math.Abs(scale - 1) > 0.0001)
        {
            dc.PushTransform(new ScaleTransform(scale, scale, w / 2, h / 2));
            pops++;
        }

        var brush = new ImageBrush(source)
        {
            Stretch = Stretch.Fill,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center,
        };
        brush.Freeze();
        dc.DrawRectangle(brush, null, new Rect(0, 0, w, h));

        for (var i = 0; i < pops; i++) dc.Pop();
        dc.Pop();
    }

    private FormattedText MakeText(string text, double size, Rgb color, FontFamily family, FontWeight? weight = null)
    {
        return new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal),
            size,
            B(color),
            Dpi);
    }

    private void DrawText(DrawingContext dc, string text, double size, Rgb color, double x, double y,
        FontFamily family, FontWeight? weight = null)
    {
        dc.DrawText(MakeText(text, size, color, family, weight), new Point(x, y));
    }
}
