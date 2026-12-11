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
    class Controller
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
        private bool altTabActive = false;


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
        private bool chatpadSuppressed;
        private bool tGreen, tOrange, tShift, tCaps, tMessenger;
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
        private bool cmdKillController = false;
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

        // The wireless receiver's battery byte is not a plain 0-255 percentage.
        // Captures documented by xboxdrv show battery notifications such as:
        //   00 00 00 13 A2  (battery status)
        //   00 00 00 13 E2 / E6 / E0 (additional observed status values)
        // The official Xbox Accessories app reports MEDIUM for this controller while
        // our log alternates between A2 and A3. Those two values differ only in bit 0,
        // so bit 0 must not be treated as part of the charge level.
        // The level field is therefore extracted from bits 2..1. The mapping below
        // follows the observed receiver values: 01 = Medium, 11 = Full. The remaining
        // states are provisionally mapped to Empty/Low until verified with a depleted pack.
        private static int BatteryLevelFromRaw(byte raw)
        {
            int encodedLevel = (raw >> 1) & 0x03;

            switch (encodedLevel)
            {
                case 0x00: return 0; // Empty (provisional)
                case 0x01: return 2; // Medium (matches 0xA2 / 0xA3 and Xbox Accessories)
                case 0x02: return 1; // Low (provisional)
                case 0x03: return 3; // Full (observed in 0xE6)
                default:   return 0;
            }
        }

        // Reports a new battery value to the window (only when it changes)
        private void ReportBattery(byte raw)
        {
            if (raw == lastBatteryRaw)
                return;

            lastBatteryRaw = raw;

            try
            {
                parentWindow.BeginInvoke(new batteryCallback(parentWindow.batteryUpdate),
                    controllerNumber, BatteryLevelFromRaw(raw), raw);
            }
            catch (Exception)
            {
            }
        }

        public void processDataPacket(object sender, EndpointDataEventArgs e)
        {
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

                        // Forget the battery value of the disconnected controller
                        lastBatteryRaw = -1;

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
            else if (e.Buffer[0] == 0x00 && e.Buffer[2] == 0x00 && e.Buffer[3] == 0xF0)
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
                if (altTabActive)
                {
                    altTabActive = false;
                    Keyboard.KeyUp(Keys.LMenu);
                }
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
                chatpadSeen = true;   // a chatpad is attached to this controller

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

                    // Set the Start Menu (Ctrl + Esc) action based on the Messenger Modifier.
                    if (chatpadMod["Messenger"])
                    {
                        Keyboard.KeyDown(Keys.ControlKey);
                        System.Threading.Thread.Sleep(50);   // short delay to make sure the combination registers
                        Keyboard.KeyDown(Keys.Escape);
                        Keyboard.KeyUp(Keys.Escape);
                        Keyboard.KeyUp(Keys.ControlKey);
                    }

                    // Duplicates the Alt-Tab functionality with the Green and Orange
                    // Modifiers. Orange is Alt, Green is Tab
                    if (chatpadMod["Orange"])
                    {
                        if (chatpadMod["Green"])
                        {
                            if (altTabActive)
                                Keyboard.KeyPress(Keys.Tab);
                            else
                            {
                                altTabActive = true;
                                Keyboard.KeyDown(Keys.LMenu);
                                Keyboard.KeyPress(Keys.Tab);
                            }
                        }
                    }
                    else
                    {
                        if (altTabActive)
                        {
                            altTabActive = false;
                            Keyboard.KeyUp(Keys.LMenu);
                        }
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
            int leftTrig = dataPacket[8];
            int rightTrig = dataPacket[9];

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

            // Indicate to shutdown controller based on the command sequence:
            // LTrig + RTrig + Back
            if ((leftTrig >= 50) && (rightTrig >= 50) && ((dataPacket[6] & 0x20) > 0))
                cmdKillController = true;
            else
                cmdKillController = false;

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
                    Keyboard.KeyDown(mk);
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
            int killControllerTick = 0;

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

                // Increment kill controller counter if key combination for killing the
                // controller is detected, otherwise reset the counter.
                if (cmdKillController)
                    killControllerTick++;
                else
                    killControllerTick = 0;

                // Kills the controller if the kill controller counter hits 6 (3 seconds)
                if (killControllerTick == 6)
                    sendData(controllerCommands["DisableController"]);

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
