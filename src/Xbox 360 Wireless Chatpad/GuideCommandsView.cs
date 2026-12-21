using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    partial class GuideMenuForm
    {
        private bool commandsView;   // la vista ampliada muestra la lista de comandos en vez del tester
        private bool gameBarOn;

        private void EnterCommands()
        {
            gameBarOn = WindowsCommands.GameBarRunning();
            commandsView = true;
            testerActive = true;     // reutiliza la animación del tester
            testerBHeld = false;
            editActive = false; startHeld = false; dragRow = -1;
            hits.Clear();
            cmdScroll = 0f; cmdDragging = false;
            Invalidate();
        }

        // Fila: { teclas separadas por espacio, español, inglés, "bar" si necesita Game Bar / "pc" si solo funciona en modo PC }
        // Título de sección: { null, español, inglés }
        // Teclas: ~xx condición junto al icono, k:X letra del chatpad, n:4 número, LS / RS stick, :click pulsar, D:xx cruceta, / "o"
        private static string[] Sec(string es, string en) { return new[] { null, es, en }; }
        private static string[] Row(string keys, string es, string en) { return new[] { keys, es, en }; }
        private static string[] Bar(string keys, string es, string en) { return new[] { keys, es, en, "bar" }; }
        private static string[] Pc(string keys, string es, string en) { return new[] { keys, es, en, "pc" }; }

        // Mismo orden que la lista de referencia: principales, modo ratón, atajos con Guide y Chatpad.
        // Las filas Bar(...) llevan el icono pequeño de Game Bar a la izquierda y las Pc(...) el del modo PC.
        private static readonly string[][] Rows = {
            Sec("Comandos principales", "Main commands"),
            Bar("Guide ~tap", "Abrir Xbox Game Bar", "Open Xbox Game Bar"),
            Row("Guide ~2s", "Abrir Xbox Guide", "Open Xbox Guide"),
            Row("Back Start ~15s", "Alternar modo ratón / juego", "Toggle mouse / game mode"),

            Sec("Modo ratón (PC)", "Mouse mode (PC)"),
            Pc("A", "Clic izquierdo", "Left click"),
            Pc("B", "Clic derecho", "Right click"),
            Pc("X", "Retroceso", "Backspace"),
            Pc("Y", "Escape", "Escape"),
            Pc("LS", "Mover puntero", "Move cursor"),
            Pc("LS:click", "Clic izquierdo", "Left click"),
            Pc("RS:click", "Tab", "Tab"),
            Pc("RS:ud", "Desplazamiento arriba / abajo", "Scroll up / down"),
            Pc("Start", "Enter", "Enter"),
            Pc("D:all", "Flechas del teclado", "Keyboard arrow keys"),
            Pc("LT ~hold", "Acelerar puntero y desplazamiento", "Faster cursor and scrolling"),
            Pc("LB ~ctrl ~hold", "Ctrl", "Ctrl"),
            Pc("RB ~alt ~hold", "Alt", "Alt"),
            Pc("RT", "Alt + Tab", "Alt + Tab"),
            Pc("RB ~alt RS:click", "Alt + Tab", "Alt + Tab"),
            Pc("RB ~alt D:all", "Navegar por menús", "Navigate menus"),
            Pc("RT ~hold", "Mantiene Alt mientras se pulsa", "Keeps Alt held while pulled"),
            Pc("LB ~ctrl A", "Ctrl + clic izquierdo", "Ctrl + left click"),
            Pc("RB ~alt A", "Alt + clic izquierdo", "Alt + left click"),

            Sec("Atajos con Guide", "Guide shortcuts"),
            Bar("Guide A", "Captura de pantalla", "Screenshot"),
            Bar("Guide B", "Iniciar / detener grabación", "Start / stop recording"),
            Row("Guide X", "Silenciar micrófono", "Mute microphone"),
            Bar("Guide Y", "Guardar últimos 30 s", "Save last 30 s"),
            Row("Guide LB", "Abrir overlay de Steam", "Open Steam overlay"),
            Row("Guide RB", "Cambiar de ventana (Alt + Tab)", "Switch window (Alt + Tab)"),
            Row("Guide D:ud", "Subir / bajar volumen", "Volume up / down"),
            Row("Guide D:lr", "Canción anterior / siguiente", "Previous / next track"),

            Sec("Chatpad – Atajos con LB (Ctrl)", "Chatpad – LB shortcuts (Ctrl)"),
            Pc("LB ~ctrl k:A", "Seleccionar todo", "Select all"),
            Pc("LB ~ctrl k:C", "Copiar", "Copy"),
            Pc("LB ~ctrl k:V", "Pegar", "Paste"),
            Pc("LB ~ctrl k:X", "Cortar", "Cut"),
            Pc("LB ~ctrl k:Y", "Rehacer", "Redo"),
            Pc("LB ~ctrl k:Z", "Deshacer", "Undo"),
            Pc("LB ~ctrl k:F", "Buscar", "Find"),
            Pc("LB ~ctrl k:P", "Imprimir", "Print"),
            Pc("LB ~ctrl k:S", "Guardar", "Save"),
            Pc("LB ~ctrl k:T", "Nueva pestaña", "New tab"),
            Pc("LB ~ctrl k:W", "Cerrar pestaña", "Close tab"),
            Pc("LB ~ctrl Shift k:T", "Reabrir pestaña cerrada", "Reopen closed tab"),
            Pc("LB ~ctrl RS:ud", "Zoom + / −", "Zoom in / out"),

            Sec("Chatpad – Atajos con RB (Alt)", "Chatpad – RB shortcuts (Alt)"),
            Pc("RB ~alt Enter", "Alt + Enter", "Alt + Enter"),
            Pc("RB ~alt Space", "Alt + Espacio", "Alt + Space"),
            Pc("RB ~alt Green n:4", "Alt + F4", "Alt + F4"),

            Sec("Chatpad – Tecla Orange", "Chatpad – Orange key"),
            Row("Orange n:1", "Insertar", "Insert"),
            Row("Orange n:2", "Inicio", "Home"),
            Row("Orange n:3", "Re Pág", "Page Up"),
            Row("Orange n:4", "Suprimir", "Delete"),
            Row("Orange n:5", "Fin", "End"),
            Row("Orange n:6", "Av Pág", "Page Down"),
            Row("Orange n:7", "Imprimir pantalla", "Print Screen"),
            Row("Orange n:8", "Pausa / Inter", "Pause / Break"),
            Row("Orange n:9", "F11", "F11"),
            Row("Orange n:0", "F12", "F12"),

            Sec("Chatpad – Tecla Green", "Chatpad – Green key"),
            Row("Green n:1", "F1", "F1"), Row("Green n:2", "F2", "F2"), Row("Green n:3", "F3", "F3"),
            Row("Green n:4", "F4", "F4"), Row("Green n:5", "F5", "F5"), Row("Green n:6", "F6", "F6"),
            Row("Green n:7", "F7", "F7"), Row("Green n:8", "F8", "F8"), Row("Green n:9", "F9", "F9"),
            Row("Green n:0", "F10", "F10"),

            Sec("Chatpad – Escritura", "Chatpad – Typing"),
            Row("Shift k:A – k:Z", "Mayúsculas", "Capital letters"),
            Row("Orange Shift", "Activar / desactivar Bloq Mayús", "Toggle Caps Lock"),
            Row("People", "Tecla Windows: Inicio y atajos Win + …", "Windows key: Start and Win + shortcuts"),

            Sec("Chatpad – Tecla Windows (People)", "Chatpad – Windows key (People)"),
            Row("People k:E", "Explorador de archivos", "File Explorer"),
            Row("People k:D", "Mostrar escritorio", "Show desktop"),
            Row("People k:R", "Ejecutar", "Run"),
            Row("People k:L", "Bloquear sesión", "Lock"),
            Row("People k:I", "Configuración de Windows", "Windows Settings"),
            Row("People k:A", "Configuración rápida", "Quick settings"),
            Row("People k:S", "Búsqueda de Windows", "Windows search"),
            Row("People k:V", "Historial del portapapeles", "Clipboard history"),
            Row("People k:M", "Minimizar todas las ventanas", "Minimize all windows"),
            Row("People k:.", "Selector de emojis", "Emoji picker"),
            Row("People Shift k:S", "Recorte de pantalla", "Snipping tool"),
            Row("People n:1 – n:9", "Abrir / cambiar a la app n.º de la barra de tareas", "Open / switch to taskbar app no."),
            Row("People Left / Right", "Ajustar ventana a la izquierda / derecha", "Snap window left / right"),
            Row("People Space", "Cambiar idioma del teclado", "Switch keyboard language") };

        // ---------- Desplazamiento ----------

        private float cmdScroll, cmdMaxScroll, cmdPage, cmdDragOffset;
        private bool cmdDragging;
        private RectangleF cmdTrack, cmdThumb;

        private void ScrollCommands(float delta)
        {
            SetCommandScroll(cmdScroll + delta);
        }

        private void SetCommandScroll(float value)
        {
            float v = Math.Max(0f, Math.Min(cmdMaxScroll, value));
            if (v == cmdScroll) return;
            cmdScroll = v;
            Invalidate();
        }

        // Cruceta o sticks mantenidos: desplazamiento continuo
        private void TickCommands(long dtMs)
        {
            if (lastPad == null) return;
            float dir = 0f;
            if (lastPad.Up) dir = -1f;
            else if (lastPad.Down) dir = 1f;
            else
            {
                int y = Math.Abs((int)lastPad.LY) > Math.Abs((int)lastPad.RY) ? lastPad.LY : lastPad.RY;
                if (Math.Abs(y) > 8000) dir = -y / 32767f;
            }
            if (dir != 0f) ScrollCommands(dir * cmdPage * 1.2f * dtMs / 1000f);
        }

        private void CommandsMouseDown(Point pt)
        {
            if (cmdMaxScroll <= 0f) return;
            RectangleF hit = cmdTrack;
            hit.Inflate(8f, 0f);     // más fácil de acertar
            if (!hit.Contains(pt)) return;
            if (pt.Y >= cmdThumb.Top && pt.Y <= cmdThumb.Bottom)
            {
                cmdDragging = true;
                cmdDragOffset = pt.Y - cmdThumb.Top;
            }
            else ScrollCommands(pt.Y < cmdThumb.Top ? -cmdPage : cmdPage);
        }

        private void CommandsDrag(int mouseY)
        {
            float room = cmdTrack.Height - cmdThumb.Height;
            if (room > 0f) SetCommandScroll((mouseY - cmdDragOffset - cmdTrack.Top) / room * cmdMaxScroll);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (commandsView && testerActive && !closing)
                ScrollCommands(-e.Delta / 120f * cmdPage * 0.12f);
        }

        // ---------- Dibujo ----------

        private Point cmdMouse = new Point(-1, -1), cmdMousePainted = new Point(-1, -1);

        // El ratón se movió sobre la lista: repinta solo si se desplazó lo suficiente
        private void CommandsHover(Point p)
        {
            cmdMouse = p;
            if (Math.Abs(p.X - cmdMousePainted.X) + Math.Abs(p.Y - cmdMousePainted.Y) >= 5) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (commandsView && cmdMouse.X >= 0) { cmdMouse = new Point(-1, -1); Invalidate(); }
        }

        // Fondo azul noche con luz difusa arriba a la izquierda, como los ajustes de PlayStation
        private static void DrawCommandsBackdrop(Graphics g, RectangleF p, float fade)
        {
            using (LinearGradientBrush bg = new LinearGradientBrush(p,
                Alpha(Color.FromArgb(31, 40, 60), fade), Alpha(Color.FromArgb(8, 11, 18), fade), 60f))
                g.FillRectangle(bg, p);
            using (GraphicsPath glow = new GraphicsPath())
            {
                glow.AddEllipse(p.X - p.Width * 0.30f, p.Y - p.Height * 0.95f, p.Width * 0.95f, p.Height * 1.6f);
                using (PathGradientBrush pg = new PathGradientBrush(glow))
                {
                    pg.CenterColor = Alpha(Color.FromArgb(150, 168, 205), fade * 0.30f);
                    pg.SurroundColors = new Color[] { Alpha(Color.FromArgb(150, 168, 205), 0f) };
                    g.FillPath(pg, glow);
                }
            }
            using (Pen edge = new Pen(Alpha(Color.FromArgb(170, 185, 215), fade * 0.22f), 1f))
                g.DrawRectangle(edge, p.X, p.Y, p.Width, p.Height);
        }

        // Icono pequeño de Game Bar, centrado verticalmente en cy
        private static float DrawGameBarIcon(Graphics g, Font f, float x, float cy, float h, float a)
        {
            if (gameBarGlyph == null)
            {
                Center(g, f, "*", new RectangleF(x, cy - h / 2f, h, h), Color.FromArgb(240, 200, 110), a);
                return h;
            }
            float w = h * gameBarGlyph.Width / gameBarGlyph.Height;
            DrawImageAlpha(g, gameBarGlyph, new RectangleF(x, cy - h / 2f, w, h), a);
            return w;
        }

        // Icono pequeño de monitor: indica que el comando solo funciona en modo PC
        private static float DrawPcIcon(Graphics g, float x, float cy, float h, float a)
        {
            float w = h * 1.15f;
            Color c = Alpha(Color.FromArgb(120, 184, 244), a);
            float sh = h * 0.72f;
            RectangleF screen = new RectangleF(x, cy - h / 2f, w, sh);
            using (Pen pen = new Pen(c, Math.Max(1.4f, h * 0.11f)))
            using (GraphicsPath gp = TesterRenderer.RoundRect(screen.X, screen.Y, screen.Width, screen.Height, h * 0.12f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawPath(pen, gp);
                float mx = x + w / 2f, by = screen.Bottom;
                g.DrawLine(pen, mx, by, mx, by + h * 0.16f);
                g.DrawLine(pen, mx - w * 0.22f, by + h * 0.2f, mx + w * 0.22f, by + h * 0.2f);
            }
            return w;
        }

        private void DrawCommands(Graphics g)
        {
            if (viewMix < 0.5f) return;
            float fade = Math.Min(1f, (viewMix - 0.5f) * 2f);
            float u = Math.Max(0.8f, Math.Min(1.6f, ClientSize.Height / 1080f));
            RectangleF panel = GuideRenderer.TesterPanel(ClientSize, u);
            float listW = Math.Min(860 * u, panel.Width - 80 * u);
            float listX = panel.X + (panel.Width - listW) / 2f;
            float gutter = 34 * u;                  // columna izquierda: icono de Game Bar
            float keysX = listX + gutter;
            float textX = keysX + 300 * u;
            float viewTop = panel.Y + 92 * u;
            float viewBottom = panel.Bottom - (gameBarOn ? 14 : 38) * u;
            cmdPage = Math.Max(1f, viewBottom - viewTop);
            cmdScroll = Math.Min(cmdScroll, cmdMaxScroll);
            cmdMousePainted = cmdMouse;
            GraphicsState st = g.Save();
            g.SetClip(panel);
            DrawCommandsBackdrop(g, panel, fade);

            Color textCol = Color.FromArgb(236, 240, 246);
            Color dimCol = Color.FromArgb(150, 166, 196);

            using (Font title = new Font("Segoe UI Light", 34 * u, GraphicsUnit.Pixel))
            using (Font sec = new Font("Segoe UI Semibold", 13.5f * u, GraphicsUnit.Pixel))
            using (Font f = new Font("Segoe UI", 16 * u, GraphicsUnit.Pixel))
            using (Font cap = new Font("Segoe UI Semibold", 13.5f * u, GraphicsUnit.Pixel))
            using (Font tiny = new Font("Segoe UI Semibold", 9.5f * u, GraphicsUnit.Pixel))
            using (Font small = new Font("Segoe UI", 13 * u, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                Txt(g, title, L("Lista de comandos", "Command list"), panel.X + 30 * u, panel.Y + 22 * u, Alpha(Color.White, fade));

                // Leyenda arriba a la derecha: icono de Game Bar + aviso
                string req = L("Game Bar requerido", "Game Bar required");
                float rw = g.MeasureString(req, small).Width + 6 * u;
                float legY = panel.Y + 44 * u;
                Center(g, small, req, new RectangleF(listX + listW - rw, legY - 12 * u, rw, 24 * u), dimCol, fade);
                float lh = 15 * u;
                float gx = listX + listW - rw - 6 * u - lh * 1.05f;
                DrawGameBarIcon(g, small, gx, legY, lh, fade);
                string pcTxt = L("Solo modo PC", "PC mode only");
                float pw = g.MeasureString(pcTxt, small).Width + 6 * u;   // margen para que no se corte la última letra
                float pcRight = gx - 20 * u;
                Center(g, small, pcTxt, new RectangleF(pcRight - pw, legY - 12 * u, pw, 24 * u), dimCol, fade);
                DrawPcIcon(g, pcRight - pw - 6 * u - lh * 1.15f, legY, lh, fade);

                g.SetClip(new RectangleF(panel.X, viewTop, panel.Width, cmdPage), CombineMode.Intersect);
                float y = viewTop - cmdScroll;
                float rowH = 44 * u;
                bool mouseOk = cmdMouse.X >= 0 && !cmdDragging;
                foreach (string[] r in Rows)
                {
                    if (r[0] == null)   // título de sección
                    {
                        if (y > viewTop - cmdScroll) y += 14 * u;
                        Txt(g, sec, L(r[1], r[2]), listX + 4 * u, y + 8 * u, Alpha(dimCol, fade));
                        y += 38 * u;
                        continue;
                    }
                    if (y + rowH > viewTop && y < viewBottom)
                    {
                        bool isBar = r.Length > 3 && r[3].Contains("bar"), isPc = r.Length > 3 && r[3].Contains("pc");
                        bool off = isBar && !gameBarOn;
                        float a = off ? fade * 0.3f : fade;
                        float cy = y + rowH / 2f;
                        RectangleF row = new RectangleF(listX - 10 * u, y + 1 * u, listW + 20 * u, rowH - 2 * u);
                        bool hot = mouseOk && cmdMouse.Y >= viewTop && cmdMouse.Y <= viewBottom && row.Contains(cmdMouse);
                        if (hot)   // fila enfocada: borde claro y relleno suave
                        {
                            Fill(g, Alpha(Color.White, fade * 0.07f), row, 6 * u);
                            using (GraphicsPath gp = TesterRenderer.RoundRect(row.X, row.Y, row.Width, row.Height, 6 * u))
                            using (Pen pen = new Pen(Alpha(Color.White, fade * 0.85f), 2f * u))
                                g.DrawPath(pen, gp);
                        }
                        else
                        {
                            using (Pen line = new Pen(Alpha(Color.White, fade * 0.10f), 1f))
                                g.DrawLine(line, listX, y + rowH - 0.5f, listX + listW, y + rowH - 0.5f);
                        }
                        float iconX = listX + 6 * u;
                        if (isBar) iconX += DrawGameBarIcon(g, small, iconX, cy, 15 * u, a) + 4 * u;
                        if (isPc) DrawPcIcon(g, iconX, cy, 15 * u, fade);
                        DrawKeys(g, cap, tiny, r[0], keysX, cy, u, a);
                        using (SolidBrush b = new SolidBrush(Alpha(textCol, a)))
                            g.DrawString(L(r[1], r[2]), f, b, new RectangleF(textX, y, listX + listW - textX, rowH), sf);
                    }
                    y += rowH;
                }
                float contentH = y + cmdScroll - viewTop;
                g.ResetClip();
                g.SetClip(panel);

                // Deslizador lateral: solo si la lista no cabe
                cmdMaxScroll = Math.Max(0f, contentH - cmdPage);
                if (cmdMaxScroll > 0f)
                {
                    cmdTrack = new RectangleF(panel.Right - 16 * u, viewTop, 6 * u, cmdPage);
                    float thumbH = Math.Max(36 * u, cmdPage * cmdPage / contentH);
                    float thumbY = viewTop + (cmdPage - thumbH) * Math.Min(1f, cmdScroll / cmdMaxScroll);
                    cmdThumb = new RectangleF(cmdTrack.X, thumbY, cmdTrack.Width, thumbH);
                    Fill(g, Alpha(Color.White, fade * 0.08f), cmdTrack, 3f * u);
                    Fill(g, Alpha(Color.White, fade * 0.55f), cmdThumb, 3f * u);
                }
                else cmdTrack = cmdThumb = RectangleF.Empty;

                if (!gameBarOn)
                {
                    float ih = DrawGameBarIcon(g, small, panel.X + 30 * u, panel.Bottom - 22 * u, 18 * u, fade);
                    Txt(g, f, L("Atenuado: requiere Xbox Game Bar, que no está iniciado", "Dimmed: needs Xbox Game Bar, which is not running"),
                        panel.X + 30 * u + ih + 8 * u, panel.Bottom - 32 * u, Alpha(Color.FromArgb(240, 190, 80), fade));
                }
                g.ResetClip();
                float footY = panel.Bottom + 22 * u;
                Glyph(g, cap, tiny, "B", panel.X, footY, u, fade);
                Txt(g, f, L("Volver", "Back"), panel.X + 32 * u, footY - 10 * u, Alpha(Color.White, fade));
                if (cmdMaxScroll > 0f)
                {
                    float w = Glyph(g, cap, tiny, "D:ud", panel.X + 120 * u, footY, u, fade);
                    Txt(g, f, L("Desplazar", "Scroll"), panel.X + 126 * u + w, footY - 10 * u, Alpha(Color.White, fade));
                }
            }
            g.Restore(st);
        }

        private static Color Alpha(Color c, float a) { return Color.FromArgb((int)(255 * Math.Max(0f, Math.Min(1f, a))), c); }

        // Icono del botón Guide: logo de Xbox (xbox-guide-logo.png) y, si falta, el de las notificaciones.
        // Icono de Game Bar: gamebar.png. Los dos se pueden reemplazar poniendo el archivo junto al .exe.
        private static readonly Bitmap guideGlyph = LoadGlyph("xbox-guide-logo.png", 96) ?? LoadGuideGlyph();
        private static readonly Bitmap gameBarGlyph = LoadGlyph("gamebar.png", 64);

        private static Bitmap LoadGuideGlyph()
        {
            try
            {
                using (Bitmap full = ConnectionPopup.LoadGuideButtonImage())
                    return full == null ? null : new Bitmap(full, new Size(96, 96));
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Carga un PNG (externo junto al .exe o incrustado) reducido a la altura dada, conservando la proporción
        private static Bitmap LoadGlyph(string fileName, int height)
        {
            try
            {
                Bitmap src = null;
                string external = ExternalAssets.Find(fileName);
                if (external != null)
                {
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(external)))
                        using (Bitmap b = new Bitmap(ms))
                            src = new Bitmap(b);
                    }
                    catch (Exception) { src = null; }
                }
                if (src == null)
                {
                    using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("Xbox360WirelessChatpad.Resources." + fileName))
                    {
                        if (st == null) return null;
                        using (Bitmap b = new Bitmap(st))
                            src = new Bitmap(b);
                    }
                }
                using (src)
                {
                    int w = Math.Max(1, (int)Math.Round(height * (double)src.Width / src.Height));
                    Bitmap result = new Bitmap(w, height, PixelFormat.Format32bppPArgb);
                    using (Graphics rg = Graphics.FromImage(result))
                    {
                        rg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        rg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        rg.DrawImage(src, new Rectangle(0, 0, w, height));
                    }
                    return result;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void DrawImageAlpha(Graphics g, Bitmap bmp, RectangleF r, float a)
        {
            using (ImageAttributes attributes = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix();
                matrix.Matrix33 = Math.Max(0f, Math.Min(1f, a));
                attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                InterpolationMode old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, Rectangle.Round(r), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attributes);
                g.InterpolationMode = old;
            }
        }

        private static void DrawKeys(Graphics g, Font f, Font tiny, string keys, float x, float cy, float u, float a)
        {
            string prev = null;
            foreach (string t in keys.Split(' '))
            {
                if (t == "/" || t == "–")
                {
                    Center(g, f, t == "/" ? L("o", "or") : "…", new RectangleF(x, cy - 12 * u, 22 * u, 24 * u), Color.FromArgb(170, 178, 190), a);
                    x += 24 * u;
                }
                else if (t.StartsWith("~"))   // condición: va pegada al icono anterior
                {
                    string note = Note(t);
                    float nw = g.MeasureString(note, f).Width;
                    Center(g, f, note, new RectangleF(x - 1 * u, cy - 12 * u, nw, 24 * u), Color.FromArgb(240, 200, 110), a);
                    x += nw + 1 * u;
                    continue;
                }
                else
                {
                    if (prev != null && prev != "/" && prev != "–")
                    {
                        Center(g, f, "+", new RectangleF(x - 2 * u, cy - 12 * u, 16 * u, 24 * u), Color.FromArgb(130, 140, 154), a);
                        x += 14 * u;
                    }
                    x += Glyph(g, f, tiny, t, x, cy, u, a) + 3 * u;
                }
                prev = t;
            }
        }

        private static string Note(string t)
        {
            if (t == "~tap") return L("(toque)", "(tap)");
            if (t == "~hold") return L("(mantener)", "(hold)");
            if (t == "~2s") return L("(mantener 2 s)", "(hold 2 s)");
            if (t == "~15s") return L("(mantener 1,5 s)", "(hold 1.5 s)");
            if (t == "~conn") return L("(mantener hasta conectar)", "(hold until connected)");
            if (t == "~ctrl") return "(Ctrl)";
            return "(Alt)";
        }

        private static void Center(Graphics g, Font f, string t, RectangleF r, Color color, float a)
        {
            using (SolidBrush b = new SolidBrush(Alpha(color, a)))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                c.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                g.DrawString(t, f, b, r, c);
            }
        }

        // Tecla negra del chatpad
        private static void Key(Graphics g, RectangleF r, float rad, float u, float a)
        {
            Fill(g, Alpha(Color.FromArgb(118, 124, 136), a), r, rad);
            r.Inflate(-1.3f * u, -1.3f * u);
            Fill(g, Alpha(Color.FromArgb(22, 23, 26), a), r, rad - 1.3f * u);
        }

        // Dibuja el icono de una tecla o botón; devuelve su ancho
        private static float Glyph(Graphics g, Font f, Font tiny, string t, float x, float cy, float u, float a)
        {
            Color white = Color.White;
            Color green = Color.FromArgb(128, 196, 70);
            Color orange = Color.FromArgb(240, 140, 40);

            if (t == "Guide")   // logo de Xbox: indica el botón Guide
            {
                float d = 28 * u;
                if (guideGlyph == null)
                {
                    GuideRenderer.DrawXboxLogo(g, x + d / 2f, cy, d, (int)(255 * a));
                    return d;
                }
                DrawImageAlpha(g, guideGlyph, new RectangleF(x, cy - d / 2f, d, d), a);
                return d;
            }

            if (t.StartsWith("LS") || t.StartsWith("RS"))   // stick analógico
            {
                float d = 32 * u;
                using (SolidBrush ring = new SolidBrush(Alpha(Color.FromArgb(150, 158, 170), a)))
                    g.FillEllipse(ring, x, cy - d / 2f, d, d);
                using (SolidBrush well = new SolidBrush(Alpha(Color.FromArgb(28, 30, 34), a)))
                    g.FillEllipse(well, x + 2 * u, cy - d / 2f + 2 * u, d - 4 * u, d - 4 * u);
                using (SolidBrush top = new SolidBrush(Alpha(Color.FromArgb(78, 84, 94), a)))
                    g.FillEllipse(top, x + 5 * u, cy - d / 2f + 5 * u, d - 10 * u, d - 10 * u);
                Center(g, tiny, t.Substring(0, 2), new RectangleF(x, cy - d / 2f, d, d), white, a);
                float w = d;
                if (t.EndsWith(":ud"))
                {
                    Arrow(g, x + d + 7 * u, cy - 7 * u, 0f, -1f, u, Alpha(white, a));
                    Arrow(g, x + d + 7 * u, cy + 7 * u, 0f, 1f, u, Alpha(white, a));
                    w += 13 * u;
                }
                else if (t.EndsWith(":click"))
                {
                    string label = L("(pulsar)", "(click)");
                    float tw = g.MeasureString(label, tiny).Width;
                    Center(g, tiny, label, new RectangleF(x + d, cy - 10 * u, tw, 20 * u), Color.FromArgb(200, 208, 220), a);
                    w += tw;
                }
                return w;
            }

            if (t.StartsWith("D:"))   // cruceta: en verde las direcciones que se usan
            {
                float d = 32 * u, arm = 11 * u, mx = x + d / 2f;
                bool vert = t != "D:lr", horz = t != "D:ud";
                Color idle = Alpha(Color.FromArgb(82, 90, 102), a), lit = Alpha(Color.FromArgb(70, 170, 60), a);
                Fill(g, idle, new RectangleF(mx - arm / 2f, cy - d / 2f, arm, d), 3 * u);
                Fill(g, idle, new RectangleF(x, cy - arm / 2f, d, arm), 3 * u);
                float len = (d - arm) / 2f;
                if (vert)
                {
                    Fill(g, lit, new RectangleF(mx - arm / 2f, cy - d / 2f, arm, len), 3 * u);
                    Fill(g, lit, new RectangleF(mx - arm / 2f, cy + arm / 2f, arm, len), 3 * u);
                }
                if (horz)
                {
                    Fill(g, lit, new RectangleF(x, cy - arm / 2f, len, arm), 3 * u);
                    Fill(g, lit, new RectangleF(x + d - len, cy - arm / 2f, len, arm), 3 * u);
                }
                float o = d / 2f - len / 2f;
                Color up = Alpha(white, vert ? a : a * 0.35f), side = Alpha(white, horz ? a : a * 0.35f);
                Arrow(g, mx, cy - o, 0f, -1f, u * 0.75f, up);
                Arrow(g, mx, cy + o, 0f, 1f, u * 0.75f, up);
                Arrow(g, mx - o, cy, -1f, 0f, u * 0.75f, side);
                Arrow(g, mx + o, cy, 1f, 0f, u * 0.75f, side);
                return d;
            }

            if (t.StartsWith("n:"))   // tecla numérica, en forma de píldora
            {
                RectangleF r = new RectangleF(x, cy - 12 * u, 40 * u, 24 * u);
                Key(g, r, 11.9f * u, u, a);
                Center(g, f, t.Substring(2), r, white, a);
                return r.Width;
            }

            if (t.StartsWith("k:"))   // letra con sus símbolos verde y naranja
            {
                string letter = t.Substring(2);
                RectangleF r = new RectangleF(x, cy - 17 * u, 36 * u, 34 * u);
                Key(g, r, 8 * u, u, a);
                string gs = "", os = "";
                int i = "QWERTYUIOPASDFGHJKLZXCVBNM".IndexOf(letter, StringComparison.Ordinal);
                if (i >= 0)
                {
                    gs = "!@€#%^&*()~š{}¨/'[]`«»-|<>"[i].ToString();
                    os = "¡åé$Þýúíó=áßð£¥\\\"☺øæœç_+ñµ"[i].ToString();
                }
                Center(g, tiny, gs, new RectangleF(r.X + 2 * u, r.Y + 2 * u, 15 * u, 12 * u), green, a);
                Center(g, tiny, os, new RectangleF(r.Right - 17 * u, r.Y + 2 * u, 15 * u, 12 * u), orange, a);
                Center(g, f, letter, new RectangleF(r.X, r.Y + 13 * u, r.Width, 20 * u), white, a);
                return r.Width;
            }

            if (t == "Shift" || t == "Green" || t == "Orange" || t == "People" || t == "Space" || t == "Enter" || t == "Back" || t == "Left" || t == "Right")
            {
                float w = (t == "Space" ? 84 : t == "Shift" || t == "Enter" || t == "Back" ? 46 : 38) * u;
                RectangleF r = new RectangleF(x, cy - 15 * u, w, 30 * u);
                Key(g, r, 8 * u, u, a);
                float mx = x + w / 2f;
                if (t == "Shift")
                {
                    Center(g, tiny, "CAPS", new RectangleF(x, r.Y + 2 * u, w, 12 * u), orange, a);
                    Center(g, f, "shift", new RectangleF(x, r.Y + 11 * u, w, 18 * u), white, a);
                }
                else if (t == "Green")
                {
                    Fill(g, Alpha(white, a), new RectangleF(mx - 9 * u, cy - 9 * u, 18 * u, 18 * u), 4 * u);
                    Fill(g, Alpha(Color.FromArgb(96, 180, 50), a), new RectangleF(mx - 7 * u, cy - 7 * u, 14 * u, 14 * u), 3 * u);
                }
                else if (t == "Orange")
                {
                    using (SolidBrush ring = new SolidBrush(Alpha(white, a)))
                        g.FillEllipse(ring, mx - 10 * u, cy - 10 * u, 20 * u, 20 * u);
                    using (SolidBrush dot = new SolidBrush(Alpha(orange, a)))
                        g.FillEllipse(dot, mx - 8 * u, cy - 8 * u, 16 * u, 16 * u);
                }
                else if (t == "People")   // dos personas
                {
                    using (SolidBrush b = new SolidBrush(Alpha(white, a)))
                    {
                        g.FillEllipse(b, mx + 1 * u, cy - 9 * u, 7 * u, 7 * u);
                        g.FillPie(b, mx - 2 * u, cy - 1 * u, 13 * u, 14 * u, 180, 180);
                        g.FillEllipse(b, mx - 8 * u, cy - 8 * u, 8 * u, 8 * u);
                        g.FillPie(b, mx - 12 * u, cy + 1 * u, 16 * u, 16 * u, 180, 180);
                    }
                }
                else Center(g, f, t == "Left" ? "←" : t == "Right" ? "→" : t.ToLowerInvariant(), r, white, a);
                return w;
            }

            // Botones del mando
            Color fill = Color.FromArgb(82, 90, 102);
            bool round = true;
            if (t == "A") fill = Color.FromArgb(96, 170, 52);
            else if (t == "B") fill = Color.FromArgb(210, 52, 62);
            else if (t == "X") fill = Color.FromArgb(40, 120, 200);
            else if (t == "Y") fill = Color.FromArgb(214, 170, 30);
            else round = false;
            float bw = round ? 28 * u : Math.Max(32 * u, g.MeasureString(t, f).Width + 10 * u);
            RectangleF box = new RectangleF(x, cy - 14 * u, bw, 28 * u);
            // Gatillos arriba redondeados; el resto, botón normal
            Fill(g, Alpha(fill, a), box, round ? 13.9f * u : (t == "LT" || t == "RT" ? 11 * u : 6 * u));
            if (t == "LT" || t == "RT")
                Fill(g, Alpha(fill, a), new RectangleF(box.X, cy, box.Width, 14 * u), 2 * u);
            Center(g, f, t, box, white, a);
            return bw;
        }

        private static void Arrow(Graphics g, float cx, float cy, float dx, float dy, float u, Color color)
        {
            float s = 4.5f * u;
            PointF[] p = {
                new PointF(cx + dx * s, cy + dy * s),
                new PointF(cx - dx * s * 0.6f - dy * s, cy - dy * s * 0.6f + dx * s),
                new PointF(cx - dx * s * 0.6f + dy * s, cy - dy * s * 0.6f - dx * s) };
            using (SolidBrush b = new SolidBrush(color)) g.FillPolygon(b, p);
        }
    }
}
