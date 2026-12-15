using System.Windows;

namespace UBM.App;

public static class Program
{
    [STAThread]
    public static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(AppHost.DataDir, "crash.log"), $"{DateTime.Now:O} {e.Exception}\n"); } catch { }
            MessageBox.Show("Erreur inattendue : " + e.Exception.Message + "\nVoir crash.log dans %AppData%\\UltimateBeeMacro", "Ultimate Bee Macro");
            e.Handled = true;
        };
        return app.Run(new MainWindow());
    }
}
