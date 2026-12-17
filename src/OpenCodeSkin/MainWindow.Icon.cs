using System.IO;
using System.Windows;
using System.Windows.Media;
using OpenCodeSkin.Core;

namespace OpenCodeSkin;

public partial class MainWindow
{
    private readonly OpenCodeIconService _iconService = new();
    private bool _iconBusy;
    private int _iconWatchBusy;

    private void WireIconUi()
    {
        OpenCodeIconChooseBtn.Click += async (_, _) => await ChooseOpenCodeIconAsync();
        OpenCodeIconResetBtn.Click += async (_, _) => await RestoreOpenCodeIconAsync(updateConfig: true, userAsked: true);
    }

    private void RefreshIconUi()
    {
        if (OpenCodeIconPreview == null) return;
        var exe = _app?.ExePath;
        ImageSource? preview = null;
        if (_config.OpenCodeIconEnabled || OpenCodeIconService.IsCustomized(exe))
        {
            preview = OpenCodeIconService.LoadPreview(OpenCodeIconService.StoredIconPath);
            if (preview == null && _app != null)
            {
                preview = OpenCodeIconService.LoadPreview(
                    OpenCodeIconService.TargetIconPath(_app.AppDir));
            }
        }
        preview ??= OpenCodeIconService.LoadExeIconPreview(exe ?? "");
        OpenCodeIconPreview.Source = preview;

        var enabled = _config.OpenCodeIconEnabled && !string.IsNullOrWhiteSpace(_config.OpenCodeIconName);
        OpenCodeIconNameText.Text = enabled ? _config.OpenCodeIconName : "Icône d'origine";
        OpenCodeIconHint.Text = enabled
            ? "Icône appliquée aux raccourcis d'OpenCode et aux fenêtres ouvertes."
            : "Choisis une icône (ICO, PNG, JPG, BMP ou GIF) pour remplacer celle d'OpenCode Desktop sur les raccourcis et les fenêtres ouvertes.";
        OpenCodeIconChooseBtn.IsEnabled = _app != null;
        OpenCodeIconResetBtn.IsEnabled = OpenCodeIconService.IsCustomized(exe) || _config.OpenCodeIconEnabled;
    }

    private async Task ApplyIconOnStartupAsync()
    {
        if (!_ready || _app == null || !_config.OpenCodeIconEnabled)
        {
            RefreshIconUi();
            return;
        }
        if (!File.Exists(OpenCodeIconService.StoredIconPath))
        {
            RefreshIconUi();
            return;
        }
        var exe = _app.ExePath;
        var result = await Task.Run(() => _iconService.Apply(exe, updateShortcuts: true));
        RefreshIconUi();
        if (!result.Ok) SetStatus(StatusKind.Warn, result.Message);
    }

    private async Task ChooseOpenCodeIconAsync()
    {
        if (_iconBusy) return;
        if (_app == null)
        {
            SetStatus(StatusKind.Warn, "OpenCode Desktop introuvable");
            return;
        }
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choisir une icône pour OpenCode",
            Filter = OpenCodeIconService.FileFilter,
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) != true) return;
        await ApplyChosenIconAsync(dialog.FileName);
    }

    private async Task ApplyChosenIconAsync(string sourcePath)
    {
        if (_iconBusy || _app == null) return;
        _iconBusy = true;
        OpenCodeIconChooseBtn.IsEnabled = false;
        OpenCodeIconResetBtn.IsEnabled = false;
        try
        {
            SetStatus(StatusKind.Work, "Préparation de l'icône…");
            var built = await Task.Run(() =>
            {
                var ok = OpenCodeIconService.TryBuildIcon(sourcePath, out var error);
                return (Ok: ok, Error: error);
            });
            if (!built.Ok)
            {
                SetStatus(StatusKind.Warn, "Icône refusée : " + built.Error);
                return;
            }

            var exe = _app.ExePath;
            var result = await Task.Run(() => _iconService.Apply(exe, updateShortcuts: true));
            if (!result.Ok)
            {
                SetStatus(StatusKind.Warn, result.Message);
                return;
            }

            _config.OpenCodeIconEnabled = true;
            _config.OpenCodeIconName = Path.GetFileName(sourcePath);
            SaveConfig();
            SetStatus(StatusKind.Ok, result.Message);
        }
        finally
        {
            _iconBusy = false;
            RefreshIconUi();
        }
    }

    private async Task RestoreOpenCodeIconAsync(bool updateConfig, bool userAsked)
    {
        if (_iconBusy) return;
        _iconBusy = true;
        OpenCodeIconChooseBtn.IsEnabled = false;
        OpenCodeIconResetBtn.IsEnabled = false;
        try
        {
            var exe = _app?.ExePath;
            var result = await Task.Run(() => _iconService.Restore(exe));
            if (updateConfig)
            {
                _config.OpenCodeIconEnabled = false;
                _config.OpenCodeIconName = "";
                SaveConfig();
            }
            if (userAsked || !result.Ok)
            {
                SetStatus(result.Ok ? StatusKind.Ok : StatusKind.Warn, result.Message);
            }
        }
        finally
        {
            _iconBusy = false;
            RefreshIconUi();
        }
    }

    /// <summary>
    /// Réapplique l'icône aux fenêtres d'OpenCode sans bloquer l'interface
    /// (utile quand OpenCode vient d'être lancé ou rouvert).
    /// </summary>
    private void ScheduleIconWindowRefresh()
    {
        var app = _app;
        if (app == null || _iconBusy) return;
        if (Interlocked.Exchange(ref _iconWatchBusy, 1) != 0) return;
        var exe = app.ExePath;
        _ = Task.Run(() =>
        {
            try
            {
                _iconService.ApplyToWindowsIfNeeded(exe);
            }
            catch
            {
                // rattrapage facultatif
            }
            finally
            {
                Interlocked.Exchange(ref _iconWatchBusy, 0);
            }
        });
    }
}
