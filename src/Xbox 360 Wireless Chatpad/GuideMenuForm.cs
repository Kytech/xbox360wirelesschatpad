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
            { "cat_config",     new[] { "Configuraciones", "Settings" } },

            { "a_tester",       new[] { "Tester de mando", "Controller tester" } },
            { "a_rumble",       new[] { "Prueba de vibración", "Vibration test" } },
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
            { "a_padsettings",  new[] { "Configuraciones del mando", "Controller settings" } },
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
            { "t_chatpad_off",  new[] { "Chatpad no detectado", "Chatpad not detected" } }
        };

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
        Tester, RumbleTest, PowerOffController, DisableController, OpenProgram,
        Shutdown, Restart, Sleep, Lock,
        Language, ControllerSettings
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
        public Func<int, int, string> Legend; // (código de tecla, capa 0=normal 1=verde 2=naranja) -> texto
        public float HoldProgress;            // 0..1 mientras se mantiene B para salir
    }

    internal sealed class GuideModel
    {
        public string[] CategoryNames;
        public int Category;
        public string[] ItemTexts;
        public string[] ItemValues;   // texto a la derecha de la fila (puede ser null)
        public int Selected;
        public bool[] Connected = new bool[4];
        public int[] Battery = new int[] { -1, -1, -1, -1 };
        public string TimeText = "";
        public float CatSlide;        // desplazamiento horizontal al cambiar de categoría (-1..1)
        public float CatAlpha = 1f;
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

            g.Restore(state);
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

        private static Color LerpColor(Color a, Color b, float t)
        {
            return Color.FromArgb((int)Lerp(a.R, b.R, t), (int)Lerp(a.G, b.G, t), (int)Lerp(a.B, b.B, t));
        }

        public static void Draw(Graphics g, Size client, GuideModel m, GuideAnim a, string title,
            string hintSelect, string hintBack, string hintCategory, string hintHoldB, string chatpadOn, string chatpadOff)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // u = factor de escala según la altura de pantalla (1.0 a 1080p)
            float u = Math.Max(0.8f, Math.Min(1.6f, client.Height / 1080f));
            float rowH = (float)Math.Round(50 * u);
            float pad = (float)Math.Round(6 * u);
            float menuW = Math.Min(client.Width - 140 * u, 640 * u);
            float menuH = rowH * 6 + pad * 2;
            float tabW = 34 * u, stripW = 30 * u;
            float testW = Math.Min(client.Width - 40, 980 * u);
            float testH = Math.Min(client.Height - 130 * u, 680 * u);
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
            int panelAlpha = (int)(255 * (0.35f + 0.65f * gr));
            Color top = LerpColor(Color.FromArgb(250, 252, 255), Color.FromArgb(34, 40, 48), mixE);
            Color bottom = LerpColor(Color.FromArgb(226, 234, 244), Color.FromArgb(20, 24, 30), mixE);
            using (LinearGradientBrush bg = new LinearGradientBrush(pr,
                Color.FromArgb(panelAlpha, top), Color.FromArgb(panelAlpha, bottom), LinearGradientMode.Vertical))
                g.FillRectangle(bg, pr);
            if (mixE > 0.01f)
                using (Pen edge = new Pen(WithAlpha(Color.FromArgb(120, 150, 160, 175), mixE * Clamp01(a.Content)), 1.5f))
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
                    DrawControllerCluster(g, right - sz.Width - 16 * u, y0 - 38 * u, u, ha, m.Connected, m.Battery);
                }
            }

            float ca = Clamp01(a.Content);
            float menuA = ca * (1f - Clamp01(mix * 2f));
            float testA = ca * Clamp01(mix * 2f - 1f);

            // --- Pestañas laterales (categoría anterior / siguiente) y franja con la categoría actual ---
            if (menuA > 0f && m.CategoryNames != null && m.CategoryNames.Length > 0)
            {
                int n = m.CategoryNames.Length;
                float tw = tabW * menuA;
                DrawTab(g, new RectangleF(x0 - tw, y0, tw, panelH), m.CategoryNames[(m.Category + n - 1) % n], 270f, menuA, u);
                DrawTab(g, new RectangleF(x0 + panelW, y0, tw, panelH), m.CategoryNames[(m.Category + 1) % n], 90f, menuA, u);

                RectangleF strip = new RectangleF(x0, y0, stripW, panelH);
                using (SolidBrush sb = new SolidBrush(WithAlpha(Color.FromArgb(206, 218, 232), menuA)))
                    g.FillRectangle(sb, strip);
                DrawRotated(g, m.CategoryNames[m.Category], strip, 270f, WithAlpha(Color.FromArgb(78, 100, 128), menuA), 15 * u);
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
                        using (Pen line = new Pen(WithAlpha(Color.FromArgb(190, 202, 218), ra)))
                            g.DrawLine(line, row.Left, row.Bottom - 1, row.Right, row.Bottom - 1);
                    }
                    Color txtCol = sel ? Color.White : Color.FromArgb(62, 72, 86);
                    using (Font font = new Font("Segoe UI", rowH * 0.36f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush text = new SolidBrush(WithAlpha(txtCol, ra)))
                    using (StringFormat mid = new StringFormat())
                    {
                        mid.LineAlignment = StringAlignment.Center;
                        mid.FormatFlags = StringFormatFlags.NoWrap;
                        mid.Trimming = StringTrimming.EllipsisCharacter;
                        g.DrawString(m.ItemTexts[i], font, text,
                            new RectangleF(row.X + 14 * u, row.Y, row.Width - 28 * u, row.Height), mid);
                        if (m.ItemValues != null && i < m.ItemValues.Length && !string.IsNullOrEmpty(m.ItemValues[i]))
                        {
                            mid.Alignment = StringAlignment.Far;
                            g.DrawString(m.ItemValues[i], font, text,
                                new RectangleF(row.X + 14 * u, row.Y, row.Width - 28 * u, row.Height), mid);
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

                bool present = m.Tester.Chatpad != null && m.Tester.Chatpad.Present;
                string status = present ? chatpadOn : chatpadOff;
                using (Font f = new Font("Segoe UI", 13 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush b = new SolidBrush(WithAlpha(present ? Color.FromArgb(120, 232, 120) : Color.FromArgb(190, 196, 204), testA)))
                {
                    SizeF sz = g.MeasureString(status, f);
                    g.DrawString(status, f, b, x0 + panelW - sz.Width - 18 * u, y0 + 14 * u);
                    g.FillEllipse(b, x0 + panelW - sz.Width - 18 * u - 14 * u, y0 + 14 * u + sz.Height / 2f - 4 * u, 8 * u, 8 * u);
                }

                RectangleF area = new RectangleF(x0 + 16 * u, y0 + 48 * u, panelW - 32 * u, panelH - 48 * u - 34 * u);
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
            bool[] connected, int[] battery)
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
                        DrawBattery(g, cx, cy, battery[i], u, alpha);
                    else
                        DrawXboxLogo(g, cx, cy, 16f * u, (int)(170 * alpha));
                    g.DrawString("P" + (i + 1), label, labelBrush,
                        new RectangleF(slotLeft, top + iconH + 1 * u, slotW, 14 * u), center);
                }
            }
        }

        // Batería horizontal estilo Windows: pezón a la izquierda y relleno desde la derecha.
        // level: -1 = desconocido, 0 = vacía, 1 = baja, 2 = media, 3 = llena
        public static void DrawBattery(Graphics g, float cx, float cy, int level, float u, float alpha)
        {
            float w = 24f * u, h = 12f * u;
            float left = cx - w / 2f + 1.5f * u, top = cy - h / 2f;
            Color white = WithAlpha(Color.White, alpha);

            using (Pen outline = new Pen(white, 1.6f * u))
            using (SolidBrush fill = new SolidBrush(white))
            using (GraphicsPath body = RoundedRect(left, top, w, h, 2.5f * u))
            {
                g.DrawPath(outline, body);
                g.FillRectangle(fill, left - 3f * u, cy - 2.5f * u, 2.2f * u, 5f * u);

                float frac;
                switch (level)
                {
                    case 0: frac = 0.12f; break;
                    case 1: frac = 0.32f; break;
                    case 2: frac = 0.60f; break;
                    case 3: frac = 1.00f; break;
                    default: frac = 0f; break;
                }
                if (frac > 0f)
                {
                    float mm = 2.2f * u;
                    float innerW = w - 2 * mm;
                    float fw = innerW * frac;
                    g.FillRectangle(fill, left + mm + (innerW - fw), top + mm, fw, h - 2 * mm);
                }
            }
        }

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
    internal sealed class GuideMenuForm : Form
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
        private static readonly string[] CategoryKeys = { "cat_controller", "cat_system", "cat_config" };
        private static readonly GuideAction[][] Catalog = new GuideAction[][]
        {
            new GuideAction[] { GuideAction.Tester, GuideAction.RumbleTest, GuideAction.PowerOffController, GuideAction.DisableController, GuideAction.OpenProgram },
            new GuideAction[] { GuideAction.Shutdown, GuideAction.Restart, GuideAction.Sleep, GuideAction.Lock },
            new GuideAction[] { GuideAction.Language, GuideAction.ControllerSettings }
        };

        private static string ActionKey(GuideAction a)
        {
            switch (a)
            {
                case GuideAction.Tester: return "a_tester";
                case GuideAction.RumbleTest: return "a_rumble";
                case GuideAction.PowerOffController: return "a_poweroff";
                case GuideAction.DisableController: return "a_disable";
                case GuideAction.OpenProgram: return "a_program";
                case GuideAction.Shutdown: return "a_shutdown";
                case GuideAction.Restart: return "a_restart";
                case GuideAction.Sleep: return "a_sleep";
                case GuideAction.Lock: return "a_lock";
                case GuideAction.Language: return "a_language";
                default: return "a_padsettings";
            }
        }

        private readonly bool[] connected = new bool[4];
        private readonly int[] battery = new int[4];
        private int category;
        private readonly int[] selectedPerCategory = new int[3];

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
        public event Action MenuClosed;
        public Func<ChatpadSnapshot> ChatpadProvider;
        public Func<int, int, string> LegendProvider;

        public GuideMenuForm(int source, bool[] states, int[] levels)
        {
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
            clockTimer.Interval = 1000;
            clockTimer.Tick += delegate { Invalidate(); };
            rumbleTimer.Interval = 40;
            rumbleTimer.Tick += OnRumbleTick;
        }

        public bool IsClosing { get { return closing; } }

        public void UpdateControllers(bool[] states, int[] levels)
        {
            for (int i = 0; i < 4; i++)
            {
                connected[i] = states != null && states.Length > i && states[i];
                battery[i] = levels != null && levels.Length > i ? levels[i] : -1;
            }
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            GuideSounds.Play(GuideSounds.Open);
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
            GuideAction[] items = CurrentItems;
            m.ItemTexts = new string[items.Length];
            m.ItemValues = new string[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                m.ItemTexts[i] = GuideLang.T(ActionKey(items[i]));
                if (items[i] == GuideAction.Language) m.ItemValues[i] = GuideLang.T("lang_name");
            }
            m.Selected = selectedPerCategory[category];
            Array.Copy(connected, m.Connected, 4);
            Array.Copy(battery, m.Battery, 4);
            m.TimeText = DateTime.Now.ToShortTimeString();
            m.CatSlide = catSlide;
            m.CatAlpha = catAlpha;
            m.ViewMix = viewMix;
            m.TesterTitle = GuideLang.T("t_title");
            m.Tester.Pad = lastPad;
            m.Tester.Chatpad = chatpadCache;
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

        private void ChangeCategory(int direction)
        {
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
                case GuideAction.Language:
                    GuideLang.Toggle();
                    Invalidate();
                    break;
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

            using (GraphicsPath path = TesterRenderer.RoundRect(x, y, w, h, 10 * u))
            using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(x, y, w, h),
                Color.FromArgb(250, 252, 255), Color.FromArgb(226, 234, 244), LinearGradientMode.Vertical))
                g.FillPath(bg, path);

            using (StringFormat left = new StringFormat())
            using (StringFormat center = new StringFormat())
            {
                left.Alignment = StringAlignment.Near;
                left.LineAlignment = StringAlignment.Center;
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;

                using (Font tf = new Font("Segoe UI Semibold", 26 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(40, 50, 64)))
                    g.DrawString(GuideLang.T("r_title"), tf, tb, new RectangleF(x + 24 * u, y + 16 * u, w - 48 * u, 48 * u), center);

                float barX = x + 28 * u;
                float barW = w - 56 * u;
                float barH = 26 * u;
                DrawMotorBar(g, u, left, barX, y + 82 * u, barW, barH, GuideLang.T("r_left"), rumbleOutL);
                DrawMotorBar(g, u, left, barX, y + 164 * u, barW, barH, GuideLang.T("r_right"), rumbleOutR);

                using (Font hf = new Font("Segoe UI", 16 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(90, 104, 122)))
                    g.DrawString(GuideLang.T("r_hint"), hf, hb, new RectangleF(x + 16 * u, y + h - 62 * u, w - 32 * u, 40 * u), center);
            }
        }

        private void DrawMotorBar(Graphics g, float u, StringFormat fmt, float x, float y, float w, float h, string label, byte value)
        {
            using (Font lf = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush lb = new SolidBrush(Color.FromArgb(60, 72, 90)))
                g.DrawString(label, lf, lb, new RectangleF(x, y - 30 * u, w - 80 * u, 26 * u), fmt);

            string pct = ((int)Math.Round(value * 100.0 / 255.0)).ToString() + " %";
            using (StringFormat right = new StringFormat())
            using (Font pf = new Font("Segoe UI Semibold", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush pb = new SolidBrush(Color.FromArgb(60, 72, 90)))
            {
                right.Alignment = StringAlignment.Far;
                right.LineAlignment = StringAlignment.Center;
                g.DrawString(pct, pf, pb, new RectangleF(x + w - 80 * u, y - 30 * u, 80 * u, 26 * u), right);
            }

            using (GraphicsPath track = TesterRenderer.RoundRect(x, y, w, h, 6 * u))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(206, 218, 232)))
                g.FillPath(tb, track);

            float fillW = w * (value / 255f);
            if (fillW >= 1f)
            {
                using (GraphicsPath fillPath = TesterRenderer.RoundRect(x, y, Math.Max(fillW, 12 * u), h, 6 * u))
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(52, 150, 56)))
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

            using (GraphicsPath path = TesterRenderer.RoundRect(x, y, w, h, 10 * u))
            using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(x, y, w, h),
                Color.FromArgb(250, 252, 255), Color.FromArgb(226, 234, 244), LinearGradientMode.Vertical))
                g.FillPath(bg, path);

            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.Trimming = StringTrimming.EllipsisCharacter;

                float textTop = y + 20 * u;
                using (Font qFont = new Font("Segoe UI Semibold", 26 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush qBrush = new SolidBrush(Color.FromArgb(40, 50, 64)))
                    g.DrawString(question, qFont, qBrush, new RectangleF(x + 16 * u, textTop, w - 32 * u, 50 * u), center);

                if (note != null)
                {
                    using (Font nFont = new Font("Segoe UI", 17 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush nBrush = new SolidBrush(Color.FromArgb(90, 104, 122)))
                        g.DrawString(note, nFont, nBrush, new RectangleF(x + 16 * u, textTop + 50 * u, w - 32 * u, 30 * u), center);
                }

                float gap = 20 * u;
                float bw = (w - gap * 3) / 2f;
                float bh = 50 * u;
                float by = y + h - bh - 24 * u;
                string[] labels = { GuideLang.T("c_cancel"), GuideLang.T("c_confirm") };
                for (int i = 0; i < 2; i++)
                {
                    bool sel = confirmSel == i;
                    float bx = x + gap + i * (bw + gap);
                    Color fill = sel ? Color.FromArgb(52, 150, 56) : Color.FromArgb(206, 218, 232);
                    Color txt = sel ? Color.White : Color.FromArgb(78, 100, 128);
                    using (GraphicsPath bp = TesterRenderer.RoundRect(bx, by, bw, bh, 6 * u))
                    using (SolidBrush fb = new SolidBrush(fill))
                        g.FillPath(fb, bp);
                    using (Font bf = new Font("Segoe UI Semibold", 20 * u, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush tb = new SolidBrush(txt))
                        g.DrawString(labels[i], bf, tb, new RectangleF(bx, by, bw, bh), center);
                }
            }
        }

        private void EnterTester()
        {
            testerActive = true;
            testerBHeld = false;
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
                // En el tester todos los botones se prueban; se sale manteniendo B 1 segundo
                if (s.B && !p.B) { testerBHeld = true; testerBStartMs = animClock.ElapsedMilliseconds; }
                else if (!s.B) testerBHeld = false;
                Invalidate();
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
                case Keys.Escape:
                case Keys.Back:
                    GuideSounds.Play(GuideSounds.Back);
                    BeginClose(true); e.Handled = true; break;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            GuideRenderer.Draw(e.Graphics, ClientSize, BuildModel(), anim, "Xbox Guide",
                GuideLang.T("h_select"), GuideLang.T("h_back"), GuideLang.T("h_category"),
                GuideLang.T("h_holdb"), GuideLang.T("t_chatpad_on"), GuideLang.T("t_chatpad_off"));
            if (rumbleActive && !closing)
                DrawRumble(e.Graphics);
            if (confirmActive && !closing)
                DrawConfirm(e.Graphics);
        }
    }
}
