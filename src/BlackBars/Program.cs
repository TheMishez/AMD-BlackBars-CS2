namespace BlackBars;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\CS2BlackBars.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("CS2 Black Bars is already running.", "CS2 Black Bars", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
