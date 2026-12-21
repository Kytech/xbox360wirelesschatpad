using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    // ------------------------------------------------------------------
    //  Sonidos del menú Guía.
    //  Por defecto se usan los .wav incrustados en el EXE (se extraen una vez
    //  a %TEMP%). Si en la carpeta de compilación (junto al .exe) existe un
    //  archivo con el mismo nombre (guide_open.wav, guide_close.wav,
    //  guide_select.wav, guide_change.wav, guide_back.wav), se usa ese en su
    //  lugar. Se reproducen con MCI para que varios sonidos puedan solaparse
    //  (p. ej. "cambiar opción" mientras todavía suena "abrir menú").
    // ------------------------------------------------------------------
    internal static class GuideSounds
    {
        public const string Open = "guide_open";
        public const string Close = "guide_close";
        public const string Select = "guide_select";
        public const string Change = "guide_change";
        public const string Back = "guide_back";

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int mciSendString(string command, StringBuilder returnValue, int returnLength, IntPtr hwndCallback);

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern bool mciGetErrorString(int errorCode, StringBuilder buffer, int bufferLength);

        private static readonly object sync = new object();
        private static readonly Dictionary<string, string> opened = new Dictionary<string, string>();
        // Sonidos que MCI no pudo abrir/reproducir: se usan con SoundPlayer (mismo método que connect.wav)
        private static readonly Dictionary<string, SoundPlayer> fallback = new Dictionary<string, SoundPlayer>();
        private static string folder;

        private static void LogMci(string what, string name, int err)
        {
            StringBuilder sb = new StringBuilder(256);
            mciGetErrorString(err, sb, sb.Capacity);
            Debug.WriteLine("[GuideSounds] " + what + " '" + name + "' fallo MCI " + err + ": " + sb);
        }

        public static void Play(string name)
        {
            try
            {
                lock (sync)
                {
                    // Si MCI ya falló con este sonido, usar SoundPlayer directamente
                    SoundPlayer sp;
                    if (fallback.TryGetValue(name, out sp))
                    {
                        sp.Play();
                        return;
                    }

                    if (!opened.ContainsKey(name))
                    {
                        string path = Extract(name);
                        if (path == null) return;

                        mciSendString("close " + name, null, 0, IntPtr.Zero);   // limpia un alias previo, si lo hubiera
                        int err = mciSendString("open \"" + path + "\" type waveaudio alias " + name, null, 0, IntPtr.Zero);
                        if (err != 0)
                        {
                            LogMci("open", path, err);
                            UseFallback(name, path);
                            return;
                        }
                        opened[name] = path;
                    }

                    // "from 0" reinicia el sonido si ya estaba sonando
                    int playErr = mciSendString("play " + name + " from 0", null, 0, IntPtr.Zero);
                    if (playErr != 0)
                    {
                        LogMci("play", name, playErr);
                        string path = opened[name];
                        mciSendString("close " + name, null, 0, IntPtr.Zero);
                        opened.Remove(name);
                        UseFallback(name, path);
                    }
                }
            }
            catch (Exception ex)
            {
                // Un fallo de audio nunca debe romper el menú
                Debug.WriteLine("[GuideSounds] " + name + ": " + ex.Message);
            }
        }

        // Reproduce con SoundPlayer (admite los .wav con cabecera de 18 bytes / bloque LIST)
        private static void UseFallback(string name, string path)
        {
            try
            {
                SoundPlayer sp = new SoundPlayer(path);
                sp.Load();                 // valida el archivo; lanza excepción si no es PCM válido
                fallback[name] = sp;
                sp.Play();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[GuideSounds] SoundPlayer tambien fallo con " + path + ": " + ex.Message);
            }
        }

        private static string Extract(string name)
        {
            // 1) Reemplazo en la carpeta de compilación (junto al .exe), si existe
            string external = ExternalAssets.Find(name + ".wav");
            if (external != null)
                return external;

            // 2) Valor por defecto: el .wav incrustado en el EXE
            if (folder == null)
            {
                folder = Path.Combine(Path.GetTempPath(), "Xbox360ChatpadGuideSfx");
                Directory.CreateDirectory(folder);
            }
            string target = Path.Combine(folder, name + ".wav");
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(
                "Xbox360WirelessChatpad.Resources." + name + ".wav"))
            {
                if (s == null) return null;
                if (!File.Exists(target) || new FileInfo(target).Length != s.Length)
                {
                    using (FileStream f = new FileStream(target, FileMode.Create, FileAccess.Write))
                        s.CopyTo(f);
                }
            }
            return target;
        }
    }

    // ------------------------------------------------------------------
    //  Idioma (menú Guía y notificaciones)
    // ------------------------------------------------------------------
    internal static class GuideLang
    {
        private static string code;

        private static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>
        {
            // { español, inglés }
            { "controller",     new[] { "Mando", "Controller" } },
            { "connected",      new[] { "conectado", "connected" } },
            { "disconnected",   new[] { "desconectado", "disconnected" } },
            { "pc_mode",        new[] { "Modo PC", "PC mode" } },
            { "game_mode",      new[] { "Modo juego", "Game mode" } },

            { "cat_controller", new[] { "Mando", "Controller" } },
            { "cat_system",     new[] { "Sistema", "System" } },
            { "cat_config",     new[] { "Ajustes", "Settings" } },

            { "a_tester",       new[] { "Tester de mando", "Controller tester" } },
            { "cat_commands",   new[] { "Comandos", "Commands" } },
            { "a_cmdlist",      new[] { "Lista de comandos", "Command list" } },
            { "a_desktop",      new[] { "Ir al escritorio", "Show desktop" } },
            { "a_taskview",     new[] { "Panel de ventanas", "Task view" } },
            { "a_taskmgr",      new[] { "Administrador de tareas", "Task Manager" } },
            { "a_closeapp",     new[] { "Cerrar aplicación actual", "Close current application" } },
            { "c_closeapp",     new[] { "¿Cerrar la aplicación actual?", "Close the current application?" } },
            { "a_rumble",       new[] { "Prueba de vibración", "Vibration test" } },
            { "a_autooff",      new[] { "Apagado por inactividad", "Inactivity power-off" } },
            { "autooff_off",    new[] { "Desactivado", "Off" } },
            { "autooff_min",    new[] { "min", "min" } },
            { "a_poweroff",     new[] { "Apagar mando", "Turn off controller" } },

            { "r_title",        new[] { "Prueba de vibración", "Vibration test" } },
            { "r_left",         new[] { "Motor izquierdo (grave)  ·  LT", "Left motor (low)  ·  LT" } },
            { "r_right",        new[] { "Motor derecho (agudo)  ·  RT", "Right motor (high)  ·  RT" } },
            { "r_hint",         new[] { "LT / RT: vibrar     A: pulso     B: salir", "LT / RT: rumble     A: pulse     B: exit" } },
            { "r_nocontroller", new[] { "No se pudo enviar la vibración a este mando", "Could not send rumble to this controller" } },
            { "a_disable",      new[] { "Desactivar controlador", "Disable controller" } },
            { "a_program",      new[] { "Configuración", "Settings" } },
            { "a_shutdown",     new[] { "Apagar sistema", "Shut down" } },
            { "a_restart",      new[] { "Reiniciar sistema", "Restart" } },
            { "a_sleep",        new[] { "Suspender sistema", "Sleep" } },
            { "a_lock",         new[] { "Bloquear sistema", "Lock" } },
            { "a_language",     new[] { "Idioma", "Language" } },
            { "a_background",   new[] { "Iniciar en segundo plano", "Start in background" } },
            { "a_connnotif",    new[] { "Notificaciones de conexión", "Connection notifications" } },
            { "a_modenotif",    new[] { "Notificaciones de modo PC / juego", "PC / Game mode notifications" } },
            { "a_notifsound",   new[] { "Sonido de notificaciones", "Notification sound" } },
            { "a_schedshutdown", new[] { "Apagado programado del sistema", "Scheduled system shutdown" } },
            { "a_darkmode",     new[] { "Modo oscuro", "Dark mode" } },
            { "opt_dynamic",    new[] { "Dinámico", "Dynamic" } },
            { "opt_on",         new[] { "Activado", "On" } },
            { "opt_off",        new[] { "Desactivado", "Off" } },
            { "hour_abbr",      new[] { "h", "h" } },
            { "shutdown_title", new[] { "Apagado programado", "Scheduled shutdown" } },
            { "shutdown_in",    new[] { "Se apagará en {0}", "Shutting down in {0}" } },
            { "shutdown_off",   new[] { "Apagado cancelado", "Shutdown cancelled" } },
            { "s_edit",         new[] { "Editar hora", "Edit time" } },
            { "s_cancelsched",  new[] { "Cancelar programado", "Cancel schedule" } },
            { "s_scheduled_at", new[] { "Programado a las {0}", "Scheduled for {0}" } },
            { "s_remaining",    new[] { "Faltan {0}", "Remaining {0}" } },
            { "s_tomorrow",     new[] { "mañana", "tomorrow" } },
            { "s_hint",         new[] { "↑ ↓ Cambiar     ← → Campo     LB / RB  ±    A Aceptar     B Atrás", "↑ ↓ Change     ← → Field     LB / RB  ±    A Accept     B Back" } },
            { "a_padsettings",  new[] { "Panel de control", "Control panel" } },
            { "a_moresettings", new[] { "+ Ajustes", "+ Settings" } },
            { "lang_name",      new[] { "Español", "English" } },

            { "h_select",       new[] { "Seleccionar", "Select" } },
            { "h_back",         new[] { "Atrás", "Back" } },
            { "h_category",     new[] { "Categoría", "Category" } },
            { "h_holdb",        new[] { "Mantén B para volver", "Hold B to go back" } },

            { "c_poweroff",     new[] { "¿Apagar el mando?", "Turn off the controller?" } },
            { "c_disable",      new[] { "¿Desactivar el controlador?", "Disable the controller?" } },
            { "c_disable_note", new[] { "Se cerrará el programa por completo.", "The program will close completely." } },
            { "c_shutdown",     new[] { "¿Apagar el sistema?", "Shut down the system?" } },
            { "c_restart",      new[] { "¿Reiniciar el sistema?", "Restart the system?" } },
            { "c_sleep",        new[] { "¿Suspender el sistema?", "Put the system to sleep?" } },
            { "c_lock",         new[] { "¿Bloquear el sistema?", "Lock the system?" } },
            { "c_cancel",       new[] { "Cancelar", "Cancel" } },
            { "c_confirm",      new[] { "Confirmar", "Confirm" } },

            { "t_title",        new[] { "Tester de mando", "Controller tester" } },
            { "t_chatpad_on",   new[] { "Chatpad conectado", "Chatpad connected" } },
            { "t_chatpad_off",  new[] { "Chatpad no detectado", "Chatpad not detected" } },
            { "t_ctrl_off",     new[] { "Mando desconectado", "Controller disconnected" } },
            { "chatpad_connected",    new[] { "Conectado", "Connected" } },
            { "chatpad_disconnected", new[] { "Desconectado", "Disconnected" } },
            { "low_battery",    new[] { "Batería baja", "Low battery" } }
        };

        // "1 h 25 min", "45 min" (rounded up to the next minute)
        public static string FormatDuration(TimeSpan span)
        {
            int m = (int)Math.Ceiling(span.TotalMinutes);
            if (m < 1) m = 1;
            int h = m / 60, r = m % 60;
            string hr = T("hour_abbr"), mn = T("autooff_min");
            if (h == 0) return r + " " + mn;
            return r == 0 ? h + " " + hr : h + " " + hr + " " + r + " " + mn;
        }

        // "1:24:35"
        public static string FormatCountdown(TimeSpan span)
        {
            int total = (int)Math.Ceiling(span.TotalSeconds);
            if (total < 0) total = 0;
            return (total / 3600) + ":" + ((total % 3600) / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        public static string Code
        {
            get { if (code == null) Load(); return code; }
        }

        private static void Load()
        {
            string saved = null;
            try { saved = Properties.Settings.Default.guideLanguage; }
            catch (Exception) { }
            code = saved == "en" ? "en" : "es";
        }

        public static void Set(string newCode)
        {
            code = newCode == "en" ? "en" : "es";
            try
            {
                Properties.Settings.Default.guideLanguage = code;
                Properties.Settings.Default.Save();
            }
            catch (Exception) { }
        }

        public static void Toggle()
        {
            Set(Code == "es" ? "en" : "es");
        }

        public static string T(string key)
        {
            string[] v;
            if (!table.TryGetValue(key, out v)) return key;
            return Code == "en" ? v[1] : v[0];
        }
    }

    // ------------------------------------------------------------------
    //  Modelos de datos que se pasan al dibujo
    // ------------------------------------------------------------------
    internal enum GuideAction
    {
        Tester, RumbleTest, CommandList, ShowDesktop, TaskView, TaskManager, CloseApp, PowerOffController, DisableController, OpenProgram,
        Shutdown, Restart, Sleep, Lock,
        Language, AutoPowerOff, ControllerSettings,
        StartInBackground, ConnNotifications, ModeNotifications, NotifSound, ScheduledShutdown, MoreSettings, DarkMode
    }

    // Estado crudo del mando (bytes tal como llegan del receptor)
    internal sealed class PadSnapshot
    {
        public byte B6, B7, LT, RT;
        public short LX, LY, RX, RY;

        public bool Up    { get { return (B6 & 0x01) != 0; } }
        public bool Down  { get { return (B6 & 0x02) != 0; } }
        public bool Left  { get { return (B6 & 0x04) != 0; } }
        public bool Right { get { return (B6 & 0x08) != 0; } }
        public bool Start { get { return (B6 & 0x10) != 0; } }
        public bool Back  { get { return (B6 & 0x20) != 0; } }
        public bool LS    { get { return (B6 & 0x40) != 0; } }
        public bool RS    { get { return (B6 & 0x80) != 0; } }
        public bool LB    { get { return (B7 & 0x01) != 0; } }
        public bool RB    { get { return (B7 & 0x02) != 0; } }
        public bool Guide { get { return (B7 & 0x04) != 0; } }
        public bool A     { get { return (B7 & 0x10) != 0; } }
        public bool B     { get { return (B7 & 0x20) != 0; } }
        public bool X     { get { return (B7 & 0x40) != 0; } }
        public bool Y     { get { return (B7 & 0x80) != 0; } }
    }

    // Estado del chatpad mientras el menú está abierto
    internal sealed class ChatpadSnapshot
    {
        public bool Present;   // se ha detectado un chatpad en este mando
        public bool Green, Orange, Shift, Caps, Messenger;
        public byte Key1, Key2; // códigos crudos de las teclas pulsadas (0 = ninguna)
    }

    internal sealed class TesterModel
    {
        public PadSnapshot Pad = new PadSnapshot();
        public ChatpadSnapshot Chatpad = new ChatpadSnapshot();
        public bool ControllerConnected = true;   // el mando que abrió el menú sigue conectado
        public Func<int, int, string> Legend; // (código de tecla, capa 0=normal 1=verde 2=naranja) -> texto
        public float HoldProgress;            // 0..1 mientras se mantiene B para salir
    }

    // ------------------------------------------------------------------
    //  Parpadeo del aviso de batería baja: medio segundo encendido, medio apagado.
    //  Lo usan el icono del menú Guía y el de las notificaciones, así que parpadean
    //  al mismo ritmo.
    // ------------------------------------------------------------------
    internal static class BatteryBlink
    {
        public static bool IsOn
        {
            get { return (unchecked((uint)Environment.TickCount) / 500u) % 2u == 0u; }
        }
    }

    // ------------------------------------------------------------------
    //  Iconos minimalistas del menú: trazo fino de una sola línea, dibujados
    //  con GDI+ sobre una cuadrícula de 24 x 24 (sin imágenes ni archivos).
    // ------------------------------------------------------------------
    internal static class GuideIcons
    {
        public static void Draw(Graphics g, GuideAction action, float x, float y, float size, Color color)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 24f, size / 24f);

            using (Pen p = new Pen(color, 1.8f))
            using (SolidBrush b = new SolidBrush(color))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                switch (action)
                {
                    case GuideAction.CommandList:
                        for (int k = 0; k < 3; k++) { g.FillEllipse(b, 3f, 5f + k * 6f, 2.5f, 2.5f); g.DrawLine(p, 9f, 6.2f + k * 6f, 21f, 6.2f + k * 6f); }
                        break;
                    case GuideAction.ShowDesktop:
                        RoundRect(g, p, 3f, 4f, 18f, 13f, 2f); g.DrawLine(p, 8f, 21f, 16f, 21f); g.DrawLine(p, 12f, 17f, 12f, 21f);
                        break;
                    case GuideAction.TaskView:
                        RoundRect(g, p, 3f, 4f, 11f, 9f, 2f); RoundRect(g, p, 10f, 11f, 11f, 9f, 2f);
                        break;
                    case GuideAction.TaskManager:
                        RoundRect(g, p, 3f, 4f, 18f, 16f, 2f); g.DrawLines(p, new[] { new PointF(5f, 13f), new PointF(9f, 13f), new PointF(11f, 8f), new PointF(14f, 16f), new PointF(16f, 12f), new PointF(19f, 12f) });
                        break;
                    case GuideAction.CloseApp:
                        RoundRect(g, p, 3f, 4f, 18f, 16f, 2f); g.DrawLine(p, 9f, 9f, 15f, 15f); g.DrawLine(p, 15f, 9f, 9f, 15f);
                        break;

                    case GuideAction.Tester:             // mando
                        RoundRect(g, p, 2.5f, 7f, 19f, 11f, 5.5f);
                        g.DrawLine(p, 7f, 10.4f, 7f, 14.6f);
                        g.DrawLine(p, 4.9f, 12.5f, 9.1f, 12.5f);
                        g.FillEllipse(b, 14.6f, 10.2f, 2.2f, 2.2f);
                        g.FillEllipse(b, 17.2f, 12.8f, 2.2f, 2.2f);
                        break;

                    case GuideAction.RumbleTest:         // vibración
                        RoundRect(g, p, 8.5f, 4.5f, 7f, 15f, 1.8f);
                        g.DrawLines(p, new PointF[] { new PointF(5.6f, 8.5f), new PointF(4.1f, 12f), new PointF(5.6f, 15.5f) });
                        g.DrawLines(p, new PointF[] { new PointF(2.7f, 6.5f), new PointF(1f, 12f), new PointF(2.7f, 17.5f) });
                        g.DrawLines(p, new PointF[] { new PointF(18.4f, 8.5f), new PointF(19.9f, 12f), new PointF(18.4f, 15.5f) });
                        g.DrawLines(p, new PointF[] { new PointF(21.3f, 6.5f), new PointF(23f, 12f), new PointF(21.3f, 17.5f) });
                        break;

                    case GuideAction.PowerOffController: // símbolo de apagado
                        PowerSymbol(g, p, 12f, 12.6f, 7.6f);
                        break;

                    case GuideAction.DisableController:  // círculo tachado
                        g.DrawEllipse(p, 4f, 4f, 16f, 16f);
                        g.DrawLine(p, 6.4f, 6.4f, 17.6f, 17.6f);
                        break;

                    case GuideAction.OpenProgram:        // ventana
                        RoundRect(g, p, 3f, 4.5f, 18f, 15f, 2.5f);
                        g.DrawLine(p, 3f, 9.5f, 21f, 9.5f);
                        g.FillEllipse(b, 5.5f, 6.3f, 1.5f, 1.5f);
                        g.FillEllipse(b, 8.3f, 6.3f, 1.5f, 1.5f);
                        break;

                    case GuideAction.Shutdown:           // tecla de encendido
                        RoundRect(g, p, 2.5f, 2.5f, 19f, 19f, 5.5f);
                        PowerSymbol(g, p, 12f, 12.4f, 4.6f);
                        break;

                    case GuideAction.Restart:            // flecha circular
                    {
                        g.DrawArc(p, 4.5f, 4.5f, 15f, 15f, -45f, 290f);
                        // punta de flecha al final del arco (sentido horario)
                        double a = 245.0 * Math.PI / 180.0;
                        PointF e = new PointF(12f + 7.5f * (float)Math.Cos(a), 12f + 7.5f * (float)Math.Sin(a));
                        double tx = -Math.Sin(a), ty = Math.Cos(a);
                        ArrowHead(g, p, e, tx, ty, 4.8f);
                        break;
                    }

                    case GuideAction.Sleep:              // luna
                        Moon(g, p);
                        break;

                    case GuideAction.Lock:               // candado
                        RoundRect(g, p, 5f, 10.5f, 14f, 10f, 2.2f);
                        g.DrawLine(p, 8.5f, 10.5f, 8.5f, 7.6f);
                        g.DrawArc(p, 8.5f, 3.6f, 7f, 7f, 180f, 180f);
                        g.DrawLine(p, 15.5f, 7.1f, 15.5f, 10.5f);
                        g.FillEllipse(b, 11f, 14.2f, 2f, 2f);
                        break;

                    case GuideAction.Language:           // globo
                        g.DrawEllipse(p, 3.5f, 3.5f, 17f, 17f);
                        g.DrawEllipse(p, 8f, 3.5f, 8f, 17f);
                        g.DrawLine(p, 3.5f, 12f, 20.5f, 12f);
                        break;

                    case GuideAction.AutoPowerOff:       // cronómetro (tiempo de inactividad)
                        g.DrawEllipse(p, 4f, 5f, 16f, 16f);
                        g.DrawLine(p, 12f, 13f, 12f, 8.8f);
                        g.DrawLine(p, 12f, 13f, 14.8f, 14.8f);
                        g.DrawLine(p, 9.5f, 2.6f, 14.5f, 2.6f);
                        g.DrawLine(p, 12f, 2.6f, 12f, 5f);
                        break;

                    case GuideAction.StartInBackground:  // ventana con flecha hacia abajo (a la bandeja)
                        RoundRect(g, p, 3f, 4.5f, 18f, 15f, 2.5f);
                        g.DrawLine(p, 12f, 8.6f, 12f, 15.2f);
                        g.DrawLines(p, new PointF[] { new PointF(8.8f, 12.4f), new PointF(12f, 15.6f), new PointF(15.2f, 12.4f) });
                        break;

                    case GuideAction.ConnNotifications:  // campana
                        g.DrawArc(p, 6f, 4.5f, 12f, 12f, 180f, 180f);
                        g.DrawLine(p, 6f, 10.5f, 6f, 16f);
                        g.DrawLine(p, 18f, 10.5f, 18f, 16f);
                        g.DrawLine(p, 4f, 17f, 20f, 17f);
                        g.DrawArc(p, 10f, 17.8f, 4f, 3.2f, 0f, 180f);
                        break;

                    case GuideAction.ModeNotifications:  // monitor
                        RoundRect(g, p, 3f, 4.5f, 18f, 12f, 2f);
                        g.DrawLine(p, 12f, 16.5f, 12f, 19.5f);
                        g.DrawLine(p, 8f, 19.5f, 16f, 19.5f);
                        break;

                    case GuideAction.DarkMode:           // círculo mitad lleno
                        g.DrawEllipse(p, 4f, 4f, 16f, 16f);
                        g.FillPie(b, 4f, 4f, 16f, 16f, 90f, 180f);
                        break;

                    case GuideAction.NotifSound:         // altavoz
                        g.DrawLines(p, new PointF[] { new PointF(4f, 9.5f), new PointF(8f, 9.5f), new PointF(12.5f, 5.5f), new PointF(12.5f, 18.5f), new PointF(8f, 14.5f), new PointF(4f, 14.5f), new PointF(4f, 9.5f) });
                        g.DrawArc(p, 11f, 8f, 7f, 8f, -60f, 120f);
                        g.DrawArc(p, 11f, 5f, 11f, 14f, -60f, 120f);
                        break;

                    case GuideAction.ScheduledShutdown:  // símbolo de apagado con un reloj dentro
                    {
                        using (Pen ring = new Pen(color, 2.1f))
                        {
                            ring.StartCap = LineCap.Flat;
                            ring.EndCap = LineCap.Flat;
                            g.DrawArc(ring, 3f, 3.6f, 18f, 18f, -76f, 332f);
                        }
                        using (Pen bar = new Pen(color, 1.9f))
                        {
                            bar.StartCap = LineCap.Round;
                            bar.EndCap = LineCap.Round;
                            g.DrawLine(bar, 12f, 3.4f, 12f, 5.8f);
                        }
                        // disco del reloj con las manecillas como hueco
                        using (GraphicsPath disc = new GraphicsPath(FillMode.Alternate))
                        {
                            disc.AddEllipse(7.2f, 7.8f, 9.6f, 9.6f);
                            disc.AddPolygon(new PointF[]
                            {
                                new PointF(11.35f, 9.9f), new PointF(12.65f, 9.9f), new PointF(12.65f, 11.95f),
                                new PointF(14.5f, 11.95f), new PointF(14.5f, 13.25f), new PointF(11.35f, 13.25f)
                            });
                            g.FillPath(b, disc);
                        }
                        break;
                    }

                    default:                             // ajustes del mando: deslizadores
                        g.DrawLine(p, 3f, 6f, 5.6f, 6f);
                        g.DrawLine(p, 10.4f, 6f, 21f, 6f);
                        g.DrawEllipse(p, 5.8f, 3.8f, 4.4f, 4.4f);
                        g.DrawLine(p, 3f, 12f, 11.6f, 12f);
                        g.DrawLine(p, 16.4f, 12f, 21f, 12f);
                        g.DrawEllipse(p, 11.8f, 9.8f, 4.4f, 4.4f);
                        g.DrawLine(p, 3f, 18f, 7.6f, 18f);
                        g.DrawLine(p, 12.4f, 18f, 21f, 18f);
                        g.DrawEllipse(p, 7.8f, 15.8f, 4.4f, 4.4f);
                        break;
                }
            }

            g.Restore(st);
        }

        private static void RoundRect(Graphics g, Pen p, float x, float y, float w, float h, float r)
        {
            float d = r * 2f;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(x, y, d, d, 180f, 90f);
                path.AddArc(x + w - d, y, d, d, 270f, 90f);
                path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
                path.AddArc(x, y + h - d, d, d, 90f, 90f);
                path.CloseFigure();
                g.DrawPath(p, path);
            }
        }

        // Símbolo de apagado: círculo abierto por arriba y una raya vertical
        private static void PowerSymbol(Graphics g, Pen p, float cx, float cy, float r)
        {
            g.DrawArc(p, cx - r, cy - r, r * 2f, r * 2f, -60f, 300f);
            g.DrawLine(p, cx, cy - r - 1.2f, cx, cy - 0.4f);
        }

        private static void ArrowHead(Graphics g, Pen p, PointF tip, double dx, double dy, float len)
        {
            double spread = 0.62; // ~35 grados a cada lado
            for (int side = -1; side <= 1; side += 2)
            {
                double ang = Math.Atan2(dy, dx) + Math.PI + side * spread;
                g.DrawLine(p, tip, new PointF(tip.X + len * (float)Math.Cos(ang), tip.Y + len * (float)Math.Sin(ang)));
            }
        }

        private static double Norm360(double a)
        {
            a %= 360.0;
            return a < 0 ? a + 360.0 : a;
        }

        private static double Norm180(double a)
        {
            a = Norm360(a);
            return a > 180.0 ? a - 360.0 : a;
        }

        // Arco entre a0 y a1 (grados) que pasa por el lado "through"
        private static void ArcThrough(Graphics g, Pen p, float cx, float cy, float r, double a0, double a1, double through)
        {
            double sweep = Norm360(a1 - a0);
            double mid = a0 + sweep / 2.0;
            if (Math.Abs(Norm180(mid - through)) > 90.0)
            {
                a0 = a1;
                sweep = 360.0 - sweep;
            }
            g.DrawArc(p, cx - r, cy - r, r * 2f, r * 2f, (float)a0, (float)sweep);
        }

        // Luna creciente: círculo grande menos un círculo desplazado hacia arriba a la derecha
        private static void Moon(Graphics g, Pen p)
        {
            double ox = 11.5, oy = 12.5, R = 8.5;   // círculo exterior
            double ix = 16.4, iy = 8.4, r = 7.0;    // círculo que recorta
            double dx = ix - ox, dy = iy - oy;
            double d = Math.Sqrt(dx * dx + dy * dy);
            double a = (R * R - r * r + d * d) / (2.0 * d);
            double h = Math.Sqrt(R * R - a * a);
            double mx = ox + a * dx / d, my = oy + a * dy / d;
            double px = mx + h * dy / d, py = my - h * dx / d;
            double qx = mx - h * dy / d, qy = my + h * dx / d;

            double towardI = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double far = towardI + 180.0;

            // arco exterior: el lado lejano al círculo que recorta
            double aP = Math.Atan2(py - oy, px - ox) * 180.0 / Math.PI;
            double aQ = Math.Atan2(qy - oy, qx - ox) * 180.0 / Math.PI;
            ArcThrough(g, p, (float)ox, (float)oy, (float)R, aP, aQ, far);

            // arco interior: el tramo del círculo pequeño que queda dentro del grande
            double bP = Math.Atan2(py - iy, px - ix) * 180.0 / Math.PI;
            double bQ = Math.Atan2(qy - iy, qx - ix) * 180.0 / Math.PI;
            ArcThrough(g, p, (float)ix, (float)iy, (float)r, bP, bQ, far);
        }
    }

    // Modo oscuro del menú: 0 = desactivado, 1 = activado, 2 = dinámico (oscuro cuando hay una
    // aplicación a pantalla completa al abrir el menú). Se guarda en el registro del usuario.
    internal static class GuideTheme
    {
        private const string KEY = @"Software\Xbox360WirelessChatpad";
        private static int? mode;

        public static int Mode
        {
            get
            {
                if (mode == null)
                {
                    int value = 0;
                    try
                    {
                        using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(KEY))
                        {
                            object v = k == null ? null : k.GetValue("guideDarkMode");
                            if (v != null) value = Convert.ToInt32(v);
                        }
                    }
                    catch (Exception) { }
                    mode = value >= 0 && value <= 2 ? value : 0;
                }
                return mode.Value;
            }
            set
            {
                mode = value;
                try
                {
                    using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(KEY))
                        k.SetValue("guideDarkMode", value, Microsoft.Win32.RegistryValueKind.DWord);
                }
                catch (Exception) { }
            }
        }

        public static bool ShouldBeDark()
        {
            return Mode == 1 || (Mode == 2 && WindowsCommands.FullscreenAtOpen);
        }
    }

    internal sealed class GuideModel
    {
        public string[] CategoryNames;
        public int Category;
        public string[] ItemTexts;
        public string[] ItemValues;   // texto a la derecha de la fila (puede ser null)
        public GuideAction[] ItemActions; // acción de cada fila (para elegir su icono)
        public int Selected;
        public bool[] Connected = new bool[4];
        public bool[] Chatpad = new bool[4];   // el mando tiene un chatpad (icono sobre la batería)
        public int[] Battery = new int[] { -1, -1, -1, -1 };
        public string TimeText = "";
        public string ShutdownCountdown;   // cuenta regresiva del apagado programado (null = no programado)
        public float CatSlide;        // desplazamiento horizontal al cambiar de categoría (-1..1)
        public float CatAlpha = 1f;
        public bool CommandsView;
        public float DarkMix;         // 0 = tema claro, 1 = tema oscuro (cambia de forma gradual)
        public float ViewMix;         // 0 = menú, 1 = tester
        public string TesterTitle = "";
        public TesterModel Tester = new TesterModel();
    }

    internal sealed class GuideAnim
    {
        public float Grow;      // 0..1  crecimiento del panel blanco
        public float Header;    // 0..1  opacidad de título / hora / mandos
        public float Content;   // 0..1  opacidad de las opciones y botones
        public float Zoom = 1f; // >1 mientras se cierra (el menú se agranda un poco)
    }

    // ------------------------------------------------------------------
    //  Dibujo del tester: mando Xbox 360 + chatpad de Xbox 360
    //  Espacio de diseño de 600 x 345 unidades, escalado al área disponible.
    // ------------------------------------------------------------------
    internal static class TesterRenderer
    {
        private static readonly int[][] ChatRows = new int[][]
        {
            new int[] { 23, 22, 21, 20, 19, 18, 17, 103, 102, 101 },
            new int[] { 39, 38, 37, 36, 35, 34, 33, 118, 117, 100 },
            new int[] { 55, 54, 53, 52, 51, 50, 49, 119, 114, 98 },
            new int[] { 70, 69, 68, 67, 66, 65, 82, 83 }
        };

        private static readonly Color PressGreen = Color.FromArgb(96, 210, 84);

        private static Color A(Color c, float alpha)
        {
            return Color.FromArgb((int)(c.A * GuideRenderer.Clamp01(alpha)), c.R, c.G, c.B);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            float d = Math.Min(r * 2f, Math.Min(w, h));
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void FillRR(Graphics g, Color c, float x, float y, float w, float h, float r)
        {
            using (GraphicsPath p = RoundRect(x, y, w, h, r))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        private static GraphicsPath BodyPath()
        {
            GraphicsPath p = new GraphicsPath();
            p.AddBezier(120, 88, 190, 50, 410, 50, 480, 88);
            p.AddBezier(480, 88, 545, 100, 585, 190, 575, 285);
            p.AddBezier(575, 285, 570, 335, 505, 335, 480, 285);
            p.AddBezier(480, 285, 455, 240, 145, 240, 120, 285);
            p.AddBezier(120, 285, 95, 335, 30, 335, 25, 285);
            p.AddBezier(25, 285, 15, 190, 55, 100, 120, 88);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, RectangleF area, TesterModel m, float alpha)
        {
            if (alpha <= 0f) return;

            // Con las imágenes de plantilla (mando original arriba, chatpad de frente debajo)
            // el espacio de diseño es TplW x TplH; si faltan, se usa el dibujo vectorial de antes.
            bool tpl = TesterTemplates.Available;
            float dw = tpl ? TplW : 600f, dh = tpl ? TplH : 345f;
            float s = Math.Min(area.Width / dw, area.Height / dh);
            GraphicsState state = g.Save();
            g.TranslateTransform(area.X + (area.Width - dw * s) / 2f, area.Y + (area.Height - dh * s) / 2f);
            g.ScaleTransform(s, s);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            PadSnapshot p = m.Pad ?? new PadSnapshot();
            ChatpadSnapshot cp = m.Chatpad ?? new ChatpadSnapshot();

            if (tpl)
            {
                DrawControllerTemplate(g, p, alpha);
                DrawChatpadTemplate(g, cp, m.Legend, alpha);
            }
            else
            {
                DrawController(g, p, alpha);
                DrawChatpad(g, cp, m.Legend, alpha);
            }

            // Porcentaje de LT y RT a los lados de los gatillos del dibujo
            if (tpl)
            {
                // Posición de los gatillos sobre la plantilla (mismas coordenadas que las capas del mando)
                float k = CtrlW / CtrlPxW;
                float ty = CtrlY + 22f * k;
                DrawTriggerLabel(g, "LT", p.LT, CtrlX + 96f * k, ty, true, alpha);
                DrawTriggerLabel(g, "RT", p.RT, CtrlX + 408f * k, ty, false, alpha);
            }
            else
            {
                DrawTriggerLabel(g, "LT", p.LT, 102f, 29f, true, alpha);
                DrawTriggerLabel(g, "RT", p.RT, 498f, 29f, false, alpha);
            }

            g.Restore(state);
        }

        // Texto "LT 45%" junto a un gatillo; onLeft = true lo coloca a la izquierda del gatillo
        private static void DrawTriggerLabel(Graphics g, string name, byte value, float x, float cy, bool onLeft, float alpha)
        {
            int percent = (int)Math.Round(value / 255f * 100f);
            using (Font f = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush t = new SolidBrush(A(percent > 0 ? PressGreen : Color.FromArgb(200, 206, 214), alpha)))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = onLeft ? StringAlignment.Far : StringAlignment.Near;
                c.LineAlignment = StringAlignment.Center;
                c.FormatFlags = StringFormatFlags.NoWrap;
                float w = 90f;
                g.DrawString(name + " " + percent + "%", f, t,
                    new RectangleF(onLeft ? x - w : x, cy - 12f, w, 24f), c);
            }
        }

        // ---------------- Mando Xbox 360 ----------------

        private static void DrawController(Graphics g, PadSnapshot p, float alpha)
        {
            Color dark = Color.FromArgb(70, 76, 86);
            Color idle = Color.FromArgb(104, 110, 120);

            // Gatillos (se rellenan según cuánto se presionan) y bumpers
            DrawTrigger(g, 108, 14, p.LT, alpha);
            DrawTrigger(g, 402, 14, p.RT, alpha);
            FillRR(g, A(p.LB ? PressGreen : Color.FromArgb(176, 182, 190), alpha), 88, 50, 130, 20, 8);
            FillRR(g, A(p.RB ? PressGreen : Color.FromArgb(176, 182, 190), alpha), 382, 50, 130, 20, 8);

            // Cuerpo
            using (GraphicsPath body = BodyPath())
            {
                RectangleF b = body.GetBounds();
                using (LinearGradientBrush lg = new LinearGradientBrush(b,
                    A(Color.FromArgb(232, 236, 240), alpha), A(Color.FromArgb(176, 183, 192), alpha), LinearGradientMode.Vertical))
                    g.FillPath(lg, body);
                using (Pen pen = new Pen(A(Color.FromArgb(110, 118, 130), alpha), 2f))
                    g.DrawPath(pen, body);
            }

            // Stick izquierdo
            DrawStick(g, 155, 125, p.LX, p.LY, p.LS, alpha);
            // Stick derecho
            DrawStick(g, 366, 198, p.RX, p.RY, p.RS, alpha);

            // Cruceta
            DrawDpad(g, 232, 198, p, alpha);

            // Botones A B X Y
            DrawFace(g, 452, 156, Color.FromArgb(82, 176, 52), "A", p.A, alpha);
            DrawFace(g, 480, 128, Color.FromArgb(206, 56, 60), "B", p.B, alpha);
            DrawFace(g, 424, 128, Color.FromArgb(48, 108, 206), "X", p.X, alpha);
            DrawFace(g, 452, 100, Color.FromArgb(232, 184, 30), "Y", p.Y, alpha);

            // Back / Start
            DrawSmall(g, 262, 128, p.Back, alpha, idle);
            DrawSmall(g, 338, 128, p.Start, alpha, idle);

            // Botón Guide
            Color face = p.Guide ? Color.FromArgb(52, 150, 56) : Color.FromArgb(34, 38, 44);
            using (SolidBrush b = new SolidBrush(A(face, alpha)))
                g.FillEllipse(b, 300 - 21, 98 - 21, 42, 42);
            using (Pen ring = new Pen(A(p.Guide ? PressGreen : Color.FromArgb(150, 158, 168), alpha), 2.5f))
                g.DrawEllipse(ring, 300 - 21, 98 - 21, 42, 42);
            GuideRenderer.DrawXboxLogo(g, 300, 98, 24, (int)(235 * alpha));
        }

        private static void DrawTrigger(Graphics g, float x, float y, byte value, float alpha)
        {
            float w = 90, h = 30;
            using (GraphicsPath path = RoundRect(x, y, w, h, 9))
            {
                using (SolidBrush b = new SolidBrush(A(Color.FromArgb(70, 76, 86), alpha)))
                    g.FillPath(b, path);
                float v = value / 255f;
                if (v > 0.02f)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    using (SolidBrush f = new SolidBrush(A(PressGreen, alpha)))
                        g.FillRectangle(f, x, y + h * (1f - v), w, h * v + 1f);
                    g.Restore(st);
                }
                using (Pen pen = new Pen(A(Color.FromArgb(150, 158, 168), alpha), 1.5f))
                    g.DrawPath(pen, path);
            }
        }

        private static void DrawStick(Graphics g, float cx, float cy, short ax, short ay, bool click, float alpha)
        {
            using (SolidBrush b = new SolidBrush(A(Color.FromArgb(56, 61, 70), alpha)))
                g.FillEllipse(b, cx - 34, cy - 34, 68, 68);
            using (Pen pen = new Pen(A(Color.FromArgb(150, 158, 168), alpha), 2f))
                g.DrawEllipse(pen, cx - 34, cy - 34, 68, 68);
            float kx = cx + ax / 32768f * 11f;
            float ky = cy - ay / 32768f * 11f;
            Color knob = click ? PressGreen : Color.FromArgb(122, 130, 142);
            using (SolidBrush b = new SolidBrush(A(knob, alpha)))
                g.FillEllipse(b, kx - 23, ky - 23, 46, 46);
            using (Pen pen = new Pen(A(Mix(knob, Color.White, 0.45f), alpha), 2f))
                g.DrawEllipse(pen, kx - 13, ky - 13, 26, 26);
        }

        private static void DrawDpad(Graphics g, float cx, float cy, PadSnapshot p, float alpha)
        {
            Color idle = Color.FromArgb(96, 102, 112);
            FillRR(g, A(idle, alpha), cx - 24, cy - 8, 48, 16, 4);
            FillRR(g, A(idle, alpha), cx - 8, cy - 24, 16, 48, 4);
            if (p.Up)    FillRR(g, A(PressGreen, alpha), cx - 8, cy - 24, 16, 17, 4);
            if (p.Down)  FillRR(g, A(PressGreen, alpha), cx - 8, cy + 7, 16, 17, 4);
            if (p.Left)  FillRR(g, A(PressGreen, alpha), cx - 24, cy - 8, 17, 16, 4);
            if (p.Right) FillRR(g, A(PressGreen, alpha), cx + 7, cy - 8, 17, 16, 4);
        }

        private static void DrawFace(Graphics g, float cx, float cy, Color color, string letter, bool pressed, float alpha)
        {
            Color fill = pressed ? color : Mix(color, Color.FromArgb(70, 74, 82), 0.55f);
            using (SolidBrush b = new SolidBrush(A(fill, alpha)))
                g.FillEllipse(b, cx - 14, cy - 14, 28, 28);
            using (Pen pen = new Pen(A(pressed ? Color.White : Color.FromArgb(150, 158, 168), alpha), pressed ? 3f : 1.5f))
                g.DrawEllipse(pen, cx - 14, cy - 14, 28, 28);
            using (Font f = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush t = new SolidBrush(A(Color.White, pressed ? 1f : 0.8f)))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                g.DrawString(letter, f, t, new RectangleF(cx - 14, cy - 13, 28, 28), c);
            }
        }

        private static void DrawSmall(Graphics g, float cx, float cy, bool pressed, float alpha, Color idle)
        {
            using (SolidBrush b = new SolidBrush(A(pressed ? PressGreen : idle, alpha)))
                g.FillEllipse(b, cx - 9, cy - 9, 18, 18);
            using (Pen pen = new Pen(A(Color.FromArgb(60, 64, 72), alpha), 1.5f))
                g.DrawEllipse(pen, cx - 9, cy - 9, 18, 18);
        }

        // ---------------- Chatpad Xbox 360 ----------------

        private static string BaseLabelFixed(int code)
        {
            switch (code)
            {
                case 99: return "Enter";
                case 85: return "\u25C4";
                case 81: return "\u25BA";
                case 113: return "\u232B";
                case 84: return "";
            }
            return null;
        }

        private static void DrawChatpad(Graphics g, ChatpadSnapshot cp, Func<int, int, string> legend, float alpha)
        {
            bool present = cp.Present;
            float pa = present ? alpha : alpha * 0.42f; // sin chatpad: se ve "opaco", como en la imagen de referencia

            Color bodyCol = present ? Color.FromArgb(28, 30, 34) : Color.FromArgb(178, 184, 192);
            Color keyCol = present ? Color.FromArgb(54, 58, 66) : Color.FromArgb(200, 206, 214);
            Color txtCol = present ? Color.FromArgb(236, 239, 244) : Color.FromArgb(110, 116, 126);

            const float cx = 140, cy = 226, cw = 320, ch = 112;
            if (!present)
                FillRR(g, A(Color.FromArgb(212, 218, 226), alpha * 0.9f), cx, cy, cw, ch, 13); // base clara: tapa el borde del mando
            FillRR(g, A(bodyCol, pa), cx, cy, cw, ch, 13);
            using (GraphicsPath outline = RoundRect(cx, cy, cw, ch, 13))
            using (Pen pen = new Pen(A(Color.FromArgb(120, 128, 140), pa), 1.5f))
                g.DrawPath(pen, outline);

            int layer = cp.Orange ? 2 : (cp.Green ? 1 : 0);
            bool upper = cp.Shift ^ cp.Caps;
            float colW = (cw - 16f) / 10f;
            float keyW = colW - 3f, keyH = 17f, pitch = 20f;
            float left = cx + 8f, top = cy + 8f;

            using (Font f1 = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font f2 = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                c.FormatFlags = StringFormatFlags.NoWrap;

                for (int r = 0; r < ChatRows.Length; r++)
                {
                    for (int i = 0; i < ChatRows[r].Length; i++)
                    {
                        int code = ChatRows[r][i];
                        float kx = left + i * colW, ky = top + r * pitch;
                        DrawKey(g, kx, ky, keyW, keyH, code, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c);
                    }
                    if (r == 3)
                    {
                        // Enter ocupa dos columnas
                        float kx = left + 8 * colW, ky = top + r * pitch;
                        DrawKey(g, kx, ky, colW * 2 - 3f, keyH, 99, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c);
                    }
                }

                // Fila inferior: Shift, Verde, Naranja, Mensajero, ◄, Espacio, ►, ⌫
                float by = top + 4 * pitch;
                float[] wcols = new float[] { 1.3f, 1f, 1f, 1f, 1f, 2.6f, 1f, 1.1f };
                float x = left;
                for (int i = 0; i < wcols.Length; i++)
                {
                    float w = wcols[i] * colW - 3f;
                    switch (i)
                    {
                        case 0: DrawModKey(g, x, by, w, keyH, cp.Shift || cp.Caps, Color.FromArgb(196, 202, 210), "Shift", keyCol, txtCol, pa, f2, c); break;
                        case 1: DrawModKey(g, x, by, w, keyH, cp.Green, Color.FromArgb(70, 214, 84), "", Color.FromArgb(30, 98, 40), txtCol, pa, f2, c); DrawDot(g, x + w / 2f, by + keyH / 2f, 4f, pa, Color.FromArgb(210, 255, 214)); break;
                        case 2: DrawModKey(g, x, by, w, keyH, cp.Orange, Color.FromArgb(255, 162, 34), "", Color.FromArgb(140, 84, 18), txtCol, pa, f2, c); DrawDot(g, x + w / 2f, by + keyH / 2f, 4f, pa, Color.FromArgb(255, 226, 190)); break;
                        case 3: DrawModKey(g, x, by, w, keyH, cp.Messenger, Color.FromArgb(90, 170, 255), "", keyCol, txtCol, pa, f2, c); DrawPerson(g, x + w / 2f, by + keyH / 2f, pa, txtCol); break;
                        case 4: DrawKey(g, x, by, w, keyH, 85, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c); break;
                        case 5: DrawKey(g, x, by, w, keyH, 84, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c); break;
                        case 6: DrawKey(g, x, by, w, keyH, 81, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c); break;
                        case 7: DrawKey(g, x, by, w, keyH, 113, cp, legend, layer, upper, keyCol, txtCol, pa, f1, f2, c); break;
                    }
                    x += wcols[i] * colW;
                }
            }
        }

        private static void DrawKey(Graphics g, float x, float y, float w, float h, int code, ChatpadSnapshot cp,
            Func<int, int, string> legend, int layer, bool upper, Color keyCol, Color txtCol, float alpha,
            Font big, Font small, StringFormat c)
        {
            bool pressed = cp.Present && (cp.Key1 == code || cp.Key2 == code);
            string text = BaseLabelFixed(code);
            if (text == null)
            {
                string t = legend != null ? legend(code, layer) : "";
                if (string.IsNullOrEmpty(t) && legend != null) t = legend(code, 0);
                text = t ?? "";
                if (upper) text = text.ToUpperInvariant();
            }

            Color fill = pressed ? PressGreen : keyCol;
            Color col = pressed ? Color.Black : (layer == 1 && BaseLabelFixed(code) == null ? Color.FromArgb(120, 232, 120)
                : (layer == 2 && BaseLabelFixed(code) == null ? Color.FromArgb(255, 176, 70) : txtCol));
            if (!cp.Present) col = txtCol;

            FillRR(g, A(fill, alpha), x, y, w, h, 3.5f);
            if (text.Length > 0)
                using (SolidBrush b = new SolidBrush(A(col, alpha)))
                    g.DrawString(text, text.Length > 2 ? small : big, b, new RectangleF(x - 2, y, w + 4, h + 1), c);
        }

        private static void DrawModKey(Graphics g, float x, float y, float w, float h, bool active, Color lit, string text,
            Color idle, Color txtCol, float alpha, Font small, StringFormat c)
        {
            FillRR(g, A(active ? lit : idle, alpha), x, y, w, h, 3.5f);
            if (text.Length > 0)
                using (SolidBrush b = new SolidBrush(A(active ? Color.Black : txtCol, alpha)))
                    g.DrawString(text, small, b, new RectangleF(x - 2, y, w + 4, h + 1), c);
        }

        private static void DrawDot(Graphics g, float cx, float cy, float r, float alpha, Color col)
        {
            using (SolidBrush b = new SolidBrush(A(col, alpha)))
                g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
        }

        private static void DrawPerson(Graphics g, float cx, float cy, float alpha, Color col)
        {
            using (SolidBrush b = new SolidBrush(A(col, alpha)))
            {
                g.FillEllipse(b, cx - 2.4f, cy - 6f, 4.8f, 4.8f);
                g.FillPie(b, cx - 5f, cy - 0.5f, 10f, 9f, 180, 180);
            }
        }

        // ==================================================================
        //  Dibujo con imágenes de plantilla
        //  Resources\controller-template.png : mando Xbox 360 original, sin líneas ni números
        //  Resources\chatpad-template.png    : chatpad de Xbox 360 visto de frente, teclas en blanco
        //  Todo lo que se pulsa se dibuja ENCIMA de la imagen. Las coordenadas de abajo están en
        //  píxeles de cada imagen; si cambias una imagen por otra, ajusta estas constantes.
        // ==================================================================

        // Espacio de diseño del tester con plantillas y colocación de las dos imágenes
        private const float TplW = 520f, TplH = 485f;
        private const float CtrlX = 25f, CtrlY = 0f, CtrlW = 470f;
        private const float PadX = 40f, PadY = 316f, PadW = 440f;

        // Tamaño (en píxeles) de cada imagen: es el sistema de coordenadas de los puntos de abajo
        private const float CtrlPxW = 507f, CtrlPxH = 325f;
        private const float PadPxW = 880f, PadPxH = 330f;

        // Mando: posiciones sobre controller-template.png
        private static readonly PointF[] PolyLT = { new PointF(101, 37), new PointF(106, 9), new PointF(111, 5), new PointF(132, 5), new PointF(138, 37) };
        private static readonly PointF[] PolyRT = { new PointF(368, 37), new PointF(372, 9), new PointF(377, 6), new PointF(392, 6), new PointF(398, 10), new PointF(403, 37) };
        private static readonly PointF[] PolyLB =
        {
            new PointF(52, 66), new PointF(75, 52), new PointF(100, 42), new PointF(138, 38), new PointF(160, 50),
            new PointF(155, 64), new PointF(120, 65), new PointF(80, 73), new PointF(52, 82)
        };
        private static readonly PointF[] PolyRB =
        {
            new PointF(450, 66), new PointF(427, 52), new PointF(402, 42), new PointF(364, 38), new PointF(342, 50),
            new PointF(347, 64), new PointF(382, 65), new PointF(422, 73), new PointF(450, 82)
        };
        private static readonly PointF StickL = new PointF(97f, 162f);
        private static readonly PointF StickR = new PointF(328f, 240f);
        private static readonly PointF DpadC = new PointF(182.5f, 224f);

        // Chatpad: geometría de las teclas sobre chatpad-template.png
        // Filas del chatpad real (cada fila es un poco más ancha que la de arriba):
        // { y, alto, x de la columna 0, separación entre columnas, ancho de tecla }
        private static readonly float[][] PadRows =
        {
            new float[] { 36f, 28f, 132f, 61.6f, 48f },
            new float[] { 80f, 44f, 76f, 72.8f, 62f },
            new float[] { 134f, 44f, 62f, 75.6f, 64f },
            new float[] { 188f, 44f, 52f, 77.6f, 66f },
            new float[] { 244f, 48f, 48f, 78.4f, 68f }
        };

        // Dibuja una plantilla (con transparencia opcional) en el rectángulo indicado
        private static void DrawTemplate(Graphics g, Image img, RectangleF dest, float alpha)
        {
            GraphicsState st = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (alpha >= 0.999f)
            {
                g.DrawImage(img, dest, new RectangleF(0f, 0f, img.Width, img.Height), GraphicsUnit.Pixel);
            }
            else
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = GuideRenderer.Clamp01(alpha);
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(img, Rectangle.Round(dest), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                }
            }
            g.Restore(st);
        }

        private static void DrawControllerTemplate(Graphics g, PadSnapshot p, float alpha)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(CtrlX, CtrlY);
            float k = CtrlW / CtrlPxW;
            g.ScaleTransform(k, k);

            DrawTemplate(g, TesterTemplates.Controller, new RectangleF(0f, 0f, CtrlPxW, CtrlPxH), alpha);

            // Gatillos (se rellenan según cuánto se presionan) y bumpers
            DrawTriggerOverlay(g, PolyLT, p.LT, alpha);
            DrawTriggerOverlay(g, PolyRT, p.RT, alpha);
            if (p.LB) DrawBumperOverlay(g, PolyLB, alpha);
            if (p.RB) DrawBumperOverlay(g, PolyRB, alpha);

            // Sticks (el punto indica hacia dónde se inclina; el círculo verde, el clic)
            DrawStickOverlay(g, StickL.X, StickL.Y, p.LX, p.LY, p.LS, alpha);
            DrawStickOverlay(g, StickR.X, StickR.Y, p.RX, p.RY, p.RS, alpha);

            // Cruceta
            DrawDpadOverlay(g, p, alpha);

            // Botones A B X Y
            DrawButtonOverlay(g, 399f, 178f, 17f, p.A, alpha);
            DrawButtonOverlay(g, 444f, 144f, 17f, p.B, alpha);
            DrawButtonOverlay(g, 365.5f, 146.5f, 17f, p.X, alpha);
            DrawButtonOverlay(g, 409.5f, 111.5f, 17f, p.Y, alpha);

            // Back / Start y botón Guide
            DrawSmallOverlay(g, 199f, 147f, p.Back, alpha);
            DrawSmallOverlay(g, 315f, 148.5f, p.Start, alpha);
            if (p.Guide)
            {
                using (SolidBrush b = new SolidBrush(A(PressGreen, alpha * 0.7f)))
                    g.FillEllipse(b, 256f - 20f, 145f - 20f, 40f, 40f);
                using (Pen ring = new Pen(A(PressGreen, alpha), 3f))
                    g.DrawEllipse(ring, 256f - 23f, 145f - 23f, 46f, 46f);
            }

            g.Restore(st);
        }

        private static void DrawTriggerOverlay(Graphics g, PointF[] poly, byte value, float alpha)
        {
            float v = value / 255f;
            if (v < 0.02f) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(poly);
                RectangleF b = path.GetBounds();
                GraphicsState st = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (SolidBrush f = new SolidBrush(A(PressGreen, alpha * 0.9f)))
                    g.FillRectangle(f, b.X - 1f, b.Bottom - b.Height * v, b.Width + 2f, b.Height * v + 1f);
                g.Restore(st);
                using (Pen pen = new Pen(A(Color.White, alpha * 0.85f), 1.4f))
                    g.DrawPath(pen, path);
            }
        }

        private static void DrawBumperOverlay(Graphics g, PointF[] poly, float alpha)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(poly);
                using (SolidBrush f = new SolidBrush(A(PressGreen, alpha * 0.75f)))
                    g.FillPath(f, path);
                using (Pen pen = new Pen(A(Color.White, alpha * 0.9f), 1.6f))
                    g.DrawPath(pen, path);
            }
        }

        private static void DrawStickOverlay(Graphics g, float cx, float cy, short ax, short ay, bool click, float alpha)
        {
            float dx = ax / 32768f * 12f, dy = -ay / 32768f * 12f;
            bool moved = Math.Abs((int)ax) > 2600 || Math.Abs((int)ay) > 2600; // (int): Math.Abs(short.MinValue) lanza OverflowException

            if (click)
            {
                using (SolidBrush b = new SolidBrush(A(PressGreen, alpha * 0.6f)))
                    g.FillEllipse(b, cx - 27f, cy - 27f, 54f, 54f);
                using (Pen pen = new Pen(A(Color.White, alpha * 0.95f), 2.4f))
                    g.DrawEllipse(pen, cx - 27f, cy - 27f, 54f, 54f);
            }

            if (moved)
                using (Pen line = new Pen(A(PressGreen, alpha * 0.8f), 2f))
                    g.DrawLine(line, cx, cy, cx + dx, cy + dy);

            Color dot = moved ? PressGreen : Color.FromArgb(210, 214, 220);
            using (SolidBrush b = new SolidBrush(A(dot, alpha * (moved ? 1f : 0.7f))))
                g.FillEllipse(b, cx + dx - 5.5f, cy + dy - 5.5f, 11f, 11f);
            using (Pen pen = new Pen(A(Color.White, alpha * 0.95f), 1.3f))
                g.DrawEllipse(pen, cx + dx - 5.5f, cy + dy - 5.5f, 11f, 11f);
        }

        private static void DrawDpadOverlay(Graphics g, PadSnapshot p, float alpha)
        {
            float cx = DpadC.X, cy = DpadC.Y;
            Color on = A(PressGreen, alpha * 0.9f);
            if (p.Up)    FillRR(g, on, cx - 14f, cy - 31f, 28f, 20f, 4f);
            if (p.Down)  FillRR(g, on, cx - 14f, cy + 12f, 28f, 22f, 4f);
            if (p.Left)  FillRR(g, on, cx - 40.5f, cy - 14f, 27f, 28f, 4f);
            if (p.Right) FillRR(g, on, cx + 13.5f, cy - 14f, 27f, 28f, 4f);
        }

        private static void DrawButtonOverlay(Graphics g, float cx, float cy, float r, bool pressed, float alpha)
        {
            if (!pressed) return;
            using (SolidBrush b = new SolidBrush(A(Color.White, alpha * 0.45f)))
                g.FillEllipse(b, cx - r, cy - r, r * 2f, r * 2f);
            using (Pen pen = new Pen(A(Color.White, alpha), 2.8f))
                g.DrawEllipse(pen, cx - r - 2f, cy - r - 2f, r * 2f + 4f, r * 2f + 4f);
        }

        private static void DrawSmallOverlay(Graphics g, float cx, float cy, bool pressed, float alpha)
        {
            if (!pressed) return;
            using (SolidBrush b = new SolidBrush(A(PressGreen, alpha)))
                g.FillEllipse(b, cx - 9f, cy - 9f, 18f, 18f);
            using (Pen pen = new Pen(A(Color.White, alpha), 1.8f))
                g.DrawEllipse(pen, cx - 9f, cy - 9f, 18f, 18f);
        }

        // ---------------- Chatpad (plantilla de frente) ----------------

        private static RectangleF KeyRect(int row, int col, int span)
        {
            float[] r = PadRows[row];
            return new RectangleF(r[2] + col * r[3], r[0], (span - 1) * r[3] + r[4], r[1]);
        }

        private static void DrawChatpadTemplate(Graphics g, ChatpadSnapshot cp, Func<int, int, string> legend, float alpha)
        {
            bool present = cp.Present;
            float pa = present ? alpha : alpha * 0.42f; // sin chatpad: se ve apagado

            GraphicsState st = g.Save();
            g.TranslateTransform(PadX, PadY);
            float k = PadW / PadPxW;
            g.ScaleTransform(k, k);

            DrawTemplate(g, TesterTemplates.Chatpad, new RectangleF(0f, 0f, PadPxW, PadPxH), pa);

            int layer = cp.Orange ? 2 : (cp.Green ? 1 : 0);
            bool upper = cp.Shift ^ cp.Caps;

            using (Font big = new Font("Segoe UI", 25f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font small = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font mid = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font tiny = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center;
                c.LineAlignment = StringAlignment.Center;
                c.FormatFlags = StringFormatFlags.NoWrap;

                // Fila 1 (números, teclas pequeñas), filas 2 y 3
                for (int i = 0; i < ChatRows[0].Length; i++)
                    DrawKeyTpl(g, KeyRect(0, i, 1), ChatRows[0][i], cp, legend, layer, upper, pa, mid, tiny, c);
                for (int r = 1; r <= 2; r++)
                    for (int i = 0; i < ChatRows[r].Length; i++)
                        DrawKeyTpl(g, KeyRect(r, i, 1), ChatRows[r][i], cp, legend, layer, upper, pa, big, small, c);

                // Fila 4: Shift, Z X C V B N M ., Enter
                RectangleF shift = KeyRect(3, 0, 1);
                DrawModTpl(g, shift, cp.Shift || cp.Caps, Color.FromArgb(214, 220, 228), pa);
                DrawTplText(g, "Shift", shift, cp.Shift || cp.Caps ? Color.Black : Color.FromArgb(240, 243, 247), pa, small, c);
                for (int i = 0; i < ChatRows[3].Length; i++)
                    DrawKeyTpl(g, KeyRect(3, i + 1, 1), ChatRows[3][i], cp, legend, layer, upper, pa, big, small, c);
                DrawKeyTpl(g, KeyRect(3, 9, 1), 99, cp, legend, layer, upper, pa, big, small, c);

                // Fila inferior: Verde, Mensajero, ◄, Espacio, ►, ⌫, Naranja
                RectangleF kg = KeyRect(4, 0, 1), km = KeyRect(4, 1, 1), ko = KeyRect(4, 9, 1);

                // Los iconos de estas teclas ya vienen dibujados en la plantilla;
                // al activarse se tapan con color y se repite el icono.
                if (cp.Green)
                {
                    DrawModTpl(g, kg, true, Color.FromArgb(70, 214, 84), pa);
                    FillRR(g, A(Color.White, pa), kg.X + kg.Width / 2f - 11f, kg.Y + kg.Height / 2f - 11f, 22f, 22f, 4f);
                }
                if (cp.Orange)
                {
                    DrawModTpl(g, ko, true, Color.FromArgb(255, 170, 40), pa);
                    DrawDot(g, ko.X + ko.Width / 2f, ko.Y + ko.Height / 2f, 12f, pa, Color.White);
                }
                if (cp.Messenger)
                {
                    DrawModTpl(g, km, true, Color.FromArgb(90, 170, 255), pa);
                    GraphicsState ps = g.Save();
                    g.TranslateTransform(km.X + km.Width / 2f, km.Y + km.Height / 2f + 2.6f);
                    g.ScaleTransform(2.6f, 2.6f);
                    DrawPerson(g, 0f, 0f, pa, Color.Black);
                    g.Restore(ps);
                }

                DrawKeyTpl(g, KeyRect(4, 2, 1), 85, cp, legend, layer, upper, pa, big, small, c);
                DrawKeyTpl(g, KeyRect(4, 3, 4), 84, cp, legend, layer, upper, pa, big, small, c);
                DrawKeyTpl(g, KeyRect(4, 7, 1), 81, cp, legend, layer, upper, pa, big, small, c);
                DrawKeyTpl(g, KeyRect(4, 8, 1), 113, cp, legend, layer, upper, pa, big, small, c);
            }

            g.Restore(st);
        }

        // Tecla normal: texto encima de la plantilla y, si está pulsada, relleno verde
        private static void DrawKeyTpl(Graphics g, RectangleF r, int code, ChatpadSnapshot cp, Func<int, int, string> legend,
            int layer, bool upper, float alpha, Font big, Font small, StringFormat c)
        {
            bool pressed = cp.Present && (cp.Key1 == code || cp.Key2 == code);
            string text = BaseLabelFixed(code);
            bool fixedLabel = text != null;
            if (text == null)
            {
                string t = legend != null ? legend(code, layer) : "";
                if (string.IsNullOrEmpty(t) && legend != null) t = legend(code, 0);
                text = t ?? "";
                if (upper) text = text.ToUpperInvariant();
            }

            if (pressed)
                FillRR(g, A(PressGreen, alpha), r.X, r.Y, r.Width, r.Height, 9f);

            Color col = pressed ? Color.Black
                : (layer == 1 && !fixedLabel ? Color.FromArgb(150, 255, 150)
                : (layer == 2 && !fixedLabel ? Color.FromArgb(255, 196, 110)
                : Color.FromArgb(240, 243, 247)));
            DrawTplText(g, text, r, col, alpha, text.Length > 2 ? small : big, c);
        }

        // Tecla Shift / Verde / Naranja / Mensajero: se ilumina mientras está activa
        private static void DrawModTpl(Graphics g, RectangleF r, bool active, Color lit, float alpha)
        {
            if (active)
                FillRR(g, A(lit, alpha), r.X, r.Y, r.Width, r.Height, 9f);
        }

        private static void DrawTplText(Graphics g, string text, RectangleF r, Color col, float alpha, Font font, StringFormat c)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (SolidBrush b = new SolidBrush(A(col, alpha)))
                g.DrawString(text, font, b, new RectangleF(r.X - 4f, r.Y, r.Width + 8f, r.Height + 2f), c);
        }
    }

    // ------------------------------------------------------------------
    //  Imágenes de plantilla del tester (incrustadas en el EXE).
    //  Si alguna falta, el tester vuelve al dibujo vectorial.
    // ------------------------------------------------------------------
    internal static class TesterTemplates
    {
        public static readonly Image Controller = Load("controller-template");
        public static readonly Image Chatpad = Load("chatpad-template");

        public static bool Available
        {
            get { return Controller != null && Chatpad != null; }
        }

        private static Image Load(string name)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Xbox360WirelessChatpad.Resources." + name + ".png"))
                {
                    if (s == null) return null;
                    using (Image raw = Image.FromStream(s))
                        return new Bitmap(raw); // copia: así el flujo se puede cerrar
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    // ------------------------------------------------------------------
    //  Dibujo del menú (separado del Form para poder probarlo sin ventana).
    //  Recrea la guía de Xbox 360: título arriba a la izquierda, hora arriba a
    //  la derecha, pestañas laterales con las categorías, panel claro con la fila
    //  seleccionada en verde y los botones de ayuda debajo.
    // ------------------------------------------------------------------
    internal static class GuideRenderer
    {
        public static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        private static Color WithAlpha(Color c, float factor)
        {
            return Color.FromArgb((int)(c.A * Clamp01(factor)), c.R, c.G, c.B);
        }

        private static Color MixArgb(Color a, Color b, float t)
        {
            return Color.FromArgb((int)Lerp(a.A, b.A, t), (int)Lerp(a.R, b.R, t), (int)Lerp(a.G, b.G, t), (int)Lerp(a.B, b.B, t));
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            return Color.FromArgb((int)Lerp(a.R, b.R, t), (int)Lerp(a.G, b.G, t), (int)Lerp(a.B, b.B, t));
        }

        public static RectangleF TesterPanel(Size client, float u)
        {
            float w = Math.Min(client.Width - 40, 1420 * u);
            float h = Math.Min(client.Height - 130 * u, 680 * u);
            return new RectangleF((client.Width - w) / 2f, client.Height / 2f - 6 * u - h / 2f, w, h);
        }

        public static float TesterSide(float panelW, float u) { return Math.Min(270 * u, panelW * 0.23f); }

        public static void Draw(Graphics g, Size client, GuideModel m, GuideAnim a, string title,
            string hintSelect, string hintBack, string hintCategory, string hintHoldB, string chatpadOn, string chatpadOff, string controllerOff)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // u = factor de escala según la altura de pantalla (1.0 a 1080p)
            float u = Math.Max(0.8f, Math.Min(1.6f, client.Height / 1080f));
            float rowH = (float)Math.Round(50 * u);
            float pad = (float)Math.Round(6 * u);
            float menuW = Math.Min(client.Width - 140 * u, 640 * u);
            float menuH = rowH * 7 + pad * 2;
            float tabW = 34 * u, stripW = 30 * u;
            RectangleF testRect = TesterPanel(client, u);
            float testW = testRect.Width;
            float testH = testRect.Height;
            float titleH = 40 * u, hintsH = 36 * u;

            float mix = Clamp01(m.ViewMix);
            float mixE = mix * mix * (3f - 2f * mix);
            float panelW = Lerp(menuW, testW, mixE);
            float panelH = Lerp(menuH, testH, mixE);
            float cy = client.Height / 2f - 6 * u;
            float x0 = (client.Width - panelW) / 2f;
            float y0 = cy - panelH / 2f;

            // Al cerrar, todo el conjunto se agranda un poco alrededor del centro de la pantalla
            GraphicsState state = g.Save();
            if (a.Zoom != 1f)
            {
                g.TranslateTransform(client.Width / 2f, client.Height / 2f);
                g.ScaleTransform(a.Zoom, a.Zoom);
                g.TranslateTransform(-client.Width / 2f, -client.Height / 2f);
            }

            // --- Panel: nace como una franja translúcida y crece hasta su tamaño ---
            float gr = Clamp01(a.Grow);
            float pw = panelW * (0.60f + 0.40f * gr);
            float ph = panelH * (0.25f + 0.75f * gr);
            RectangleF pr = new RectangleF(x0 + (panelW - pw) / 2f, y0 + (panelH - ph) / 2f, pw, ph);
            float dk = m.DarkMix * m.DarkMix * (3f - 2f * m.DarkMix);   // 0 claro .. 1 oscuro, suavizado
            float dark = Math.Max(mixE, dk);                             // el tester siempre es oscuro
            int panelAlpha = (int)(255 * (0.35f + 0.65f * gr));
            Color top = LerpColor(Color.FromArgb(250, 252, 255), Color.FromArgb(34, 40, 48), dark);
            Color bottom = LerpColor(Color.FromArgb(226, 234, 244), Color.FromArgb(20, 24, 30), dark);
            using (LinearGradientBrush bg = new LinearGradientBrush(pr,
                Color.FromArgb(panelAlpha, top), Color.FromArgb(panelAlpha, bottom), LinearGradientMode.Vertical))
                g.FillRectangle(bg, pr);
            if (dark > 0.01f)
                using (Pen edge = new Pen(WithAlpha(Color.FromArgb(120, 150, 160, 175), dark * Clamp01(a.Content)), 1.5f))
                    g.DrawRectangle(edge, pr.X, pr.Y, pr.Width, pr.Height);

            // --- Cabecera: "Xbox Guide", mandos P1..P4 y hora ---
            float ha = Clamp01(a.Header);
            if (ha > 0f)
            {
                float right = x0 + panelW;
                using (Font titleFont = new Font("Segoe UI Semibold", 15 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush white = new SolidBrush(WithAlpha(Color.White, ha)))
                    g.DrawString(title, titleFont, white, x0, y0 - titleH + 4 * u);

                using (Font clockFont = new Font("Segoe UI Semibold", 14 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush white = new SolidBrush(WithAlpha(Color.White, ha)))
                {
                    SizeF sz = g.MeasureString(m.TimeText, clockFont);
                    g.DrawString(m.TimeText, clockFont, white, right - sz.Width, y0 - sz.Height - 4 * u);
                    float clusterRight = right - sz.Width - 16 * u;
                    DrawControllerCluster(g, clusterRight, y0 - 38 * u, u, ha, m.Connected, m.Battery, m.Chatpad);

                    // Apagado programado: icono pequeño y cuenta regresiva a la izquierda de los mandos
                    if (!string.IsNullOrEmpty(m.ShutdownCountdown))
                    {
                        float clusterLeft = clusterRight - 4 * 30 * u;
                        float cyHead = y0 - 38 * u + 15 * u / 2f;
                        SizeF cs = g.MeasureString(m.ShutdownCountdown, clockFont);
                        float textX = clusterLeft - 14 * u - cs.Width;
                        g.DrawString(m.ShutdownCountdown, clockFont, white, textX, cyHead - cs.Height / 2f);
                        float iconSz = 20 * u;
                        GuideIcons.Draw(g, GuideAction.ScheduledShutdown, textX - 6 * u - iconSz, cyHead - iconSz / 2f, iconSz,
                            WithAlpha(Color.White, ha));
                    }
                }
            }

            float ca = Clamp01(a.Content);
            float menuA = ca * (1f - Clamp01(mix * 2f));
            float testA = m.CommandsView ? 0f : ca * Clamp01(mix * 2f - 1f);

            // --- Pestañas laterales (categoría anterior / siguiente) y franja con la categoría actual ---
            if (menuA > 0f && m.CategoryNames != null && m.CategoryNames.Length > 0)
            {
                int n = m.CategoryNames.Length;
                float tw = tabW * menuA;
                if (n > 1)
                {
                    DrawTab(g, new RectangleF(x0 - tw, y0, tw, panelH), m.CategoryNames[(m.Category + n - 1) % n], 270f, menuA, u);
                    DrawTab(g, new RectangleF(x0 + panelW, y0, tw, panelH), m.CategoryNames[(m.Category + 1) % n], 90f, menuA, u);
                }

                RectangleF strip = new RectangleF(x0, y0, stripW, panelH);
                using (SolidBrush sb = new SolidBrush(WithAlpha(MixArgb(Color.FromArgb(255, 206, 218, 232), Color.FromArgb(46, 255, 255, 255), dk), menuA)))
                    g.FillRectangle(sb, strip);
                DrawRotated(g, m.CategoryNames[m.Category], strip, 270f, WithAlpha(MixArgb(Color.FromArgb(78, 100, 128), Color.White, dk), menuA), 15 * u);
            }

            // --- Filas de la categoría actual ---
            if (menuA > 0f && m.ItemTexts != null)
            {
                float rowsLeft = x0 + stripW;
                float rowsW = panelW - stripW;
                GraphicsState st = g.Save();
                g.SetClip(new RectangleF(rowsLeft, y0, rowsW, panelH));
                g.TranslateTransform(m.CatSlide * 40 * u, 0);
                float ra = menuA * Clamp01(m.CatAlpha);
                for (int i = 0; i < m.ItemTexts.Length; i++)
                {
                    RectangleF row = new RectangleF(rowsLeft + pad, y0 + pad + i * rowH, rowsW - pad * 2, rowH);
                    bool sel = i == m.Selected;
                    if (sel)
                    {
                        using (LinearGradientBrush gb = new LinearGradientBrush(row,
                            WithAlpha(Color.FromArgb(82, 190, 52), ra), WithAlpha(Color.FromArgb(22, 135, 28), ra),
                            LinearGradientMode.Vertical))
                            g.FillRectangle(gb, row);
                    }
                    else
                    {
                        using (Pen line = new Pen(WithAlpha(MixArgb(Color.FromArgb(255, 190, 202, 218), Color.FromArgb(96, 255, 255, 255), dk), ra)))
                            g.DrawLine(line, row.Left, row.Bottom - 1, row.Right, row.Bottom - 1);
                    }
                    Color txtCol = sel ? Color.White : MixArgb(Color.FromArgb(62, 72, 86), Color.White, dk);
                    using (Font font = new Font("Segoe UI", rowH * 0.36f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush text = new SolidBrush(WithAlpha(txtCol, ra)))
                    using (StringFormat mid = new StringFormat())
                    {
                        mid.LineAlignment = StringAlignment.Center;
                        mid.FormatFlags = StringFormatFlags.NoWrap;
                        mid.Trimming = StringTrimming.EllipsisCharacter;

                        // Minimalist icon at the left of the row; the text starts after it
                        float textLeft = 14 * u;
                        if (m.ItemActions != null && i < m.ItemActions.Length)
                        {
                            float iconSize = rowH * 0.46f;
                            GuideIcons.Draw(g, m.ItemActions[i], row.X + 14 * u,
                                row.Y + (row.Height - iconSize) / 2f, iconSize, WithAlpha(txtCol, ra));
                            textLeft = 14 * u + iconSize + 12 * u;
                        }

                        g.DrawString(m.ItemTexts[i], font, text,
                            new RectangleF(row.X + textLeft, row.Y, row.Width - textLeft - 14 * u, row.Height), mid);
                        if (m.ItemValues != null && i < m.ItemValues.Length && !string.IsNullOrEmpty(m.ItemValues[i]))
                        {
                            mid.Alignment = StringAlignment.Far;
                            g.DrawString(m.ItemValues[i], font, text,
                                new RectangleF(row.X + textLeft, row.Y, row.Width - textLeft - 14 * u, row.Height), mid);
                        }
                    }
                }
                g.Restore(st);
            }

            // --- Botones de ayuda bajo el panel ---
            float hy = y0 + panelH + 9 * u;
            float hx = x0 + 4 * u;
            if (menuA > 0f)
            {
                hx = DrawHint(g, hx, hy, u, menuA, Color.FromArgb(70, 178, 50), hintSelect);
                hx = DrawHint(g, hx + 14 * u, hy, u, menuA, Color.FromArgb(210, 52, 62), hintBack);
                hx = DrawPill(g, hx + 14 * u, hy, u, menuA, "LB");
                hx = DrawPill(g, hx + 3 * u, hy, u, menuA, "RB");
                using (Font f = new Font("Segoe UI", 12 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush w = new SolidBrush(WithAlpha(Color.White, menuA)))
                    g.DrawString(hintCategory, f, w, hx + 4 * u, hy - 1 * u);
            }
            if (testA > 0f)
            {
                DrawHint(g, hx, hy, u, testA, Color.FromArgb(210, 52, 62), hintHoldB);
            }

            // --- Tester ---
            if (testA > 0f)
            {
                using (Font titleFont = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush white = new SolidBrush(WithAlpha(Color.White, testA)))
                    g.DrawString(m.TesterTitle, titleFont, white, x0 + 18 * u, y0 + 12 * u);

                bool ctrlOn = m.Tester.ControllerConnected;
                bool present = ctrlOn && m.Tester.Chatpad != null && m.Tester.Chatpad.Present;
                string status = !ctrlOn ? controllerOff : (present ? chatpadOn : chatpadOff);
                Color statusColor = !ctrlOn ? Color.FromArgb(236, 112, 102)
                    : (present ? Color.FromArgb(120, 232, 120) : Color.FromArgb(190, 196, 204));
                using (Font f = new Font("Segoe UI", 13 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush b = new SolidBrush(WithAlpha(statusColor, testA)))
                {
                    SizeF sz = g.MeasureString(status, f);
                    g.DrawString(status, f, b, x0 + panelW - sz.Width - 18 * u, y0 + 14 * u);
                    g.FillEllipse(b, x0 + panelW - sz.Width - 18 * u - 14 * u, y0 + 14 * u + sz.Height / 2f - 4 * u, 8 * u, 8 * u);
                }

                float side = TesterSide(panelW, u);
                RectangleF area = new RectangleF(x0 + 16 * u + side, y0 + 48 * u, panelW - 32 * u - 2 * side, panelH - 48 * u - 52 * u);
                TesterRenderer.Draw(g, area, m.Tester, testA);

                // barra de progreso al mantener B
                if (m.Tester.HoldProgress > 0f)
                {
                    float bw = 240 * u, bh = 6 * u;
                    float bx = x0 + (panelW - bw) / 2f, by = y0 + panelH - 22 * u;
                    using (SolidBrush back = new SolidBrush(WithAlpha(Color.FromArgb(90, 255, 255, 255), testA)))
                        g.FillRectangle(back, bx, by, bw, bh);
                    using (SolidBrush fill = new SolidBrush(WithAlpha(Color.FromArgb(210, 52, 62), testA)))
                        g.FillRectangle(fill, bx, by, bw * Clamp01(m.Tester.HoldProgress), bh);
                }
            }

            g.Restore(state);
        }

        private static void DrawRotated(Graphics g, string text, RectangleF rect, float angle, Color color, float px)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
            g.RotateTransform(angle);
            using (Font f = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center;
                c.LineAlignment = StringAlignment.Center;
                c.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, f, b, new RectangleF(-rect.Height / 2f, -rect.Width / 2f - 2, rect.Height, rect.Width + 4), c);
            }
            g.Restore(st);
        }

        private static void DrawTab(Graphics g, RectangleF r, string text, float angle, float alpha, float u)
        {
            if (r.Width < 2f) return;
            using (LinearGradientBrush gb = new LinearGradientBrush(r,
                WithAlpha(Color.FromArgb(104, 146, 188), alpha), WithAlpha(Color.FromArgb(58, 92, 130), alpha),
                LinearGradientMode.Vertical))
                g.FillRectangle(gb, r);
            DrawRotated(g, text, r, angle, WithAlpha(Color.FromArgb(235, 244, 252), alpha), 14 * u);
        }

        private static float DrawHint(Graphics g, float x, float y, float u, float alpha, Color dot, string label)
        {
            float d = 15 * u;
            using (SolidBrush b = new SolidBrush(WithAlpha(dot, alpha)))
                g.FillEllipse(b, x, y, d, d);
            using (Pen rim = new Pen(WithAlpha(Color.FromArgb(200, 255, 255, 255), alpha), 1f))
                g.DrawEllipse(rim, x, y, d, d);
            using (Font f = new Font("Segoe UI", 12 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush w = new SolidBrush(WithAlpha(Color.White, alpha)))
            {
                g.DrawString(label, f, w, x + d + 4 * u, y - 1 * u);
                return x + d + 4 * u + g.MeasureString(label, f).Width;
            }
        }

        private static float DrawPill(Graphics g, float x, float y, float u, float alpha, string text)
        {
            using (Font f = new Font("Segoe UI", 10 * u, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                float w = g.MeasureString(text, f).Width + 4 * u, h = 15 * u;
                using (GraphicsPath p = TesterRenderer.RoundRect(x, y, w, h, 5 * u))
                using (SolidBrush b = new SolidBrush(WithAlpha(Color.FromArgb(205, 215, 226), alpha)))
                    g.FillPath(b, p);
                using (SolidBrush t = new SolidBrush(WithAlpha(Color.FromArgb(40, 50, 62), alpha)))
                using (StringFormat c = new StringFormat())
                {
                    c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, f, t, new RectangleF(x, y, w, h + 1), c);
                }
                return x + w;
            }
        }

        // Cuatro ranuras P1..P4 como en la imagen de referencia, en tamaño reducido.
        //   - Mando conectado  -> icono de batería con su nivel
        //   - Ranura libre     -> logo de Xbox (atenuado)
        private static void DrawControllerCluster(Graphics g, float right, float top, float u, float alpha,
            bool[] connected, int[] battery, bool[] chatpad)
        {
            float slotW = 30 * u;
            float iconH = 15 * u;
            using (Font label = new Font("Segoe UI", 9 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush labelBrush = new SolidBrush(WithAlpha(Color.FromArgb(235, 255, 255, 255), alpha)))
            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                float cy = top + iconH / 2f;
                for (int i = 0; i < 4; i++)
                {
                    float slotLeft = right - (4 - i) * slotW;
                    float cx = slotLeft + slotW / 2f;
                    if (connected[i])
                    {
                        DrawBattery(g, cx, cy, battery[i], u, alpha);
                        // Small chatpad above the battery when the controller has one
                        if (chatpad != null && chatpad.Length > i && chatpad[i])
                            DrawChatpadIcon(g, cx, cy, u, alpha);
                    }
                    else
                        DrawXboxLogo(g, cx, cy, 16f * u, (int)(170 * alpha));
                    g.DrawString("P" + (i + 1), label, labelBrush,
                        new RectangleF(slotLeft, top + iconH + 1 * u, slotW, 14 * u), center);
                }
            }
        }

        // Batería horizontal estilo Windows con 4 segmentos, igual que la de las notificaciones:
        // pezón a la izquierda y segmentos desde la derecha.
        // level: -1 = desconocido, 0 = vacía, 1 = baja (1 barra), 2 = media (2 barras), 3 = llena (4 barras)
        public static void DrawBattery(Graphics g, float cx, float cy, int level, float u, float alpha)
        {
            float w = 24f * u, h = 12f * u;
            float left = cx - w / 2f + 1.5f * u, top = cy - h / 2f;
            Color outlineColor = WithAlpha(level == 0 ? Color.FromArgb(222, 70, 55) : Color.White, alpha);
            // Low battery: the last bar is red and blinks
            Color fillColor = WithAlpha(level == 1 ? Color.FromArgb(222, 70, 55) : Color.White, alpha);

            using (Pen outline = new Pen(outlineColor, 1.6f * u))
            using (SolidBrush nub = new SolidBrush(outlineColor))
            using (SolidBrush fill = new SolidBrush(fillColor))
            using (GraphicsPath body = RoundedRect(left, top, w, h, 2.5f * u))
            {
                g.DrawPath(outline, body);
                g.FillRectangle(nub, left - 3f * u, cy - 2.5f * u, 2.2f * u, 5f * u);

                float mm = 2.2f * u;
                float gap = 1.2f * u;
                float segW = (w - 2 * mm - 3 * gap) / 4f;
                float segH = h - 2 * mm;
                int lit = level == 3 ? 4 : Math.Max(0, Math.Min(level, 3));
                if (level == 1 && !BatteryBlink.IsOn)
                    lit = 0; // blink: the red bar is hidden half of the time
                for (int i = 0; i < lit; i++)
                    g.FillRectangle(fill, left + w - mm - segW - i * (segW + gap), top + mm, segW, segH);
            }
        }

        // Chatpad del mando, minimalista y pensado para el tamaño pequeño: contorno de la silueta del
        // chatpad de Xbox 360 (trazo fino como el de la batería) con tres filas de teclas dentro.
        // Mismo ancho que el cuerpo de la batería y separado 4u por encima de ella.
        // cx, cy = centro de la batería (el mismo que usa DrawBattery).
        public static void DrawChatpadIcon(Graphics g, float cx, float cy, float u, float alpha)
        {
            float w = 24f * u;                       // mismo ancho que la batería
            float h = w * ChatpadAspect;
            float left = cx - w / 2f + 1.5f * u;     // alineado con el cuerpo de la batería
            float top = cy - 6f * u - 4f * u - h;    // 4u por encima de ella

            DrawChatpadShape(g, left, top, w, WithAlpha(Color.White, alpha), 1.25f * u);
        }

        // Dibuja la silueta con su esquina superior izquierda en (x, y) y el ancho indicado
        // (el alto es width * ChatpadIconAspect). strokePx = grosor del trazo en píxeles.
        public static void DrawChatpadShape(Graphics g, float x, float y, float width, Color color, float strokePx)
        {
            if (chatpadOutlinePath == null)
                BuildChatpadPaths();

            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y);
            g.ScaleTransform(width, width);
            using (Pen pen = new Pen(color, strokePx / width))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, chatpadOutlinePath);
                g.FillPath(brush, chatpadKeysPath);
            }
            g.Restore(st);
        }

        public const float ChatpadIconAspect = ChatpadAspect;

        private static GraphicsPath chatpadOutlinePath;
        private static GraphicsPath chatpadKeysPath;

        // Coordenadas normalizadas al ancho del icono (x de 0 a 1, y de 0 a ChatpadAspect)
        private static void BuildChatpadPaths()
        {
            // La silueta trazada se estira un poco en vertical para que se lea mejor en pequeño
            float stretch = ChatpadAspect / ChatpadTracedAspect;

            GraphicsPath outline = new GraphicsPath();
            PointF[] pts = new PointF[ChatpadOutline.Length / 2];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PointF(ChatpadOutline[2 * i], ChatpadOutline[2 * i + 1] * stretch);
            outline.AddPolygon(pts);

            // Tres filas de teclas: 5, 5 y 4 + barra espaciadora
            GraphicsPath keys = new GraphicsPath(FillMode.Winding);
            float[] rowY = { 0.085f, 0.16f, 0.235f };
            float keyH = 0.045f * stretch, keyW = 0.09f, gap = 0.04f;
            for (int r = 0; r < rowY.Length; r++)
            {
                float[] widths = r == rowY.Length - 1
                    ? new float[] { keyW, keyW, 0.2f, keyW, keyW }
                    : new float[] { keyW, keyW, keyW, keyW, keyW };
                float total = gap * (widths.Length - 1);
                foreach (float kw in widths) total += kw;
                float x = 0.5f - total / 2f;
                foreach (float kw in widths)
                {
                    keys.AddRectangle(new RectangleF(x, rowY[r] * stretch - keyH / 2f, kw, keyH));
                    x += kw + gap;
                }
            }

            chatpadOutlinePath = outline;
            chatpadKeysPath = keys;
        }

        private const float ChatpadTracedAspect = 0.3589f; // alto / ancho de la silueta trazada
        private const float ChatpadAspect = 0.42f;         // alto / ancho del icono dibujado
        private static readonly float[] ChatpadOutline =
        {
            0.0000f, 0.3042f, 0.0000f, 0.3096f, 0.0033f, 0.3173f, 0.0153f, 0.3260f,
            0.0591f, 0.3446f, 0.1061f, 0.3578f, 0.1214f, 0.3567f, 0.1510f, 0.3435f,
            0.1827f, 0.3326f, 0.2440f, 0.3184f, 0.3249f, 0.3074f, 0.4387f, 0.3009f,
            0.5919f, 0.3020f, 0.6597f, 0.3063f, 0.7210f, 0.3129f, 0.7965f, 0.3271f,
            0.8326f, 0.3381f, 0.8775f, 0.3567f, 0.8928f, 0.3578f, 0.9234f, 0.3501f,
            0.9705f, 0.3326f, 0.9934f, 0.3195f, 0.9989f, 0.3096f, 0.9967f, 0.2976f,
            0.9891f, 0.2823f, 0.9617f, 0.2363f, 0.9147f, 0.1050f, 0.8895f, 0.0580f,
            0.8753f, 0.0383f, 0.8534f, 0.0175f, 0.8304f, 0.0055f, 0.8042f, 0.0000f,
            0.1947f, 0.0000f, 0.1685f, 0.0055f, 0.1521f, 0.0131f, 0.1335f, 0.0274f,
            0.1160f, 0.0481f, 0.0996f, 0.0744f, 0.0744f, 0.1291f, 0.0536f, 0.1937f,
            0.0372f, 0.2363f, 0.0055f, 0.2899f,
        };

        // Logo de Xbox: círculo blanco con la "X" recortada (en el color negro del fondo)
        public static void DrawXboxLogo(Graphics g, float cx, float cy, float diameter, int alpha)
        {
            float r = diameter / 2f;
            if (alpha > 255) alpha = 255;
            using (SolidBrush disc = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                g.FillEllipse(disc, cx - r, cy - r, diameter, diameter);
            if (alpha < 40) return;

            using (Pen cut = new Pen(Color.Black, Math.Max(1.2f, diameter * 0.12f)))
            {
                cut.StartCap = LineCap.Round;
                cut.EndCap = LineCap.Round;
                float k = r * 0.52f;
                g.DrawBezier(cut, cx - k, cy - k * 0.55f, cx - k * 0.2f, cy - k * 0.1f,
                    cx + k * 0.2f, cy + k * 0.1f, cx + k, cy + k * 0.95f);
                g.DrawBezier(cut, cx + k, cy - k * 0.55f, cx + k * 0.2f, cy - k * 0.1f,
                    cx - k * 0.2f, cy + k * 0.1f, cx - k, cy + k * 0.95f);
                using (Pen thin = new Pen(Color.Black, Math.Max(1f, diameter * 0.07f)))
                    g.DrawArc(thin, cx - r * 0.78f, cy - r * 0.95f, r * 1.56f, r * 1.1f, 205, 130);
            }
        }

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float rad)
        {
            return TesterRenderer.RoundRect(x, y, w, h, rad);
        }
    }

    // ------------------------------------------------------------------
    //  Ventana del menú Guía
    // ------------------------------------------------------------------
    internal sealed partial class GuideMenuForm : Form
    {
        // ---- Tiempos de la animación (ms), medidos del video de referencia ----
        private const int DIM_MS = 100;            // el fondo se oscurece casi de golpe
        private const int GROW_START_MS = 40;      // el panel blanco empieza a crecer
        private const int GROW_MS = 300;           // ...y llega a su tamaño completo
        private const int HEADER_START_MS = 240;   // aparecen título / hora / mandos
        private const int HEADER_MS = 100;
        private const int CONTENT_DELAY_MS = 560;  // el panel queda en blanco un instante (en el video ~1.2 s)
        private const int CONTENT_MS = 120;        // fundido de las opciones
        private const int CLOSE_MS = 220;          // cierre: se agranda y se desvanece
        private const float CLOSE_ZOOM = 0.12f;
        private const double MAX_OPACITY = 0.90;   // oscurecimiento del fondo (1.0 = negro total)
        private const int CATEGORY_MS = 180;       // cambio de categoría
        private const int VIEW_MS = 220;           // paso menú <-> tester
        private const int TESTER_EXIT_HOLD_MS = 1000; // mantener B para salir del tester

        // ---- Catálogo: categorías y opciones ----
        private static readonly string[] CategoryKeys = { "cat_controller", "cat_commands", "cat_system", "cat_config" };
        private static readonly GuideAction[][] Catalog = new GuideAction[][]
        {
            new GuideAction[] { GuideAction.Tester, GuideAction.RumbleTest, GuideAction.CommandList, GuideAction.PowerOffController, GuideAction.DisableController },
            new GuideAction[] { GuideAction.ShowDesktop, GuideAction.TaskView, GuideAction.TaskManager },
            new GuideAction[] { GuideAction.Shutdown, GuideAction.ScheduledShutdown, GuideAction.Restart, GuideAction.Sleep, GuideAction.Lock },
            new GuideAction[] { GuideAction.Language, GuideAction.DarkMode, GuideAction.AutoPowerOff, GuideAction.MoreSettings, GuideAction.ControllerSettings },
            // Pantalla aparte a la que se entra con "+ Ajustes" (no es una categoría del carrusel)
            new GuideAction[] { GuideAction.StartInBackground, GuideAction.ConnNotifications, GuideAction.ModeNotifications, GuideAction.NotifSound }
        };
        private const int SETTINGS_PAGE = 4;

        private static string ActionKey(GuideAction a)
        {
            switch (a)
            {
                case GuideAction.Tester: return "a_tester";
                case GuideAction.RumbleTest: return "a_rumble";
                case GuideAction.CommandList: return "a_cmdlist";
                case GuideAction.ShowDesktop: return "a_desktop";
                case GuideAction.TaskView: return "a_taskview";
                case GuideAction.TaskManager: return "a_taskmgr";
                case GuideAction.CloseApp: return "a_closeapp";
                case GuideAction.PowerOffController: return "a_poweroff";
                case GuideAction.DisableController: return "a_disable";
                case GuideAction.OpenProgram: return "a_program";
                case GuideAction.Shutdown: return "a_shutdown";
                case GuideAction.Restart: return "a_restart";
                case GuideAction.Sleep: return "a_sleep";
                case GuideAction.Lock: return "a_lock";
                case GuideAction.Language: return "a_language";
                case GuideAction.AutoPowerOff: return "a_autooff";
                case GuideAction.StartInBackground: return "a_background";
                case GuideAction.ConnNotifications: return "a_connnotif";
                case GuideAction.ModeNotifications: return "a_modenotif";
                case GuideAction.NotifSound: return "a_notifsound";
                case GuideAction.ScheduledShutdown: return "a_schedshutdown";
                case GuideAction.MoreSettings: return "a_moresettings";
                case GuideAction.DarkMode: return "a_darkmode";
                default: return "a_padsettings";
            }
        }

        private readonly bool[] connected = new bool[4];
        private readonly bool[] chatpadPresent = new bool[4];
        public Func<bool[]> ChatpadPresenceProvider;   // chatpad detectado en cada uno de los 4 mandos
        private readonly int[] battery = new int[4];
        private int category;
        private readonly int[] selectedPerCategory = new int[5];
        private bool themeDark = GuideTheme.ShouldBeDark();
        private float themeMix = GuideTheme.ShouldBeDark() ? 1f : 0f;   // transición gradual entre temas
        private const int THEME_MS = 600;

        private readonly Timer animTimer = new Timer();
        private readonly Timer clockTimer = new Timer();
        private readonly Stopwatch animClock = new Stopwatch();
        private readonly Stopwatch catClock = new Stopwatch();
        private readonly GuideAnim anim = new GuideAnim();
        private bool closing;
        private bool closeFired;
        private float closeStartOpacity;
        private long closeStartMs;

        // cambio de categoría
        private int catDirection;
        private bool catAnimating;

        // tester
        private bool testerActive;
        private float viewMix;       // 0 = menú, 1 = tester
        private long lastTickMs;
        private PadSnapshot prevPad;
        private PadSnapshot lastPad = new PadSnapshot();
        private bool testerBHeld;
        private long testerBStartMs;

        // prueba de vibración: LT = motor izquierdo (grave), RT = motor derecho (agudo), A = pulso de ambos
        private const int RUMBLE_PULSE_MS = 600;
        private bool rumbleActive;
        private byte rumbleTrigL, rumbleTrigR;      // gatillos actuales
        private byte rumbleOutL, rumbleOutR;        // valores que se están enviando al mando
        private bool rumbleSentOnce;
        private long rumblePulseEndMs;
        private readonly Timer rumbleTimer = new Timer();
        private readonly Stopwatch rumbleClock = new Stopwatch();
        public Action<byte, byte> RumbleSender;     // la ventana principal lo conecta al mando que abrió el menú

        // confirmación de acciones peligrosas (apagar, reiniciar, suspender, bloquear, apagar/desactivar mando)
        private bool confirmActive;
        private GuideAction confirmAction;
        private int confirmSel;      // 0 = Cancelar (por defecto), 1 = Confirmar

        public event Action<GuideAction> ItemSelected;
        public event Action<int> AutoPowerOffChanged;   // minutes (0 = off)
        public event Action MenuClosed;
        public Func<ChatpadSnapshot> ChatpadProvider;
        public Func<int, int, string> LegendProvider;

        private readonly int sourceController;   // mando (1 a 4) que abrió el menú

        public GuideMenuForm(int source, bool[] states, int[] levels)
        {
            sourceController = source;
            UpdateControllers(states, levels);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.FromPoint(Cursor.Position).Bounds;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.0; // arranca invisible; el fundido lo hace la animación
            DoubleBuffered = true;
            KeyPreview = true;

            animTimer.Interval = 15;
            animTimer.Tick += OnAnimTick;
            clockTimer.Interval = 250; // redraws the clock and the blinking low battery bar
            clockTimer.Tick += delegate { RefreshChatpadPresence(); Invalidate(); };
            rumbleTimer.Interval = 40;
            rumbleTimer.Tick += OnRumbleTick;
        }

        public bool IsClosing { get { return closing; } }

        // Reads which controllers have a chatpad (only connected controllers show the icon)
        private void RefreshChatpadPresence()
        {
            if (ChatpadPresenceProvider == null)
                return;
            try
            {
                bool[] present = ChatpadPresenceProvider();
                for (int i = 0; i < 4; i++)
                    chatpadPresent[i] = present != null && present.Length > i && present[i] && connected[i];
            }
            catch (Exception)
            {
            }
        }

        public void UpdateControllers(bool[] states, int[] levels)
        {
            for (int i = 0; i < 4; i++)
            {
                connected[i] = states != null && states.Length > i && states[i];
                battery[i] = levels != null && levels.Length > i ? levels[i] : -1;
            }

            // If the controller that opened the menu is gone, the tester must show it right away:
            // no pressed buttons or keys left on screen
            int src = sourceController - 1;
            if (src >= 0 && src < 4 && !connected[src])
            {
                lastPad = new PadSnapshot();
                prevPad = null;
                chatpadCache = new ChatpadSnapshot();
            }

            RefreshChatpadPresence();
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            GuideSounds.Play(GuideSounds.Open);
            RefreshChatpadPresence();
            animClock.Start();
            animTimer.Start();
            clockTimer.Start();
        }

        // ---------- Modelo para el dibujo ----------

        private GuideAction[] CurrentItems { get { return Catalog[category]; } }

        private GuideModel BuildModel()
        {
            GuideModel m = new GuideModel();
            m.CategoryNames = new string[CategoryKeys.Length];
            for (int i = 0; i < CategoryKeys.Length; i++) m.CategoryNames[i] = GuideLang.T(CategoryKeys[i]);
            m.Category = category;
            if (settingsPage)   // pantalla aparte: sin pestañas, solo su título en la franja
            {
                m.CategoryNames = new string[] { GuideLang.T("a_moresettings") };
                m.Category = 0;
            }
            GuideAction[] items = CurrentItems;
            m.ItemTexts = new string[items.Length];
            m.ItemValues = new string[items.Length];
            m.ItemActions = items;
            for (int i = 0; i < items.Length; i++)
            {
                m.ItemTexts[i] = GuideLang.T(ActionKey(items[i]));
                if (items[i] == GuideAction.Language) m.ItemValues[i] = GuideLang.T("lang_name");
                if (items[i] == GuideAction.AutoPowerOff) m.ItemValues[i] = AutoOffText();
                if (items[i] == GuideAction.DarkMode) m.ItemValues[i] = GuideLang.T(GuideTheme.Mode == 1 ? "opt_on" : GuideTheme.Mode == 2 ? "opt_dynamic" : "opt_off");
                if (items[i] == GuideAction.StartInBackground) m.ItemValues[i] = OnOffText(GetBool("startInBackground"));
                if (items[i] == GuideAction.ConnNotifications) m.ItemValues[i] = OnOffText(GetBool("showNotifications"));
                if (items[i] == GuideAction.ModeNotifications) m.ItemValues[i] = OnOffText(GetBool("showModeNotifications"));
                if (items[i] == GuideAction.NotifSound) m.ItemValues[i] = OnOffText(GetBool("notificationSound"));
                if (items[i] == GuideAction.ScheduledShutdown) m.ItemValues[i] = ScheduledCountdownText();
            }
            m.Selected = selectedPerCategory[category];
            Array.Copy(connected, m.Connected, 4);
            Array.Copy(chatpadPresent, m.Chatpad, 4);
            Array.Copy(battery, m.Battery, 4);
            m.TimeText = DateTime.Now.ToShortTimeString();
            m.ShutdownCountdown = ScheduledCountdownText();
            m.CatSlide = catSlide;
            m.CatAlpha = catAlpha;
            m.ViewMix = viewMix;
            m.CommandsView = commandsView;
            m.DarkMix = themeMix;
            m.TesterTitle = GuideLang.T("t_title");
            m.Tester.Pad = lastPad;
            m.Tester.Chatpad = chatpadCache;
            int srcIndex = sourceController - 1;
            m.Tester.ControllerConnected = srcIndex < 0 || srcIndex > 3 || connected[srcIndex];
            m.Tester.Legend = LegendProvider;
            m.Tester.HoldProgress = HoldProgress();
            return m;
        }

        private float catSlide;
        private float catAlpha = 1f;
        private ChatpadSnapshot chatpadCache = new ChatpadSnapshot();

        private float HoldProgress()
        {
            if (!testerActive || !testerBHeld) return 0f;
            long elapsed = animClock.ElapsedMilliseconds - testerBStartMs;
            return GuideRenderer.Clamp01(elapsed / (float)TESTER_EXIT_HOLD_MS);
        }

        // ---------- Animación ----------

        private static float EaseOut(float t)
        {
            t = GuideRenderer.Clamp01(t);
            return 1f - (float)Math.Pow(1f - t, 3);
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            long ms = animClock.ElapsedMilliseconds;
            long dt = ms - lastTickMs;
            lastTickMs = ms;

            float themeTarget = themeDark ? 1f : 0f;
            if (themeMix != themeTarget)
            {
                float themeStep = dt / (float)THEME_MS;
                themeMix = themeMix < themeTarget ? Math.Min(themeTarget, themeMix + themeStep) : Math.Max(themeTarget, themeMix - themeStep);
                Invalidate();
            }

            if (!closing)
            {
                anim.Grow = EaseOut((ms - GROW_START_MS) / (float)GROW_MS);
                anim.Header = GuideRenderer.Clamp01((ms - HEADER_START_MS) / (float)HEADER_MS);
                anim.Content = GuideRenderer.Clamp01((ms - CONTENT_DELAY_MS) / (float)CONTENT_MS);
                anim.Zoom = 1f;
                Opacity = MAX_OPACITY * EaseOut(ms / (float)DIM_MS);

                // cambio de categoría
                if (catAnimating)
                {
                    float t = GuideRenderer.Clamp01(catClock.ElapsedMilliseconds / (float)CATEGORY_MS);
                    float e2 = EaseOut(t);
                    catSlide = catDirection * (1f - e2);
                    catAlpha = e2;
                    if (t >= 1f) { catAnimating = false; catSlide = 0f; catAlpha = 1f; }
                }

                // paso menú <-> tester
                float target = testerActive ? 1f : 0f;
                if (viewMix != target)
                {
                    float step = dt / (float)VIEW_MS;
                    viewMix = viewMix < target ? Math.Min(target, viewMix + step) : Math.Max(target, viewMix - step);
                }

                // tester: leer el chatpad y comprobar si se mantiene B
                if (testerActive)
                {
                    if (ChatpadProvider != null)
                    {
                        try { chatpadCache = ChatpadProvider() ?? chatpadCache; } catch (Exception) { }
                    }
                    if (commandsView) TickCommands(dt);
                    else TickTesterSettings();
                    if (testerBHeld && HoldProgress() >= 1f)
                        ExitTester();
                }
            }
            else
            {
                float c = GuideRenderer.Clamp01((ms - closeStartMs) / (float)CLOSE_MS);
                anim.Zoom = 1f + CLOSE_ZOOM * EaseOut(c);
                Opacity = closeStartOpacity * (1f - c * c);
                if (c >= 1f)
                {
                    animTimer.Stop();
                    animClock.Stop();
                    Close();
                    return;
                }
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animTimer.Dispose();
                clockTimer.Dispose();
                rumbleTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------- Navegación ----------

        // ---------- Pantalla "+ Ajustes" ----------

        private bool settingsPage;
        private int settingsReturnCategory;

        private void SwitchPage(int newCategory, int direction)
        {
            category = newCategory;
            catDirection = direction;
            catAnimating = true;
            catClock.Reset();
            catClock.Start();
            catSlide = direction;
            catAlpha = 0f;
            Invalidate();
        }

        private void EnterSettingsPage()
        {
            settingsPage = true;
            settingsReturnCategory = category;
            selectedPerCategory[SETTINGS_PAGE] = 0;
            SwitchPage(SETTINGS_PAGE, 1);
        }

        private void ExitSettingsPage()
        {
            GuideSounds.Play(GuideSounds.Back);
            settingsPage = false;
            SwitchPage(settingsReturnCategory, -1);
        }

        private void ChangeCategory(int direction)
        {
            if (settingsPage) return;
            int n = CategoryKeys.Length;
            category = (category + direction + n) % n;
            catDirection = direction;
            catAnimating = true;
            catClock.Reset();
            catClock.Start();
            catSlide = direction;
            catAlpha = 0f;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        private void MoveSelection(int direction)
        {
            int n = CurrentItems.Length;
            selectedPerCategory[category] = (selectedPerCategory[category] + direction + n) % n;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        private void Activate()
        {
            GuideAction action = CurrentItems[selectedPerCategory[category]];
            GuideSounds.Play(GuideSounds.Select);
            switch (action)
            {
                case GuideAction.Tester:
                    EnterTester();
                    break;
                case GuideAction.RumbleTest:
                    EnterRumble();
                    break;
                case GuideAction.CommandList:
                    EnterCommands();
                    break;
                case GuideAction.MoreSettings:
                    EnterSettingsPage();
                    break;
                case GuideAction.Language:
                    GuideLang.Toggle();
                    Invalidate();
                    break;
                case GuideAction.AutoPowerOff:
                    CycleAutoPowerOff(1);
                    break;
                case GuideAction.DarkMode:
                    // Activado -> Desactivado -> Dinámico -> Activado
                    GuideTheme.Mode = GuideTheme.Mode == 1 ? 0 : GuideTheme.Mode == 0 ? 2 : 1;
                    themeDark = GuideTheme.ShouldBeDark();
                    Invalidate();
                    break;
                case GuideAction.ScheduledShutdown:
                    OpenSchedule();
                    break;
                case GuideAction.StartInBackground:
                case GuideAction.ConnNotifications:
                case GuideAction.ModeNotifications:
                case GuideAction.NotifSound:
                {
                    // The program window flips the option (it keeps the tray menu in sync)
                    Action<GuideAction> toggle = ItemSelected;
                    if (toggle != null) toggle(action);
                    Invalidate();
                    break;
                }
                default:
                    if (NeedsConfirm(action))
                    {
                        OpenConfirm(action);
                        break;
                    }
                    Action<GuideAction> handler = ItemSelected;
                    if (handler != null) handler(action);
                    break;
            }
        }

        // ---------- Apagado automático ----------

        private static readonly int[] AutoOffOptions = { 0, 2, 5, 10, 15 };

        private static int CurrentAutoOff()
        {
            try { return Properties.Settings.Default.autoPowerOffMinutes; }
            catch (Exception) { return 0; }
        }

        private static string AutoOffText()
        {
            int m = CurrentAutoOff();
            return m <= 0 ? GuideLang.T("autooff_off") : m + " " + GuideLang.T("autooff_min");
        }

        // step = +1 (A): Off -> 2 -> 5 -> 10 -> 15 -> Off;  step = -1 (X): previous option;  step = 0 (Y): Off
        private void CycleAutoPowerOff(int step)
        {
            int current = CurrentAutoOff();
            int idx = Array.IndexOf(AutoOffOptions, current);
            if (idx < 0) idx = 0;
            int next;
            if (step > 0) next = AutoOffOptions[(idx + 1) % AutoOffOptions.Length];
            else if (step < 0) next = AutoOffOptions[Math.Max(0, idx - 1)];
            else next = 0;
            if (next == current) return;
            try
            {
                Properties.Settings.Default.autoPowerOffMinutes = next;
                Properties.Settings.Default.Save();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[AutoOff] " + ex.Message);
            }
            Action<int> handler = AutoPowerOffChanged;
            if (handler != null) handler(next);
            Invalidate();
        }

        // ---------- Opciones de la bandeja (activado / desactivado) ----------

        private static bool GetBool(string name)
        {
            try
            {
                switch (name)
                {
                    case "startInBackground": return Properties.Settings.Default.startInBackground;
                    case "showNotifications": return Properties.Settings.Default.showNotifications;
                    case "showModeNotifications": return Properties.Settings.Default.showModeNotifications;
                    case "notificationSound": return Properties.Settings.Default.notificationSound;
                }
            }
            catch (Exception) { }
            return false;
        }

        private static string OnOffText(bool on)
        {
            return GuideLang.T(on ? "opt_on" : "opt_off");
        }

        // ---------- Apagado por inactividad: X retrocede, Y desactiva ----------

        private void AdjustSelected(int step)
        {
            if (CurrentItems[selectedPerCategory[category]] != GuideAction.AutoPowerOff) return;
            CycleAutoPowerOff(step);
            GuideSounds.Play(GuideSounds.Change);
        }

        // ---------- Apagado programado del sistema (ventana emergente) ----------

        public Func<DateTime> ScheduledShutdownProvider;        // hora del apagado programado (DateTime.MinValue = ninguno)
        public event Action<DateTime> ScheduledShutdownChanged; // nueva hora de apagado (DateTime.MinValue = cancelar)

        private bool schedActive;
        private int schedStage;     // 0 = ya programado: editar o cancelar;  1 = elegir la hora
        private int schedSel;       // etapa 0: 0 = editar hora, 1 = cancelar programado
        private int schedFocus;     // etapa 1: 0 = hora, 1 = minutos, 2 = Cancelar, 3 = Confirmar
        private int schedHour, schedMinute;

        private DateTime ScheduledTarget()
        {
            Func<DateTime> f = ScheduledShutdownProvider;
            DateTime t = f == null ? DateTime.MinValue : f();
            return t > DateTime.Now ? t : DateTime.MinValue;
        }

        // Cuenta regresiva (h:mm:ss) o null si no hay apagado programado
        private string ScheduledCountdownText()
        {
            DateTime t = ScheduledTarget();
            return t == DateTime.MinValue ? null : GuideLang.FormatCountdown(t - DateTime.Now);
        }

        // Próxima vez que el reloj marque la hora elegida (si ya pasó hoy, mañana)
        private DateTime SchedPickedTarget()
        {
            DateTime n = DateTime.Now;
            DateTime t = new DateTime(n.Year, n.Month, n.Day, schedHour, schedMinute, 0);
            if (t <= n) t = t.AddDays(1);
            return t;
        }

        private void OpenSchedule()
        {
            DateTime t = ScheduledTarget();
            schedActive = true;
            schedSel = 0;
            schedFocus = 0;
            if (t != DateTime.MinValue)
            {
                schedStage = 0;
                schedHour = t.Hour;
                schedMinute = t.Minute;
            }
            else
            {
                // Propuesta: dentro de una hora, redondeada a 5 minutos
                schedStage = 1;
                DateTime d = DateTime.Now.AddHours(1);
                int mm = ((d.Minute + 4) / 5) * 5;
                if (mm >= 60) { d = d.AddHours(1); mm = 0; }
                schedHour = d.Hour;
                schedMinute = mm;
            }
            Invalidate();
        }

        private void SchedClose(bool playBack)
        {
            schedActive = false;
            if (playBack) GuideSounds.Play(GuideSounds.Back);
            Invalidate();
        }

        private void SchedBack()
        {
            if (schedStage == 1 && ScheduledTarget() != DateTime.MinValue)
            {
                schedStage = 0;
                schedSel = 0;
                GuideSounds.Play(GuideSounds.Back);
                Invalidate();
            }
            else SchedClose(true);
        }

        // Arriba / abajo: cambia el valor del campo (arriba suma); en los botones vuelve a los minutos
        private void SchedUpDown(int dir)
        {
            if (schedStage == 0) { schedSel = 1 - schedSel; }
            else if (schedFocus == 0) schedHour = (schedHour + dir + 24) % 24;
            else if (schedFocus == 1) schedMinute = (schedMinute + dir + 60) % 60;
            else schedFocus = 1;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        // Izquierda / derecha: cambia de campo o de botón
        private void SchedLeftRight(int dir)
        {
            if (schedStage == 0) schedSel = 1 - schedSel;
            else schedFocus = (schedFocus + dir + 4) % 4;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        // LB / RB: salto grande (3 horas o 5 minutos)
        private void SchedBigStep(int dir)
        {
            if (schedStage != 1) return;
            if (schedFocus == 0) schedHour = (schedHour + 3 * dir + 24) % 24;
            else if (schedFocus == 1) schedMinute = (schedMinute + 5 * dir + 60) % 60;
            else return;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        private void SchedAccept()
        {
            Action<DateTime> handler = ScheduledShutdownChanged;
            if (schedStage == 0)
            {
                if (schedSel == 0)
                {
                    schedStage = 1;
                    schedFocus = 0;
                    GuideSounds.Play(GuideSounds.Select);
                    Invalidate();
                }
                else
                {
                    schedActive = false;
                    GuideSounds.Play(GuideSounds.Select);
                    Invalidate();
                    if (handler != null) handler(DateTime.MinValue);
                }
                return;
            }

            if (schedFocus == 0) { schedFocus = 1; GuideSounds.Play(GuideSounds.Change); Invalidate(); }
            else if (schedFocus == 1) { schedFocus = 3; GuideSounds.Play(GuideSounds.Change); Invalidate(); }
            else if (schedFocus == 2) SchedClose(true);
            else
            {
                DateTime target = SchedPickedTarget();
                schedActive = false;
                GuideSounds.Play(GuideSounds.Select);
                Invalidate();
                if (handler != null) handler(target);
            }
        }

        private void DrawDialogButton(Graphics g, StringFormat center, float bx, float by, float bw, float bh, float u, string text, bool sel, bool cancel)
        {
            Color color = cancel ? Color.FromArgb(210, 52, 62) : Color.FromArgb(52, 150, 56);
            using (GraphicsPath bp = TesterRenderer.RoundRect(bx, by, bw, bh, 6 * u))
            using (SolidBrush fb = new SolidBrush(sel ? color : Color.FromArgb(110, color)))
            {
                g.FillPath(fb, bp);
                if (sel)
                    using (Pen ring = new Pen(Color.White, 3 * u))
                    using (Pen outer = new Pen(color, 6 * u))
                    {
                        g.DrawPath(outer, bp);
                        g.DrawPath(ring, bp);
                    }
            }
            using (Font bf = new Font("Segoe UI Semibold", 20 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush tb = new SolidBrush(Color.White))
                g.DrawString(text, bf, tb, new RectangleF(bx, by, bw, bh), center);
        }

        private void DrawSchedule(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float u = Math.Max(0.8f, Math.Min(1.6f, ClientSize.Height / 1080f));

            using (SolidBrush dim = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, ClientSize.Width, ClientSize.Height);

            float w = Math.Min(ClientSize.Width - 80 * u, 620 * u);
            float h = (schedStage == 0 ? 280 : 372) * u;
            float x = (ClientSize.Width - w) / 2f;
            float y = (ClientSize.Height - h) / 2f - 10 * u;

            using (GraphicsPath path = TesterRenderer.RoundRect(x, y, w, h, 10 * u))
            using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(x, y, w, h),
                Color.FromArgb(250, 252, 255), Color.FromArgb(226, 234, 244), LinearGradientMode.Vertical))
                g.FillPath(bg, path);

            Color dark = Color.FromArgb(40, 50, 64);
            Color soft = Color.FromArgb(90, 104, 122);
            Color green = Color.FromArgb(52, 150, 56);

            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.Trimming = StringTrimming.EllipsisCharacter;

                // Título con el icono
                float iconSz = 34 * u;
                using (Font tFont = new Font("Segoe UI Semibold", 26 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush tBrush = new SolidBrush(dark))
                {
                    string title = GuideLang.T("a_schedshutdown");
                    SizeF ts = g.MeasureString(title, tFont);
                    float total = iconSz + 10 * u + ts.Width;
                    float tx = x + (w - Math.Min(total, w - 24 * u)) / 2f;
                    GuideIcons.Draw(g, GuideAction.ScheduledShutdown, tx, y + 18 * u + (46 * u - iconSz) / 2f, iconSz, dark);
                    g.DrawString(title, tFont, tBrush,
                        new RectangleF(tx + iconSz + 10 * u, y + 18 * u, w - 24 * u - iconSz - 10 * u - (tx - x), 46 * u), center);
                }

                float gap = 20 * u;
                float bw = (w - gap * 3) / 2f;
                float bh = 50 * u;
                float by = y + h - bh - 24 * u;

                if (schedStage == 0)
                {
                    DateTime t = ScheduledTarget();
                    if (t == DateTime.MinValue) { schedActive = false; return; }
                    string at = string.Format(GuideLang.T("s_scheduled_at"), t.ToString("HH:mm")) +
                        (t.Date > DateTime.Now.Date ? " (" + GuideLang.T("s_tomorrow") + ")" : "");
                    using (Font f1 = new Font("Segoe UI", 24 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush b1 = new SolidBrush(dark))
                        g.DrawString(at, f1, b1, new RectangleF(x + 16 * u, y + 80 * u, w - 32 * u, 40 * u), center);
                    using (Font f2 = new Font("Segoe UI Semibold", 30 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush b2 = new SolidBrush(green))
                        g.DrawString(string.Format(GuideLang.T("s_remaining"), GuideLang.FormatCountdown(t - DateTime.Now)),
                            f2, b2, new RectangleF(x + 16 * u, y + 124 * u, w - 32 * u, 46 * u), center);
                    DrawDialogButton(g, center, x + gap, by, bw, bh, u, GuideLang.T("s_edit"), schedSel == 0, false);
                    DrawDialogButton(g, center, x + gap * 2 + bw, by, bw, bh, u, GuideLang.T("s_cancelsched"), schedSel == 1, true);
                }
                else
                {
                    // Hora : minutos
                    float boxW = 116 * u, boxH = 96 * u, colonW = 36 * u;
                    float tx0 = x + (w - (boxW * 2 + colonW)) / 2f;
                    float ty0 = y + 96 * u;
                    string[] vals = { schedHour.ToString("00"), schedMinute.ToString("00") };
                    for (int i = 0; i < 2; i++)
                    {
                        float bx = tx0 + i * (boxW + colonW);
                        bool foc = schedFocus == i;
                        RectangleF box = new RectangleF(bx, ty0, boxW, boxH);
                        using (GraphicsPath bp = TesterRenderer.RoundRect(bx, ty0, boxW, boxH, 8 * u))
                        using (SolidBrush fb = new SolidBrush(foc ? green : Color.FromArgb(206, 218, 232)))
                            g.FillPath(fb, bp);
                        using (Font nf = new Font("Segoe UI Semibold", 66 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (SolidBrush nb = new SolidBrush(foc ? Color.White : dark))
                            g.DrawString(vals[i], nf, nb, box, center);
                        if (foc)
                        {
                            float cxm = bx + boxW / 2f, ah = 10 * u, aw = 16 * u;
                            using (SolidBrush ab = new SolidBrush(green))
                            {
                                g.FillPolygon(ab, new PointF[] { new PointF(cxm - aw, ty0 - 8 * u), new PointF(cxm + aw, ty0 - 8 * u), new PointF(cxm, ty0 - 8 * u - ah) });
                                g.FillPolygon(ab, new PointF[] { new PointF(cxm - aw, ty0 + boxH + 8 * u), new PointF(cxm + aw, ty0 + boxH + 8 * u), new PointF(cxm, ty0 + boxH + 8 * u + ah) });
                            }
                        }
                    }
                    using (Font cf = new Font("Segoe UI Semibold", 66 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush cb = new SolidBrush(dark))
                        g.DrawString(":", cf, cb, new RectangleF(tx0 + boxW, ty0 - 4 * u, colonW, boxH), center);

                    // Vista previa: cuánto falta para el apagado con la hora elegida
                    DateTime target = SchedPickedTarget();
                    string preview = string.Format(GuideLang.T("shutdown_in"), GuideLang.FormatDuration(target - DateTime.Now)) +
                        (target.Date > DateTime.Now.Date ? " (" + GuideLang.T("s_tomorrow") + ")" : "");
                    using (Font pf = new Font("Segoe UI", 20 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush pb = new SolidBrush(soft))
                        g.DrawString(preview, pf, pb, new RectangleF(x + 16 * u, ty0 + boxH + 34 * u, w - 32 * u, 32 * u), center);

                    DrawDialogButton(g, center, x + gap, by, bw, bh, u, GuideLang.T("c_cancel"), schedFocus == 2, true);
                    DrawDialogButton(g, center, x + gap * 2 + bw, by, bw, bh, u, GuideLang.T("c_confirm"), schedFocus == 3, false);
                }

                using (Font hf = new Font("Segoe UI", 16 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(220, 255, 255, 255)))
                    g.DrawString(GuideLang.T("s_hint"), hf, hb, new RectangleF(x, y + h + 12 * u, w, 26 * u), center);
            }
        }

        // Mismo fondo y borde que el tester de mando
        private static void DrawTesterPanel(Graphics g, float x, float y, float w, float h)
        {
            RectangleF r = new RectangleF(x, y, w, h);
            using (LinearGradientBrush bg = new LinearGradientBrush(r,
                Color.FromArgb(34, 40, 48), Color.FromArgb(20, 24, 30), LinearGradientMode.Vertical))
                g.FillRectangle(bg, r);
            using (Pen edge = new Pen(Color.FromArgb(120, 150, 160, 175), 1.5f))
                g.DrawRectangle(edge, x, y, w, h);
        }

        // ---------- Prueba de vibración ----------

        private void EnterRumble()
        {
            rumbleActive = true;
            rumbleTrigL = rumbleTrigR = 0;
            rumbleOutL = rumbleOutR = 0;
            rumbleSentOnce = false;
            rumblePulseEndMs = 0;
            rumbleClock.Restart();
            rumbleTimer.Start();
            Invalidate();
        }

        // Envía el estado de los motores al mando (solo si cambió, salvo que se fuerce)
        private void SendRumbleState(byte l, byte r, bool force)
        {
            if (!force && rumbleSentOnce && l == rumbleOutL && r == rumbleOutR) return;
            rumbleOutL = l;
            rumbleOutR = r;
            rumbleSentOnce = true;
            try
            {
                Action<byte, byte> sender = RumbleSender;
                if (sender != null) sender(l, r);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Rumble] " + ex.Message);
            }
        }

        private void OnRumbleTick(object sender, EventArgs e)
        {
            if (!rumbleActive) return;
            bool pulsing = rumbleClock.ElapsedMilliseconds < rumblePulseEndMs;
            byte l = pulsing ? (byte)255 : rumbleTrigL;
            byte r = pulsing ? (byte)255 : rumbleTrigR;
            // Los gatillos generan muchos valores distintos: se agrupan en pasos de 8 para no saturar el receptor
            if (!pulsing)
            {
                l = (byte)(l < 8 ? 0 : (l / 8) * 8);
                r = (byte)(r < 8 ? 0 : (r / 8) * 8);
            }
            if (!rumbleSentOnce || l != rumbleOutL || r != rumbleOutR)
            {
                SendRumbleState(l, r, false);
                Invalidate();
            }
            else if (pulsing)
            {
                Invalidate();
            }
            if (!pulsing) rumblePulseEndMs = 0;
        }

        private void StartRumblePulse()
        {
            rumblePulseEndMs = rumbleClock.ElapsedMilliseconds + RUMBLE_PULSE_MS;
            GuideSounds.Play(GuideSounds.Select);
        }

        // Para los motores y sale de la prueba (siempre envía 0,0)
        private void StopRumble()
        {
            if (!rumbleActive) return;
            rumbleActive = false;
            rumbleTimer.Stop();
            rumbleTrigL = rumbleTrigR = 0;
            SendRumbleState(0, 0, true);
        }

        private void ExitRumble()
        {
            StopRumble();
            GuideSounds.Play(GuideSounds.Back);
            Invalidate();
        }

        private void DrawRumble(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float u = Math.Max(0.8f, Math.Min(1.6f, ClientSize.Height / 1080f));

            using (SolidBrush dim = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, ClientSize.Width, ClientSize.Height);

            float w = Math.Min(ClientSize.Width - 80 * u, 640 * u);
            float h = 330 * u;
            float x = (ClientSize.Width - w) / 2f;
            float y = (ClientSize.Height - h) / 2f;

            DrawTesterPanel(g, x, y, w, h);

            using (StringFormat left = new StringFormat())
            using (StringFormat center = new StringFormat())
            {
                left.Alignment = StringAlignment.Near;
                left.LineAlignment = StringAlignment.Center;
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;

                using (Font tf = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush tb = new SolidBrush(Color.White))
                    g.DrawString(GuideLang.T("r_title"), tf, tb, new RectangleF(x + 18 * u, y + 10 * u, w - 36 * u, 32 * u), left);

                float barX = x + 28 * u;
                float barW = w - 56 * u;
                float barH = 26 * u;
                DrawMotorBar(g, u, left, barX, y + 82 * u, barW, barH, GuideLang.T("r_left"), rumbleOutL);
                DrawMotorBar(g, u, left, barX, y + 164 * u, barW, barH, GuideLang.T("r_right"), rumbleOutR);

                using (Font hf = new Font("Segoe UI", 16 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush hb = new SolidBrush(Color.White))
                    g.DrawString(GuideLang.T("r_hint"), hf, hb, new RectangleF(x, y + h + 9 * u, w, 26 * u), left);
            }
        }

        private void DrawMotorBar(Graphics g, float u, StringFormat fmt, float x, float y, float w, float h, string label, byte value)
        {
            using (Font lf = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush lb = new SolidBrush(Color.White))
                g.DrawString(label, lf, lb, new RectangleF(x, y - 30 * u, w - 80 * u, 26 * u), fmt);

            string pct = ((int)Math.Round(value * 100.0 / 255.0)).ToString() + " %";
            using (StringFormat right = new StringFormat())
            using (Font pf = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush pb = new SolidBrush(Color.White))
            {
                right.Alignment = StringAlignment.Far;
                right.LineAlignment = StringAlignment.Center;
                g.DrawString(pct, pf, pb, new RectangleF(x + w - 80 * u, y - 30 * u, 80 * u, 26 * u), right);
            }

            using (GraphicsPath track = TesterRenderer.RoundRect(x, y, w, h, 6 * u))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                g.FillPath(tb, track);

            float fillW = w * (value / 255f);
            if (fillW >= 1f)
            {
                using (GraphicsPath fillPath = TesterRenderer.RoundRect(x, y, Math.Max(fillW, 12 * u), h, 6 * u))
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(96, 210, 84)))
                    g.FillPath(fb, fillPath);
            }
        }

        // ---------- Confirmación ----------

        private static bool NeedsConfirm(GuideAction a)
        {
            switch (a)
            {
                case GuideAction.PowerOffController:
                case GuideAction.DisableController:
                case GuideAction.Shutdown:
                case GuideAction.Restart:
                case GuideAction.Sleep:
                case GuideAction.Lock:
                case GuideAction.CloseApp:
                    return true;
                default:
                    return false;
            }
        }

        private static string ConfirmKey(GuideAction a)
        {
            switch (a)
            {
                case GuideAction.PowerOffController: return "c_poweroff";
                case GuideAction.DisableController: return "c_disable";
                case GuideAction.Shutdown: return "c_shutdown";
                case GuideAction.Restart: return "c_restart";
                case GuideAction.Sleep: return "c_sleep";
                case GuideAction.Lock: return "c_lock";
                case GuideAction.CloseApp: return "c_closeapp";
                default: return "c_confirm";
            }
        }

        private void OpenConfirm(GuideAction action)
        {
            confirmAction = action;
            confirmSel = 0;          // empieza en "Cancelar" para evitar accidentes
            confirmActive = true;
            Invalidate();
        }

        private void ConfirmMove()
        {
            confirmSel = 1 - confirmSel;
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        private void ConfirmCancel()
        {
            confirmActive = false;
            GuideSounds.Play(GuideSounds.Back);
            Invalidate();
        }

        private void ConfirmAccept()
        {
            if (confirmSel == 0) { ConfirmCancel(); return; }
            confirmActive = false;
            GuideSounds.Play(GuideSounds.Select);
            Invalidate();
            Action<GuideAction> handler = ItemSelected;
            if (handler != null) handler(confirmAction);
        }

        private void DrawConfirm(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float u = Math.Max(0.8f, Math.Min(1.6f, ClientSize.Height / 1080f));

            using (SolidBrush dim = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, ClientSize.Width, ClientSize.Height);

            string question = GuideLang.T(ConfirmKey(confirmAction));
            string note = confirmAction == GuideAction.DisableController ? GuideLang.T("c_disable_note") : null;
            float w = Math.Min(ClientSize.Width - 80 * u, 560 * u);
            float h = (note == null ? 190 : 225) * u;
            float x = (ClientSize.Width - w) / 2f;
            float y = (ClientSize.Height - h) / 2f;

            DrawTesterPanel(g, x, y, w, h);

            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.Trimming = StringTrimming.EllipsisCharacter;

                float textTop = y + 20 * u;
                using (Font qFont = new Font("Segoe UI Semibold", 26 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush qBrush = new SolidBrush(Color.White))
                    g.DrawString(question, qFont, qBrush, new RectangleF(x + 16 * u, textTop, w - 32 * u, 50 * u), center);

                if (note != null)
                {
                    using (Font nFont = new Font("Segoe UI", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush nBrush = new SolidBrush(Color.FromArgb(170, 178, 190)))
                        g.DrawString(note, nFont, nBrush, new RectangleF(x + 16 * u, textTop + 50 * u, w - 32 * u, 30 * u), center);
                }

                float gap = 20 * u;
                float bw = (w - gap * 3) / 2f;
                float bh = 50 * u;
                float by = y + h - bh - 24 * u;
                string[] labels = { GuideLang.T("c_cancel"), GuideLang.T("c_confirm") };
                for (int i = 0; i < 2; i++)
                {
                    float bx = x + gap + i * (bw + gap);
                    DrawDialogButton(g, center, bx, by, bw, bh, u, labels[i], confirmSel == i, i == 0);
                }
            }
        }

        private void EnterTester()
        {
            commandsView = false;
            testerActive = true;
            testerBHeld = false;
            ResetTesterSettings();
            if (ChatpadProvider != null)
            {
                try { chatpadCache = ChatpadProvider() ?? chatpadCache; } catch (Exception) { }
            }
            Invalidate();
        }

        private void ExitTester()
        {
            testerActive = false;
            testerBHeld = false;
            GuideSounds.Play(GuideSounds.Back);
            Invalidate();
        }

        // ---------- Entrada del mando ----------

        public void HandlePadInput(PadSnapshot s)
        {
            PadSnapshot p = prevPad ?? s; // el primer paquete no genera "flancos"
            prevPad = s;
            lastPad = s;
            if (closing) return;

            if (testerActive)
            {
                if (!commandsView) TesterPadInput(s, p);
                else if (s.B && !p.B) ExitTester();
                else if (s.LB && !p.LB) ScrollCommands(-cmdPage * 0.9f);
                else if (s.RB && !p.RB) ScrollCommands(cmdPage * 0.9f);
                return;
            }

            if (rumbleActive)
            {
                rumbleTrigL = s.LT;
                rumbleTrigR = s.RT;
                if (s.B && !p.B) ExitRumble();
                else if (s.Guide && !p.Guide) BeginClose(true);
                else if (s.A && !p.A) StartRumblePulse();
                return;
            }

            if (schedActive)
            {
                if (s.B && !p.B) SchedBack();
                else if (s.Guide && !p.Guide) BeginClose(true);
                else if (s.Up && !p.Up) SchedUpDown(1);
                else if (s.Down && !p.Down) SchedUpDown(-1);
                else if (s.Left && !p.Left) SchedLeftRight(-1);
                else if (s.Right && !p.Right) SchedLeftRight(1);
                else if (s.RB && !p.RB) SchedBigStep(1);
                else if (s.LB && !p.LB) SchedBigStep(-1);
                else if (s.A && !p.A) SchedAccept();
                return;
            }

            if (confirmActive)
            {
                if (s.B && !p.B) ConfirmCancel();
                else if (s.Guide && !p.Guide) BeginClose(true);
                else if ((s.Left && !p.Left) || (s.Right && !p.Right) || (s.Up && !p.Up) || (s.Down && !p.Down)
                    || (s.LB && !p.LB) || (s.RB && !p.RB)) ConfirmMove();
                else if (s.A && !p.A) ConfirmAccept();
                return;
            }

            if (s.B && !p.B)
            {
                if (settingsPage) { ExitSettingsPage(); return; }
                GuideSounds.Play(GuideSounds.Back);
                BeginClose(true);
                return;
            }
            if (s.Guide && !p.Guide)
            {
                BeginClose(true);
                return;
            }
            if (s.Up && !p.Up) MoveSelection(-1);
            else if (s.Down && !p.Down) MoveSelection(1);
            else if ((s.Left && !p.Left) || (s.LB && !p.LB)) ChangeCategory(-1);
            else if ((s.Right && !p.Right) || (s.RB && !p.RB)) ChangeCategory(1);
            else if (s.A && !p.A) Activate();
            else if (s.X && !p.X) AdjustSelected(-1);
            else if (s.Y && !p.Y) AdjustSelected(0);
        }

        // Cierra el menú con animación. playSound = false cuando ya sonó otro efecto
        // (p. ej. al elegir una opción con A).
        public void BeginClose(bool playSound)
        {
            if (closing || IsDisposed) return;
            StopRumble();   // los motores se paran antes de que la ventana suelte el control del mando
            if (playSound) GuideSounds.Play(GuideSounds.Close);
            if (!closeFired)
            {
                closeFired = true;
                Action handler = MenuClosed; // libera el control del mando enseguida
                if (handler != null) handler();
            }
            closeStartOpacity = (float)Opacity;
            closeStartMs = animClock.ElapsedMilliseconds;
            closing = true;
            if (!animTimer.Enabled) { animClock.Start(); animTimer.Start(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (closing) { e.Handled = true; return; }

            if (testerActive)
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Back) { ExitTester(); e.Handled = true; }
                else if (commandsView)
                {
                    switch (e.KeyCode)
                    {
                        case Keys.Up: ScrollCommands(-cmdPage * 0.1f); e.Handled = true; break;
                        case Keys.Down: ScrollCommands(cmdPage * 0.1f); e.Handled = true; break;
                        case Keys.PageUp: ScrollCommands(-cmdPage * 0.9f); e.Handled = true; break;
                        case Keys.PageDown: ScrollCommands(cmdPage * 0.9f); e.Handled = true; break;
                        case Keys.Home: SetCommandScroll(0f); e.Handled = true; break;
                        case Keys.End: SetCommandScroll(cmdMaxScroll); e.Handled = true; break;
                    }
                }
                return;
            }
            if (rumbleActive)
            {
                switch (e.KeyCode)
                {
                    case Keys.Enter:
                    case Keys.Space: StartRumblePulse(); e.Handled = true; break;
                    case Keys.Escape:
                    case Keys.Back: ExitRumble(); e.Handled = true; break;
                }
                return;
            }
            if (schedActive)
            {
                switch (e.KeyCode)
                {
                    case Keys.Up: SchedUpDown(1); e.Handled = true; break;
                    case Keys.Down: SchedUpDown(-1); e.Handled = true; break;
                    case Keys.Left: SchedLeftRight(-1); e.Handled = true; break;
                    case Keys.Right: SchedLeftRight(1); e.Handled = true; break;
                    case Keys.PageUp: SchedBigStep(1); e.Handled = true; break;
                    case Keys.PageDown: SchedBigStep(-1); e.Handled = true; break;
                    case Keys.Enter: SchedAccept(); e.Handled = true; break;
                    case Keys.Escape:
                    case Keys.Back: SchedBack(); e.Handled = true; break;
                }
                return;
            }
            if (confirmActive)
            {
                switch (e.KeyCode)
                {
                    case Keys.Left:
                    case Keys.Right:
                    case Keys.Up:
                    case Keys.Down: ConfirmMove(); e.Handled = true; break;
                    case Keys.Enter: ConfirmAccept(); e.Handled = true; break;
                    case Keys.Escape:
                    case Keys.Back: ConfirmCancel(); e.Handled = true; break;
                }
                return;
            }
            switch (e.KeyCode)
            {
                case Keys.Up: MoveSelection(-1); e.Handled = true; break;
                case Keys.Down: MoveSelection(1); e.Handled = true; break;
                case Keys.Left: ChangeCategory(-1); e.Handled = true; break;
                case Keys.Right: ChangeCategory(1); e.Handled = true; break;
                case Keys.Enter: Activate(); e.Handled = true; break;
                case Keys.Delete: AdjustSelected(-1); e.Handled = true; break;
                case Keys.End: AdjustSelected(0); e.Handled = true; break;
                case Keys.Escape:
                case Keys.Back:
                    if (settingsPage) { ExitSettingsPage(); e.Handled = true; break; }
                    GuideSounds.Play(GuideSounds.Back);
                    BeginClose(true); e.Handled = true; break;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            GuideRenderer.Draw(e.Graphics, ClientSize, BuildModel(), anim, "Xbox Guide",
                GuideLang.T("h_select"), GuideLang.T("h_back"), GuideLang.T("h_category"),
                GuideLang.T("h_holdb"), GuideLang.T("t_chatpad_on"), GuideLang.T("t_chatpad_off"), GuideLang.T("t_ctrl_off"));
            if (commandsView && !closing)
                DrawCommands(e.Graphics);
            else if (testerActive && !closing)
                DrawTesterSettings(e.Graphics);
            if (rumbleActive && !closing)
                DrawRumble(e.Graphics);
            if (confirmActive && !closing)
                DrawConfirm(e.Graphics);
            if (schedActive && !closing)
                DrawSchedule(e.Graphics);
        }
    }
}
