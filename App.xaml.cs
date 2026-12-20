using System.Windows;

namespace TheSingularityWorkshop.AnyApp;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            HostExceptionDiagnostics.Record("WPF dispatcher", args.Exception);
            MessageBox.Show(
                $"AnyApp caught an unexpected UI failure. Diagnostics were written to:\n{HostExceptionDiagnostics.LogPath}\n\n{args.Exception.Message}",
                "AnyApp — recoverable UI failure",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
                HostExceptionDiagnostics.Record("AppDomain unhandled exception", exception);
            else
                HostExceptionDiagnostics.Record("AppDomain unhandled exception", new InvalidOperationException(
                    $"Non-Exception failure object: {args.ExceptionObject}"));
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            HostExceptionDiagnostics.Record("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }
}
