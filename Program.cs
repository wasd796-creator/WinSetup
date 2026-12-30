namespace WinSetup;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Второй экземпляр не нужен: он полез бы ставить те же программы параллельно
        using var mutex = new Mutex(true, @"Local\WinSetup-Installer", out bool first);
        if (!first)
        {
            MessageBox.Show("Установщик уже запущен.", "Установщик программ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
