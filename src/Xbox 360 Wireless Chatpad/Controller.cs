using System;
using System.Collections.Generic;
using System.Windows.Forms;

using InputManager;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

using LibUsbDotNet;
using LibUsbDotNet.Main;

namespace Xbox360WirelessChatpad
{
    partial class Controller
    {

        private int leftTriggerValue = 0;

        private void RepeatStart(Keys key)
        {
            if (!mouseModeFlag) return;
            lock (repeatKeys)
            {
                if (!repeatKeys.TryGetValue(key, out var st))
                {
                    st = new RepeatState();
                    repeatKeys[key] = st;
                }
                st.Active = true;
                st.DueAtMs = Environment.TickCount + REPEAT_DELAY_MS;
            }
        }

        private void RepeatStop(Keys key)
        {
            lock (repeatKeys)
            {
                if (repeatKeys.TryGetValue(key, out var st))
                    st.Active = false;
            }
        }

        private void RepeatLoop()
        {
            while (repeatWorkerRun)
            {
                int now = Environment.TickCount;
                List<Keys> fire = null;

                lock (repeatKeys)
                {
                    foreach (var kv in repeatKeys)
                    {
                        var k = kv.Key; var st = kv.Value;
                        if (st.Active && unchecked(now - st.DueAtMs) >= 0)
                        {
                            if (fire == null)
                                fire = new List<Keys>();
                            fire.Add(k);
                            st.DueAtMs = now + REPEAT_RATE_MS;
                        }
                    }
                }

                if (fire != null)
                    foreach (var k in fire) Keyboard.KeyPress(k);

                System.Threading.Thread.Sleep(8);
            }
        }

        private bool aClickActive = false;
        private bool lsClickActive = false;

        // Tracks if the Wireless Controller is attached
        public bool controllerAttached = false;

        // Tracks the connected controller's number
        private int controllerNumber;

        // Tracks if the trigger will behave like a button or axis
        private bool triggerAsButton;

        // The Controllers associated endpoint writer in the receiver
        private UsbEndpointWriter epWriter;
        
        // Parent Window object necessary to communicate with form controls
        private Window_Main parentWindow;

        // Keep-Alive Thread, this will execute keep-alive commands periodically
        private System.Threading.Thread threadKeepAlive = null;
        private bool inhibitKeepAlive = false;
        private int inhibitCounter = 0;

        // Button Combo Thread, this will execute to monitor for special button
        // combinations like Mouse Mode and Shutdown
        private System.Threading.Thread threadButtonCombo = null;

        // MouseMode Thread, this will execute periodically to move the mouse cursor
        // and scroll vertical when inidcated by joystick data
        private System.Threading.Thread mouseModeThread = null;

        // Determines if the chatpad needs initialization/handshake command.
        private bool chatpadInitNeeded = true;

        // Mapping for various device commands
        private Dictionary<string, byte[]> controllerCommands = new Dictionary<string, byte[]>()
            {
                // General Device Commands
                { "RefreshConnection",  new byte[4] {0x08, 0x00, 0x00, 0x00} },
                { "KeepAlive1",         new byte[4] {0x00, 0x00, 0x0C, 0x1F} },
                { "KeepAlive2",         new byte[4] {0x00, 0x00, 0x0C, 0x1E} },
                { "ChatpadInit",        new byte[4] {0x00, 0x00, 0x0C, 0x1B} },
                { "SetControllerNum1",  new byte[4] {0x00, 0x00, 0x08, 0x42} },
                { "SetControllerNum2",  new byte[4] {0x00, 0x00, 0x08, 0x43} },
                { "SetControllerNum3",  new byte[4] {0x00, 0x00, 0x08, 0x44} },
                { "SetControllerNum4",  new byte[4] {0x00, 0x00, 0x08, 0x45} },
                { "DisableController",  new byte[4] {0x00, 0x00, 0x08, 0xC0} },

                // Chatpad LED Commands
                { "GreenOn",       new byte[4] {0x00, 0x00, 0x0C, 0x09} },
                { "GreenOff",      new byte[4] {0x00, 0x00, 0x0C, 0x01} },
                { "OrangeOn",      new byte[4] {0x00, 0x00, 0x0C, 0x0A} },
                { "OrangeOff",     new byte[4] {0x00, 0x00, 0x0C, 0x02} },
                { "MessengerOn",   new byte[4] {0x00, 0x00, 0x0C, 0x0B} },
                { "MessengerOff",  new byte[4] {0x00, 0x00, 0x0C, 0x03} },
                { "CapslockOn",    new byte[4] {0x00, 0x00, 0x0C, 0x08} },
                { "CapslockOff",   new byte[4] {0x00, 0x00, 0x0C, 0x00} }
            };

        // Contains the mapping of Chatpad Buttons, Green Modifiers, and
        // Orange Modifiers respectively.
        private Dictionary<int, Keys> keyMap = new Dictionary<int, Keys>();
        private Dictionary<int, string> greenMap = new Dictionary<int, string>();
        private Dictionary<int, string> orangeMap = new Dictionary<int, string>();


        // Tracks which Chatpad Modifiers are active
        private Dictionary<string, bool> chatpadMod = new Dictionary<string, bool>()
            {
                { "Green", false },
                { "Orange", false },
                { "Shift", false },
                { "Capslock", false },
                { "Messenger", false }
            };

        // Tracks which Chatpad LEDs are illuminated
        private Dictionary<string, bool> chatpadLED = new Dictionary<string, bool>()
            {
                { "Green", false },
                { "Orange", false },
                { "Capslock", false },
                { "Messenger", false }
            };

        // Tracks which keys are currently being held down, used to
        // determine if a keystroke should be sent or not
        private List<byte> chatpadKeysHeld = new List<byte>();

        // Tracks which keyboard keys are down, used to track if a
        // KeyUp command needs to be sent or not
        private List<Keys> keyboardKeysDown = new List<Keys>();

        // Identifies if the sent key data should be upper case or lower case
        private bool flagUpperCase = false;

        // Identifies if Alt-Tab cycling has begun


        // Used to determine if the data has changed since the last packet
        private byte[] dataPacketLast = new byte[3]; 


        // -----------------
        // Gamepad Variables
        // -----------------

        // ------------------------------------------------------------------
        // Virtual Xbox 360 gamepad (ViGEmBus). Replaces the former vJoy output: Windows, games,
        // Game Bar and tools such as JoyXoff see a normal XInput controller.
        // ------------------------------------------------------------------

        // One ViGEm client shared by the four controller slots
        private static ViGEmClient vigemClient = null;

        // The virtual Xbox 360 pad of this slot. It is only plugged in while
        // the physical wireless controller is connected.
        private IXbox360Controller pad = null;
        private bool padConnected = false;
        private readonly object padLock = new object();

        // Virtual Guide button: it is pressed for a fixed time (GUIDE_PULSE_MS) and then released
        // by a timer. The receiver only sends a packet when something changes, so relying on
        // "the next packet" to release it left the button stuck (or pressed for only a few ms,
        // which Game Bar often missed).
        private const int GUIDE_PULSE_MS = 120;
        private bool guideVirtualDown;
        private System.Threading.Timer guidePulseTimer;
        private ushort lastPadButtons;
        private short lastPadLX, lastPadLY, lastPadRX, lastPadRY;
        private byte lastPadLT, lastPadRT;

        // Serializes writes to the receiver (keep-alive, LEDs and rumble share the endpoint)
        private readonly object sendLock = new object();

        // True while Start is held together with Back (the mouse mode toggle combo), so that
        // releasing Start does not send an Enter key press in mouse mode
        private bool startUsedInCombo = false;

        // ---- Inactivity power-off: the controller turns off after a period without input ----
        // Input = a button pressed or held, a trigger pulled, a stick moved noticeably or held away
        // from the center (e.g. moving the mouse in Mouse Mode), or a chatpad key event.
        private int autoOffMinutes;
        private int lastActivityTick = Environment.TickCount;
        private byte actLT, actRT;
        private short actLX, actLY, actRX, actRY;
        private const int ACTIVITY_TRIGGER_DELTA = 20;
        private const int ACTIVITY_STICK_DELTA = 6000;
        private const int ACTIVITY_TRIGGER_HELD = 60;     // a trigger kept pulled is not inactivity
        private const int ACTIVITY_STICK_HELD_MIN = 7000; // a stick kept pushed beyond this (and the deadzone) is not inactivity

        // Minutes without input before the controller turns itself off (0 = disabled)
        public int autoPowerOffMinutes
        {
            get { return autoOffMinutes; }
            set { autoOffMinutes = value; lastActivityTick = Environment.TickCount; }
        }

        private void MarkActivity()
        {
            lastActivityTick = Environment.TickCount;
        }

        private void TrackGamepadActivity(byte[] d, byte b6, byte b7)
        {
            bool active = b6 != lastBtn6 || b7 != lastBtn7;
            byte lt = d[8], rt = d[9];
            short lx = (short)(d[10] | (d[11] << 8));
            short ly = (short)(d[12] | (d[13] << 8));
            short rx = (short)(d[14] | (d[15] << 8));
            short ry = (short)(d[16] | (d[17] << 8));

            if (Math.Abs(lt - actLT) >= ACTIVITY_TRIGGER_DELTA || Math.Abs(rt - actRT) >= ACTIVITY_TRIGGER_DELTA ||
                Math.Abs(lx - actLX) >= ACTIVITY_STICK_DELTA || Math.Abs(ly - actLY) >= ACTIVITY_STICK_DELTA ||
                Math.Abs(rx - actRX) >= ACTIVITY_STICK_DELTA || Math.Abs(ry - actRY) >= ACTIVITY_STICK_DELTA)
                active = true;

            // Input that is being held counts as activity too, not only changes: a button kept
            // pressed, a trigger kept pulled, or a stick kept away from the center
            if (b6 != 0 || b7 != 0)
                active = true;
            if (lt >= ACTIVITY_TRIGGER_HELD || rt >= ACTIVITY_TRIGGER_HELD)
                active = true;
            if (Math.Max(Math.Abs((int)lx), Math.Abs((int)ly)) > Math.Max(deadzoneL, ACTIVITY_STICK_HELD_MIN) ||
                Math.Max(Math.Abs((int)rx), Math.Abs((int)ry)) > Math.Max(deadzoneR, ACTIVITY_STICK_HELD_MIN))
                active = true;

            if (active)
            {
                actLT = lt; actRT = rt; actLX = lx; actLY = ly; actRX = rx; actRY = ry;
                MarkActivity();
            }
        }

        // Called twice a second: turns the controller off after the configured time of inactivity
        private void CheckAutoPowerOff()
        {
            int minutes = autoOffMinutes;
            if (minutes <= 0 || !controllerAttached)
                return;

            int idleMs = unchecked(Environment.TickCount - lastActivityTick);
            if (idleMs >= minutes * 60000)
            {
                lastActivityTick = Environment.TickCount;
                try
                {
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                        "Controller " + controllerNumber + " turned off after " + minutes + " minutes of inactivity.");
                    killController();
                }
                catch (Exception)
                {
                }
            }
        }

        // Last battery value reported by the controller (-1 = none yet)
        private int lastBatteryRaw = -1;

        // Guide button: a short tap is forwarded to Windows/Xbox Game Bar;
        // holding it for two seconds opens this application's Guide overlay.
        private const int GUIDE_MENU_HOLD_MS = 2000;
        private DateTime guidePressStartedUtc;
        private bool guidePressPending;
        private bool guideTapPulsePending;
        // The receiver only sends a packet when something changes, so a held Guide button
        // would not be noticed after 1 s without a timer. This timer opens the menu on time.
        private readonly object guideLock = new object();
        private System.Threading.Timer guideHoldTimer;
        private volatile bool guideHeld;

