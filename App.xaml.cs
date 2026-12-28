using System.Windows;

namespace PaDonsToDoList;

public partial class App : Application
{
    private System.Threading.Mutex? instance;
    private bool ownsInstance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new System.Threading.Mutex(true, @"Local\PaDonsToDoList-v1", out ownsInstance);
        if (!ownsInstance)
        {
            MessageBox.Show("PaDonsToDoList is already open.", "PaDonsToDoList");
            Shutdown();
            return;
        }
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open PaDonsToDoList. Your existing data has not been reset.\n\n" +
                ex.Message, "PaDonsToDoList", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (ownsInstance) instance?.ReleaseMutex();
        instance?.Dispose();
        base.OnExit(e);
    }
}
