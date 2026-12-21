using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    // Ajustes de un mando tal como se muestran en el tester
    internal sealed class PadSettings
    {
        public int TriggerL, TriggerR;      // zona muerta de gatillos (0..50 %)
        public int StickL, StickR;          // zona muerta de sticks (0..50 %)
        public bool TriggersAsButtons, MouseMode;
        public int Keyboard;                // 0 QWERTY, 1 QWERTZ, 2 AZERTY
    }

    // Detecta un stick que descansa fuera del centro
    internal sealed class DriftMeter
    {
        private const int STABLE_MS = 1500;
        private const int JITTER = 650;     // ~2 % del recorrido
        private int ax, ay;
        private long since = -1;

        public float Now;                   // posición actual en %
        public float Rest = -1f;            // posición de reposo medida (-1 = sin medir)

        public void Reset() { since = -1; Rest = -1f; Now = 0f; }

        public void Sample(short x, short y, long ms)
        {
            Now = (float)Math.Min(100.0, Math.Sqrt((double)x * x + (double)y * y) / 327.67);
            if (since < 0 || Math.Abs(x - ax) > JITTER || Math.Abs(y - ay) > JITTER)
            {
                ax = x; ay = y; since = ms;
            }
            else if (ms - since >= STABLE_MS && Now <= 35f)   // más lejos = el usuario lo está sujetando
                Rest = Now;
        }
    }

    partial class GuideMenuForm
    {
        public Func<PadSettings> SettingsProvider;
        public Action<PadSettings> SettingsChanged;

        private const int EDIT_HOLD_MS = 1000;  // mantener Start para ajustar con el mando
        private const int EDIT_ROWS = 6;        // LT, stick izq., gatillos, RT, stick der., teclado
        private bool editActive;
        private int editRow;
        private bool startHeld;
        private long startHeldMs;
        private readonly DriftMeter driftL = new DriftMeter();
        private readonly DriftMeter driftR = new DriftMeter();
        private readonly List<KeyValuePair<RectangleF, int>> hits = new List<KeyValuePair<RectangleF, int>>(); // fila, área
        private int dragRow = -1;
        private RectangleF dragRect;

        private PadSettings CurrentSettings()
        {
            return SettingsProvider == null ? null : SettingsProvider();
        }

        private void ResetTesterSettings()
        {
            editActive = false; startHeld = false; editRow = 0; dragRow = -1;
            driftL.Reset(); driftR.Reset();
        }

        private void TickTesterSettings()
        {
            int src = sourceController - 1;
            if (src >= 0 && src < 4 && !connected[src]) { driftL.Reset(); driftR.Reset(); return; }
            long ms = animClock.ElapsedMilliseconds;
            driftL.Sample(lastPad.LX, lastPad.LY, ms);
            driftR.Sample(lastPad.RX, lastPad.RY, ms);
            if (startHeld && ms - startHeldMs >= EDIT_HOLD_MS)
            {
                startHeld = false;
                editActive = !editActive;
                testerBHeld = false;
                GuideSounds.Play(GuideSounds.Select);
            }
        }

        private void TesterPadInput(PadSnapshot s, PadSnapshot p)
        {
            if (s.Start && !p.Start) { startHeld = true; startHeldMs = animClock.ElapsedMilliseconds; }
            else if (!s.Start) startHeld = false;

            if (editActive)
            {
                testerBHeld = false;
                if (s.B && !p.B) { editActive = false; GuideSounds.Play(GuideSounds.Back); }
                else if (s.Up && !p.Up) MoveEditRow(-1);
                else if (s.Down && !p.Down) MoveEditRow(1);
                else if (s.Left && !p.Left) ChangeRow(editRow, -1);
                else if (s.Right && !p.Right) ChangeRow(editRow, 1);
                else if (s.LB && !p.LB) ChangeRow(editRow, -5);
                else if (s.RB && !p.RB) ChangeRow(editRow, 5);
                else if (s.A && !p.A) ChangeRow(editRow, editRow == 5 ? 1 : 0);
            }
            else
            {
                // Todos los botones se prueban; se sale manteniendo B 1 segundo
                if (s.B && !p.B) { testerBHeld = true; testerBStartMs = animClock.ElapsedMilliseconds; }
                else if (!s.B) testerBHeld = false;
            }
            Invalidate();
        }

        private void MoveEditRow(int d)
        {
            editRow = (editRow + d + EDIT_ROWS) % EDIT_ROWS;
            GuideSounds.Play(GuideSounds.Change);
        }

        private static int Clamp50(int v) { return Math.Max(0, Math.Min(50, v)); }

        // step = 0 solo conmuta las casillas
        private void ChangeRow(int row, int step)
        {
            PadSettings s = CurrentSettings();
            if (s == null || SettingsChanged == null) return;
            if (row == 0) s.TriggerL = Clamp50(s.TriggerL + step);
            else if (row == 1) s.StickL = Clamp50(s.StickL + step);
            else if (row == 2) s.TriggersAsButtons = !s.TriggersAsButtons;
            else if (row == 3) s.TriggerR = Clamp50(s.TriggerR + step);
            else if (row == 4) s.StickR = Clamp50(s.StickR + step);
            else s.Keyboard = (s.Keyboard + Math.Sign(step) + 3) % 3;
            SettingsChanged(s);
            GuideSounds.Play(GuideSounds.Change);
            Invalidate();
        }

        // ---------- Ratón ----------

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!testerActive || closing || e.Button != MouseButtons.Left) return;
            if (commandsView) { CommandsMouseDown(e.Location); return; }
            foreach (KeyValuePair<RectangleF, int> h in hits)
            {
                if (!h.Key.Contains(e.Location)) continue;
                int id = h.Value;
                if (id >= 20) { PadSettings s = CurrentSettings(); if (s != null) { s.Keyboard = id - 20; SettingsChanged(s); } }
                else if (id == 2) ChangeRow(2, 0);
                else { dragRow = id; dragRect = h.Key; DragTo(e.X); }
                if (id < 6) editRow = id; else editRow = 5;
                Invalidate();
                break;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (cmdDragging) CommandsDrag(e.Y);
            else if (commandsView) CommandsHover(e.Location);
            else if (dragRow >= 0) DragTo(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragRow = -1;
            cmdDragging = false;
        }

        private void DragTo(int mouseX)
        {
            PadSettings s = CurrentSettings();
            if (s == null || SettingsChanged == null) return;
            int v = Clamp50((int)Math.Round((mouseX - dragRect.X) / dragRect.Width * 50f));
            if (dragRow == 0) s.TriggerL = v;
            else if (dragRow == 1) s.StickL = v;
            else if (dragRow == 3) s.TriggerR = v;
            else s.StickR = v;
            SettingsChanged(s);
            Invalidate();
        }

        // ---------- Dibujo de las columnas laterales ----------

        private static string L(string es, string en)
        {
            return GuideLang.T("lang_name").StartsWith("Espa") ? es : en;
        }

        private void DrawTesterSettings(Graphics g)
        {
            hits.Clear();
            PadSettings s = CurrentSettings();
            if (s == null || viewMix < 0.98f) return;

            float u = Math.Max(0.8f, Math.Min(1.6f, ClientSize.Height / 1080f));
            RectangleF panel = GuideRenderer.TesterPanel(ClientSize, u);
            float side = GuideRenderer.TesterSide(panel.Width, u);
            float w = side - 14 * u;
            float lx = panel.X + 14 * u, rx = panel.Right - 14 * u - w;
            float top = panel.Y + 52 * u;

            using (Font head = new Font("Segoe UI Semibold", 14 * u, GraphicsUnit.Pixel))
            using (Font f = new Font("Segoe UI", 12.5f * u, GraphicsUnit.Pixel))
            {
                for (int k = 0; k < 2; k++)
                {
                    bool left = k == 0;
                    float x = left ? lx : rx, y = top;
                    Txt(g, head, left ? L("Lado izquierdo", "Left side") : L("Lado derecho", "Right side"), x, y, Color.White);
                    y += 28 * u;

                    int trig = left ? s.TriggerL : s.TriggerR;
                    byte raw = left ? lastPad.LT : lastPad.RT;
                    float press = raw / 2.55f;
                    float sent = press <= trig ? 0f : (press - trig) * 100f / (100 - trig);
                    y = Slider(g, f, x, y, w, u, left ? 0 : 3, L("Zona muerta ", "Deadzone ") + (left ? "LT" : "RT"), trig, press);
                    Txt(g, f, L("Presión ", "Pressed ") + (int)press + "%  ·  " + L("se envía ", "sent ")
                        + (s.TriggersAsButtons ? (sent > 0f ? "100" : "0") : ((int)sent).ToString()) + "%", x, y, Color.FromArgb(170, 178, 190));
                    y += 30 * u;

                    int dz = left ? s.StickL : s.StickR;
                    DriftMeter d = left ? driftL : driftR;
                    y = Slider(g, f, x, y, w, u, left ? 1 : 4, L("Zona muerta stick", "Stick deadzone"), dz, d.Now);
                    y = DriftBox(g, f, x, y + 2 * u, w, u, d, dz) + 14 * u;

                    if (left)
                    {
                        RectangleF r = new RectangleF(x, y, w, 30 * u);
                        Choice(g, f, r, L("Gatillos como botones", "Triggers as buttons") + ": " + (s.TriggersAsButtons ? L("Sí", "Yes") : "No"),
                            s.TriggersAsButtons, editActive && editRow == 2, u);
                        hits.Add(new KeyValuePair<RectangleF, int>(r, 2));
                    }
                    else
                    {
                        Txt(g, f, L("Tipo de teclado", "Keyboard type"), x, y, Color.White);
                        y += 20 * u;
                        string[] names = { "QWERTY", "QWERTZ", "AZERTY" };
                        float bw = (w - 8 * u) / 3f;
                        for (int i = 0; i < 3; i++)
                        {
                            RectangleF r = new RectangleF(x + i * (bw + 4 * u), y, bw, 30 * u);
                            Choice(g, f, r, names[i], s.Keyboard == i, editActive && editRow == 5 && s.Keyboard == i, u);
                            hits.Add(new KeyValuePair<RectangleF, int>(r, 20 + i));
                        }
                        y += 40 * u;
                        Txt(g, f, L("Modo ratón: ", "Mouse mode: ") + (s.MouseMode ? L("activo", "on") : L("inactivo", "off"))
                            + "  (Back + Start)", x, y, Color.FromArgb(170, 178, 190));
                    }
                }

                string help = editActive
                    ? L("Ajustando: ↑↓ elegir · ←→ cambiar (LB/RB ±5) · A activar · B terminar",
                        "Editing: ↑↓ select · ←→ change (LB/RB ±5) · A toggle · B done")
                    : L("Mantén Start para ajustar con el mando, o usa el ratón",
                        "Hold Start to edit with the controller, or use the mouse");
                SizeF sz = g.MeasureString(help, f);
                Txt(g, f, help, panel.X + (panel.Width - sz.Width) / 2f, panel.Bottom - 44 * u,
                    editActive ? Color.FromArgb(120, 232, 120) : Color.FromArgb(170, 178, 190));
            }
        }

        private static void Txt(Graphics g, Font f, string t, float x, float y, Color c)
        {
            using (SolidBrush b = new SolidBrush(c)) g.DrawString(t, f, b, x, y);
        }

        private static void Fill(Graphics g, Color c, RectangleF r, float rad)
        {
            using (GraphicsPath p = TesterRenderer.RoundRect(r.X, r.Y, r.Width, r.Height, rad))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        // Barra 0..50 %: el tramo ámbar es la zona muerta y la línea blanca la posición actual
        private float Slider(Graphics g, Font f, float x, float y, float w, float u, int row, string label, int value, float live)
        {
            bool sel = editActive && editRow == row;
            Color accent = sel ? Color.FromArgb(120, 232, 120) : Color.White;
            Txt(g, f, label, x, y, accent);
            string v = value + "%";
            Txt(g, f, v, x + w - g.MeasureString(v, f).Width, y, accent);
            RectangleF track = new RectangleF(x, y + 24 * u, w, 8 * u);
            Fill(g, Color.FromArgb(70, 255, 255, 255), track, 4 * u);
            if (value > 0) Fill(g, Color.FromArgb(224, 160, 60), new RectangleF(x, track.Y, w * value / 50f, track.Height), 4 * u);
            float kx = x + w * value / 50f;
            Fill(g, accent, new RectangleF(kx - 6 * u, track.Y - 3 * u, 12 * u, 14 * u), 3 * u);
            float lx = x + w * Math.Min(50f, live) / 50f;
            using (Pen pen = new Pen(Color.FromArgb(96, 210, 84), 2 * u))
                g.DrawLine(pen, lx, track.Y - 5 * u, lx, track.Bottom + 5 * u);
            hits.Add(new KeyValuePair<RectangleF, int>(new RectangleF(x, y + 16 * u, w, 24 * u), row));
            return y + 42 * u;
        }

        private float DriftBox(Graphics g, Font f, float x, float y, float w, float u, DriftMeter d, int deadzone)
        {
            Color c; string a, b;
            if (d.Rest < 0f) { c = Color.FromArgb(170, 178, 190); a = L("Drift: midiendo…", "Drift: measuring…"); b = L("Suelta el stick", "Release the stick"); }
            else if (d.Rest <= 3f) { c = Color.FromArgb(120, 232, 120); a = L("Sin drift", "No drift"); b = L("Reposo ", "Resting ") + d.Rest.ToString("0.0") + "%"; }
            else if (d.Rest < deadzone) { c = Color.FromArgb(240, 190, 80); a = "Drift " + d.Rest.ToString("0.0") + "%"; b = L("Cubierto por la zona muerta", "Covered by the deadzone"); }
            else { c = Color.FromArgb(236, 112, 102); a = "Drift " + d.Rest.ToString("0.0") + "%"; b = L("Sube la zona muerta a ", "Raise the deadzone to ") + ((int)Math.Ceiling(d.Rest) + 2) + "%"; }
            Fill(g, Color.FromArgb(36, c), new RectangleF(x, y, w, 44 * u), 6 * u);
            Fill(g, c, new RectangleF(x + 8 * u, y + 10 * u, 8 * u, 8 * u), 4 * u);
            Txt(g, f, a, x + 22 * u, y + 4 * u, c);
            Txt(g, f, b, x + 22 * u, y + 23 * u, Color.FromArgb(200, 206, 216));
            return y + 44 * u;
        }

        private static void Choice(Graphics g, Font f, RectangleF r, string text, bool on, bool focus, float u)
        {
            Fill(g, on ? Color.FromArgb(52, 150, 56) : Color.FromArgb(50, 255, 255, 255), r, 6 * u);
            if (focus)
                using (Pen pen = new Pen(Color.White, 2 * u))
                using (GraphicsPath p = TesterRenderer.RoundRect(r.X, r.Y, r.Width, r.Height, 6 * u)) g.DrawPath(pen, p);
            using (StringFormat c = new StringFormat())
            using (SolidBrush b = new SolidBrush(Color.White))
            {
                c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                g.DrawString(text, f, b, r, c);
            }
        }
    }

    // Lee y escribe a través de los controles de la ventana de configuración, de modo que
    // ambas pantallas quedan sincronizadas y el guardado usa los mismos eventos de siempre.
    public partial class Window_Main
    {
        private T Ctl<T>(int ctrl, string name) where T : Control
        {
            return (T)Controls.Find("ctrl" + ctrl + name, true)[0];
        }

        internal PadSettings ReadPadSettings(int ctrl)
        {
            PadSettings s = new PadSettings();
            s.StickL = Ctl<TrackBar>(ctrl, "LeftDeadzone").Value;
            s.StickR = Ctl<TrackBar>(ctrl, "RightDeadzone").Value;
            s.TriggersAsButtons = Ctl<CheckBox>(ctrl, "TriggerTypeBox").Checked;
            s.MouseMode = xboxControllers[ctrl - 1].mouseModeFlag;
            s.Keyboard = Ctl<RadioButton>(ctrl, "QwertzButton").Checked ? 1 : Ctl<RadioButton>(ctrl, "AzertyButton").Checked ? 2 : 0;
            s.TriggerL = (int)Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneL"];
            s.TriggerR = (int)Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneR"];
            return s;
        }

        internal void WritePadSettings(int ctrl, PadSettings s)
        {
            Ctl<TrackBar>(ctrl, "LeftDeadzone").Value = s.StickL;
            Ctl<TrackBar>(ctrl, "RightDeadzone").Value = s.StickR;
            Ctl<CheckBox>(ctrl, "TriggerTypeBox").Checked = s.TriggersAsButtons;
            string[] names = { "QwertyButton", "QwertzButton", "AzertyButton" };
            Ctl<RadioButton>(ctrl, names[s.Keyboard]).Checked = true;
            Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneL"] = s.TriggerL;
            Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneR"] = s.TriggerR;
            ApplyTriggerDeadzones(ctrl);
            QueueSettingsSave();
        }

        private void ApplyTriggerDeadzones(int ctrl)
        {
            xboxControllers[ctrl - 1].triggerDeadzoneL = (int)Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneL"];
            xboxControllers[ctrl - 1].triggerDeadzoneR = (int)Properties.Settings.Default["ctrl" + ctrl + "TriggerDeadzoneR"];
        }
    }
}
