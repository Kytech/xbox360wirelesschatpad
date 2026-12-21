using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    /// <summary>
    /// Animated connection notification, shown at the bottom center of the screen when a
    /// controller connects or disconnects. It is also shown when a controller switches between
    /// PC mode (mouse mode) and Game mode.
    ///
    /// The animation follows the timing measured from a reference video of the console
    /// notification: an orb pops in, a capsule extends from it (with a small overshoot) while
    /// going from translucent to solid, the ring lights up, the text appears, and after a few
    /// seconds the capsule collapses back into the orb and disappears.
    ///
    /// Everything is drawn by this program: no frames, logos or artwork from the original are
    /// used. The window never takes focus and ignores mouse clicks. It cannot be shown on top of
    /// exclusive full-screen games.
    ///
    /// The Guide image and the sounds have built-in defaults (embedded in the executable).
    /// Any of them can be replaced by placing a file with the same name in the build folder
    /// (the folder that contains the .exe):
    ///   xbox360-guide.png              replaces the Xbox 360 logo (Guide button)
    ///   connect.wav                    replaces the connect sound (PCM .wav)
    ///   disconnect.wav                 replaces the disconnect sound (PCM .wav)
    ///   mode.wav                       replaces the PC mode / Game mode notification sound
    /// </summary>
    internal sealed class ConnectionPopup : Form
    {
        // ------------------------------------------------------------------
        // Size and timing (adjust here)
        // ------------------------------------------------------------------
        private const int PillHeight = 64;            // height of the capsule in pixels
        private const int Pad = 22;                   // room around the capsule for the glow
        private const int BottomMargin = 56;          // distance from the bottom of the work area

        private const double HoldSeconds = 4.5;       // reference video: visible until about 5.5 seconds
        private const double EntrySeconds = 1.0;      // capsule entry settles in about 1 second
        private const double ExitSeconds = 1.0;       // reference video: collapse takes about 1 second
        private const double ExitCurveTimeScale = 0.60; // stretches the original 0.60-second curves over 1 second

        // ------------------------------------------------------------------
        // Animation curves, measured from the reference video.
        // Each row is { time in seconds, value }; values are linearly interpolated.
        // "In" curves use seconds since the notification appeared.
        // "Out" curves use seconds since the exit started (u = 0).
        // ------------------------------------------------------------------

        // Orb (the round icon at the left end of the capsule)
        private static readonly double[,] OrbScaleIn = { { 0.10, 0.30 }, { 0.125, 0.50 }, { 0.167, 0.88 }, { 0.209, 1.12 }, { 0.25, 1.18 }, { 0.292, 1.03 }, { 0.334, 1.00 } };
        private static readonly double[,] OrbAlphaIn = { { 0.10, 0.0 }, { 0.125, 0.5 }, { 0.167, 1.0 } };
        private static readonly double[,] GlowIn = { { 0.125, 0.0 }, { 0.209, 0.9 }, { 0.25, 1.0 }, { 0.334, 0.5 }, { 0.45, 0.0 } };

        // Capsule width (fraction of the final width, with overshoot) and opacity
        private static readonly double[,] PillWidthIn = { { 0.29, 0.26 }, { 0.334, 0.58 }, { 0.375, 0.757 }, { 0.417, 0.927 }, { 0.459, 1.097 }, { 0.50, 1.092 }, { 0.542, 1.078 }, { 0.584, 1.058 }, { 0.626, 1.039 }, { 0.667, 1.029 }, { 0.709, 1.01 }, { 0.751, 1.0 } };
        private static readonly double[,] PillAlphaIn = { { 0.29, 0.0 }, { 0.334, 0.22 }, { 0.375, 0.25 }, { 0.417, 0.28 }, { 0.459, 0.31 }, { 0.50, 0.35 }, { 0.542, 0.38 }, { 0.584, 0.42 }, { 0.626, 0.46 }, { 0.667, 0.50 }, { 0.709, 0.55 }, { 0.751, 0.60 }, { 0.792, 0.65 }, { 0.834, 0.72 }, { 0.876, 0.77 }, { 0.918, 0.84 }, { 0.959, 0.94 }, { 1.0, 1.0 } };

        // Ring of light and text
        private static readonly double[,] RingAlphaIn = { { 0.38, 0.0 }, { 0.46, 1.0 } };
        private static readonly double[,] RingLitIn = { { 0.46, 0.0 }, { 0.56, 1.0 } };
        private static readonly double[,] TextAlphaIn = { { 0.40, 0.0 }, { 0.75, 1.0 } };

        // Exit
        private static readonly double[,] RingLitOut = { { -0.04, 1.0 }, { 0.04, 0.0 } };
        private static readonly double[,] OrbScaleOut = { { 0.08, 1.0 }, { 0.167, 1.18 }, { 0.29, 1.12 }, { 0.375, 0.95 } };
        private static readonly double[,] GlowOut = { { 0.08, 0.0 }, { 0.167, 1.0 }, { 0.29, 0.7 }, { 0.42, 0.0 } };
        private static readonly double[,] OrbAlphaOut = { { 0.40, 1.0 }, { 0.56, 0.0 } };
        private static readonly double[,] PillWidthOut = { { 0.25, 1.0 }, { 0.29, 1.0 }, { 0.333, 0.873 }, { 0.375, 0.703 }, { 0.417, 0.538 }, { 0.459, 0.387 }, { 0.50, 0.231 }, { 0.542, 0.08 } };
        private static readonly double[,] PillAlphaOut = { { 0.21, 1.0 }, { 0.25, 0.92 }, { 0.29, 0.78 }, { 0.333, 0.69 }, { 0.375, 0.61 }, { 0.417, 0.54 }, { 0.50, 0.30 }, { 0.58, 0.0 } };
        private static readonly double[,] LeftShiftOut = { { 0.29, 0.0 }, { 0.333, 7.0 }, { 0.375, 18.0 }, { 0.417, 20.0 }, { 0.459, 18.0 }, { 0.50, 22.0 }, { 0.542, 40.0 } };   // pixels at a capsule height of 104
        private static readonly double[,] SizeScaleOut = { { 0.375, 1.0 }, { 0.417, 0.92 }, { 0.459, 0.82 }, { 0.50, 0.68 }, { 0.542, 0.48 }, { 0.58, 0.30 } };
        private static readonly double[,] TextAlphaOut = { { 0.15, 1.0 }, { 0.30, 0.0 } };

        // ------------------------------------------------------------------
        // Colors
        // ------------------------------------------------------------------
        private static readonly Color RingLit = Color.FromArgb(140, 184, 50);
        private static readonly Color RingUnlit = Color.FromArgb(24, 26, 24);
        private static readonly Color PcModeTextColor = Color.FromArgb(45, 200, 255);   // luminescent blue for the "PC mode" text
        private static readonly Color ChatpadOnTextColor = Color.FromArgb(45, 200, 255);   // same blue: "Chatpad connected" text
        private static readonly Color ChatpadOffTextColor = Color.FromArgb(130, 138, 145);  // lead gray: "Chatpad disconnected" text

        // ------------------------------------------------------------------
        // State
        // ------------------------------------------------------------------
        private static ConnectionPopup current;
        private static SoundPlayer player;
        private static Stream playerStream;

        private readonly int controllerNumber;
        private readonly bool connected;
        private readonly string controllerLabel;
        private readonly string statusLabel;
        private bool isPcModeNotification;
        private readonly bool showsBattery;     // connection and mode notifications show the battery
        private readonly int chatpadIcon;       // 0 = none, 1 = chatpad connected, 2 = chatpad disconnected,
                                                // 3 = shutdown scheduled, 4 = shutdown cancelled
        private int batteryLevel;               // -1 = unknown, 0 = empty, 1 = low, 2 = medium, 3 = full
        private readonly Font textFont;
        private readonly Font statusFont;
        private readonly Timer animationTimer = new Timer();
        private readonly Stopwatch clock = new Stopwatch();

        private readonly int finalWidth;      // width of the capsule once it has settled
        private readonly int canvasWidth;
        private readonly int canvasHeight;
        private readonly int canvasLeft;
        private readonly int canvasTop;

        private readonly Bitmap frame;
        private readonly Graphics frameGraphics;
        private readonly Bitmap guideButtonImage;

        private readonly double exitStart;
        private readonly double totalSeconds;

        /// <summary>
        /// Shows the notification for a controller (1 to 4). An earlier notification that
        /// is still visible is replaced. Must be called from the UI thread.
        /// </summary>
        public static void ShowNotification(int controller, bool connected, bool playSound, int battery = -1)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(controller, connected, null, battery);
            current.Show();

            if (playSound)
                PlaySound(connected);
        }

        /// <summary>
        /// Shows the notification for a mode change of a controller (1 to 4): "PC mode" when
        /// mouse mode is switched on, "Game mode" when it is switched off. It looks like the
        /// connection notification, with the same ring quadrant for the player, and uses a
        /// softer sound. Must be called from the UI thread.
        /// </summary>
        public static void ShowModeNotification(int controller, bool pcMode, bool playSound, int battery = -1)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(controller, true, pcMode ? GuideLang.T("pc_mode") : GuideLang.T("game_mode"), battery);
            current.isPcModeNotification = pcMode;
            current.Show();

            if (playSound)
                PlayModeSound(pcMode);
        }

        /// <summary>True while a notification is on screen.</summary>
        public static bool IsShowing
        {
            get { return current != null && !current.IsDisposed; }
        }

        /// <summary>
        /// Shows that the chatpad of a controller (1 to 4) was connected or disconnected. It looks like
        /// the connection notification, with a chatpad icon at the right end of the capsule.
        /// Must be called from the UI thread.
        /// </summary>
        public static void ShowChatpadNotification(int controller, bool chatpadConnected, bool playSound, int battery = -1)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(controller, true,
                GuideLang.T(chatpadConnected ? "chatpad_connected" : "chatpad_disconnected"), battery,
                chatpadConnected ? 1 : 2);
            current.Show();

            if (playSound)
                PlaySound(chatpadConnected);
        }

        /// <summary>
        /// Shows that the scheduled system shutdown was set, edited (status = "Shutting down in ...")
        /// or cancelled. The clock-and-power icon sits at the right end of the capsule.
        /// Must be called from the UI thread.
        /// </summary>
        public static void ShowShutdownNotification(string status, bool scheduled, bool playSound)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(0, true, status, -1, scheduled ? 3 : 4);
            current.Show();

            if (playSound)
                PlaySound(scheduled);
        }

        /// <summary>
        /// Shows the low battery warning of a controller (1 to 4), with the battery icon and its
        /// blinking red bar. Must be called from the UI thread.
        /// </summary>
        public static void ShowLowBatteryNotification(int controller, bool playSound)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(controller, true, GuideLang.T("low_battery"), 1);
            current.Show();

            if (playSound)
                PlaySound(false);
        }

        /// <summary>Closes the notification if one is visible.</summary>
        public static void CloseCurrent()
        {
            if (current != null && !current.IsDisposed)
                current.Close();
            current = null;
        }

        /// <summary>
        /// Sets the battery level (0 = empty, 1 = low, 2 = medium, 3 = full) shown by the
        /// notification that is on screen, if it belongs to that controller. The battery level
        /// can arrive a moment after the controller connects.
        /// </summary>
        public static void UpdateBattery(int controller, int level)
        {
            if (current != null && !current.IsDisposed && current.showsBattery && current.controllerNumber == controller)
                current.batteryLevel = level;
        }

        private ConnectionPopup(int controller, bool isConnected, string status, int battery, int chatpad = 0)
        {
            controllerNumber = controller;
            connected = isConnected;
            chatpadIcon = chatpad;
            showsBattery = isConnected && chatpad == 0;
            batteryLevel = battery;
            guideButtonImage = LoadGuideButtonImage();
            controllerLabel = chatpad >= 3 ? GuideLang.T("shutdown_title")
                : chatpad != 0 ? "Chatpad" : GuideLang.T("controller") + " " + controllerNumber;
            statusLabel = status ?? (connected ? GuideLang.T("connected") : GuideLang.T("disconnected"));

            exitStart = EntrySeconds + HoldSeconds;
            totalSeconds = exitStart + ExitSeconds;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            textFont = new Font("Segoe UI", PillHeight * 0.34f, FontStyle.Regular, GraphicsUnit.Pixel);
            statusFont = new Font("Segoe UI", PillHeight * 0.24f, FontStyle.Regular, GraphicsUnit.Pixel);

            // Keep the original Controller label size; place the smaller status on a second line.
            float textWidth;
            using (Bitmap measureBitmap = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(measureBitmap))
            {
                float labelWidth = measure.MeasureString(controllerLabel, textFont, 10000, StringFormat.GenericTypographic).Width;
                float statusWidth = measure.MeasureString(statusLabel, statusFont, 10000, StringFormat.GenericTypographic).Width;
                textWidth = Math.Max(labelWidth, statusWidth);
            }

            // Room for the battery icon at the right end of the capsule
            float batteryRoom = (showsBattery || chatpadIcon != 0) ? PillHeight * 0.80f : 0f;
            finalWidth = (int)Math.Ceiling(PillHeight + textWidth + PillHeight * 0.55f + batteryRoom);
            canvasWidth = (int)(finalWidth * 1.10) + 2 * Pad + 4;
            canvasHeight = PillHeight + 2 * Pad;

            // The capsule is centered on the screen once it has settled; it grows to the right
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            canvasLeft = area.Left + (area.Width - finalWidth) / 2 - Pad;
            canvasTop = area.Bottom - BottomMargin - PillHeight - Pad;

            Size = new Size(canvasWidth, canvasHeight);
            Location = new Point(canvasLeft, canvasTop);

            frame = new Bitmap(canvasWidth, canvasHeight, PixelFormat.Format32bppArgb);
            frameGraphics = Graphics.FromImage(frame);
            frameGraphics.SmoothingMode = SmoothingMode.AntiAlias;
            frameGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            frameGraphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            frameGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            animationTimer.Interval = 15;
            animationTimer.Tick += OnAnimationTick;
        }

        // ------------------------------------------------------------------
        // Window behavior: layered (per-pixel alpha), click-through, no focus
        // ------------------------------------------------------------------
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000;   // WS_EX_LAYERED
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW (hidden from Alt+Tab)
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000020;   // WS_EX_TRANSPARENT (mouse clicks pass through)
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            RenderFrame(0.0);
            ApplyLayered(canvasLeft, canvasTop);

            clock.Start();
            animationTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            animationTimer.Stop();
            animationTimer.Dispose();
            frameGraphics.Dispose();
            frame.Dispose();
            if (guideButtonImage != null)
                guideButtonImage.Dispose();
            textFont.Dispose();
            statusFont.Dispose();

            if (current == this)
                current = null;

            base.OnFormClosed(e);
        }

        private void OnAnimationTick(object sender, EventArgs e)
        {
            double t = clock.Elapsed.TotalSeconds;

            if (t >= totalSeconds)
            {
                animationTimer.Stop();
                Close();
                return;
            }

            RenderFrame(t);
            ApplyLayered(canvasLeft, canvasTop);
        }

        // ------------------------------------------------------------------
        // Animation helpers
        // ------------------------------------------------------------------

        // Linear interpolation over a table of { time, value } rows (clamped at both ends)
        private static double Curve(double[,] keys, double t)
        {
            int n = keys.GetLength(0);

            if (t <= keys[0, 0])
                return keys[0, 1];
            if (t >= keys[n - 1, 0])
                return keys[n - 1, 1];

            for (int i = 0; i < n - 1; i++)
            {
                double t0 = keys[i, 0];
                double t1 = keys[i + 1, 0];
                if (t >= t0 && t <= t1)
                {
                    double f = (t - t0) / (t1 - t0);
                    return keys[i, 1] + (keys[i + 1, 1] - keys[i, 1]) * f;
                }
            }

            return keys[n - 1, 1];
        }

        private static int ClampByte(double value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return (int)Math.Round(value);
        }

        private static Color Mix(Color a, Color b, double amount)
        {
            return Color.FromArgb(
                ClampByte(a.R + (b.R - a.R) * amount),
                ClampByte(a.G + (b.G - a.G) * amount),
                ClampByte(a.B + (b.B - a.B) * amount));
        }

        // ------------------------------------------------------------------
        // Drawing of one frame
        // ------------------------------------------------------------------
        private void RenderFrame(double t)
        {
            Graphics g = frameGraphics;
            g.Clear(Color.Transparent);

            // --- Animation state at time t ---
            double u = t - exitStart;
            double exitCurveTime = u * ExitCurveTimeScale;
            bool exiting = u > -0.06;

            double widthFraction, pillAlpha, leftShift, sizeScale, orbScale, glow, orbAlpha;
            double ringAlpha, ringLit, textAlpha;

            if (exiting)
            {
                widthFraction = Curve(PillWidthOut, exitCurveTime);
                pillAlpha = Curve(PillAlphaOut, exitCurveTime);
                leftShift = Curve(LeftShiftOut, exitCurveTime) * PillHeight / 104.0;
                sizeScale = Curve(SizeScaleOut, exitCurveTime);
                orbScale = Curve(OrbScaleOut, exitCurveTime) * sizeScale;
                glow = Curve(GlowOut, exitCurveTime);
                orbAlpha = Curve(OrbAlphaOut, exitCurveTime);
                ringAlpha = 1.0;
                ringLit = Curve(RingLitOut, exitCurveTime);
                textAlpha = Curve(TextAlphaOut, exitCurveTime);
            }
            else
            {
                widthFraction = Curve(PillWidthIn, t);
                pillAlpha = Curve(PillAlphaIn, t);
                leftShift = 0.0;
                sizeScale = 1.0;
                orbScale = Curve(OrbScaleIn, t);
                glow = Curve(GlowIn, t);
                orbAlpha = Curve(OrbAlphaIn, t);
                ringAlpha = Curve(RingAlphaIn, t);
                ringLit = Curve(RingLitIn, t);
                textAlpha = Curve(TextAlphaIn, t);
            }

            // A disconnection notification keeps the ring unlit
            if (!connected)
                ringLit = 0.0;

            float pillH = (float)(PillHeight * sizeScale);
            float pillW = (float)Math.Max(pillH, widthFraction * finalWidth);
            float left = (float)(Pad + leftShift);
            float top = Pad + (PillHeight - pillH) / 2f;
            float cx = left + pillH / 2f;
            float cy = top + pillH / 2f;

            RectangleF pillRect = new RectangleF(left, top, pillW, pillH);

            // --- Capsule ---
            using (GraphicsPath pillPath = Capsule(pillRect))
            {
                if (pillAlpha > 0.003)
                {
                    DrawPill(g, pillPath, pillRect, pillAlpha);
                }

                // --- Text (clipped to the capsule, so it is revealed as the capsule grows) ---
                if (textAlpha > 0.01 && pillAlpha > 0.01)
                {
                    g.SetClip(pillPath);
                    using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
                    using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(ClampByte(255 * textAlpha), 235, 235, 235)))
                    using (SolidBrush statusBrush = new SolidBrush(isPcModeNotification
                        ? Color.FromArgb(ClampByte(255 * textAlpha), PcModeTextColor)
                        : (chatpadIcon == 1 || chatpadIcon == 3)
                        ? Color.FromArgb(ClampByte(255 * textAlpha), ChatpadOnTextColor)
                        : (chatpadIcon == 2 || chatpadIcon == 4)
                        ? Color.FromArgb(ClampByte(255 * textAlpha), ChatpadOffTextColor)
                        : connected
                        ? Color.FromArgb(ClampByte(255 * textAlpha), 125, 205, 55)
                        : Color.FromArgb(ClampByte(255 * textAlpha), 190, 190, 190)))
                    {
                        format.FormatFlags |= StringFormatFlags.NoWrap;
                        float textX = left + pillH * 1.04f; // Small, clear gap after the Guide button
                        RectangleF labelRect = new RectangleF(textX, top + pillH * 0.13f, 10000f, textFont.Height + 2f);
                        RectangleF statusRect = new RectangleF(textX, top + pillH * 0.53f, 10000f, statusFont.Height + 2f);
                        g.DrawString(controllerLabel, textFont, labelBrush, labelRect, format);
                        g.DrawString(statusLabel, statusFont, statusBrush, statusRect, format);
                    }

                    DrawBattery(g, left, top, pillH, textAlpha);
                    DrawChatpadSlot(g, left, top, pillH, textAlpha);
                    g.ResetClip();
                }
            }

            // --- Glow and original Xbox 360 Guide button artwork ---
            if (orbAlpha > 0.01 && orbScale > 0.01)
            {
                // The supplied artwork fills almost the full height of the notification capsule.
                float orbRadius = (float)(0.44 * PillHeight * orbScale); // Slightly better proportion inside the capsule

                if (glow > 0.01)
                    DrawGlow(g, cx, cy, orbRadius, pillH, glow, orbAlpha);

                DrawOrb(g, cx, cy, orbRadius, orbAlpha);

                // Draw the four-segment controller indicator over the button edge, like
                // the physical Ring of Light. Only the connected controller's quadrant glows.
                if (ringAlpha > 0.01)
                    DrawRing(g, cx, cy, pillH, ringAlpha, ringLit, controllerNumber, connected);
            }
        }

        // ------------------------------------------------------------------
        // Battery indicator: a small battery with four segments
        // ------------------------------------------------------------------
        private static readonly Color BatteryOutline = Color.FromArgb(205, 205, 205);
        private static readonly Color BatteryLowColor = Color.FromArgb(222, 70, 55); // last bar, blinks
        private static readonly Color BatteryEmptyColor = Color.FromArgb(222, 70, 55);

        private void DrawBattery(Graphics g, float left, float top, float pillH, double alpha)
        {
            int level = batteryLevel;
            if (!showsBattery || level < 0 || level > 3 || alpha <= 0.01)
                return;

            float bodyW = 0.52f * pillH;
            float bodyH = 0.24f * pillH;
            float nubW = 0.05f * pillH;
            float nubH = 0.11f * pillH;

            // The icon is anchored to the final right end of the capsule
            float right = left + finalWidth - 0.38f * pillH;
            float bodyX = right - nubW - bodyW;
            float bodyY = top + (pillH - bodyH) / 2f;

            Color fillColor = level == 0 ? BatteryEmptyColor : (level == 1 ? BatteryLowColor : RingLit);
            Color outlineColor = level == 0 ? BatteryEmptyColor : BatteryOutline;
            int a = ClampByte(255 * alpha);

            using (Pen pen = new Pen(Color.FromArgb(a, outlineColor), 1.6f))
            using (SolidBrush nub = new SolidBrush(Color.FromArgb(a, outlineColor)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(a, fillColor)))
            using (GraphicsPath body = BatteryBody(new RectangleF(bodyX, bodyY, bodyW, bodyH), 0.05f * pillH))
            {
                g.DrawPath(pen, body);
                g.FillRectangle(nub, bodyX + bodyW + 0.5f, bodyY + (bodyH - nubH) / 2f, nubW, nubH);

                // Four fixed segments inside the existing battery outline. The overall icon
                // dimensions and notification layout remain unchanged. Levels 0..3 fill
                // zero, one, two or four segments; level 3 represents a full battery.
                float pad = 0.035f * pillH + 0.8f;
                float gap = 0.025f * pillH;
                float segmentW = (bodyW - 2f * pad - 3f * gap) / 4f;
                float segmentH = bodyH - 2f * pad;
                int litSegments = level == 3 ? 4 : level;
                if (level == 1 && !BatteryBlink.IsOn)
                    litSegments = 0; // low battery: the red bar blinks

                for (int i = 0; i < litSegments; i++)
                    g.FillRectangle(fill, bodyX + pad + i * (segmentW + gap), bodyY + pad, segmentW, segmentH);
            }
        }

        // Chatpad icon at the right end of the capsule (chatpad notifications): same place and width
        // as the battery. When the chatpad is disconnected it is dimmed and crossed out in red.
        private void DrawChatpadSlot(Graphics g, float left, float top, float pillH, double alpha)
        {
            if (chatpadIcon == 0 || alpha <= 0.01)
                return;

            float w = 0.57f * pillH;                       // battery body plus its tip
            float h = w * GuideRenderer.ChatpadIconAspect;
            float right = left + finalWidth - 0.38f * pillH;
            float x = right - w;
            float y = top + (pillH - h) / 2f;
            int a = ClampByte(255 * alpha);

            if (chatpadIcon >= 3)
            {
                // Clock-and-power icon; dimmed when the shutdown was cancelled
                float sz = 0.62f * pillH;
                GuideIcons.Draw(g, GuideAction.ScheduledShutdown, right - sz, top + (pillH - sz) / 2f, sz,
                    Color.FromArgb(chatpadIcon == 3 ? a : ClampByte(a * 0.55), BatteryOutline));
                if (chatpadIcon == 4)
                {
                    using (Pen slash = new Pen(Color.FromArgb(a, BatteryEmptyColor), 2.2f))
                    {
                        slash.StartCap = LineCap.Round;
                        slash.EndCap = LineCap.Round;
                        g.DrawLine(slash, right - sz * 0.92f, top + pillH / 2f + sz * 0.5f, right - sz * 0.08f, top + pillH / 2f - sz * 0.5f);
                    }
                }
            }
            else if (chatpadIcon == 1)
            {
                GuideRenderer.DrawChatpadShape(g, x, y, w, Color.FromArgb(a, BatteryOutline), 1.6f);
            }
            else
            {
                GuideRenderer.DrawChatpadShape(g, x, y, w, Color.FromArgb(ClampByte(a * 0.55), BatteryOutline), 1.6f);
                using (Pen slash = new Pen(Color.FromArgb(a, BatteryEmptyColor), 2.2f))
                {
                    slash.StartCap = LineCap.Round;
                    slash.EndCap = LineCap.Round;
                    g.DrawLine(slash, x + w * 0.10f, y + h * 1.12f, x + w * 0.90f, y - h * 0.12f);
                }
            }
        }

        private static GraphicsPath BatteryBody(RectangleF r, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180f, 90f);
            path.AddArc(r.Right - d, r.Top, d, d, 270f, 90f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static void DrawPill(Graphics g, GraphicsPath path, RectangleF rect, double alpha)
        {
            // Two-tone body: lighter top half, darker bottom half
            ColorBlend blend = new ColorBlend();
            blend.Positions = new float[] { 0f, 0.5f, 0.52f, 1f };
            blend.Colors = new Color[]
            {
                Color.FromArgb(ClampByte(255 * alpha), 34, 34, 36),
                Color.FromArgb(ClampByte(255 * alpha), 39, 39, 39),
                Color.FromArgb(ClampByte(255 * alpha), 27, 27, 27),
                Color.FromArgb(ClampByte(255 * alpha), 18, 17, 18)
            };

            using (LinearGradientBrush body = new LinearGradientBrush(
                new PointF(0f, rect.Top), new PointF(0f, rect.Bottom), Color.Black, Color.Black))
            {
                body.InterpolationColors = blend;
                g.FillPath(body, path);
            }

            using (Pen border = new Pen(Color.FromArgb(ClampByte(150 * alpha), 70, 72, 80), 1.4f))
            {
                g.DrawPath(border, path);
            }
        }

        // Four separate quadrant lights, matching the Xbox 360 ring of light.
        // Controller 1 = upper-left, 2 = upper-right, 3 = lower-left, 4 = lower-right.
        private static void DrawRing(Graphics g, float cx, float cy, float pillH, double alpha,
            double lit, int controller, bool isConnected)
        {
            float outer = 0.475f * pillH;
            float thickness = 0.065f * pillH;
            float middle = outer - thickness / 2f;

            // GDI+ angles: 0 = 3 o'clock, increasing clockwise.
            // These centers correspond to the physical Xbox 360 controller quadrants.
            float[] centers = { 225f, 315f, 135f, 45f };

            for (int i = 0; i < centers.Length; i++)
            {
                bool activeQuadrant = isConnected && controller == i + 1;
                double intensity = activeQuadrant ? lit : 0.0;
                Color color = Mix(RingUnlit, RingLit, intensity);

                using (Pen pen = new Pen(Color.FromArgb(ClampByte(255 * alpha), color), thickness))
                {
                    pen.StartCap = LineCap.Flat;
                    pen.EndCap = LineCap.Flat;
                    g.DrawArc(pen, cx - middle, cy - middle, 2f * middle, 2f * middle,
                        centers[i] - 33f, 66f);
                }
            }
        }

        // Soft light around the orb while it "pops"
        private static void DrawGlow(Graphics g, float cx, float cy, float orbRadius, float pillH, double glow, double orbAlpha)
        {
            float outerRadius = orbRadius + 0.30f * pillH * (float)glow;
            if (outerRadius - orbRadius < 1f)
                return;

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(cx - outerRadius, cy - outerRadius, 2f * outerRadius, 2f * outerRadius);

                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    int a = ClampByte(95 * glow * orbAlpha);
                    float edge = 1f - orbRadius / outerRadius;

                    ColorBlend blend = new ColorBlend();
                    blend.Positions = new float[] { 0f, edge, 1f };
                    blend.Colors = new Color[]
                    {
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(a, 255, 255, 255),
                        Color.FromArgb(a, 255, 255, 255)
                    };

                    brush.CenterPoint = new PointF(cx, cy);
                    brush.InterpolationColors = blend;
                    g.FillEllipse(brush, cx - outerRadius, cy - outerRadius, 2f * outerRadius, 2f * outerRadius);
                }
            }
        }

        // Xbox 360 Guide-button style orb with the Xbox sphere/X mark.
        // The controller-specific quadrant is drawn by DrawRing around this icon.
        private void DrawOrb(Graphics g, float cx, float cy, float r, double alpha)
        {
            RectangleF orbRect = new RectangleF(cx - r, cy - r, 2f * r, 2f * r);
            int a = ClampByte(255 * alpha);

            if (guideButtonImage != null)
            {
                // Exact supplied Xbox 360 Guide-button design, with its background made transparent.
                using (ImageAttributes attributes = new ImageAttributes())
                {
                    ColorMatrix matrix = new ColorMatrix();
                    matrix.Matrix33 = (float)alpha;
                    attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                    g.DrawImage(guideButtonImage,
                        Rectangle.Round(orbRect), 0, 0, guideButtonImage.Width, guideButtonImage.Height,
                        GraphicsUnit.Pixel, attributes);
                }
                return;
            }

            // Fallback if neither the embedded nor the external xbox360-guide.png could be loaded.
            using (GraphicsPath sphere = new GraphicsPath())
            {
                sphere.AddEllipse(orbRect);
                using (PathGradientBrush brush = new PathGradientBrush(sphere))
                {
                    brush.CenterPoint = new PointF(cx - r * 0.28f, cy - r * 0.34f);
                    brush.CenterColor = Color.FromArgb(a, 92, 101, 96);
                    brush.SurroundColors = new Color[] { Color.FromArgb(a, 13, 16, 15) };
                    g.FillEllipse(brush, orbRect);
                }
            }

            using (Pen outline = new Pen(Color.FromArgb(ClampByte(220 * alpha), 5, 8, 7),
                Math.Max(1f, r * 0.055f)))
            {
                g.DrawEllipse(outline, orbRect);
            }

            DrawXboxMark(g, cx, cy, r, alpha);
        }

        internal static Bitmap LoadGuideButtonImage()
        {
            // 1) Replacement placed in the build folder (beside the .exe), if any.
            string external = ExternalAssets.Find("xbox360-guide.png");
            if (external != null)
            {
                try
                {
                    // Read into memory so the file is never locked and can be replaced while running.
                    using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(external)))
                    using (Bitmap source = new Bitmap(ms))
                        return new Bitmap(source);
                }
                catch (Exception)
                {
                    // Invalid image: fall back to the embedded default
                }
            }

            // 2) Default: embedded in the EXE; clone it before disposing the resource stream.
            const string resourceName = "Xbox360WirelessChatpad.Resources.xbox360-guide.png";
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    return null;

                using (Bitmap source = new Bitmap(stream))
                    return new Bitmap(source);
            }
        }

        // Stylized Xbox sphere mark: four tapered green arms form the familiar X.
        private static void DrawXboxMark(Graphics g, float cx, float cy, float r, double alpha)
        {
            Color green = Color.FromArgb(ClampByte(255 * alpha), 120, 190, 32);
            using (SolidBrush brush = new SolidBrush(green))
            {
                float w = r * 0.18f;
                using (GraphicsPath leftArm = new GraphicsPath())
                {
                    leftArm.AddBezier(cx - 0.53f * r, cy - 0.48f * r,
                        cx - 0.18f * r, cy - 0.38f * r,
                        cx + 0.02f * r, cy - 0.06f * r,
                        cx + 0.38f * r, cy + 0.48f * r);
                    leftArm.AddBezier(cx + 0.38f * r, cy + 0.48f * r,
                        cx + 0.12f * r, cy + 0.34f * r,
                        cx - 0.10f * r, cy + 0.06f * r,
                        cx - 0.53f * r, cy - 0.48f * r);
                    leftArm.CloseFigure();
                    g.FillPath(brush, leftArm);
                }

                using (GraphicsPath rightArm = new GraphicsPath())
                {
                    rightArm.AddBezier(cx + 0.53f * r, cy - 0.48f * r,
                        cx + 0.18f * r, cy - 0.38f * r,
                        cx - 0.02f * r, cy - 0.06f * r,
                        cx - 0.38f * r, cy + 0.48f * r);
                    rightArm.AddBezier(cx - 0.38f * r, cy + 0.48f * r,
                        cx - 0.12f * r, cy + 0.34f * r,
                        cx + 0.10f * r, cy + 0.06f * r,
                        cx + 0.53f * r, cy - 0.48f * r);
                    rightArm.CloseFigure();
                    g.FillPath(brush, rightArm);
                }
            }
        }

        private static GraphicsPath Capsule(RectangleF r)
        {
            float d = r.Height;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 90f, 180f);
            path.AddArc(r.Right - d, r.Y, d, d, 270f, 180f);
            path.CloseFigure();
            return path;
        }

        private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180f, 90f);
            path.AddArc(r.Right - d, r.Top, d, d, 270f, 90f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        // ------------------------------------------------------------------
        // Sound: defaults are built in (connect.wav embedded, disconnect generated).
        // connect.wav / disconnect.wav in the build folder replace them.
        // ------------------------------------------------------------------
        private static void PlaySound(bool connected)
        {
            try
            {
                DisposeCurrentPlayer();

                string externalFile = ExternalAssets.Find(connected ? "connect.wav" : "disconnect.wav");
                if (externalFile != null)
                {
                    try
                    {
                        player = new SoundPlayer(externalFile);
                        player.Load();   // validates the file; throws if it is not a valid PCM .wav
                    }
                    catch (Exception)
                    {
                        if (player != null) { player.Dispose(); player = null; }
                    }
                }

                if (player == null && connected)
                {
                    playerStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(
                        "Xbox360WirelessChatpad.Resources.connect.wav");

                    if (playerStream != null)
                        player = new SoundPlayer(playerStream);
                }

                if (player == null)
                    player = new SoundPlayer(BuildChime(connected));

                player.Play();
            }
            catch (Exception)
            {
                // The notification is cosmetic: never fail because of the sound
                DisposeCurrentPlayer();
            }
        }

        private static void DisposeCurrentPlayer()
        {
            if (player != null)
            {
                try { player.Stop(); } catch { }
                player.Dispose();
                player = null;
            }

            if (playerStream != null)
            {
                playerStream.Dispose();
                playerStream = null;
            }
        }

        // Two soft notes generated in memory: rising when connecting, falling when disconnecting
        private static MemoryStream BuildChime(bool connected)
        {
            const int sampleRate = 22050;
            double[] frequencies = connected ? new double[] { 783.99, 1174.66 } : new double[] { 1174.66, 783.99 };
            int[] lengthsMs = { 110, 280 };

            System.Collections.Generic.List<short> samples = new System.Collections.Generic.List<short>();
            for (int note = 0; note < frequencies.Length; note++)
            {
                int count = sampleRate * lengthsMs[note] / 1000;
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)sampleRate;
                    double attack = Math.Min(1.0, i / (sampleRate * 0.006));
                    double envelope = attack * Math.Exp(-t * 9.0);
                    double wave = Math.Sin(2 * Math.PI * frequencies[note] * t)
                                + 0.30 * Math.Sin(2 * Math.PI * frequencies[note] * 2 * t);
                    samples.Add((short)(wave * envelope * 0.30 * short.MaxValue));
                }
            }

            return ToWaveStream(samples, sampleRate);
        }

        // Plays the soft sound for a mode change: connect-style notes, but quieter and shorter
        private static void PlayModeSound(bool pcMode)
        {
            try
            {
                DisposeCurrentPlayer();

                string customFile = ExternalAssets.Find("mode.wav");

                if (customFile != null)
                {
                    try
                    {
                        player = new SoundPlayer(customFile);
                        player.Load();
                    }
                    catch (Exception)
                    {
                        if (player != null) { player.Dispose(); player = null; }
                    }
                }

                if (player == null)
                    player = new SoundPlayer(BuildSubtleChime(pcMode));

                player.Play();
            }
            catch (Exception)
            {
                // The notification is cosmetic: never fail because of the sound
            }
        }

        // Two quiet, short notes: rising for PC mode, falling for Game mode
        private static MemoryStream BuildSubtleChime(bool pcMode)
        {
            const int sampleRate = 22050;
            double[] frequencies = pcMode ? new double[] { 659.25, 880.00 } : new double[] { 880.00, 659.25 };
            int[] lengthsMs = { 70, 130 };

            System.Collections.Generic.List<short> samples = new System.Collections.Generic.List<short>();
            for (int note = 0; note < frequencies.Length; note++)
            {
                int count = sampleRate * lengthsMs[note] / 1000;
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)sampleRate;
                    double attack = Math.Min(1.0, i / (sampleRate * 0.008));
                    double release = Math.Min(1.0, (count - i) / (sampleRate * 0.020));   // no click at the end
                    double envelope = attack * release * Math.Exp(-t * 18.0);
                    double wave = Math.Sin(2 * Math.PI * frequencies[note] * t);
                    samples.Add((short)(wave * envelope * 0.10 * short.MaxValue));
                }
            }

            return ToWaveStream(samples, sampleRate);
        }

        // Wraps 16-bit mono samples in a PCM .wav stream
        private static MemoryStream ToWaveStream(System.Collections.Generic.List<short> samples, int sampleRate)
        {
            int dataLength = samples.Count * 2;
            MemoryStream stream = new MemoryStream();
            BinaryWriter writer = new BinaryWriter(stream);

            writer.Write(new char[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataLength);
            writer.Write(new char[] { 'W', 'A', 'V', 'E' });
            writer.Write(new char[] { 'f', 'm', 't', ' ' });
            writer.Write(16);                  // fmt chunk size
            writer.Write((short)1);            // PCM
            writer.Write((short)1);            // mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);      // bytes per second
            writer.Write((short)2);            // block align
            writer.Write((short)16);           // bits per sample
            writer.Write(new char[] { 'd', 'a', 't', 'a' });
            writer.Write(dataLength);
            foreach (short sample in samples)
                writer.Write(sample);

            writer.Flush();
            stream.Position = 0;
            return stream;
        }

        // ------------------------------------------------------------------
        // Per-pixel alpha window update (Win32)
        // ------------------------------------------------------------------
        private const int ULW_ALPHA = 2;
        private const byte AC_SRC_OVER = 0;
        private const byte AC_SRC_ALPHA = 1;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst,
            ref Size psize, IntPtr hdcSrc, ref Point pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        // Shows the current frame at the given position (the frame carries its own transparency)
        private void ApplyLayered(int left, int top)
        {
            if (!IsHandleCreated)
                return;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmapHandle = IntPtr.Zero;
            IntPtr previousBitmap = IntPtr.Zero;

            try
            {
                bitmapHandle = frame.GetHbitmap(Color.FromArgb(0));
                previousBitmap = SelectObject(memoryDc, bitmapHandle);

                Size size = frame.Size;
                Point source = Point.Empty;
                Point position = new Point(left, top);

                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = AC_SRC_ALPHA;

                UpdateLayeredWindow(Handle, screenDc, ref position, ref size, memoryDc, ref source, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);

                if (bitmapHandle != IntPtr.Zero)
                {
                    SelectObject(memoryDc, previousBitmap);
                    DeleteObject(bitmapHandle);
                }

                DeleteDC(memoryDc);
            }
        }
    }

    // ------------------------------------------------------------------
    //  Archivos opcionales en la carpeta de compilación (la del .exe).
    //  Los valores por defecto están incrustados en el EXE; si existe un
    //  archivo con el mismo nombre junto al .exe, se usa en su lugar.
    // ------------------------------------------------------------------
    internal static class ExternalAssets
    {
        // Devuelve la ruta completa del archivo si existe en la carpeta del .exe; si no, null.
        public static string Find(string fileName)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                return File.Exists(path) ? path : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

namespace Xbox360WirelessChatpad.Properties
{
    // Extra user settings (notifications and background start). They live here, in their own
    // partial class, so the designer-generated Settings.Designer.cs does not need to change.
    internal sealed partial class Settings
    {
        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("True")]
        public bool showNotifications
        {
            get { return ((bool)(this["showNotifications"])); }
            set { this["showNotifications"] = value; }
        }

        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("False")]
        public bool startInBackground
        {
            get { return ((bool)(this["startInBackground"])); }
            set { this["startInBackground"] = value; }
        }

        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("True")]
        public bool notificationSound
        {
            get { return ((bool)(this["notificationSound"])); }
            set { this["notificationSound"] = value; }
        }

        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("True")]
        public bool showModeNotifications
        {
            get { return ((bool)(this["showModeNotifications"])); }
            set { this["showModeNotifications"] = value; }
        }

        // Minutes without input after which the controller turns itself off (0 = disabled)
        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("0")]
        public int autoPowerOffMinutes
        {
            get { return ((int)(this["autoPowerOffMinutes"])); }
            set { this["autoPowerOffMinutes"] = value; }
        }

        // True until the settings saved by a previous build of the program have been imported.
        // The program version changes with every build, and Windows keeps the user settings in a
        // separate file per version, so without importing them the options would be lost.
        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("True")]
        public bool upgradeRequired
        {
            get { return ((bool)(this["upgradeRequired"])); }
            set { this["upgradeRequired"] = value; }
        }

        // Language of the Guide menu and the notifications: "es" (Spanish) or "en" (English)
        [global::System.Configuration.UserScopedSettingAttribute()]
        [global::System.Configuration.DefaultSettingValueAttribute("es")]
        public string guideLanguage
        {
            get { return ((string)(this["guideLanguage"])); }
            set { this["guideLanguage"] = value; }
        }
    }
}
