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

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Window_Main(startMinimized));
        }
    }
}
