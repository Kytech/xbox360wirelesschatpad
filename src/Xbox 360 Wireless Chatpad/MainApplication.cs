using System;
using System.Linq;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    static class MainApplication
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            // "/minimized" (also "-minimized" or "--minimized") starts the program
            // hidden in the system tray, e.g. when launched with Windows
            bool startMinimized = args.Any(a =>
                a.Equals("/minimized", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("-minimized", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            // Import the saved options of the previous build before anything reads them
            ImportPreviousSettings();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Window_Main(startMinimized));
        }

        // User settings live in a per-version file, and every build gets a new version number
        // (0.9.*). Upgrade() copies the options of the previous version into the current one.
        private static void ImportPreviousSettings()
        {
            try
            {
                if (Properties.Settings.Default.upgradeRequired)
                {
                    Properties.Settings.Default.Upgrade();
                    Properties.Settings.Default.upgradeRequired = false;
                    Properties.Settings.Default.Save();
                }
            }
            catch (Exception)
            {
                // Without the previous options the defaults are used; never block the startup
            }
        }
    }
}