        // Chatpad state while the Guide menu is open (used by the controller tester).
        // While the menu is open nothing the chatpad does is sent to Windows.
        private readonly object testerLock = new object();
        private volatile bool chatpadSeen;
        // Time (Environment.TickCount) of the last frame sent by the chatpad. An attached chatpad
        // sends a counter frame every second (F0 04 ...) even when no key is pressed; the longest
        // pause seen while it was attached is 3.8 s. When it is unplugged the frames stop.
        private int lastChatpadFrameTick;
        private const int CHATPAD_TIMEOUT_MS = 6000;
        private bool chatpadSuppressed;
        private bool tGreen, tOrange, tShift, tCaps, tMessenger;
        private bool messengerWinDown;   // la tecla Messenger mantiene pulsada la tecla Windows
        private byte tKey1, tKey2;

        // The wireless packet already uses the XInput bit layout for bytes 6 and 7
        // (wButtons), so every bit maps 1:1 onto a ViGEm button.
        private static readonly ushort[] PadMasks =
        {
            0x0001, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080,
            0x0100, 0x0200, 0x0400, 0x1000, 0x2000, 0x4000, 0x8000
        };

        private static readonly Xbox360Button[] PadButtons =
        {
            Xbox360Button.Up, Xbox360Button.Down, Xbox360Button.Left, Xbox360Button.Right,
            Xbox360Button.Start, Xbox360Button.Back, Xbox360Button.LeftThumb, Xbox360Button.RightThumb,
            Xbox360Button.LeftShoulder, Xbox360Button.RightShoulder, Xbox360Button.Guide,
            Xbox360Button.A, Xbox360Button.B, Xbox360Button.X, Xbox360Button.Y
        };

        // Keeps the RT -> Alt+Tab shortcut from firing inside games. Set to false
        // to get the previous behaviour (Alt+Tab with RT in every mode).
        private const bool ALT_TAB_ONLY_IN_MOUSE_MODE = true;

        // Deadzone variables for the joysticks on the gamepad
        public int deadzoneL = 0;
        public int deadzoneR = 0;
        // Deadzones of the analog triggers, in percent (0 to 50)
        public int triggerDeadzoneL = 0;
        public int triggerDeadzoneR = 0;

        // Below the deadzone nothing is sent; the rest of the travel is rescaled to 0..255
        private static int ApplyTriggerDeadzone(int value, int percent)
        {
            int limit = percent * 255 / 100;
            return value <= limit ? 0 : (value - limit) * 255 / (255 - limit);
        }

        // Global Mouse Mode Flag for use by data packet processing
        public bool mouseModeFlag = false;

        // Relative Mouse Data based on Joystick location. This will
        // be used by a higher level timer function to continually move
        // the mouse.
        private int mouseVelX, mouseVelY;

        // Direction Data for the Right Joystick location. This will
        // be used by a higher level timer function to continually hold
        // down an arrow key, allowing for scrolling or other fast navigation.
        // 0 = Neutral, 
        private int rightStickDir;

        // Special Command booleans used to detect when special button
        // combinations are pressed
        private bool cmdMouseModeToggle = false;

        // Identifies if the left or right mouse buttons are depressed
        // Only used in Mouse Mode.
        private bool leftButtonDown = false;
        private bool rightButtonDown = false;
        private bool navActive = false;

        // --- Auto-Repeat en modo mouse ---
        private class RepeatState { public bool Active; public int DueAtMs; }

        private readonly Dictionary<Keys, RepeatState> repeatKeys = new Dictionary<Keys, RepeatState>();
        private System.Threading.Thread repeatWorker;
        private volatile bool repeatWorkerRun = false;

        // Key repeat settings (similar to the OS keyboard)
        private const int REPEAT_DELAY_MS = 420;   // initial delay
        private const int REPEAT_RATE_MS = 50;    // repeat interval

        // RT -> Alt+Tab (hold Alt)
        private bool altHeldByRT = false;
        private int lastRightTrig = 0; // previous RT value (0-255)

        // --- Mouse-mode helpers ---
        // D-pad -> arrow keys ("key held" state)
        private bool dpadUpHeld = false, dpadDownHeld = false, dpadLeftHeld = false, dpadRightHeld = false;

        // Modifiers held by the gamepad
        private bool ctrlHeldByPad = false;
        private bool altHeldByPad = false;

        // Previous state of the button bytes (used to detect edges)
        private byte lastBtn6 = 0; // Start/Back/LStick/RStick (y otros)
        private byte lastBtn7 = 0; // A/B/X/Y + LB/RB
        private bool suppressGamepadUntilReleased = false;

        private void HoldArrow(ref bool heldFlag, bool wantDown, Keys key)
        {
            if (wantDown && !heldFlag)
            {
                Keyboard.KeyDown(key);
                heldFlag = true;
                RepeatStart(key);   // start auto-repeat
            }
            else if (!wantDown && heldFlag)
            {
                RepeatStop(key);    // << y esto
                Keyboard.KeyUp(key);
                heldFlag = false;
            }
        }

        public Controller(Window_Main window)
        {
            // Stores the passed window as parentWindow for furtue use
            parentWindow = window;

            // Create the shared ViGEm client once and one virtual Xbox 360 pad per slot.
            // The pad is not plugged in yet: that happens when the physical controller connects.
            try
            {
                if (vigemClient == null)
                    vigemClient = new ViGEmClient();

                pad = vigemClient.CreateXbox360Controller();
                pad.AutoSubmitReport = false;
                pad.FeedbackReceived += OnPadFeedback;
            }
            catch (Exception)
            {
                // ViGEmBus is not installed or not running
                throw new ViGEmNotAvailableException();
            }
        }

        public void registerEndpointWriter(UsbEndpointWriter writer)
        {
            // Store the Endpoint Writer for future use
            epWriter = writer;
        }

        public void registerJoystick(int ctrlNum)
        {
            // Only stores the slot number now. The virtual Xbox 360 pad is plugged
            // in when the physical controller connects (see ConnectPad).
            controllerNumber = ctrlNum;
        }

        // ---------------------------------------------
        // Virtual Xbox 360 pad helpers (ViGEmBus)
        // ---------------------------------------------

