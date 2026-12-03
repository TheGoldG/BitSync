using System;
using System.Threading;
using System.Windows.Forms;
using AppleMusicAudioSwitcher.Tray;

namespace AppleMusicAudioSwitcher;

internal static class Program
{
    private const string MutexName = @"Local\AppleMusicAudioSwitcher_SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show(
                "BitSync is already running in the system tray.",
                "BitSync",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }
}
