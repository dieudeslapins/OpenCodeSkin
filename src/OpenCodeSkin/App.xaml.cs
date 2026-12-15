using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using OpenCodeSkin.Core;

namespace OpenCodeSkin;

public partial class App : System.Windows.Application
{
    public const string ShowSettingsMessageName = "OpenCodeSkin.ShowSettings";

    private static Mutex? _instanceMutex;

    /// <summary>Lancé par le raccourci de démarrage Windows : reste en arrière-plan.</summary>
    public static bool StartInBackground { get; private set; }

    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Log(e.Exception);
            e.Handled = false;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Log(e.Exception);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            var args = e.Args;
            StartInBackground = args.Any(a =>
                string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));

            // Le mode portable utilise son propre verrou : il peut tourner à côté
            // d'une installation classique sans lui voler son instance.
            var mutexName = AppPaths.IsPortable
                ? @"Local\OpenCodeSkin.Portable.SingleInstance"
                : @"Local\OpenCodeSkin.SingleInstance";
            _instanceMutex = new Mutex(true, mutexName, out var createdNew);
            if (!createdNew)
            {
                // Une instance tourne déjà : on lui demande d'afficher le paramétrage.
                if (!StartInBackground)
                {
                    var message = RegisterWindowMessage(ShowSettingsMessageName);
                    // L'instance peut être encore en train de démarrer : on réessaie
                    // brièvement pour ne pas perdre le message.
                    for (var i = 0; i < 6; i++)
                    {
                        PostMessage(HwndBroadcast, message, UIntPtr.Zero, IntPtr.Zero);
                        Thread.Sleep(150);
                    }
                }
                Shutdown();
                return;
            }

            base.OnStartup(e);

            // La fenêtre est créée ici (et non via StartupUri) pour pouvoir la
            // rendre invisible avant son premier affichage : au démarrage de
            // Windows, aucun rectangle noir ne doit apparaître.
            var window = new MainWindow();
            MainWindow = window;
            if (StartInBackground)
            {
                window.ShowActivated = false;
                window.ShowInTaskbar = false;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -20000;
                window.Top = -20000;
                window.Opacity = 0;
            }
            window.Show();
        }
        catch (Exception ex)
        {
            Log(ex);
            throw;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _instanceMutex?.ReleaseMutex(); } catch { /* ignore */ }
        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }

    private static readonly IntPtr HwndBroadcast = new(0xffff);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, UIntPtr wParam, IntPtr lParam);

    private static void Log(Exception? ex)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "crash.log"),
                $"[{DateTime.Now:u}] {ex}\n\n");
        }
        catch
        {
            // nothing else we can do
        }
    }
}
