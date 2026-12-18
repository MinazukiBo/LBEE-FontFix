using System;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace LBEE.Desktop;

internal static class Program
{
    internal static string InitialFolder { get; private set; }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--ui" && args[1] == "--game" &&
            !String.IsNullOrWhiteSpace(args[2])) InitialFolder = args[2];
        else if (args.Length != 0) return Agent.Execute(args);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        return 0;
    }
}

public partial class App : Application
{
    private MainWindow window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
    }
}
