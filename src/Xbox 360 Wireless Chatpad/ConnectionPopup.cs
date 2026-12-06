using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    /// <summary>
    /// Animated connection notification, shown at the bottom center of the screen when a
    /// controller connects or disconnects. It slides up and fades in, stays for a few
    /// seconds, then slides down and fades out.
    ///
    /// The window never takes focus and ignores mouse clicks, so it does not interrupt
    /// whatever the user is doing. It is drawn by this program (no Microsoft artwork or
    /// sounds are used). It cannot be shown on top of exclusive full-screen games.
    /// </summary>
    internal sealed class ConnectionPopup : Form
    {
        // ------------------------------------------------------------------
        // Look and timing (adjust here)
        // ------------------------------------------------------------------
        private const int PopupWidth = 330;
        private const int PopupHeight = 82;
        private const int BottomMargin = 56;      // distance from the bottom of the work area
        private const int SlideDistance = 44;     // how far the popup slides while appearing

        private const int SlideInMs = 380;
        private const int HoldMs = 3000;
        private const int SlideOutMs = 420;

        private static readonly Color ConnectedColor = Color.FromArgb(125, 200, 40);
        private static readonly Color DisconnectedColor = Color.FromArgb(240, 170, 40);
        private static readonly Color UnlitColor = Color.FromArgb(72, 76, 80);

        // ------------------------------------------------------------------
        // State
        // ------------------------------------------------------------------
        private static ConnectionPopup current;
        private static SoundPlayer player;

        private readonly int controllerNumber;
        private readonly bool connected;
        private readonly Bitmap artwork;
        private readonly Timer animationTimer = new Timer();
        private readonly Stopwatch clock = new Stopwatch();

        private int targetLeft;
        private int targetTop;

        /// <summary>
        /// Shows the notification for a controller (1 to 4). An earlier notification that
        /// is still visible is replaced. Must be called from the UI thread.
        /// </summary>
        public static void ShowNotification(int controller, bool connected, bool playSound)
        {
            if (current != null && !current.IsDisposed)
                current.Close();

            current = new ConnectionPopup(controller, connected);
            current.Show();

            if (playSound)
                PlaySound(connected);
        }

        /// <summary>Closes the notification if one is visible.</summary>
        public static void CloseCurrent()
        {
            if (current != null && !current.IsDisposed)
                current.Close();
            current = null;
        }

        private ConnectionPopup(int controller, bool isConnected)
        {
            controllerNumber = controller;
            connected = isConnected;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(PopupWidth, PopupHeight);

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            targetLeft = area.Left + (area.Width - PopupWidth) / 2;
            targetTop = area.Bottom - PopupHeight - BottomMargin;
            Location = new Point(targetLeft, targetTop + SlideDistance);

            artwork = RenderArtwork();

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

            // Start fully transparent, then animate
            ApplyLayered(targetLeft, targetTop + SlideDistance, 0);
            clock.Start();
            animationTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            animationTimer.Stop();
            animationTimer.Dispose();
            artwork.Dispose();

            if (current == this)
                current = null;

            base.OnFormClosed(e);
        }

        // ------------------------------------------------------------------
        // Animation
        // ------------------------------------------------------------------
        private void OnAnimationTick(object sender, EventArgs e)
        {
            long t = clock.ElapsedMilliseconds;
            int top;
            byte alpha;

            if (t < SlideInMs)
            {
                // Appearing: fast at the start, slowing down (ease out)
                double p = 1.0 - Math.Pow(1.0 - (t / (double)SlideInMs), 3);
                top = targetTop + (int)Math.Round(SlideDistance * (1.0 - p));
                alpha = (byte)Math.Round(255 * p);
            }
            else if (t < SlideInMs + HoldMs)
            {
                top = targetTop;
                alpha = 255;
            }
            else if (t < SlideInMs + HoldMs + SlideOutMs)
            {
                // Disappearing: slow at the start, speeding up (ease in)
                double p = (t - SlideInMs - HoldMs) / (double)SlideOutMs;
                double q = p * p;
                top = targetTop + (int)Math.Round(SlideDistance * q);
                alpha = (byte)Math.Round(255 * (1.0 - q));
            }
            else
            {
                animationTimer.Stop();
                Close();
                return;
            }

            ApplyLayered(targetLeft, top, alpha);
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------
        private Bitmap RenderArtwork()
        {
            Bitmap bmp = new Bitmap(PopupWidth, PopupHeight, PixelFormat.Format32bppArgb);
            Color accent = connected ? ConnectedColor : DisconnectedColor;

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                Rectangle body = new Rectangle(1, 1, PopupWidth - 3, PopupHeight - 3);

                using (GraphicsPath path = RoundedRectangle(body, 16))
                {
                    using (LinearGradientBrush background = new LinearGradientBrush(
                        body, Color.FromArgb(240, 54, 58, 62), Color.FromArgb(240, 20, 22, 24), 90f))
                    {
                        g.FillPath(background, path);
                    }

                    using (Pen edge = new Pen(Color.FromArgb(80, 255, 255, 255), 1f))
                    {
                        g.DrawPath(edge, path);
                    }
                }

                DrawRing(g, new Rectangle(18, 17, 48, 48), accent);

                using (Font titleFont = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font subtitleFont = new Font("Segoe UI", 16f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (Brush titleBrush = new SolidBrush(Color.FromArgb(245, 245, 245)))
                using (Brush subtitleBrush = new SolidBrush(accent))
                {
                    g.DrawString("Controller " + controllerNumber, titleFont, titleBrush, 82, 16);
                    g.DrawString(connected ? "Connected" : "Disconnected", subtitleFont, subtitleBrush, 83, 43);
                }
            }

            return bmp;
        }

        // Ring made of four quadrants, like the light ring of the controller.
        // Controller 1 = top left, 2 = top right, 3 = bottom left, 4 = bottom right.
        private void DrawRing(Graphics g, Rectangle bounds, Color accent)
        {
            const float penWidth = 7f;
            RectangleF arcBounds = new RectangleF(
                bounds.X + penWidth, bounds.Y + penWidth,
                bounds.Width - 2 * penWidth, bounds.Height - 2 * penWidth);

            // GDI+ angles: 0 = 3 o'clock, increasing clockwise
            float[] quadrantStart = { 180f, 270f, 90f, 0f };
            int lit = Math.Max(1, Math.Min(4, controllerNumber)) - 1;

            for (int i = 0; i < 4; i++)
            {
                float start = quadrantStart[i] + 12f;
                float sweep = 66f;

                if (i == lit)
                {
                    // Soft glow around the lit quadrant
                    DrawArc(g, arcBounds, start, sweep, Color.FromArgb(55, accent), penWidth + 7f);
                    DrawArc(g, arcBounds, start, sweep, Color.FromArgb(110, accent), penWidth + 3f);
                    DrawArc(g, arcBounds, start, sweep, accent, penWidth);
                }
                else
                {
                    DrawArc(g, arcBounds, start, sweep, UnlitColor, penWidth);
                }
            }

            using (Brush center = new SolidBrush(Color.FromArgb(150, accent)))
            {
                float cx = bounds.X + bounds.Width / 2f;
                float cy = bounds.Y + bounds.Height / 2f;
                g.FillEllipse(center, cx - 4f, cy - 4f, 8f, 8f);
            }
        }

        private static void DrawArc(Graphics g, RectangleF bounds, float start, float sweep, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, bounds, start, sweep);
            }
        }

        private static GraphicsPath RoundedRectangle(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ------------------------------------------------------------------
        // Sound: a short chime generated in memory (no audio files needed)
        // ------------------------------------------------------------------
        private static void PlaySound(bool connected)
        {
            try
            {
                if (player != null)
                    player.Dispose();

                // Optional: connect.wav / disconnect.wav next to the program replace the built-in
                // chime (PCM .wav files only)
                string customFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    connected ? "connect.wav" : "disconnect.wav");

                if (File.Exists(customFile))
                {
                    player = new SoundPlayer(customFile);
                }
                else
                {
                    player = new SoundPlayer(BuildChime(connected));
                }

                player.Play();
            }
            catch (Exception)
            {
                // The notification is cosmetic: never fail because of the sound
            }
        }

        // Two soft notes: rising when a controller connects, falling when it disconnects
        private static MemoryStream BuildChime(bool connected)
        {
            const int sampleRate = 22050;
            double[] frequencies = connected ? new double[] { 783.99, 1174.66 } : new double[] { 1174.66, 783.99 };
            int[] lengthsMs = { 110, 280 };

            List<short> samples = new List<short>();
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

        // Draws the artwork at the given position with the given overall opacity (0-255)
        private void ApplyLayered(int left, int top, byte alpha)
        {
            if (!IsHandleCreated)
                return;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmapHandle = IntPtr.Zero;
            IntPtr previousBitmap = IntPtr.Zero;

            try
            {
                bitmapHandle = artwork.GetHbitmap(Color.FromArgb(0));
                previousBitmap = SelectObject(memoryDc, bitmapHandle);

                Size size = artwork.Size;
                Point source = Point.Empty;
                Point position = new Point(left, top);

                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = alpha;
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
}

namespace Xbox360WirelessChatpad.Properties
{
    // Extra user settings for the connection notification. They live here, in their own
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
    }
}