        private void ConnectPad()
        {
            lock (padLock)
            {
                if (pad == null || padConnected)
                    return;

                try
                {
                    pad.Connect();
                    padConnected = true;
                }
                catch (Exception)
                {
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                        "WARNING: Failed to create the virtual Xbox 360 gamepad for controller " + controllerNumber + ".");
                }
            }
        }

        private void DisconnectPad()
        {
            lock (padLock)
            {
                if (pad == null || !padConnected)
                    return;

                try { pad.Disconnect(); } catch (Exception) { }
                padConnected = false;
            }

            // Make sure the physical motors stop
            SendRumble(0, 0);
        }

        // Sends one complete state to the virtual pad
        private void SubmitPad(ushort buttons, short lx, short ly, short rx, short ry, byte lt, byte rt)
        {
            lock (padLock)
            {
                if (pad == null || !padConnected)
                    return;

                // Remember the real state so the Guide pulse can be released later
                lastPadButtons = buttons;
                lastPadLX = lx; lastPadLY = ly; lastPadRX = rx; lastPadRY = ry;
                lastPadLT = lt; lastPadRT = rt;

                // The physical Guide bit never goes straight to the virtual pad: only the timed pulse does
                buttons = (ushort)(buttons & ~0x0400);
                if (guideVirtualDown)
                    buttons = (ushort)(buttons | 0x0400);

                for (int i = 0; i < PadMasks.Length; i++)
                    pad.SetButtonState(PadButtons[i], (buttons & PadMasks[i]) != 0);

                pad.SetAxisValue(Xbox360Axis.LeftThumbX, lx);
                pad.SetAxisValue(Xbox360Axis.LeftThumbY, ly);
                pad.SetAxisValue(Xbox360Axis.RightThumbX, rx);
                pad.SetAxisValue(Xbox360Axis.RightThumbY, ry);
                pad.SetSliderValue(Xbox360Slider.LeftTrigger, lt);
                pad.SetSliderValue(Xbox360Slider.RightTrigger, rt);
                pad.SubmitReport();
            }
        }

        // Presses the virtual Guide button for GUIDE_PULSE_MS and releases it with a timer,
        // independent of whether more packets arrive from the controller.
        private void StartGuidePulse()
        {
            lock (padLock)
            {
                if (pad == null || !padConnected)
                    return;
                if (guidePulseTimer != null) { guidePulseTimer.Dispose(); guidePulseTimer = null; }
                guideVirtualDown = true;
            }
            SubmitPad(lastPadButtons, lastPadLX, lastPadLY, lastPadRX, lastPadRY, lastPadLT, lastPadRT);

            lock (padLock)
            {
                guidePulseTimer = new System.Threading.Timer(EndGuidePulse, null,
                    GUIDE_PULSE_MS, System.Threading.Timeout.Infinite);
            }
        }

        private void EndGuidePulse(object state)
        {
            try
            {
                lock (padLock)
                {
                    guideVirtualDown = false;
                    if (guidePulseTimer != null) { guidePulseTimer.Dispose(); guidePulseTimer = null; }
                }
                SubmitPad(lastPadButtons, lastPadLX, lastPadLY, lastPadRX, lastPadRY, lastPadLT, lastPadRT);
            }
            catch (Exception)
            {
            }
        }

        // Releases every button and centers every axis
        private void ResetPad()
        {
            SubmitPad(0, 0, 0, 0, 0, 0, 0);
        }

        // A game asked the virtual pad to vibrate: forward it to the real controller
        private void OnPadFeedback(object sender, Xbox360FeedbackReceivedEventArgs e)
        {
            SendRumble(e.LargeMotor, e.SmallMotor);
        }

        // Short, light vibration used as feedback when mouse mode is switched on or off
        private void HapticPulse()
        {
            System.Threading.Thread pulse = new System.Threading.Thread(() =>
            {
                try
                {
                    SendRumble(110, 190);
                    System.Threading.Thread.Sleep(140);
                    SendRumble(0, 0);
                }
                catch (Exception)
                {
                }
            });
            pulse.IsBackground = true;
            pulse.Start();
        }

        // Opens the Guide overlay after the Guide button has been held long enough.
        // Called from the packet handler and from the hold timer; only one of them wins.
        private bool TryOpenGuideMenuFromHold()
        {
            lock (guideLock)
            {
                if (!guidePressPending || !guideHeld)
                    return false;
                guidePressPending = false;
                guideTapPulsePending = false;
            }
            GuideMenuHaptic();
            parentWindow.ToggleGuideMenu(controllerNumber);
            return true;
        }

        private void OnGuideHoldTimer(object state)
        {
            try
            {
                if (!parentWindow.IsGuideMenuOpen)
                    TryOpenGuideMenuFromHold();
            }
            catch (Exception)
            {
            }
        }

        // Short vibration confirming that the Guide menu has opened
        private void GuideMenuHaptic()
        {
            System.Threading.Thread pulse = new System.Threading.Thread(() =>
            {
                try
                {
                    SendRumble(150, 220);
                    System.Threading.Thread.Sleep(120);
                    SendRumble(0, 0);
                }
                catch (Exception)
                {
                }
            });
            pulse.IsBackground = true;
            pulse.Start();
        }

        private void SendRumble(byte largeMotor, byte smallMotor)
        {
            if (epWriter == null || !controllerAttached)
                return;

            // Rumble command for the Xbox 360 wireless receiver (12 bytes, same layout as the
            // Linux xpad driver). Verified on a receiver with VID 0x045E / PID 0x02A9.
            byte[] rumble = new byte[12]
            {
                0x00, 0x01, 0x0F, 0xC0, 0x00, largeMotor, smallMotor, 0x00, 0x00, 0x00, 0x00, 0x00
            };

            sendData(rumble);
        }

        // Used by the Guide menu's vibration test (large = left motor, small = right motor)
        public void TestRumble(byte largeMotor, byte smallMotor)
        {
            SendRumble(largeMotor, smallMotor);
        }

        // ------------------------------------------------------------------------------------
        // Battery level calibration
        //
        // The wireless receiver's battery byte (00 00 00 13 xx and the 13/1B header variants) is not
        // a plain percentage. Bits 7..5 are a voltage-like scale of 8 steps (0 to 7) and the rest of
        // the byte is always 0x02 or 0x03. Readings of battery-log.csv / packet-log.csv
        // (9 to 20 Dec 2026, Duracell AA batteries, one controller) show that:
        //  - fresh batteries rest at E2/E3 (7) with dips to C2 (6) and sometimes A2 (5);
        //  - after about five days they rest at A2/A3 (5) with dips to 82 (4), and E2 shows up
        //    only now and then while the controller is idle (the voltage recovers);
        //  - worn batteries also rest at A2 (5) but under load they drop to 62/22/02 (3/1/0),
        //    in nearly half of the readings, many times per minute.
        // So a single reading says little: the dips are caused by the load (motors, radio), not by
        // the charge, and the same value (A2) is read with half and with worn batteries. The level
        // is therefore estimated with two slow averages over the readings (bursts closer than
        // 1.5 s count as one, keeping the highest value):
        //  - rest: the average of the readings, never taken below step 4, so load dips do not
        //          count. >= 6.3 Full, < 5.7 Medium (hysteresis in between), < 4.2 Low.
        //  - deep: the share of readings at step 3 or lower. >= 18 % means worn batteries (Low,
        //          or Empty if the plain average is under 1.8); it clears under 8 %.
        // The averages are kept across reconnections (the controller reconnects every few
        // seconds) and only start over when new batteries are detected: while the batteries are
        // marked as worn, five consecutive readings at step 6 or higher.
        // The constants below are the calibration; change them to tune the readings.
        // ------------------------------------------------------------------------------------
        private const int BATTERY_FLOOR = 4;              // lowest step counted for the resting level
        private const double BATTERY_ALPHA = 0.10;        // weight of each new reading (slow average)
        private const double BATTERY_FULL_UP = 6.3;       // resting level to go up to Full
        private const double BATTERY_FULL_DOWN = 5.7;     // resting level to go down from Full
        private const double BATTERY_LOW_BELOW = 4.2;     // resting level under which it is Low
        private const double BATTERY_WORN_IN = 0.18;      // share of deep dips that marks worn batteries
        private const double BATTERY_WORN_OUT = 0.08;     // share under which they are not worn any more
        private const double BATTERY_EMPTY_BELOW = 1.8;   // plain average (worn batteries) for Empty
        private const int BATTERY_DEEP_STEP = 3;          // steps at or under this are deep dips
        private const int BATTERY_WARMUP = 6;             // readings before the worn state can be set
        private const int BATTERY_BURST_MS = 1500;        // readings closer than this count as one
        private const int BATTERY_NEW_RUN = 5;            // consecutive high readings = new batteries
        private const int BATTERY_NEW_STEP = 6;           // "high" for the new batteries check

        private readonly object batteryLock = new object();
        private int batteryCount;
        private double batteryRest, batteryDeep, batteryPlain;
        private int prevCount;
        private double prevRest, prevDeep, prevPlain;    // averages before the current burst
        private int curBurstStep;
        private int batteryWarmMax;                        // highest step seen while the averages warm up
        private bool batteryHasReading;
        private int lastBatteryReadingTick;
        private bool batteryWorn;
        private int batteryShownLevel = -1;
        private readonly System.Collections.Generic.List<int> recentBursts = new System.Collections.Generic.List<int>();
        private int lastBatteryLevel = -1;

        private void CommitBatteryStep(int step)
        {
            batteryCount++;
            if (step > batteryWarmMax) batteryWarmMax = step;
            double a = Math.Max(1.0 / batteryCount, BATTERY_ALPHA);   // plain mean while there are few readings
            batteryRest += a * (Math.Max(step, BATTERY_FLOOR) - batteryRest);
            batteryDeep += a * ((step <= BATTERY_DEEP_STEP ? 1.0 : 0.0) - batteryDeep);
            batteryPlain += a * (step - batteryPlain);
        }

        private int ComputeBatteryLevel()
        {
            if (batteryCount >= BATTERY_WARMUP)
            {
                if (batteryDeep >= BATTERY_WORN_IN) batteryWorn = true;
                else if (batteryDeep <= BATTERY_WORN_OUT) batteryWorn = false;
            }

            int level;
            if (batteryCount < BATTERY_WARMUP)   // too few readings: judge by the highest one
                level = batteryWarmMax >= BATTERY_NEW_STEP ? 3 : (batteryWarmMax >= 5 ? 2 : 1);
            else if (batteryWorn)
                level = batteryPlain < BATTERY_EMPTY_BELOW ? 0 : 1;
            else if (batteryRest < BATTERY_LOW_BELOW)
                level = 1;
            else if (batteryRest >= BATTERY_FULL_UP)
                level = 3;
            else if (batteryRest < BATTERY_FULL_DOWN)
                level = 2;
            else
                level = (batteryShownLevel == 2 || batteryShownLevel == 3) ? batteryShownLevel : 2;   // hysteresis

            batteryShownLevel = level;
            return level;
        }

        // Adds a reading and returns the level to show (0 empty, 1 low, 2 medium, 3 full)
        private int SmoothBatteryLevel(byte raw)
        {
            lock (batteryLock)
            {
                int step = (raw >> 5) & 0x07;
                int now = Environment.TickCount;
                bool sameBurst = batteryHasReading && unchecked(now - lastBatteryReadingTick) < BATTERY_BURST_MS;
                batteryHasReading = true;
                lastBatteryReadingTick = now;

                if (sameBurst)
                {
                    // Load only lowers the reading, so the burst keeps its highest value
                    if (step > curBurstStep)
                    {
                        batteryCount = prevCount; batteryRest = prevRest; batteryDeep = prevDeep; batteryPlain = prevPlain;
                        curBurstStep = step;
                        CommitBatteryStep(step);
                        if (recentBursts.Count > 0) recentBursts[recentBursts.Count - 1] = step;
                    }
                }
                else
                {
                    prevCount = batteryCount; prevRest = batteryRest; prevDeep = batteryDeep; prevPlain = batteryPlain;
                    curBurstStep = step;
                    CommitBatteryStep(step);
                    recentBursts.Add(step);
                    if (recentBursts.Count > BATTERY_NEW_RUN) recentBursts.RemoveAt(0);
                }

                // New batteries: worn batteries never give a run of high readings
                if (batteryWorn && recentBursts.Count >= BATTERY_NEW_RUN)
                {
                    bool allHigh = true;
                    foreach (int s in recentBursts)
                        if (s < BATTERY_NEW_STEP) { allHigh = false; break; }
                    if (allHigh)
                    {
                        batteryCount = 0; batteryRest = 0; batteryDeep = 0; batteryPlain = 0; batteryWarmMax = 0;
                        foreach (int s in recentBursts) CommitBatteryStep(s);
                        prevCount = batteryCount; prevRest = batteryRest; prevDeep = batteryDeep; prevPlain = batteryPlain;
                        batteryWorn = false;
                    }
                }

                return ComputeBatteryLevel();
            }
        }

        // The averages are kept on purpose when the controller connects or disconnects (it does
        // it every few seconds): only the last value reported is forgotten, so the window is
        // refreshed with the level that is already known.
        private void ResetBatteryReadings()
        {
            lastBatteryRaw = -1;
            lastBatteryLevel = -1;
        }

        // Reports the battery to the window when the raw value or the level shown changes
        private void ReportBattery(byte raw)
        {
            int level = SmoothBatteryLevel(raw);

            if (raw == lastBatteryRaw && level == lastBatteryLevel)
                return;

            lastBatteryRaw = raw;
            lastBatteryLevel = level;

            try
            {
                parentWindow.BeginInvoke(new batteryCallback(parentWindow.batteryUpdate),
                    controllerNumber, level, raw);
            }
            catch (Exception)
            {
            }
        }

        // DIAGNOSTIC: records the full content of every packet that is not regular gamepad or
        // chatpad input (connection status, battery, controller info, unknown packets) in
        // packet-log.csv next to the program. It is used to find which byte really carries the
        // battery charge. Remove this method and its call in processDataPacket when done.
        private static readonly object packetLogLock = new object();
        private string lastChatpadLogKey = "";

        private void LogDiagnosticPacket(EndpointDataEventArgs e)
        {
            try
            {
                byte[] b = e.Buffer;
                int n = Math.Min(e.Count, b.Length);
                if (n < 1)
                    return;

                // Skip the high-frequency gamepad input packets (01)
                if (n >= 4 && b[0] == 0x00 && b[2] == 0x00 && b[3] == 0xF0 && b[1] == 0x01)
                    return;

                // Chatpad frames (02, and 03 = gamepad + chatpad): log them only when the chatpad part
                // (bytes 24 to 28) changes, to see how the chatpad attaching or detaching is reported
                if (n >= 29 && b[0] == 0x00 && b[2] == 0x00 && b[3] == 0xF0 && (b[1] == 0x02 || b[1] == 0x03))
                {
                    string key = b[1] + "-" + b[24] + "-" + b[25] + "-" + b[26] + "-" + b[27] + "-" + b[28];
                    lock (packetLogLock)
                    {
                        if (key == lastChatpadLogKey)
                            return;
                        lastChatpadLogKey = key;
                    }
                }

                System.Text.StringBuilder hex = new System.Text.StringBuilder();
                for (int i = 0; i < n; i++)
                {
                    if (i > 0)
                        hex.Append(' ');
                    hex.Append(b[i].ToString("X2"));
                }

                string file = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "packet-log.csv");
                lock (packetLogLock)
                {
                    bool isNew = !System.IO.File.Exists(file);
                    System.IO.File.AppendAllText(file,
                        (isNew ? "time,controller,length,packet_hex" + "\r\n" : "") +
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "," + controllerNumber + "," + n + "," + hex + "\r\n");
                }
            }
            catch (Exception)
            {
                // The diagnostic must never break the program
            }
        }

        public void processDataPacket(object sender, EndpointDataEventArgs e)
        {
            LogDiagnosticPacket(e);

            // The battery value also comes in the 13/1B header variants of the other packet kinds
            // (e.g. 00 01 00 13 A2 ..., 00 02 00 1B 62 ...). 00 00 00 13 is handled below.
            if (e.Count >= 5 && e.Buffer[0] == 0x00 && e.Buffer[2] == 0x00 &&
                (e.Buffer[3] == 0x13 || e.Buffer[3] == 0x1B) &&
                e.Buffer[1] != 0x0F && !(e.Buffer[1] == 0x00 && e.Buffer[3] == 0x13))
                ReportBattery(e.Buffer[4]);

            if (e.Buffer[0] == 0x08)
            {
                // This is a status packet, determine if the controller is connected
                bool controllerConnected = ((e.Buffer[1] & 0x80) > 0);

                if (!controllerConnected)
                {
                    // If the controller is not connected but used to be, report the error
                    if (controllerAttached)
                    {
                        parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                            "Xbox 360 Wireless Controller " + controllerNumber + " Disconnected.");

                        // Clean up the Mouse Mode thread
                        killMouseMode();

                        // Clean up the Keep-Alive thread
                        killKeepAlive();

                        // Clean up the Button Combo thread
                        killButtonCombo();

                        // Remove the virtual Xbox 360 pad
                        DisconnectPad();

                        // The chatpad goes away with the controller: the Guide menu and the tester
                        // must show it at once (no notification: the controller one is enough)
                        SetChatpadPresent(false, false);
                        ClearTesterState();

                        // Forget the battery readings of the disconnected controller
                        ResetBatteryReadings();

                        // Refresh the form due to a disconnection
                        parentWindow.Invoke(new controllerDisconnectCallback(parentWindow.controllerDisconnected), controllerNumber);
                    }

                    controllerAttached = false;
                }
                else
                {
                    // Flag that the controller has connected
                    controllerAttached = true;
                    chatpadSeen = false;
                    MarkActivity();
                    ResetBatteryReadings();

                    // Plug in the virtual Xbox 360 pad
                    ConnectPad();

                    // Set the LED for the controller number
                    switch (controllerNumber)
                    {
                        case 1:
                            sendData(controllerCommands["SetControllerNum1"]);
                            break;
                        case 2:
                            sendData(controllerCommands["SetControllerNum2"]);
                            break;
                        case 3:
                            sendData(controllerCommands["SetControllerNum3"]);
                            break;
                        case 4:
                            sendData(controllerCommands["SetControllerNum4"]);
                            break;
                        default:
                            parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                                "ERROR: Unknown Controller Number.");
                            break;
                    }

                    // Create and start the Keep-Alive thread
                    threadKeepAlive = new System.Threading.Thread(new System.Threading.ThreadStart(tickKeepAlive));
                    threadKeepAlive.IsBackground = true;
                    threadKeepAlive.Start();

                    // Create and start the Special Button thread
                    threadButtonCombo = new System.Threading.Thread(new System.Threading.ThreadStart(tickButtonCombo));
                    threadButtonCombo.IsBackground = true;
                    threadButtonCombo.Start();

                    // If Mouse Mode, create and start the Mouse Mode thread
                    if (mouseModeFlag)
                        startMouseMode();

                    // Refresh the form due to a connection
                    parentWindow.Invoke(new controllerConnectCallback(parentWindow.controllerConnected), controllerNumber);

                    // Reports the Controller is Connected
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                        "Xbox 360 Wireless Controller " + controllerNumber + " Connected.");
                }
            }
            else if (e.Count >= 5 && e.Buffer[0] == 0x00 && e.Buffer[1] == 0x00 && e.Buffer[2] == 0x00 && e.Buffer[3] == 0x13)
            {
                // Battery status packet: the battery value is in byte 4
                ReportBattery(e.Buffer[4]);
            }
            else if (e.Buffer[0] == 0x00 && e.Buffer[2] == 0x00 &&
                     (e.Buffer[3] == 0xF0 ||
                      // The controller also sends full 29-byte frames with other values in byte 3
                      // (e.g. 13, 1B, 60, 00). They carry real button and stick data, and ignoring
                      // them made a button press or release get lost (stuck or unresponsive button).
                      (e.Count >= 29 && e.Buffer[1] >= 0x01 && e.Buffer[1] <= 0x03)))
            {
                // Packet sent when the controller connects: the initial battery value is in byte 17
                if (e.Buffer[1] == 0x0F && e.Count >= 18)
                    ReportBattery(e.Buffer[17]);

                if (controllerAttached)
                {
                    switch (e.Buffer[1])
                    {
                        case 0x01: // This is Gamepad data
                            ProcessGamepadData(e.Buffer);
                            break;
                        case 0x02: // This is Chatpad data
                            ProcessChatpadData(e.Buffer);
                            break;
                        case 0x03: // Gamepad and chatpad data in the same frame
                            ProcessGamepadData(e.Buffer);
                            ProcessChatpadData(e.Buffer);
                            break;
                        default:  // Unknown Data, do nothing with it
                            break;
                    }
                }
            }
        }

        // Records the chatpad state for the tester while the Guide menu is open.
        private void ProcessChatpadForMenu(byte[] dataPacket)
        {
            if (!chatpadSuppressed)
            {
                chatpadSuppressed = true;
                ReleaseChatpadOutput();
            }

            bool green = (dataPacket[25] & 0x02) > 0;
            bool orange = (dataPacket[25] & 0x04) > 0;
            bool shift = (dataPacket[25] & 0x01) > 0;
            bool messenger = (dataPacket[25] & 0x08) > 0;

            lock (testerLock)
            {
                // Orange + Shift toggles Caps Lock, like in normal use
                if (orange && shift && !(tOrange && tShift))
                    tCaps = !tCaps;
                tGreen = green;
                tOrange = orange;
                tShift = shift;
                tMessenger = messenger;
                tKey1 = dataPacket[26];
                tKey2 = dataPacket[27];
            }

            // Keep the "changed since last packet" check consistent for when the menu closes
            dataPacketLast[0] = dataPacket[25];
            dataPacketLast[1] = dataPacket[26];
            dataPacketLast[2] = dataPacket[27];
        }

        // Releases every key the chatpad may be holding down in Windows
        private void ReleaseChatpadOutput()
        {
            try
            {
                foreach (Keys k in keyboardKeysDown.ToArray())
                    Keyboard.KeyUp(k);
                keyboardKeysDown.Clear();
                chatpadKeysHeld.Clear();
                RepeatStop(Keys.Left);
                RepeatStop(Keys.Right);
                RepeatStop(Keys.Space);
                RepeatStop(Keys.Back);
                Keyboard.KeyUp(Keys.LShiftKey);
                if (messengerWinDown) { messengerWinDown = false; WindowsCommands.WinKey(false); }
                chatpadMod["Green"] = false;
                chatpadMod["Orange"] = false;
                chatpadMod["Shift"] = false;
                chatpadMod["Messenger"] = false;
            }
            catch (Exception)
            {
            }
            lock (testerLock)
            {
                tGreen = tOrange = tShift = tMessenger = false;
                tCaps = chatpadMod["Capslock"];
                tKey1 = tKey2 = 0;
            }
        }

        // True once a chatpad has been detected on this controller since it connected
        public bool HasChatpad
        {
            get { return chatpadSeen; }
        }

        // Changes the chatpad state and tells the window (log, Guide menu and notification).
        // notify = false when the change is only a consequence of the controller disconnecting.
        private void SetChatpadPresent(bool present, bool notify)
        {
            if (chatpadSeen == present)
                return;

            chatpadSeen = present;

            try
            {
                parentWindow.BeginInvoke(new chatpadCallback(parentWindow.chatpadStateChanged),
                    controllerNumber, present, notify);
            }
            catch (Exception)
            {
            }
        }

        // Forgets the keys and modifiers shown by the tester (the controller is gone)
        private void ClearTesterState()
        {
            lock (testerLock)
            {
                tGreen = tOrange = tShift = tCaps = tMessenger = false;
                tKey1 = 0;
                tKey2 = 0;
            }
        }

        // State of the chatpad for the controller tester
        public ChatpadSnapshot GetChatpadSnapshot()
        {
            ChatpadSnapshot snap = new ChatpadSnapshot();
            snap.Present = chatpadSeen;
            lock (testerLock)
            {
                snap.Green = tGreen;
                snap.Orange = tOrange;
                snap.Shift = tShift;
                snap.Caps = tCaps;
                snap.Messenger = tMessenger;
                snap.Key1 = tKey1;
                snap.Key2 = tKey2;
            }
            return snap;
        }

        // Text shown on a chatpad key in the tester. layer: 0 = normal, 1 = green, 2 = orange.
        // It follows the keyboard layout chosen for this controller.
        public string GetChatpadLegend(int code, int layer)
        {
            try
            {
                if (layer == 1 && greenMap.ContainsKey(code))
                    return CleanLegend(greenMap[code]);
                if (layer == 2 && orangeMap.ContainsKey(code))
                    return CleanLegend(orangeMap[code]);
                Keys k;
                if (keyMap.TryGetValue(code, out k))
                    return KeyLegend(k);
            }
            catch (Exception)
            {
            }
            return "";
        }

        private static string KeyLegend(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)k - (int)Keys.D0).ToString();
            switch (k)
            {
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.Enter: return "Enter";
                case Keys.Space: return "";
                case Keys.Left: return "";
                case Keys.Right: return "";
                case Keys.Back: return "";
            }
            return k.ToString();
        }

        // Turns a SendKeys string like "{HOME}" or "{(}" into the text shown on the key
        private static string CleanLegend(string send)
        {
            if (string.IsNullOrEmpty(send)) return "";
            switch (send)
            {
                case "{HOME}": return "Home";
                case "{END}": return "End";
                case "{PGUP}": return "PgUp";
                case "{PGDN}": return "PgDn";
                case "{INS}": return "Ins";
                case "{DEL}": return "Del";
                case "{SCROLLLOCK}": return "ScrLk";
                case "{BREAK}": return "Break";
                case "{PRTSC}": return "PrtSc";
                case "{PAUSE}": return "Pause";
            }
            if (send.Length >= 3 && send[0] == '{' && send[send.Length - 1] == '}')
            {
                string inner = send.Substring(1, send.Length - 2);
                if (inner.Length == 1) return inner;             // "{(}" -> "(", "{%}" -> "%"
                if (inner.Length == 2 && inner[1] == '}') return "}";   // "{}}" -> "}"
                if (inner.Length == 2 && inner[0] == '{') return "{";   // "{{}" -> "{"
                return inner;                                    // "{F1}" -> "F1"
            }
            return send;
        }

        public void ProcessChatpadData(byte[] dataPacket)
        {
            // This function is called anytime received data is identified as chatpad data
            // It will parse the data, and depending on the value, send a keyboard command,
            // adjust a modifier for later use, flag initialization, or note the LED status.
            if (dataPacket[24] == 0xF0 || dataPacket[24] == 0x00)
            {
                lastChatpadFrameTick = Environment.TickCount;
                SetChatpadPresent(true, true);   // a chatpad is attached to this controller
            }
            if (dataPacket[24] == 0x00)
                MarkActivity();       // a key event counts as input for the inactivity power-off

            if (dataPacket[24] == 0x00 && parentWindow.IsGuideMenuOpen)
            {
                // Guide menu open: keep the keys for the tester, send nothing to Windows
                ProcessChatpadForMenu(dataPacket);
                return;
            }
            chatpadSuppressed = false;

            if (dataPacket[24] == 0xF0)
            {
                if (dataPacket[25] == 0x03)
                    // This data represents handshake request, flag keep-alive to send
                    // chatpad initialization data.
                    chatpadInitNeeded = true;
                else if (dataPacket[25] == 0x04)
                {
                    // This data represents the LED status. Not used because unsure of workings
                    //chatpadLED["Green"] = (dataPacket[26] & 0x08) > 0;
                    //chatpadLED["Orange"] = (dataPacket[26] & 0x10) > 0;
                    //chatpadLED["Messenger"] = (dataPacket[26] & 0x01) > 0;
                    //chatpadLED["Capslock"] = (dataPacket[26] & 0x20) > 0;
                    //Backlight = (dataPacket[26] & 0x80) > 0;
                }
                else
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage), "WARNING: Unknown Chatpad Status Data.");
            }
            else if (dataPacket[24] == 0x00)
            {
                // This data represents a key-press event
                // Check if anything has changed since the last dataPacket
                bool dataChanged = false;
                if (dataPacketLast != null)
                {
                    if (dataPacketLast[0] != dataPacket[25])
                        dataChanged = true;
                    else if (dataPacketLast[1] != dataPacket[26])
                        dataChanged = true;
                    else if (dataPacketLast[2] != dataPacket[27])
                        dataChanged = true;
                }
                else
                    dataChanged = true;

                // Store bits 25-27 of the data packet for later comparison
                dataPacketLast[0] = dataPacket[25];
                dataPacketLast[1] = dataPacket[26];
                dataPacketLast[2] = dataPacket[27];

                if (dataChanged)
                {
                    // Restart the keep alive inhibiter
                    inhibitKeepAlive = true;
                    inhibitCounter = 0;

                    // Record the Modifier Statuses
                    chatpadMod["Green"] = (dataPacket[25] & 0x02) > 0;
                    chatpadMod["Orange"] = (dataPacket[25] & 0x04) > 0;
                    chatpadMod["Shift"] = (dataPacket[25] & 0x01) > 0;
                    chatpadMod["Messenger"] = (dataPacket[25] & 0x08) > 0;

                    // Toggle Capslock Modifier based on Orange and Shift Modifiers
                    if (chatpadMod["Orange"] && chatpadMod["Shift"])
                        chatpadMod["Capslock"] = !chatpadMod["Capslock"];

                    // Set LEDs based on Modifiers
                    // Turning the LEDs on.
                    if (chatpadMod["Green"] && !chatpadLED["Green"])
                    {
                        sendData(controllerCommands["GreenOn"]);
                        chatpadLED["Green"] = true;
                    }
                    if (chatpadMod["Orange"] && !chatpadLED["Orange"])
                    {
                        sendData(controllerCommands["OrangeOn"]);
                        chatpadLED["Orange"] = true;
                    }
                    if (chatpadMod["Messenger"] && !chatpadLED["Messenger"])
                    {
                        sendData(controllerCommands["MessengerOn"]);
                        chatpadLED["Messenger"] = true;
                    }
                    if (chatpadMod["Capslock"] && !chatpadLED["Capslock"])
                    {
                        sendData(controllerCommands["CapslockOn"]);
                        chatpadLED["Capslock"] = true;
                    }

                    // Turning the LEDs off.
                    if (!chatpadMod["Green"] && chatpadLED["Green"])
                    {
                        sendData(controllerCommands["GreenOff"]);
                        chatpadLED["Green"] = false;
                    }
                    if (!chatpadMod["Orange"] && chatpadLED["Orange"])
                    {
                        sendData(controllerCommands["OrangeOff"]);
                        chatpadLED["Orange"] = false;
                    }
                    if (!chatpadMod["Messenger"] && chatpadLED["Messenger"])
                    {
                        sendData(controllerCommands["MessengerOff"]);
                        chatpadLED["Messenger"] = false;
                    }
                    if (!chatpadMod["Capslock"] && chatpadLED["Capslock"])
                    {
                        sendData(controllerCommands["CapslockOff"]);
                        chatpadLED["Capslock"] = false;
                    }

                    // Set the Upper-Case flag and Shift Key status based on the
                    // XOR of Shift and Capslock Modifiers.
                    flagUpperCase = chatpadMod["Shift"] ^ chatpadMod["Capslock"];
                    if (flagUpperCase)
                        Keyboard.KeyDown(Keys.LShiftKey);
                    else
                        Keyboard.KeyUp(Keys.LShiftKey);

                    // Messenger = tecla Windows: mientras se mantiene, Windows la ve pulsada
                    // (Win + E, Win + D, Win + R...). Un toque solo abre el menu Inicio.
                    if (chatpadMod["Messenger"] != messengerWinDown)
                    {
                        messengerWinDown = chatpadMod["Messenger"];
                        WindowsCommands.WinKey(messengerWinDown);
                    }

                    // Process the two different possible keys that could be held down
                    ProcessKeypress(dataPacket[26]);
                    ProcessKeypress(dataPacket[27]);

                    // Compile the list of keys that were once held but no longer being held
                    // For each one, send the KeyUp command if it was down and remove from the list.
                    List<byte> keysToRemove = new List<byte>();
                    foreach (var key in chatpadKeysHeld)
                        if (key != dataPacket[26] && key != dataPacket[27])
                            keysToRemove.Add(key);

                    foreach (var key in keysToRemove)
                    {
                        Keys mk = keyMap[key];

                        if (mouseModeFlag && (mk == Keys.Left || mk == Keys.Right || mk == Keys.Space || mk == Keys.Back))
                        {
                            // Stop auto-repeat (no KeyUp needed because the key was sent with KeyPress)
                            RepeatStop(mk);
                        }
                        else
                        {
                            if (keyboardKeysDown.Contains(mk))
                            {
                                keyboardKeysDown.Remove(mk);
                                Keyboard.KeyUp(mk);
                            }
                        }
                        chatpadKeysHeld.Remove(key);
                    }
                }
            }
            else
                parentWindow.Invoke(new logCallback(parentWindow.logMessage), "WARNING: Unknown Chatpad Data.");
        }

        public void ProcessGamepadData(byte[] dataPacket)
        {
            // This function is called anytime received data is identified as gamepad data
            // It will parse the data and feed it to the virtual Xbox 360 pad as necessary

            // --------------------------
            // ===== Directional Pad Processing =====
            byte dpad = dataPacket[6];

            // -----------------
            // Button Processing
            // -----------------

            // All button data comes in on 2 bytes, specifically 6 and 7. The following code
            // uses a Bitwise AND for each button to determine if it is being held down

            // --- Read current and previous buttons ---
            byte b6 = dataPacket[6];
            byte b7 = dataPacket[7];
            byte p6 = lastBtn6;
            byte p7 = lastBtn7;

            TrackGamepadActivity(dataPacket, b6, b7);

            bool guide = (b7 & 0x04) != 0;
            bool prevGuide = (p7 & 0x04) != 0;
            bool menuWasOpen = parentWindow.IsGuideMenuOpen;

            // Do not open the custom menu on a tap. Wait until release: a tap is
            // then forwarded as a Guide pulse to the virtual controller (Game Bar),
            // while a continuous 2-second hold opens our own menu.
            guideHeld = guide;
            if (!menuWasOpen)
            {
                if (guide && !prevGuide)
                {
                    lock (guideLock)
                    {
                        guidePressStartedUtc = DateTime.UtcNow;
                        guidePressPending = true;
                        guideTapPulsePending = false;
                    }
                    // Fire the hold check even if no further packet arrives
                    if (guideHoldTimer != null) guideHoldTimer.Dispose();
                    guideHoldTimer = new System.Threading.Timer(OnGuideHoldTimer, null,
                        GUIDE_MENU_HOLD_MS, System.Threading.Timeout.Infinite);
                }

                if (guide && guidePressPending &&
                    (DateTime.UtcNow - guidePressStartedUtc).TotalMilliseconds >= GUIDE_MENU_HOLD_MS)
                {
                    if (TryOpenGuideMenuFromHold())
                        menuWasOpen = true;
                }

                if (!guide && prevGuide)
                {
                    if (guideHoldTimer != null) { guideHoldTimer.Dispose(); guideHoldTimer = null; }
                    bool startPulse = false;
                    lock (guideLock)
                    {
                        if (guidePressPending)
                        {
                            // Short press: forward a timed Guide press to Game Bar.
                            guidePressPending = false;
                            startPulse = true;
                        }
                    }
                    if (startPulse)
                        StartGuidePulse();
                }
            }

            if (!menuWasOpen)
                HandleGuideShortcuts(guide, b6, b7, p6, p7);

            if (menuWasOpen)
                suppressGamepadUntilReleased = true;
            else if (suppressGamepadUntilReleased)
            {
                bool allReleased = b6 == 0 && b7 == 0 && dataPacket[8] < 50 && dataPacket[9] < 50;
                if (allReleased)
                    suppressGamepadUntilReleased = false;
                else
                {
                    lastBtn6 = b6;
                    lastBtn7 = b7;
                    SubmitPad(0, 0, 0, 0, 0, 0, 0);
                    return;
                }
            }

            // While the Guide overlay is open, route navigation/selection buttons
            // to the menu and keep them out of games and desktop input.
            if (menuWasOpen)
            {
                PadSnapshot snap = new PadSnapshot();
                snap.B6 = b6;
                snap.B7 = b7;
                snap.LT = dataPacket[8];
                snap.RT = dataPacket[9];
                snap.LX = (short)(dataPacket[10] | (dataPacket[11] << 8));
                snap.LY = (short)(dataPacket[12] | (dataPacket[13] << 8));
                snap.RX = (short)(dataPacket[14] | (dataPacket[15] << 8));
                snap.RY = (short)(dataPacket[16] | (dataPacket[17] << 8));
                parentWindow.HandleGuideMenuInput(controllerNumber, snap);
                lastBtn6 = b6;
                lastBtn7 = b7;
                SubmitPad(0, 0, 0, 0, 0, 0, 0);
                return;
            }

            // Outside the Guide overlay, PC Mode keeps its normal D-pad-to-arrow mapping.
            if (mouseModeFlag)
            {
                bool up = (dpad == 0x01 || dpad == 0x05 || dpad == 0x09);
                bool down = (dpad == 0x02 || dpad == 0x0A || dpad == 0x06);
                bool left = (dpad == 0x04 || dpad == 0x06 || dpad == 0x05);
                bool right = (dpad == 0x08 || dpad == 0x09 || dpad == 0x0A);
                HoldArrow(ref dpadUpHeld, up, Keys.Up);
                HoldArrow(ref dpadDownHeld, down, Keys.Down);
                HoldArrow(ref dpadLeftHeld, left, Keys.Left);
                HoldArrow(ref dpadRightHeld, right, Keys.Right);
            }

            // Current states
            bool a = (b7 & 0x10) != 0;
            bool bBtn = (b7 & 0x20) != 0;
            bool b = (b7 & 0x20) != 0;
            bool x = (b7 & 0x40) != 0;
            bool y = (b7 & 0x80) != 0;
            bool lb = (b7 & 0x01) != 0;
            bool rb = (b7 & 0x02) != 0;
            bool ls = (b6 & 0x40) != 0; // Left stick click
            bool rs = (b6 & 0x80) != 0;  // Right stick click
            bool start = (b6 & 0x10) != 0; // Start button
            bool messenger = chatpadMod["Messenger"]; // Already tracked by the chatpad code

            // Previous states
            bool prevA = (p7 & 0x10) != 0;
            bool prevBBtn = (p7 & 0x20) != 0;
            bool px = (p7 & 0x40) != 0;
            bool py = (p7 & 0x80) != 0;
            bool plb = (p7 & 0x01) != 0;
            bool prb = (p7 & 0x02) != 0;
            bool pls = (p6 & 0x40) != 0;
            bool prs = (p6 & 0x80) != 0;
            bool pstart = (p6 & 0x10) != 0;

            // Start is also part of the mouse mode toggle (Back + Start). Track it in every mode
            // so that Enter is only sent when Start was pressed on its own.
            bool back = (b6 & 0x20) != 0;
            if (start && back)
                startUsedInCombo = true;
            bool sendEnter = !start && pstart && !startUsedInCombo;
            if (!start)
                startUsedInCombo = false;

            // If in mouse mode use A and B as mouse clicks; otherwise set joystick buttons.
            if (mouseModeFlag)
            {

                // A = Left click (hold)
                if (a && !prevA)
                {
                    if (!aClickActive)
                    {
                        aClickActive = true;
                        if (!leftButtonDown)
                        {
                            Mouse.ButtonDown(Mouse.MouseKeys.Left);
                            leftButtonDown = true;
                        }
                    }
                }
                else if (!a && prevA)
                {
                    if (aClickActive)
                    {
                        aClickActive = false;
                        // Only release if nobody else (LS) is holding the click
                        if (!lsClickActive && leftButtonDown)
                        {
                            Mouse.ButtonUp(Mouse.MouseKeys.Left);
                            leftButtonDown = false;
                        }
                    }
                }

                // B = Right click (hold)
                if (bBtn && !prevBBtn)
                {
                    if (!rightButtonDown)
                    {
                        Mouse.ButtonDown(Mouse.MouseKeys.Right);
                        rightButtonDown = true;
                    }
                }
                else if (!bBtn && prevBBtn)
                {
                    if (rightButtonDown)
                    {
                        Mouse.ButtonUp(Mouse.MouseKeys.Right);
                        rightButtonDown = false;
                    }
                }


                // X = Backspace with auto-repeat
                if (x && !px)
                {
                    Keyboard.KeyPress(Keys.Back);    // initial press
                    RepeatStart(Keys.Back);
                }
                if (!x && px)
                {
                    RepeatStop(Keys.Back);
                }

                // Y = Escape (single press)
                if (y && !py)
                    Keyboard.KeyPress(Keys.Escape);

                // LB = Ctrl (hold)
                if (lb && !plb && !ctrlHeldByPad) { Keyboard.KeyDown(Keys.ControlKey); ctrlHeldByPad = true; }
                if (!lb && plb && ctrlHeldByPad) { Keyboard.KeyUp(Keys.ControlKey); ctrlHeldByPad = false; }

                // RB = Alt (hold)
                if (rb && !prb && !altHeldByPad) { Keyboard.KeyDown(Keys.Menu); altHeldByPad = true; }
                if (!rb && prb && altHeldByPad) { Keyboard.KeyUp(Keys.Menu); altHeldByPad = false; }

                // LS = Left click (hold)
                if (ls && !pls)
                {
                    if (!lsClickActive)
                    {
                        lsClickActive = true;
                        if (!leftButtonDown)
                        {
                            Mouse.ButtonDown(Mouse.MouseKeys.Left);
                            leftButtonDown = true;
                        }
                    }
                }
                else if (!ls && pls)
                {
                    if (lsClickActive)
                    {
                        lsClickActive = false;
                        // Only release if nobody else (A) is holding the click
                        if (!aClickActive && leftButtonDown)
                        {
                            Mouse.ButtonUp(Mouse.MouseKeys.Left);
                            leftButtonDown = false;
                        }
                    }
                }

                // RS = Tab (single press)
                if (rs && !prs)
                    Keyboard.KeyPress(Keys.Tab);

                // Start = Enter (single press, sent when Start is released on its own)
                if (sendEnter)
                    Keyboard.KeyPress(Keys.Enter);

            }

            // ---------------
            // Axis Processing
            // ---------------

            // Record the left stick and right stick X and Y values and left and right trigger values
            short leftX = (short)(dataPacket[10] | (dataPacket[11] << 8));
            short leftY = (short)(dataPacket[12] | (dataPacket[13] << 8));
            short rightX = (short)(dataPacket[14] | (dataPacket[15] << 8));
            short rightY = (short)(dataPacket[16] | (dataPacket[17] << 8));
            int leftTrig = ApplyTriggerDeadzone(dataPacket[8], triggerDeadzoneL);
            int rightTrig = ApplyTriggerDeadzone(dataPacket[9], triggerDeadzoneR);

            leftTriggerValue = leftTrig;

            // State that will be sent to the virtual Xbox 360 pad
            ushort padButtons = 0;
            short padLX = 0, padLY = 0, padRX = 0, padRY = 0;
            byte padLT = 0, padRT = 0;

            // --- RT = ALT+TAB (on press) and keep ALT held while RT is pressed ---
            bool rtPressed = rightTrig >= 50;         // same threshold used for the triggers
            bool prevRtPressed = lastRightTrig >= 50;
            bool rtAltTabEnabled = mouseModeFlag || !ALT_TAB_ONLY_IN_MOUSE_MODE;

            if (!rtAltTabEnabled)
            {
                // Outside mouse mode RT belongs to the game; release Alt if it was held
                if (altHeldByRT)
                {
                    Keyboard.KeyUp(Keys.LMenu);
                    altHeldByRT = false;
                }
            }
            else if (rtPressed && !prevRtPressed)
            {
                // If Alt is not held by RT yet, press it and send Tab once
                if (!altHeldByRT)
                {
                    Keyboard.KeyDown(Keys.LMenu); // ALT
                    altHeldByRT = true;
                }
                Keyboard.KeyPress(Keys.Tab);      // ALT+TAB on the initial press
            }
            else if (!rtPressed && prevRtPressed)
            {
                // When RT is released, release ALT (only if RT was holding it)
                if (altHeldByRT)
                {
                    Keyboard.KeyUp(Keys.LMenu);
                    altHeldByRT = false;
                }
            }

            // Filter the left stick X and Y values based on the left circular deadzone
            double leftDistance = Math.Sqrt((double)(leftX * leftX) + (double)(leftY * leftY));
            if (leftDistance < deadzoneL)
            {
                leftX = 0;
                leftY = 0;
            }
            else
            {
                if (Math.Abs(Convert.ToInt32(leftX)) < deadzoneL)
                    leftX = 0;
                if (Math.Abs(Convert.ToInt32(leftY)) < deadzoneL)
                    leftY = 0;
            }

            // Filter the right stick X and Y values based on the right circular deadzone
            double rightDistance = Math.Sqrt((double)(rightX * rightX) + (double)(rightY * rightY));
            if (rightDistance < deadzoneR)
            {
                rightX = 0;
                rightY = 0;
            }
            else
            {
                if (Math.Abs(Convert.ToInt32(rightX)) < deadzoneR)
                    rightX = 0;
                if (Math.Abs(Convert.ToInt32(rightY)) < deadzoneR)
                    rightY = 0;
            }

            // If in Mouse Mode use the left stick and left trigger to determine the movement
            // of the mouse. Use the right stick and right trigger to determine the movement
            // of the scrollbars. If not in mouse mode, simply set the joysticks.
            if (mouseModeFlag)
            {
                // Sets the maximum velocity based on the amount of Left Trigger depressed.
                // A more depressed trigger yields a higher max velocity.
                int maxVelocity = 10;
                if (leftTrig >= 50)
                    maxVelocity = 20;

                // Sets the mouse X and Y velocity to a fraction of the maximum velocity based on
                // the position of the Left stick.
                mouseVelX = maxVelocity * leftX / 32767;
                mouseVelY = maxVelocity * leftY / 32767;

                // Sets the right stick direction based on the Y position of the Right stick.
                if (rightY < 0)
                    rightStickDir = -1;
                else if (rightY > 0)
                    rightStickDir = 1;
                else
                    rightStickDir = 0;
            }
            else
            {
                // Normal mode: forward everything to the virtual Xbox 360 pad.
                // Bytes 6 and 7 already use the XInput wButtons layout (bit 0x0800 is unused).
                padButtons = (ushort)((b6 | (b7 << 8)) & 0xF3FF);

                // Raw stick values already follow the XInput convention (Y up = positive)
                padLX = leftX;
                padLY = leftY;
                padRX = rightX;
                padRY = rightY;

                // "Triggers as Buttons" keeps its meaning: digital 0/255 instead of analog
                padLT = triggerAsButton ? (byte)(leftTrig >= 50 ? 255 : 0) : (byte)leftTrig;
                padRT = triggerAsButton ? (byte)(rightTrig >= 50 ? 255 : 0) : (byte)rightTrig;
            }

            // In mouse mode the virtual pad stays neutral so games do not react to
            // the desktop controls. The physical Guide button is reserved for our Guide menu.
            if (mouseModeFlag)
                padButtons = 0;

            // Suppress Guide while the hold duration is undecided. On release,
            // emit a one-report pulse so a normal tap still opens Xbox Game Bar.
            // (SubmitPad masks the physical Guide bit; the timed pulse is the only way it gets through.)
            padButtons = (ushort)(padButtons & ~0x0400);

            SubmitPad(padButtons, padLX, padLY, padRX, padRY, padLT, padRT);

            // ------------------
            // Special Processing
            // ------------------

            // The special button combinations will be stored as booleans when they are
            // detected. A higher level timer function will use these booleans to determine
            // if the associated actions should be executed.

            // Indicate to toggle mouse mode based on the command sequence:
            // Back + Start
            if (((dataPacket[6] & 0x20) > 0) && ((dataPacket[6] & 0x10) > 0))
                cmdMouseModeToggle = true;
            else
                cmdMouseModeToggle = false;


            // update the previous states
            lastBtn6 = b6;
            lastBtn7 = b7;

            lastRightTrig = rightTrig;
        }

        private void sendData(byte[] dataToSend)
        {
            // This function sends the supplied data via the Endpoint Writer
            // to the Wireless Receiver as long as it is attached.
            int bytesWritten;

            ErrorCode ec;
            lock (sendLock)
            {
                ec = epWriter.Write(dataToSend, 2000, out bytesWritten);
            }

            if (ec != ErrorCode.None)
                parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                    "ERROR: Problem Sending Controller Data.");
        }

        // Sends the text of a Green/Orange map entry. SendKeys has no usable code for
        // Print Screen ({PRTSC} is reserved and does nothing) or Pause, so those two are
        // sent as real key presses; everything else goes through SendKeys as before.
        private static void SendMapped(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            string code = text.ToUpperInvariant();
            if (code == "{PRTSC}")
                Keyboard.KeyPress(Keys.PrintScreen);
            else if (code == "{PAUSE}")
                Keyboard.KeyPress(Keys.Pause);
            else
                SendKeys.SendWait(text);
        }

        private void ProcessKeypress(byte key)
        {
            if (key != 0 && !chatpadKeysHeld.Contains(key))
            {
                // mark as currently pressed
                chatpadKeysHeld.Add(key);

                // Orange / Green modifiers -> original behavior using SendKeys
                // (SendMapped also handles Print Screen and Pause, which SendKeys cannot send)
                if (chatpadMod["Orange"])
                {
                    SendMapped(flagUpperCase ? orangeMap[key].ToUpper() : orangeMap[key]);
                    return;
                }
                else if (chatpadMod["Green"])
                {
                    SendMapped(flagUpperCase ? greenMap[key].ToUpper() : greenMap[key]);
                    return;
                }

                // No modifier: direct mapping
                Keys mk = keyMap[key];

                if (mouseModeFlag && (mk == Keys.Left || mk == Keys.Right || mk == Keys.Space || mk == Keys.Back))
                {
                    // initial press + schedule repeat
                    Keyboard.KeyPress(mk);
                    RepeatStart(mk);
                    // Do not add to keyboardKeysDown (KeyPress is used for repeating)
                }
                else
                {
                    keyboardKeysDown.Add(mk);

                    // With Caps Lock on in the regular keyboard, Windows inverts the case of letters,
                    // so the chatpad's own Shift/Caps state would come out reversed. For letters,
                    // flip Shift for this one key press so the chatpad decides the case.
                    bool osCaps = mk >= Keys.A && mk <= Keys.Z && Control.IsKeyLocked(Keys.CapsLock);
                    if (osCaps)
                    {
                        if (flagUpperCase) Keyboard.KeyUp(Keys.LShiftKey);
                        else Keyboard.KeyDown(Keys.LShiftKey);
                    }
                    Keyboard.KeyDown(mk);
                    if (osCaps)
                    {
                        if (flagUpperCase) Keyboard.KeyDown(Keys.LShiftKey);
                        else Keyboard.KeyUp(Keys.LShiftKey);
                    }
                }

            }
        }

        public void configureChatpad(string keyboardType)
        {
            // Updates the controller dictionaries with keystrokes based on the
            // specified keyboard type.
            switch (keyboardType)
            {
                case "Q W E R T Y":
                    keyMap[23] = Keys.D1;              greenMap[23] = "{F1}";      orangeMap[23] = "{INS}";
                    keyMap[22] = Keys.D2;              greenMap[22] = "{F2}";      orangeMap[22] = "{HOME}";
                    keyMap[21] = Keys.D3;              greenMap[21] = "{F3}";      orangeMap[21] = "{PGUP}";
                    keyMap[20] = Keys.D4;              greenMap[20] = "{F4}";      orangeMap[20] = "{DEL}";
                    keyMap[19] = Keys.D5;              greenMap[19] = "{F5}";      orangeMap[19] = "{END}";
                    keyMap[18] = Keys.D6;              greenMap[18] = "{F6}";      orangeMap[18] = "{PGDN}";
                    keyMap[17] = Keys.D7;              greenMap[17] = "{F7}";      orangeMap[17] = "{PRTSC}";
                    keyMap[103] = Keys.D8;              greenMap[103] = "{F8}";      orangeMap[103] = "{PAUSE}";
                    keyMap[102] = Keys.D9;              greenMap[102] = "{F9}";      orangeMap[102] = "{F11}";
                    keyMap[101] = Keys.D0;              greenMap[101] = "{F10}";     orangeMap[101] = "{F12}";

                    keyMap[39] = Keys.Q;            greenMap[39] = "!";             orangeMap[39] = "¡";
                    keyMap[38] = Keys.W;            greenMap[38] = "@";             orangeMap[38] = "å";
                    keyMap[37] = Keys.E;            greenMap[37] = "€";             orangeMap[37] = "é";
                    keyMap[36] = Keys.R;            greenMap[36] = "#";             orangeMap[36] = "$";
                    keyMap[35] = Keys.T;            greenMap[35] = "{%}";           orangeMap[35] = "Þ";
                    keyMap[34] = Keys.Y;            greenMap[34] = "{^}";           orangeMap[34] = "ý";
                    keyMap[33] = Keys.U;            greenMap[33] = "&";             orangeMap[33] = "ú";
                    keyMap[118] = Keys.I;           greenMap[118] = "*";            orangeMap[118] = "í";
                    keyMap[117] = Keys.O;           greenMap[117] = "{(}";          orangeMap[117] = "ó";
                    keyMap[100] = Keys.P;           greenMap[100] = "{)}";          orangeMap[100] = "=";

                    keyMap[55] = Keys.A;            greenMap[55] = "{~}";           orangeMap[55] = "á";
                    keyMap[54] = Keys.S;            greenMap[54] = "š";             orangeMap[54] = "ß";
                    keyMap[53] = Keys.D;            greenMap[53] = "{{}";           orangeMap[53] = "ð";
                    keyMap[52] = Keys.F;            greenMap[52] = "{}}";           orangeMap[52] = "£";
                    keyMap[51] = Keys.G;            greenMap[51] = "¨";             orangeMap[51] = "¥";
                    keyMap[50] = Keys.H;            greenMap[50] = "/";             orangeMap[50] = "\\";
                    keyMap[49] = Keys.J;            greenMap[49] = "'";             orangeMap[49] = "\"";
                    keyMap[119] = Keys.K;           greenMap[119] = "{[}";          orangeMap[119] = "☺";
                    keyMap[114] = Keys.L;           greenMap[114] = "{]}";          orangeMap[114] = "ø";
                    keyMap[98] = Keys.Oemcomma;     greenMap[98] = ":";             orangeMap[98] = ";";

                    keyMap[70] = Keys.Z;            greenMap[70] = "`";             orangeMap[70] = "æ";
                    keyMap[69] = Keys.X;            greenMap[69] = "«";             orangeMap[69] = "œ";
                    keyMap[68] = Keys.C;            greenMap[68] = "»";             orangeMap[68] = "ç";
                    keyMap[67] = Keys.V;            greenMap[67] = "-";             orangeMap[67] = "_";
                    keyMap[66] = Keys.B;            greenMap[66] = "|";             orangeMap[66] = "{+}";
                    keyMap[65] = Keys.N;            greenMap[65] = "<";             orangeMap[65] = "ñ";
                    keyMap[82] = Keys.M;            greenMap[82] = ">";             orangeMap[82] = "µ";
                    keyMap[83] = Keys.OemPeriod;    greenMap[83] = "?";             orangeMap[83] = "¿";
                    keyMap[99] = Keys.Enter;        greenMap[99] = "";              orangeMap[99] = "";

                    keyMap[85] = Keys.Left;         greenMap[85] = "";              orangeMap[85] = "";
                    keyMap[84] = Keys.Space;        greenMap[84] = "";              orangeMap[84] = "";
                    keyMap[81] = Keys.Right;        greenMap[81] = "";              orangeMap[81] = "";
                    keyMap[113] = Keys.Back;        greenMap[113] = "";             orangeMap[113] = "";
                    break;

                case "Q W E R T Z":
                    keyMap[23] = Keys.D1;              greenMap[23] = "{F1}";      orangeMap[23] = "{INS}";
                    keyMap[22] = Keys.D2;              greenMap[22] = "{F2}";      orangeMap[22] = "{HOME}";
                    keyMap[21] = Keys.D3;              greenMap[21] = "{F3}";      orangeMap[21] = "{PGUP}";
                    keyMap[20] = Keys.D4;              greenMap[20] = "{F4}";      orangeMap[20] = "{DEL}";
                    keyMap[19] = Keys.D5;              greenMap[19] = "{F5}";      orangeMap[19] = "{END}";
                    keyMap[18] = Keys.D6;              greenMap[18] = "{F6}";      orangeMap[18] = "{PGDN}";
                    keyMap[17] = Keys.D7;              greenMap[17] = "{F7}";      orangeMap[17] = "{PRTSC}";
                    keyMap[103] = Keys.D8;              greenMap[103] = "{F8}";      orangeMap[103] = "{PAUSE}";
                    keyMap[102] = Keys.D9;              greenMap[102] = "{F9}";      orangeMap[102] = "{F11}";
                    keyMap[101] = Keys.D0;              greenMap[101] = "{F10}";     orangeMap[101] = "{F12}";

                    keyMap[39] = Keys.Q; greenMap[39] = "!"; orangeMap[39] = "@";
                    keyMap[38] = Keys.W; greenMap[38] = "\""; orangeMap[38] = "¡";
                    keyMap[37] = Keys.E; greenMap[37] = "€"; orangeMap[37] = "é";
                    keyMap[36] = Keys.R; greenMap[36] = "$"; orangeMap[36] = "¥";
                    keyMap[35] = Keys.T; greenMap[35] = "{%}"; orangeMap[35] = "Þ";
                    keyMap[34] = Keys.Z; greenMap[34] = "&"; orangeMap[34] = "{^}";
                    keyMap[33] = Keys.U; greenMap[33] = "/"; orangeMap[33] = "ü";
                    keyMap[118] = Keys.I; greenMap[118] = "{(}"; orangeMap[118] = "í";
                    keyMap[117] = Keys.O; greenMap[117] = "{)}"; orangeMap[117] = "ö";
                    keyMap[100] = Keys.P; greenMap[100] = "="; orangeMap[100] = "\\";

                    keyMap[55] = Keys.A; greenMap[55] = "å"; orangeMap[55] = "ä";
                    keyMap[54] = Keys.S; greenMap[54] = "ß"; orangeMap[54] = "š";
                    keyMap[53] = Keys.D; greenMap[53] = "«"; orangeMap[53] = "ð";
                    keyMap[52] = Keys.F; greenMap[52] = "»"; orangeMap[52] = "£";
                    keyMap[51] = Keys.G; greenMap[51] = "¨"; orangeMap[51] = "☺";
                    keyMap[50] = Keys.H; greenMap[50] = "{{}"; orangeMap[50] = "`";
                    keyMap[49] = Keys.J; greenMap[49] = "{}}"; orangeMap[49] = "ø";
                    keyMap[119] = Keys.K; greenMap[119] = "{[}"; orangeMap[119] = "æ";
                    keyMap[114] = Keys.L; greenMap[114] = "{]}"; orangeMap[114] = "œ";
                    keyMap[98] = Keys.Oemcomma; greenMap[98] = "':"; orangeMap[98] = "#;";

                    keyMap[70] = Keys.Y; greenMap[70] = "<"; orangeMap[70] = "°";
                    keyMap[69] = Keys.X; greenMap[69] = ">"; orangeMap[69] = "|";
                    keyMap[68] = Keys.C; greenMap[68] = "{~}"; orangeMap[68] = "ç";
                    keyMap[67] = Keys.V; greenMap[67] = "-"; orangeMap[67] = "_";
                    keyMap[66] = Keys.B; greenMap[66] = "*"; orangeMap[66] = "{+}";
                    keyMap[65] = Keys.N; greenMap[65] = ";"; orangeMap[65] = "ñ";
                    keyMap[82] = Keys.M; greenMap[82] = ":"; orangeMap[82] = "µ";
                    keyMap[83] = Keys.OemPeriod; greenMap[83] = "?"; orangeMap[83] = "¿";
                    keyMap[99] = Keys.Enter; greenMap[99] = ""; orangeMap[99] = "";

                    keyMap[85] = Keys.Left; greenMap[85] = ""; orangeMap[85] = "";
                    keyMap[84] = Keys.Space; greenMap[84] = ""; orangeMap[84] = "";
                    keyMap[81] = Keys.Right; greenMap[81] = ""; orangeMap[81] = "";
                    keyMap[113] = Keys.Back; greenMap[113] = ""; orangeMap[113] = "";
                    break;

                case "A Z E R T Y":
                    keyMap[23] = Keys.D1;              greenMap[23] = "{F1}";      orangeMap[23] = "{INS}";
                    keyMap[22] = Keys.D2;              greenMap[22] = "{F2}";      orangeMap[22] = "{HOME}";
                    keyMap[21] = Keys.D3;              greenMap[21] = "{F3}";      orangeMap[21] = "{PGUP}";
                    keyMap[20] = Keys.D4;              greenMap[20] = "{F4}";      orangeMap[20] = "{DEL}";
                    keyMap[19] = Keys.D5;              greenMap[19] = "{F5}";      orangeMap[19] = "{END}";
                    keyMap[18] = Keys.D6;              greenMap[18] = "{F6}";      orangeMap[18] = "{PGDN}";
                    keyMap[17] = Keys.D7;              greenMap[17] = "{F7}";      orangeMap[17] = "{PRTSC}";
                    keyMap[103] = Keys.D8;              greenMap[103] = "{F8}";      orangeMap[103] = "{PAUSE}";
                    keyMap[102] = Keys.D9;              greenMap[102] = "{F9}";      orangeMap[102] = "{F11}";
                    keyMap[101] = Keys.D0;              greenMap[101] = "{F10}";     orangeMap[101] = "{F12}";

                    keyMap[39] = Keys.A; greenMap[39] = "à"; orangeMap[39] = "&";
                    keyMap[38] = Keys.Z; greenMap[38] = "æ"; orangeMap[38] = "{~}";
                    keyMap[37] = Keys.E; greenMap[37] = "€"; orangeMap[37] = "\"";
                    keyMap[36] = Keys.R; greenMap[36] = "é"; orangeMap[36] = "$";
                    keyMap[35] = Keys.T; greenMap[35] = "#"; orangeMap[35] = "{(}";
                    keyMap[34] = Keys.Y; greenMap[34] = "ý"; orangeMap[34] = "-";
                    keyMap[33] = Keys.U; greenMap[33] = "ù"; orangeMap[33] = "`";
                    keyMap[118] = Keys.I; greenMap[118] = "ì"; orangeMap[118] = "_";
                    keyMap[117] = Keys.O; greenMap[117] = "œ"; orangeMap[117] = "@";
                    keyMap[100] = Keys.P; greenMap[100] = "ó"; orangeMap[100] = "{)}";

                    keyMap[55] = Keys.Q; greenMap[55] = "å"; orangeMap[55] = "☺";
                    keyMap[54] = Keys.S; greenMap[54] = "š"; orangeMap[54] = "«";
                    keyMap[53] = Keys.D; greenMap[53] = "ð"; orangeMap[53] = "»";
                    keyMap[52] = Keys.F; greenMap[52] = "Þ"; orangeMap[52] = "{{}";
                    keyMap[51] = Keys.G; greenMap[51] = "¨"; orangeMap[51] = "¥";
                    keyMap[50] = Keys.H; greenMap[50] = "|"; orangeMap[50] = "ø";
                    keyMap[49] = Keys.J; greenMap[49] = "µ"; orangeMap[49] = "¨";
                    keyMap[119] = Keys.K; greenMap[119] = "/"; orangeMap[119] = "\\";
                    keyMap[114] = Keys.L; greenMap[114] = "$"; orangeMap[114] = "£";
                    keyMap[98] = Keys.M; greenMap[98] = "*"; orangeMap[98] = "{^}";

                    keyMap[70] = Keys.W; greenMap[70] = "¡"; orangeMap[70] = "<";
                    keyMap[69] = Keys.X; greenMap[69] = "¿"; orangeMap[69] = ">";
                    keyMap[68] = Keys.C; greenMap[68] = "ç"; orangeMap[68] = "{[}";
                    keyMap[67] = Keys.V; greenMap[67] = "="; orangeMap[67] = "{]}";
                    keyMap[66] = Keys.B; greenMap[66] = "{+}"; orangeMap[66] = "{%}";
                    keyMap[65] = Keys.N; greenMap[65] = "?"; orangeMap[65] = "ñ";
                    keyMap[82] = Keys.Oemcomma; greenMap[82] = "!"; orangeMap[82] = "'";
                    keyMap[83] = Keys.OemPeriod; greenMap[83] = ":"; orangeMap[83] = ";";
                    keyMap[99] = Keys.Enter; greenMap[99] = ""; orangeMap[99] = "";

                    keyMap[85] = Keys.Left; greenMap[85] = ""; orangeMap[85] = "";
                    keyMap[84] = Keys.Space; greenMap[84] = ""; orangeMap[84] = "";
                    keyMap[81] = Keys.Right; greenMap[81] = ""; orangeMap[81] = "";
                    keyMap[113] = Keys.Back; greenMap[113] = ""; orangeMap[113] = "";
                    break;

                default:
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                        "ERROR: Unknown Keyboard Type.");
                    break;
            }
        }

        public void configureGamepad(bool triggerAsBtn)
        {
            // Records whether the triggers are reported as buttons (digital 0/255)
            // or as analog axes to the virtual Xbox 360 pad.
            triggerAsButton = triggerAsBtn;
        }

        public void startController()
        {
            // Sends command to begin polling for controller data
            // Note: This is intentionally redundant, things seem to work better as a result
            sendData(controllerCommands["RefreshConnection"]);
            sendData(controllerCommands["RefreshConnection"]);
        }

        public void killController()
        {
            // Sends command to disable the controller
            sendData(controllerCommands["DisableController"]);
            DisconnectPad();
            parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                "Disconnecting Xbox 360 Wireless Controller " + controllerNumber + ".");
        }

        private void tickButtonCombo()
        {
            // This function is executed periodically to process special button combinations when they
            // are held down for a specific amount of time.
            int mouseModeTick = 0;

            while (true)
            {
                // Increment mouse mode counter if key combination for toggling the mouse
                // mode is detected, otherwise reset the counter.
                if (cmdMouseModeToggle)
                    mouseModeTick++;
                else
                    mouseModeTick = 0;

                // Toggle the mouse mode if the mouse mode counter hits 3 (1.5 seconds)
                if (mouseModeTick == 3)
                    toggleMouseMode(!mouseModeFlag);

                // Inactivity power-off: turns the controller off after N minutes without input
                CheckAutoPowerOff();

                System.Threading.Thread.Sleep(500);
            }
        }

        public void killButtonCombo()
        {
            // Cleans up the Button Combo thread
            if (threadButtonCombo != null)
            {
                threadButtonCombo.Abort();
                threadButtonCombo = null;
            }
        }

        private void tickKeepAlive()
        {
            // This function loops every second on a separate background thread
            // as long as the controller is connected. It will send unique alternating
            // device commands in order to keep the device alive, and if necessary send
            // chatpad initialization commands.

            // Keep-Alive Toggle, this will determine which keep-alive command will be sent
            // during each execution cycle, True = Command 1, False = Command 2
            bool keepAliveToggle = false;

            while (true)
            {
                if (epWriter != null)
                {
                    if (inhibitKeepAlive)
                    {
                        if (inhibitCounter >= 2)
                        {
                            inhibitCounter = 0;
                            inhibitKeepAlive = false;
                        }
                        else
                            inhibitCounter++;
                    }
                    else
                    {
                        if (keepAliveToggle)
                            sendData(controllerCommands["KeepAlive1"]);
                        else
                            sendData(controllerCommands["KeepAlive2"]);

                        keepAliveToggle = !keepAliveToggle;
                    }

                    if (chatpadInitNeeded)
                    {
                        // Initialize Chatpad Communication
                        sendData(controllerCommands["ChatpadInit"]);

                        // Set Initialization flag to False, no need to do it again
                        chatpadInitNeeded = false;
                    }

                    // The chatpad stopped sending its frames: it was unplugged
                    if (chatpadSeen && unchecked(Environment.TickCount - lastChatpadFrameTick) > CHATPAD_TIMEOUT_MS)
                        SetChatpadPresent(false, true);

                    System.Threading.Thread.Sleep(1000);
                }
            }
        }

        public void killKeepAlive()
        {
            // Cleans up the Keep-Alive thread
            if (threadKeepAlive != null)
            {
                threadKeepAlive.Abort();
                threadKeepAlive = null;
            }
        }

        private void tickMouseMode()
        {
            // Exponential smoothing
            double smoothX = 0.0, smoothY = 0.0;
            const double smoothFactor = 0.35; // 0.2-0.5 recommended (lower = smoother)
            const double dead = 0.05;         // deadzone to avoid micro jitter

            int tickCount = 0;
            int navActCount = 0;

            // Timing settings:
            // - Before: Sleep(20) -> ~50 Hz. Scroll every 4 ticks = ~80 ms
            // - Now: Sleep(8) -> ~125 Hz. For ~80 ms ~ 10 ticks
            const int scrollEveryTicks = 10;

            // To keep the ~500 ms navActive lock as before:
            // 500 ms / 8 ms ~ 62 ticks
            const int navDeactivateTicks = 62;

            while (true)
            {
                // Interpolate toward the target speed computed from the sticks
                // Note: original Y axis is inverted
                smoothX += (mouseVelX - smoothX) * smoothFactor;
                smoothY += ((-mouseVelY) - smoothY) * smoothFactor;

                // Deadzone to remove tiny steps and jitter
                double moveX = (Math.Abs(smoothX) < dead) ? 0.0 : smoothX;
                double moveY = (Math.Abs(smoothY) < dead) ? 0.0 : smoothY;

                if (moveX != 0.0 || moveY != 0.0)
                    Mouse.MoveRelative((int)moveX, (int)moveY);


                // Scroll with the same cadence as the original (~80 ms)
                if (tickCount == 4)
                {
                    if (rightStickDir != 0)
                    {
                        // Acceleration factor based on how far LT is pressed (0-255)
                        double scrollMultiplier = 1.0 + (leftTriggerValue / 255.0) * 3.0; // up to 4x faster

                        int scrollSteps = (int)Math.Round(scrollMultiplier); // convert to whole steps

                        for (int i = 0; i < scrollSteps; i++)
                        {
                            if (rightStickDir == -1)
                                Mouse.Scroll(Mouse.ScrollDirection.Down);
                            else if (rightStickDir == 1)
                                Mouse.Scroll(Mouse.ScrollDirection.Up);
                        }
                    }

                    tickCount = 0;
                }

                // Anti double-navigation window (same real duration as before)
                if (navActive)
                {
                    if (navActCount >= navDeactivateTicks)
                    {
                        navActive = false;
                        navActCount = 0;
                    }
                    else
                    {
                        navActCount++;
                    }
                }

                tickCount++;
                System.Threading.Thread.Sleep(8); // ~125 Hz -> much smoother movement
            }
        }


        private void startMouseMode()
        {
            // Start the Mouse Mode thread
            mouseModeThread = new System.Threading.Thread(new System.Threading.ThreadStart(tickMouseMode));
            mouseModeThread.IsBackground = true;
            mouseModeThread.Start();

            // Start the repeat worker
            repeatWorkerRun = true;
            repeatWorker = new System.Threading.Thread(RepeatLoop);
            repeatWorker.IsBackground = true;
            repeatWorker.Start();

            // When toggling mouse mode, some buttons will still be processed as being held down.
            // The buttons need to be set in the released position to stop this from occuring.
            ResetPad();

            // Send Commands to Flash Green Modifier
            for (int i = 0; i < 3; i++)
            {
                sendData(controllerCommands["GreenOn"]);
                System.Threading.Thread.Sleep(100);
                sendData(controllerCommands["GreenOff"]);
                System.Threading.Thread.Sleep(100); 
            }
        }

        private void toggleMouseMode(bool mouseMode)
        {
            // This function will be used to enable/disable Mouse Mode

            // Small vibration to confirm the change
            HapticPulse();

            // Show the PC mode / Game mode notification right away (the LED flashing below takes a moment)
            try
            {
                parentWindow.BeginInvoke(new modeChangeCallback(parentWindow.modeChangeNotification), controllerNumber, mouseMode);
            }
            catch (Exception)
            {
            }

            if (mouseMode)
            {
                // Set the Gamepad instantiation to Mouse Mode
                mouseModeFlag = true;

                // Start the Mouse Mode thread
                startMouseMode();

                // Update to Mouse Mode Label to ON
                parentWindow.Invoke(new mouseModeLabelCallback(parentWindow.mouseModeUpdate), controllerNumber, true);
            }
            else
            {
                // Set the Gamepad instantiation to Normal Mode
                mouseModeFlag = false;

                // Kill the Mouse Mode thread
                killMouseMode();

                // Update to Mouse Mode Label to OFF
                parentWindow.Invoke(new mouseModeLabelCallback(parentWindow.mouseModeUpdate), controllerNumber, false);
            }
        }

        public void killMouseMode()
        {
            // Clean up the Mouse Mode thread
            if (mouseModeThread != null)
            {
                mouseModeThread.Abort();
                mouseModeThread = null;
            }

            // Stop the repeat worker and clear states
            repeatWorkerRun = false;
            try { repeatWorker?.Join(100); } catch { }
            lock (repeatKeys) repeatKeys.Clear();

            // Send Commands to Flash Orange Modifier
            for (int i = 0; i < 3; i++)
            {
                sendData(controllerCommands["OrangeOn"]);
                System.Threading.Thread.Sleep(100);
                sendData(controllerCommands["OrangeOff"]);
                System.Threading.Thread.Sleep(100);
            }

            // Release modifiers if they were left pressed
            if (ctrlHeldByPad) { Keyboard.KeyUp(Keys.ControlKey); ctrlHeldByPad = false; }
            if (altHeldByPad) { Keyboard.KeyUp(Keys.Menu); altHeldByPad = false; }

            // Release arrow keys if they were pressed
            if (dpadUpHeld) { Keyboard.KeyUp(Keys.Up); dpadUpHeld = false; }
            if (dpadDownHeld) { Keyboard.KeyUp(Keys.Down); dpadDownHeld = false; }
            if (dpadLeftHeld) { Keyboard.KeyUp(Keys.Left); dpadLeftHeld = false; }
            if (dpadRightHeld) { Keyboard.KeyUp(Keys.Right); dpadRightHeld = false; }

            // Release RT if it was pressed
            if (altHeldByRT)
            {
                Keyboard.KeyUp(Keys.LMenu);
                altHeldByRT = false;
            }

        }

        private void resetComboButtons()
        {
            // When the controller disconnects using the button combo, the buttons are still
            // processed as being pressed even when the controller is disconnected. Releasing
            // everything on the virtual pad stops this from occurring.
            ResetPad();
        }
    }

    class ViGEmNotAvailableException : Exception
    {
        internal ViGEmNotAvailableException()
        {
        }
    }
}
