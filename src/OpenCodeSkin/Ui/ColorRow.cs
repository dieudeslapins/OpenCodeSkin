using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OpenCodeSkin.Core;

namespace OpenCodeSkin.Ui;

/// <summary>Label + color swatch + hex field.</summary>
public sealed class ColorRow : Grid
{
    private readonly Border _swatch;
    private readonly Border _swatchInner;
    private readonly TextBox _hex;
    private string _colorHex;

    public event EventHandler? ColorEdited;

    public ColorRow(string label, string hex)
    {
        _colorHex = hex;
        Margin = new Thickness(0, 0, 0, 8);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });

        var text = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.Resources["ChromeText"],
            FontSize = 12,
        };
        Children.Add(text);

        _swatchInner = new Border
        {
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(2),
        };
        _swatch = new Border
        {
            Width = 40,
            Height = 22,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x38, 0x49)),
            Background = new SolidColorBrush(Color.FromRgb(0x12, 0x14, 0x1b)),
            Child = _swatchInner,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = "Choisir la couleur",
        };
        _swatch.MouseLeftButtonUp += (_, _) => OpenPicker();
        SetColumn(_swatch, 1);
        Children.Add(_swatch);

        _hex = new TextBox
        {
            Text = hex,
            Style = (Style)Application.Current.Resources["DarkTextBox"],
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 11.5,
            Padding = new Thickness(6, 4, 6, 4),
        };
        _hex.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                CommitHex();
                Keyboard.ClearFocus();
            }
        };
        _hex.LostFocus += (_, _) => CommitHex();
        SetColumn(_hex, 2);
        Children.Add(_hex);

        ApplySwatch();
    }

    public string ColorHex
    {
        get => _colorHex;
        set
        {
            if (string.Equals(_colorHex, value, StringComparison.OrdinalIgnoreCase)) return;
            _colorHex = value;
            _hex.Text = value;
            ApplySwatch();
        }
    }

    private void CommitHex()
    {
        var raw = _hex.Text.Trim();
        if (raw.Length == 0) return;
        if (!raw.StartsWith('#')) raw = "#" + raw;
        var parsed = Rgb.Parse(raw, default);
        if (parsed.Equals(default(Rgb)) && !raw.Equals("#000000", StringComparison.OrdinalIgnoreCase))
        {
            _hex.Text = _colorHex;
            return;
        }
        _colorHex = raw.ToUpperInvariant();
        _hex.Text = _colorHex;
        ApplySwatch();
        ColorEdited?.Invoke(this, EventArgs.Empty);
    }

    private void OpenPicker()
    {
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.Color.FromArgb(255, Rgb.Parse(_colorHex, new Rgb(122, 162, 247)).R,
                Rgb.Parse(_colorHex, new Rgb(122, 162, 247)).G, Rgb.Parse(_colorHex, new Rgb(122, 162, 247)).B),
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var c = dlg.Color;
        _colorHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        _hex.Text = _colorHex;
        ApplySwatch();
        ColorEdited?.Invoke(this, EventArgs.Empty);
    }

    private void ApplySwatch()
    {
        var c = Rgb.Parse(_colorHex, new Rgb(122, 162, 247));
        _swatchInner.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
    }
}
