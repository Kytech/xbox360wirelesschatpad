using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    // Atajos de Windows usados por la categoría "Comandos" y por Guide + botón
    internal static class WindowsCommands
    {
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int max);

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

        // True si, al abrir el menú, había una aplicación a pantalla completa (lo usa el modo oscuro dinámico)
        public static bool FullscreenAtOpen;

        public static IntPtr Foreground()
        {
            IntPtr h = GetForegroundWindow();
            FullscreenAtOpen = IsFullscreen(h);
            return h;
        }

        // Pantalla completa: la ventana cubre todo el monitor y no tiene barra de título (una ventana
        // maximizada normal no cuenta). También se acepta el aviso de Windows de "aplicación a pantalla completa".
        public static bool IsFullscreen(IntPtr h)
        {
            try
            {
                int state;
                if (SHQueryUserNotificationState(out state) == 0 && (state == 2 || state == 3)) return true;
                if (h == IntPtr.Zero) return false;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                StringBuilder name = new StringBuilder(64);
                GetClassName(h, name, name.Capacity);
                string c = name.ToString();
                if (pid == Process.GetCurrentProcess().Id || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;
                RECT r;
                if (!GetWindowRect(h, out r)) return false;
                MONITORINFO mi = new MONITORINFO();
                mi.Size = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(MonitorFromWindow(h, 2 /* MONITOR_DEFAULTTONEAREST */), ref mi)) return false;
                bool covers = r.Left <= mi.Monitor.Left && r.Top <= mi.Monitor.Top && r.Right >= mi.Monitor.Right && r.Bottom >= mi.Monitor.Bottom;
                bool hasCaption = (GetWindowLong(h, -16 /* GWL_STYLE */) & 0x00C00000) == 0x00C00000;
                return covers && !hasCaption;
            }
            catch (Exception) { return false; }
        }

        // Presiona las teclas en orden y las suelta al revés
        public static void Send(params Keys[] keys)
        {
            foreach (Keys k in keys) keybd_event((byte)k, 0, Extended(k), UIntPtr.Zero);
            System.Threading.Thread.Sleep(30);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event((byte)keys[i], 0, Extended(keys[i]) | 2u, UIntPtr.Zero);
        }

        // Pulsa o suelta la tecla Windows izquierda y se queda asi hasta la siguiente llamada
        public static void WinKey(bool down)
        {
            keybd_event((byte)Keys.LWin, 0, 1u | (down ? 0u : 2u), UIntPtr.Zero);
        }

        private static uint Extended(Keys k)
        {
            return k == Keys.LWin || k == Keys.PrintScreen || k == Keys.VolumeUp || k == Keys.VolumeDown
                || k == Keys.MediaNextTrack || k == Keys.MediaPreviousTrack ? 1u : 0u;
        }

        // Pide a la ventana que se cierre. Nunca toca el escritorio, la barra de tareas ni esta app
        public static void Close(IntPtr window)
        {
            if (window == IntPtr.Zero) return;
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            StringBuilder name = new StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            string c = name.ToString();
            if (pid == Process.GetCurrentProcess().Id || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return;
            PostMessage(window, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
        }

        public static bool GameBarRunning()
        {
            try
            {
                return Process.GetProcessesByName("GameBar").Length > 0 || Process.GetProcessesByName("GameBarFTServer").Length > 0;
            }
            catch (Exception) { return false; }
        }
    }
}
