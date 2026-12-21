using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Xbox360WirelessChatpad
{
    // Necessary to update the form items in a thread-safe manner
    delegate void controllerDisconnectCallback(int ctrl);
    delegate void controllerConnectCallback(int ctrl);
    delegate void mouseModeLabelCallback(int ctrl, bool modeStatus);
    delegate void modeChangeCallback(int ctrl, bool pcMode);
    delegate void batteryCallback(int ctrl, int level, byte raw);
    delegate void chatpadCallback(int ctrl, bool present, bool notify);
    delegate void logCallback(string message);

    public partial class Window_Main : Form
    {
        private GuideMenuForm guideMenu;
        private int guideMenuController = 0;
        private volatile bool guideMenuOpenFlag = false;

        // ---- Notifications for the chatpad and the low battery ----
        // They are queued and shown one at a time, after the notification that is on screen (a
        // connection notification, for example), so that they do not cut each other off.
        private readonly bool[] controllerChatpadState = new bool[5];
        private readonly bool[] lowBatteryShown = new bool[5];
        private readonly int[] lowBatteryTick = new int[5];
        private readonly Queue<Action> notificationQueue = new Queue<Action>();
        private readonly System.Windows.Forms.Timer notificationQueueTimer = new System.Windows.Forms.Timer();
        private const int LOW_BATTERY_REMINDER_MS = 30 * 60 * 1000;   // reminds again after 30 minutes

        private void QueueNotification(Action show)
        {
            notificationQueue.Enqueue(show);
            if (!notificationQueueTimer.Enabled)
                notificationQueueTimer.Start();
        }

        private void ProcessNotificationQueue()
        {
            if (ConnectionPopup.IsShowing)
                return;   // wait until the notification on screen is gone

            if (notificationQueue.Count == 0)
            {
                notificationQueueTimer.Stop();
                return;
            }

            try
            {
                notificationQueue.Dequeue()();
            }
            catch (Exception)
            {
                // The notification is cosmetic: never let it break anything
            }
        }

        // Called by a controller when its chatpad is detected or goes away
        public void chatpadStateChanged(int ctrl, bool present, bool notify)
        {
            if (ctrl < 1 || ctrl > 4 || controllerChatpadState[ctrl] == present)
                return;

            controllerChatpadState[ctrl] = present;

            if (notify)
                logMessage("Controller " + ctrl + " chatpad " + (present ? "connected." : "disconnected."));

            // The Guide menu and the tester show it at once
            RefreshGuideMenu();

            if (!notify || !Properties.Settings.Default.showNotifications)
                return;

            QueueNotification(delegate
            {
                // Only if the controller is still on and the chatpad is still in that state
                if (controllerConnectedState[ctrl] && controllerChatpadState[ctrl] == present)
                    ConnectionPopup.ShowChatpadNotification(ctrl, present,
                        Properties.Settings.Default.notificationSound, controllerBattery[ctrl]);
            });
        }

        // A Full reading means new batteries; a Low one is notified once (and again after 30 minutes)
        private void CheckLowBattery(int ctrl, int level)
        {
            if (level == 3)
            {
                lowBatteryShown[ctrl] = false;
                return;
            }

            if (level != 1 || !controllerConnectedState[ctrl])
                return;

            if (lowBatteryShown[ctrl] && unchecked(Environment.TickCount - lowBatteryTick[ctrl]) < LOW_BATTERY_REMINDER_MS)
                return;

            lowBatteryShown[ctrl] = true;
            lowBatteryTick[ctrl] = Environment.TickCount;
            logMessage("Controller " + ctrl + ": low battery.");

            if (!Properties.Settings.Default.showNotifications)
                return;

            QueueNotification(delegate
            {
                if (controllerConnectedState[ctrl] && controllerBattery[ctrl] == 1)
                    ConnectionPopup.ShowLowBatteryNotification(ctrl, Properties.Settings.Default.notificationSound);
            });
        }

        // The settings window options (mouse mode, triggers, deadzones, keyboard type) are saved to
        // disk shortly after the last change, not only when the program closes. A slider fires many
        // events while it is dragged, so the file is written once, 600 ms after the last one.
        private readonly System.Windows.Forms.Timer settingsSaveTimer = new System.Windows.Forms.Timer();

        private void QueueSettingsSave()
        {
            settingsSaveTimer.Stop();
            settingsSaveTimer.Start();
        }

        private void SaveSettingsNow()
        {
            settingsSaveTimer.Stop();
            try
            {
                Properties.Settings.Default.Save();
            }
            catch (Exception)
            {
                // A problem with the settings file must never break the program
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();
        // The Xbox Wireless Receiver connected to the computer via USB
        private Receiver xboxReceiver;

        // The Xbox Wireless Controllers. Each controller is comprised of a
        // Gamepad (Joystick and Buttons) and a Chatpad (Attached Keyboard)
        private Controller[] xboxControllers = new Controller[4];

        // Last known connection state of each controller (index 1 to 4), used to show the
        // connection notification only when the state actually changes
        private bool[] controllerConnectedState = new bool[5];

        // Last known battery level of each controller (index 1 to 4):
        // -1 = unknown, 0 = empty, 1 = low, 2 = medium, 3 = full
        private int[] controllerBattery = new int[5] { -1, -1, -1, -1, -1 };

        private static readonly string[] BatteryNames = { "Empty", "Low", "Medium", "Full" };

        // True while the window must stay hidden at startup: the program was started with
        // /minimized, or the "Start in background" option is enabled. The program then runs
        // from the system tray without ever showing its window.
        private bool startHidden = false;

        // The startup logic (configuration + receiver connection) normally runs when the window
        // is shown for the first time (Load event). When starting hidden it runs without it.
        private bool startupDone = false;

        public Window_Main(bool startMinimized) : this()
        {
            if (startMinimized)
                startHidden = true;
        }

        public Window_Main()
        {
            try
            {
                // Instantiate the Controllers
                xboxControllers[0] = new Controller(this);
                xboxControllers[1] = new Controller(this);
                xboxControllers[2] = new Controller(this);
                xboxControllers[3] = new Controller(this);
                ApplyAutoPowerOff(Properties.Settings.Default.autoPowerOffMinutes);
            }
            catch (ViGEmNotAvailableException)
            {
                MessageBox.Show("Xbox 360 Wireless Chatpad could not be loaded.\n\nThe ViGEmBus driver is not installed or is not running. Install ViGEmBus (virtual Xbox 360 gamepad driver) and start the application again.",
                    "Xbox 360 Wireless Chatpad Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Environment.Exit(1);
            }

            // Initialize the Form Components
            InitializeComponent();

            // Delayed save of the settings after a change (see QueueSettingsSave)
            settingsSaveTimer.Interval = 600;
            settingsSaveTimer.Tick += delegate { SaveSettingsNow(); };

            // Notifications wait their turn: they are shown one at a time
            notificationQueueTimer.Interval = 500;
            notificationQueueTimer.Tick += delegate { ProcessNotificationQueue(); };

            // Add the options to the System Tray menu
            InitializeNotificationMenu();

            // Start hidden if the user enabled "Start in background"
            startHidden = Properties.Settings.Default.startInBackground;
        }

        // Tray menu items, kept so the Guide menu can flip them (and the tray stays in sync)
        private ToolStripMenuItem trayBackgroundItem, trayNotifyItem, trayModeItem, traySoundItem;

        // Scheduled system shutdown (set from the Guide menu); the countdown is done by Windows
        private DateTime scheduledShutdownAt = DateTime.MinValue;

        // Time of the scheduled shutdown (DateTime.MinValue = none)
        private DateTime ScheduledShutdownTarget()
        {
            if (scheduledShutdownAt != DateTime.MinValue && scheduledShutdownAt <= DateTime.Now)
                scheduledShutdownAt = DateTime.MinValue;
            return scheduledShutdownAt;
        }

        // target = DateTime.MinValue cancels the scheduled shutdown. Shows a notification with the result.
        private void SetScheduledShutdown(DateTime target)
        {
            try
            {
                RunShutdown("/a");   // cancels a previous schedule (fails harmlessly if there is none)
                if (target != DateTime.MinValue)
                {
                    TimeSpan left = target - DateTime.Now;
                    int seconds = Math.Max(1, (int)Math.Ceiling(left.TotalSeconds));
                    RunShutdown("/s /t " + seconds);
                    scheduledShutdownAt = target;
                    string text = string.Format(GuideLang.T("shutdown_in"), GuideLang.FormatDuration(left));
                    logMessage("System shutdown scheduled for " + target.ToString("yyyy-MM-dd HH:mm") + ".");
                    ConnectionPopup.ShowShutdownNotification(text, true, Properties.Settings.Default.notificationSound);
                }
                else
                {
                    scheduledShutdownAt = DateTime.MinValue;
                    logMessage("Scheduled system shutdown cancelled.");
                    ConnectionPopup.ShowShutdownNotification(GuideLang.T("shutdown_off"), false, Properties.Settings.Default.notificationSound);
                }
            }
            catch (Exception ex)
            {
                logMessage("Scheduled shutdown failed: " + ex.Message);
            }
        }

        private static void RunShutdown(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo("shutdown.exe", args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            using (Process p = Process.Start(psi))
                if (p != null) p.WaitForExit(3000);
        }

        private void InitializeNotificationMenu()
        {
            ToolStripMenuItem backgroundItem = new ToolStripMenuItem("Start in background");
            backgroundItem.CheckOnClick = true;
            backgroundItem.Checked = Properties.Settings.Default.startInBackground;
            backgroundItem.CheckedChanged += delegate
            {
                Properties.Settings.Default.startInBackground = backgroundItem.Checked;
                Properties.Settings.Default.Save();
            };

            ToolStripMenuItem notifyItem = new ToolStripMenuItem("Connection notifications");
            notifyItem.CheckOnClick = true;
            notifyItem.Checked = Properties.Settings.Default.showNotifications;

            ToolStripMenuItem modeItem = new ToolStripMenuItem("PC / Game mode notifications");
            modeItem.CheckOnClick = true;
            modeItem.Checked = Properties.Settings.Default.showModeNotifications;

            ToolStripMenuItem soundItem = new ToolStripMenuItem("Notification sound");
            soundItem.CheckOnClick = true;
            soundItem.Checked = Properties.Settings.Default.notificationSound;
            soundItem.Enabled = notifyItem.Checked || modeItem.Checked;

            ToolStripMenuItem testItem = new ToolStripMenuItem("Test notification");
            ToolStripMenuItem testModeItem = new ToolStripMenuItem("Test mode notification");

            notifyItem.CheckedChanged += delegate
            {
                Properties.Settings.Default.showNotifications = notifyItem.Checked;
                soundItem.Enabled = notifyItem.Checked || modeItem.Checked;
                Properties.Settings.Default.Save();
            };

            modeItem.CheckedChanged += delegate
            {
                Properties.Settings.Default.showModeNotifications = modeItem.Checked;
                soundItem.Enabled = notifyItem.Checked || modeItem.Checked;
                Properties.Settings.Default.Save();
            };

            soundItem.CheckedChanged += delegate
            {
                Properties.Settings.Default.notificationSound = soundItem.Checked;
                Properties.Settings.Default.Save();
            };

            testItem.Click += delegate
            {
                // Preview, regardless of the "Connection notifications" option
                ConnectionPopup.ShowNotification(1, true, Properties.Settings.Default.notificationSound, 3);
            };

            // Each click alternates between the "PC mode" and the "Game mode" preview
            bool nextTestIsPcMode = true;
            testModeItem.Click += delegate
            {
                ConnectionPopup.ShowModeNotification(1, nextTestIsPcMode, Properties.Settings.Default.notificationSound, 2);
                nextTestIsPcMode = !nextTestIsPcMode;
            };

            trayBackgroundItem = backgroundItem;
            trayNotifyItem = notifyItem;
            trayModeItem = modeItem;
            traySoundItem = soundItem;

            trayIconMenu.Items.Insert(0, backgroundItem);
            trayIconMenu.Items.Insert(1, notifyItem);
            trayIconMenu.Items.Insert(2, modeItem);
            trayIconMenu.Items.Insert(3, soundItem);
            trayIconMenu.Items.Insert(4, testItem);
            trayIconMenu.Items.Insert(5, testModeItem);
            trayIconMenu.Items.Insert(6, new ToolStripSeparator());
        }

        public bool IsGuideMenuOpen
        {
            get { return guideMenuOpenFlag; }
        }

        private IntPtr previousWindow;

        // Cierra el menú y ejecuta el comando cuando Windows ya devolvió el foco
        private void RunWindowsCommand(GuideAction action)
        {
            IntPtr target = previousWindow;
            if (guideMenu != null && !guideMenu.IsDisposed) guideMenu.BeginClose(true);
            guideMenuOpenFlag = false;
            guideMenuController = 0;
            System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer();
            delay.Interval = 450;
            delay.Tick += delegate
            {
                delay.Dispose();
                try
                {
                    if (action == GuideAction.ShowDesktop) WindowsCommands.Send(Keys.LWin, Keys.D);
                    else if (action == GuideAction.TaskView) WindowsCommands.Send(Keys.LWin, Keys.Tab);
                    else if (action == GuideAction.TaskManager) Process.Start("taskmgr.exe");
                    else WindowsCommands.Close(target);
                }
                catch (Exception ex) { logMessage("Command failed: " + ex.Message); }
            };
            delay.Start();
        }

        public void ToggleGuideMenu(int sourceController)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<int>(ToggleGuideMenu), sourceController);
                return;
            }
            if (guideMenuOpenFlag)
            {
                guideMenuOpenFlag = false;
                if (guideMenu != null && !guideMenu.IsDisposed) guideMenu.BeginClose(true);
                guideMenuController = 0;
                return;
            }
            bool[] states = new bool[4];
            int[] levels = new int[4];
            for (int i = 0; i < 4; i++)
            {
                states[i] = controllerConnectedState[i + 1];
                levels[i] = controllerBattery[i + 1];
            }
            guideMenuController = sourceController;
            previousWindow = WindowsCommands.Foreground(); // antes de que el menú tome el foco
            guideMenu = new GuideMenuForm(sourceController, states, levels);
            guideMenuOpenFlag = true;
            GuideMenuForm created = guideMenu;
            created.ItemSelected += OnGuideMenuAction;
            created.AutoPowerOffChanged += ApplyAutoPowerOff;
            created.ScheduledShutdownProvider = ScheduledShutdownTarget;
            created.ScheduledShutdownChanged += SetScheduledShutdown;
            // The header shows a small chatpad icon above the battery of the controllers that have one
            created.ChatpadPresenceProvider = delegate
            {
                bool[] present = new bool[4];
                for (int i = 0; i < 4 && i < xboxControllers.Length; i++)
                    present[i] = xboxControllers[i] != null && xboxControllers[i].HasChatpad;
                return present;
            };
            int padNumber = sourceController >= 1 && sourceController <= 4 ? sourceController : 1;
            created.SettingsProvider = delegate { return ReadPadSettings(padNumber); };
            created.SettingsChanged = delegate (PadSettings s) { WritePadSettings(padNumber, s); };
            // The tester reads the chatpad and the key legends of the controller that opened the menu
            int ctrlIndex = sourceController - 1;
            if (ctrlIndex >= 0 && ctrlIndex < xboxControllers.Length)
            {
                created.ChatpadProvider = delegate { return xboxControllers[ctrlIndex].GetChatpadSnapshot(); };
                created.LegendProvider = delegate (int code, int layer) { return xboxControllers[ctrlIndex].GetChatpadLegend(code, layer); };
                // The vibration test drives the motors of the controller that opened the menu
                created.RumbleSender = delegate (byte large, byte small) { xboxControllers[ctrlIndex].TestRumble(large, small); };
            }
            // Se libera el control del mando en cuanto empieza la animación de cierre
            created.MenuClosed += delegate
            {
                if (guideMenu == created) { guideMenuOpenFlag = false; guideMenuController = 0; }
            };
            // El menú anterior puede terminar de cerrarse cuando ya hay uno nuevo: no tocar el nuevo
            created.FormClosed += delegate
            {
                if (guideMenu == created) { guideMenuOpenFlag = false; guideMenu = null; guideMenuController = 0; }
            };
            created.Show();
            created.Activate();
        }

        internal void HandleGuideMenuInput(int sourceController, PadSnapshot pad)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<int, PadSnapshot>(HandleGuideMenuInput), sourceController, pad);
                return;
            }
            if (!guideMenuOpenFlag || guideMenu == null || guideMenu.IsDisposed) return;
            // The controller that opened the Guide menu owns navigation until it closes.
            if (sourceController != guideMenuController && !pad.Guide) return;
            guideMenu.HandlePadInput(pad);
        }

        private void RefreshGuideMenu()
        {
            if (!guideMenuOpenFlag || guideMenu == null || guideMenu.IsDisposed) return;
            bool[] states = new bool[4];
            int[] levels = new int[4];
            for (int i = 0; i < 4; i++)
            {
                states[i] = controllerConnectedState[i + 1];
                levels[i] = controllerBattery[i + 1];
            }
            guideMenu.UpdateControllers(states, levels);
        }

        // Applies the auto power-off time (minutes without input, 0 = off) to every controller
        public void ApplyAutoPowerOff(int minutes)
        {
            foreach (Controller c in xboxControllers)
                if (c != null) c.autoPowerOffMinutes = minutes;
        }

        private void OnGuideMenuAction(GuideAction action)
        {
            try
            {
                switch (action)
                {
                    case GuideAction.ShowDesktop:
                    case GuideAction.TaskView:
                    case GuideAction.TaskManager:
                    case GuideAction.CloseApp:
                        RunWindowsCommand(action);
                        return;
                    case GuideAction.PowerOffController: // turn off the controller that opened the menu
                        if (guideMenuController >= 1 && guideMenuController <= 4)
                            xboxControllers[guideMenuController - 1].killController();
                        break;
                    case GuideAction.DisableController: // close the application completely
                        Application.Exit();
                        return;
                    case GuideAction.Shutdown:
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 0") { UseShellExecute = false });
                        break;
                    case GuideAction.Restart:
                        Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { UseShellExecute = false });
                        break;
                    case GuideAction.Sleep:
                        Application.SetSuspendState(PowerState.Suspend, true, true);
                        break;
                    case GuideAction.Lock:
                        LockWorkStation();
                        break;
                    case GuideAction.OpenProgram:        // Controller > Settings
                    case GuideAction.ControllerSettings: // Settings > Controller settings
                        if (guideMenu != null && !guideMenu.IsDisposed) guideMenu.BeginClose(false);
                        Show();
                        WindowState = FormWindowState.Normal;
                        Activate();
                        BringToFront();
                        return;
                    // Options of the tray menu: flip them without closing the Guide menu
                    case GuideAction.StartInBackground:
                        if (trayBackgroundItem != null) trayBackgroundItem.Checked = !trayBackgroundItem.Checked;
                        return;
                    case GuideAction.ConnNotifications:
                        if (trayNotifyItem != null) trayNotifyItem.Checked = !trayNotifyItem.Checked;
                        return;
                    case GuideAction.ModeNotifications:
                        if (trayModeItem != null) trayModeItem.Checked = !trayModeItem.Checked;
                        return;
                    case GuideAction.NotifSound:
                        if (traySoundItem != null) traySoundItem.Checked = !traySoundItem.Checked;
                        return;
                    default:
                        return;
                }
                if (guideMenu != null && !guideMenu.IsDisposed) guideMenu.BeginClose(false);
            }
            catch (Exception ex)
            {
                logMessage("Guide menu action failed: " + ex.Message);
            }
        }

        // Receives the battery level of a controller (called when the controller reports it)
        public void batteryUpdate(int ctrl, int level, byte raw)
        {
            if (ctrl < 1 || ctrl > 4 || level < 0 || level > 3)
                return;

            controllerBattery[ctrl] = level;

            // The raw value is shown in hexadecimal and binary to help check the interpretation
            string bits = Convert.ToString(raw, 2).PadLeft(8, '0');
            logMessage("Controller " + ctrl + " battery: " + BatteryNames[level] +
                " (raw 0x" + raw.ToString("X2") + " = " + bits + ")");
            AppendBatteryLog(ctrl, raw, level);
            UpdateTrayText();

            // If a notification of this controller is on screen, show the battery in it
            ConnectionPopup.UpdateBattery(ctrl, level);
            CheckLowBattery(ctrl, level);
            RefreshGuideMenu();
        }

        // Keeps a record of every battery value in battery-log.csv (next to the program),
        // to compare the raw values with what Windows shows for the same controller
        private void AppendBatteryLog(int ctrl, byte raw, int level)
        {
            try
            {
                string file = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "battery-log.csv");
                bool isNew = !System.IO.File.Exists(file);

                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "," + ctrl + ",0x" +
                    raw.ToString("X2") + "," + Convert.ToString(raw, 2).PadLeft(8, '0') + "," + BatteryNames[level];

                System.IO.File.AppendAllText(file,
                    (isNew ? "time,controller,raw_hex,raw_binary,level_shown\r\n" : "") + line + "\r\n");
            }
            catch (Exception)
            {
                // The record is only a help: never let it break anything
            }
        }

        // Shows the battery of each connected controller in the System Tray icon tooltip
        private void UpdateTrayText()
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder("Xbox 360 Chatpad");
            bool any = false;

            for (int i = 1; i <= 4; i++)
            {
                if (controllerBattery[i] < 0)
                    continue;

                text.Append(any ? ", " : ": ");
                text.Append("C" + i + " " + BatteryNames[controllerBattery[i]]);
                any = true;
            }

            string value = text.ToString();
            if (value.Length > 63)
                value = value.Substring(0, 63);

            try
            {
                trayIcon.Text = value;
            }
            catch (Exception)
            {
            }
        }

        // Shows the animated notification when a controller switches between PC mode
        // (mouse mode on) and Game mode (mouse mode off)
        public void modeChangeNotification(int ctrl, bool pcMode)
        {
            if (ctrl < 1 || ctrl > 4)
                return;

            if (!Properties.Settings.Default.showModeNotifications)
                return;

            try
            {
                ConnectionPopup.ShowModeNotification(ctrl, pcMode, Properties.Settings.Default.notificationSound, controllerBattery[ctrl]);
            }
            catch (Exception)
            {
                // The notification is cosmetic: never let it break the mode change
            }
        }

        // Shows the animated notification when a controller connects or disconnects
        private void ShowConnectionNotification(int ctrl, bool connected)
        {
            if (ctrl < 1 || ctrl > 4)
                return;

            // Ignore repeated reports of the same state
            bool changed = (controllerConnectedState[ctrl] != connected);
            controllerConnectedState[ctrl] = connected;

            // A disconnected controller has no battery information
            if (!connected && controllerBattery[ctrl] != -1)
            {
                controllerBattery[ctrl] = -1;
                UpdateTrayText();
            }

            if (!changed || !Properties.Settings.Default.showNotifications)
                return;

            try
            {
                ConnectionPopup.ShowNotification(ctrl, connected, Properties.Settings.Default.notificationSound, controllerBattery[ctrl]);
            }
            catch (Exception)
            {
                // The notification is cosmetic: never let it break the connection
            }
        }

        private void Window_Main_Load(object sender, EventArgs e)
        {
            InitializeApplication();
        }

        private void InitializeApplication()
        {
            // Runs only once: from the Load event, or from the hidden start, whichever comes first
            if (startupDone)
                return;
            startupDone = true;

            // Load the Configuration Settings
            Properties.Settings.Default.Reload();

            // Load Controller 1 Configuration
            // Keyboard Type
            ApplyTriggerDeadzones(1);
            xboxControllers[0].configureChatpad(Properties.Settings.Default.ctrl1KeyboardType);
            switch (Properties.Settings.Default.ctrl1KeyboardType)
            {
                case "Q W E RT Y":
                    ctrl1QwertyButton.Checked = true;
                    break;
                case "Q W E R T Z":
                    ctrl1QwertzButton.Checked = true;
                    break;
                case "A Z E R T Y":
                    ctrl1AzertyButton.Checked = true;
                    break;
                default:
                    // Use QWERTY if the configuration file has junk data
                    ctrl1QwertyButton.Checked = true;
                    break;
            }

            // Trigger Type
            xboxControllers[0].configureGamepad(Properties.Settings.Default.ctrl1TriggerAsButton);
            if (Properties.Settings.Default.ctrl1TriggerAsButton)
                ctrl1TriggerTypeBox.Checked = true;
            else
                ctrl1TriggerTypeBox.Checked = false;

            // Mouse Mode
            xboxControllers[0].mouseModeFlag = Properties.Settings.Default.ctrl1MouseMode;
            if (Properties.Settings.Default.ctrl1MouseMode)
                ctrl1MouseModeBox.Checked = true;
            else
                ctrl1MouseModeBox.Checked = false;

            // Deadzones
            ctrl1LeftDeadzone.Value = Properties.Settings.Default.ctrl1DeadzoneL;
            ctrl1RightDeadzone.Value = Properties.Settings.Default.ctrl1DeadzoneR;


            // Load Controller 2 Configuration
            // Keyboard Type
            ApplyTriggerDeadzones(2);
            xboxControllers[1].configureChatpad(Properties.Settings.Default.ctrl2KeyboardType);
            switch (Properties.Settings.Default.ctrl2KeyboardType)
            {
                case "Q W E RT Y":
                    ctrl2QwertyButton.Checked = true;
                    break;
                case "Q W E R T Z":
                    ctrl2QwertzButton.Checked = true;
                    break;
                case "A Z E R T Y":
                    ctrl2AzertyButton.Checked = true;
                    break;
                default:
                    // Use QWERTY if the configuration file has junk data
                    ctrl2QwertyButton.Checked = true;
                    break;
            }

            // Trigger Type
            xboxControllers[1].configureGamepad(Properties.Settings.Default.ctrl2TriggerAsButton);
            if (Properties.Settings.Default.ctrl2TriggerAsButton)
                ctrl2TriggerTypeBox.Checked = true;
            else
                ctrl2TriggerTypeBox.Checked = false;

            // Mouse Mode
            xboxControllers[1].mouseModeFlag = Properties.Settings.Default.ctrl2MouseMode;
            if (Properties.Settings.Default.ctrl2MouseMode)
                ctrl2MouseModeBox.Checked = true;
            else
                ctrl2MouseModeBox.Checked = false;

            // Deadzones
            ctrl2LeftDeadzone.Value = Properties.Settings.Default.ctrl2DeadzoneL;
            ctrl2RightDeadzone.Value = Properties.Settings.Default.ctrl2DeadzoneR;

            // Load Controller 3 Configuration
            // Keyboard Type
            ApplyTriggerDeadzones(3);
            xboxControllers[2].configureChatpad(Properties.Settings.Default.ctrl3KeyboardType);
            switch (Properties.Settings.Default.ctrl3KeyboardType)
            {
                case "Q W E RT Y":
                    ctrl3QwertyButton.Checked = true;
                    break;
                case "Q W E R T Z":
                    ctrl3QwertzButton.Checked = true;
                    break;
                case "A Z E R T Y":
                    ctrl3AzertyButton.Checked = true;
                    break;
                default:
                    // Use QWERTY if the configuration file has junk data
                    ctrl3QwertyButton.Checked = true;
                    break;
            }

            // Trigger Type
            xboxControllers[2].configureGamepad(Properties.Settings.Default.ctrl3TriggerAsButton);
            if (Properties.Settings.Default.ctrl3TriggerAsButton)
                ctrl3TriggerTypeBox.Checked = true;
            else
                ctrl3TriggerTypeBox.Checked = false;

            // Mouse Mode
            xboxControllers[2].mouseModeFlag = Properties.Settings.Default.ctrl3MouseMode;
            if (Properties.Settings.Default.ctrl3MouseMode)
                ctrl3MouseModeBox.Checked = true;
            else
                ctrl3MouseModeBox.Checked = false;

            // Deadzones
            ctrl3LeftDeadzone.Value = Properties.Settings.Default.ctrl3DeadzoneL;
            ctrl3RightDeadzone.Value = Properties.Settings.Default.ctrl3DeadzoneR;

            // Load Controller 4 Configuration
            // Keyboard Type
            ApplyTriggerDeadzones(4);
            xboxControllers[3].configureChatpad(Properties.Settings.Default.ctrl4KeyboardType);
            switch (Properties.Settings.Default.ctrl4KeyboardType)
            {
                case "Q W E RT Y":
                    ctrl4QwertyButton.Checked = true;
                    break;
                case "Q W E R T Z":
                    ctrl4QwertzButton.Checked = true;
                    break;
                case "A Z E R T Y":
                    ctrl4AzertyButton.Checked = true;
                    break;
                default:
                    // Use QWERTY if the configuration file has junk data
                    ctrl4QwertyButton.Checked = true;
                    break;
            }

            // Trigger Type
            xboxControllers[3].configureGamepad(Properties.Settings.Default.ctrl4TriggerAsButton);
            if (Properties.Settings.Default.ctrl4TriggerAsButton)
                ctrl4TriggerTypeBox.Checked = true;
            else
                ctrl4TriggerTypeBox.Checked = false;

            // Mouse Mode
            xboxControllers[3].mouseModeFlag = Properties.Settings.Default.ctrl4MouseMode;
            if (Properties.Settings.Default.ctrl4MouseMode)
                ctrl4MouseModeBox.Checked = true;
            else
                ctrl4MouseModeBox.Checked = false;

            // Deadzones
            ctrl4LeftDeadzone.Value = Properties.Settings.Default.ctrl4DeadzoneL;
            ctrl4RightDeadzone.Value = Properties.Settings.Default.ctrl4DeadzoneR;

            // Register each Controller to its slot (virtual Xbox 360 pad is created on connect)
            xboxControllers[0].registerJoystick(1);
            xboxControllers[1].registerJoystick(2);
            xboxControllers[2].registerJoystick(3);
            xboxControllers[3].registerJoystick(4);

            // Instantiate and Connect to the Receiver
            xboxReceiver = new Receiver(xboxControllers, this);
            xboxReceiver.connectReceiver();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && value)
            {
                // Starting in the background: the first request to show the window is ignored,
                // so the window never appears. The program works from the system tray.
                startHidden = false;

                if (!IsHandleCreated)
                    CreateHandle();

                InitializeApplication();
                base.SetVisibleCore(false);
                return;
            }

            base.SetVisibleCore(value);
        }

        private void Window_Main_Resize(object sender, EventArgs e)
        {
            // Hides the window and minimizes to the System Tray upon Resize
            if (WindowState == FormWindowState.Minimized)
                Hide();
        }

        private void Window_Main_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Save the settings first: nothing that fails below may make them be lost
            SaveSettingsNow();

            try
            {
                // Close the connection notification if it is still visible
                ConnectionPopup.CloseCurrent();

                // Cleanup the Wireless Receiver
                xboxReceiver.killReceiver();
            }
            catch
            {
                // If we have an exception, force the process to close
                System.Environment.Exit(0);
            }
        }

        private void trayIcon_DoubleClick(object sender, EventArgs e)
        {
            // Moves the window to the Taskbar when clicking the System Tray icon
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void exitMenuItem_Click(object sender, EventArgs e)
        {
            // Close the Window
            this.Close();
        }

        private void appLogTextbox_TextChanged(object sender, EventArgs e)
        {
            // Automatically scrolls to the end of the textbox whenever the text changes
            appLogTextbox.SelectionStart = appLogTextbox.Text.Length;
            appLogTextbox.ScrollToCaret();
            appLogTextbox.Refresh();
        }

        private void chatpadTextBox_Enter(object sender, EventArgs e)
        {
            // Removes out pre-populated message in the chatpadTextBox
            chatpadTextBox.TextAlign = HorizontalAlignment.Left;
            chatpadTextBox.Text = "";

            // Removes the event handler so we don't continually remove the text
            chatpadTextBox.Enter -= chatpadTextBox_Enter;
        }

        private void triggerType_CheckChanged(object sender, EventArgs e)
        {
            // Set corresponding controller trigger type based on the check box
            string checkBoxName = ((CheckBox)sender).Name;

            if (checkBoxName.Contains("1"))
            {
                if (((CheckBox)sender).Checked)
                    Properties.Settings.Default.ctrl1TriggerAsButton = true;
               else
                    Properties.Settings.Default.ctrl1TriggerAsButton = false;

                xboxControllers[0].configureGamepad(Properties.Settings.Default.ctrl1TriggerAsButton);
            }
            else if (checkBoxName.Contains("2"))
            {
                if (((CheckBox)sender).Checked)
                    Properties.Settings.Default.ctrl2TriggerAsButton = true;
                else
                    Properties.Settings.Default.ctrl2TriggerAsButton = false;

                xboxControllers[1].configureGamepad(Properties.Settings.Default.ctrl2TriggerAsButton);
            }
            else if (checkBoxName.Contains("3"))
            {
                if (((CheckBox)sender).Checked)
                    Properties.Settings.Default.ctrl3TriggerAsButton = true;
                else
                    Properties.Settings.Default.ctrl3TriggerAsButton = false;

                xboxControllers[2].configureGamepad(Properties.Settings.Default.ctrl3TriggerAsButton);
            }
            else
            {
                if (((CheckBox)sender).Checked)
                    Properties.Settings.Default.ctrl4TriggerAsButton = true;
                else
                    Properties.Settings.Default.ctrl4TriggerAsButton = false;

                xboxControllers[3].configureGamepad(Properties.Settings.Default.ctrl4TriggerAsButton);
            }

            // Keep the option on disk
            QueueSettingsSave();
        }

        private void keyboardType_Selected(object sender, EventArgs e)
        {
            // Set the corresponding controller keyboard type based on the radio buttons
            string radioButtonName = ((RadioButton)sender).Name;

            if (radioButtonName.Contains("1"))
            {
                if (((RadioButton)sender).Checked)
                {
                    Properties.Settings.Default.ctrl1KeyboardType = ((RadioButton)sender).Text;
                    xboxControllers[0].configureChatpad(((RadioButton)sender).Text);
                }
            }
            else if (radioButtonName.Contains("2"))
            {   
                if (((RadioButton)sender).Checked)
                {
                    Properties.Settings.Default.ctrl2KeyboardType = ((RadioButton)sender).Text;
                    xboxControllers[1].configureChatpad(((RadioButton)sender).Text);
                }
            }
            else if (radioButtonName.Contains("3"))
            {
                if (((RadioButton)sender).Checked)
                {
                    Properties.Settings.Default.ctrl3KeyboardType = ((RadioButton)sender).Text;
                    xboxControllers[2].configureChatpad(((RadioButton)sender).Text);
                }
            }
            else
            {
                if (((RadioButton)sender).Checked)
                {
                    Properties.Settings.Default.ctrl4KeyboardType = ((RadioButton)sender).Text;
                    xboxControllers[3].configureChatpad(((RadioButton)sender).Text);
                }
            }

            // Keep the option on disk
            QueueSettingsSave();
        }

        private void deadzoneL_ValueChanged(object sender, EventArgs e)
        {
            // Set the corresponding controllers right deadzone based on the slider
            string trackBarName = ((TrackBar)sender).Name;

            if (trackBarName.Contains("1"))
            {
                // Controller 1
                Properties.Settings.Default.ctrl1DeadzoneL = ctrl1LeftDeadzone.Value;
                xboxControllers[0].deadzoneL = (int)Math.Round(ctrl1LeftDeadzone.Value * 327.67);
                ctrl1LeftDeadzonePercentLabel.Text = ctrl1LeftDeadzone.Value.ToString() + "%";
            }
            else if (trackBarName.Contains("2"))
            {
                // Controller 2
                Properties.Settings.Default.ctrl2DeadzoneL = ctrl2LeftDeadzone.Value;
                xboxControllers[1].deadzoneL = (int)Math.Round(ctrl2LeftDeadzone.Value * 327.67);
                ctrl2LeftDeadzonePercentLabel.Text = ctrl2LeftDeadzone.Value.ToString() + "%";
            }
            else if (trackBarName.Contains("3"))
            {
                // Controller 3
                Properties.Settings.Default.ctrl3DeadzoneL = ctrl3LeftDeadzone.Value;
                xboxControllers[2].deadzoneL = (int)Math.Round(ctrl3LeftDeadzone.Value * 327.67);
                ctrl3LeftDeadzonePercentLabel.Text = ctrl3LeftDeadzone.Value.ToString() + "%";
            }
            else
            {
                // Controller 4
                Properties.Settings.Default.ctrl4DeadzoneL = ctrl4LeftDeadzone.Value;
                xboxControllers[3].deadzoneL = (int)Math.Round(ctrl4LeftDeadzone.Value * 327.67);
                ctrl4LeftDeadzonePercentLabel.Text = ctrl4LeftDeadzone.Value.ToString() + "%";
            }

            // Keep the option on disk
            QueueSettingsSave();
        }

        private void deadzoneR_ValueChanged(object sender, EventArgs e)
        {
            // Set the corresponding controllers right deadzone based on the slider
            string trackBarName = ((TrackBar)sender).Name;

            if (trackBarName.Contains("1"))
            {
                // Controller 1
                Properties.Settings.Default.ctrl1DeadzoneR = ctrl1RightDeadzone.Value;
                xboxControllers[0].deadzoneR = (int)Math.Round(ctrl1RightDeadzone.Value * 327.67);
                ctrl1RightDeadzonePercentLabel.Text = ctrl1RightDeadzone.Value.ToString() + "%";
            }
            else if (trackBarName.Contains("2"))
            {
                // Controller 2
                Properties.Settings.Default.ctrl2DeadzoneR = ctrl2RightDeadzone.Value;
                xboxControllers[1].deadzoneR = (int)Math.Round(ctrl2RightDeadzone.Value * 327.67);
                ctrl2RightDeadzonePercentLabel.Text = ctrl2RightDeadzone.Value.ToString() + "%";
            }
            else if (trackBarName.Contains("3"))
            {
                // Controller 3
                Properties.Settings.Default.ctrl3DeadzoneR = ctrl3RightDeadzone.Value;
                xboxControllers[2].deadzoneR = (int)Math.Round(ctrl3RightDeadzone.Value * 327.67);
                ctrl3RightDeadzonePercentLabel.Text = ctrl3RightDeadzone.Value.ToString() + "%";
            }
            else
            {
                // Controller 4
                Properties.Settings.Default.ctrl4DeadzoneR = ctrl4RightDeadzone.Value;
                xboxControllers[3].deadzoneR = (int)Math.Round(ctrl4RightDeadzone.Value * 327.67);
                ctrl4RightDeadzonePercentLabel.Text = ctrl4RightDeadzone.Value.ToString() + "%";
            }            

            // Keep the option on disk
            QueueSettingsSave();
        }

        public void controllerConnected(int ctrl)
        {
            ShowConnectionNotification(ctrl, true);
            RefreshGuideMenu();

            switch (ctrl)
            {
                case 1:
                    ctrl1Group.Enabled = true;
                    break;
                case 2:
                    ctrl2Group.Enabled = true;
                    break;
                case 3:
                    ctrl3Group.Enabled = true;
                    break;
                case 4:
                    ctrl4Group.Enabled = true;
                    break;
                default:
                    break;
            }
        }

        public void controllerDisconnected(int ctrl)
        {
            ShowConnectionNotification(ctrl, false);
            controllerBattery[ctrl] = -1;
            controllerChatpadState[ctrl] = false;
            RefreshGuideMenu();

            switch (ctrl)
            {
                case 1:
                    ctrl1Group.Enabled = false;
                    break;
                case 2:
                    ctrl2Group.Enabled = false;
                    break;
                case 3:
                    ctrl3Group.Enabled = false;
                    break;
                case 4:
                    ctrl4Group.Enabled = false;
                    break;
                default:
                    break;
            }
        }

        public void mouseModeUpdate(int ctrl, bool modeStatus)
        {
            switch (ctrl)
            {
                case 1:
                    ctrl1MouseModeBox.Checked = modeStatus;
                    Properties.Settings.Default.ctrl1MouseMode = modeStatus;
                    break;
                case 2:
                    ctrl2MouseModeBox.Checked = modeStatus;
                    Properties.Settings.Default.ctrl2MouseMode = modeStatus;
                    break;
                case 3:
                    ctrl3MouseModeBox.Checked = modeStatus;
                    Properties.Settings.Default.ctrl3MouseMode = modeStatus;
                    break;
                case 4:
                    ctrl4MouseModeBox.Checked = modeStatus;
                    Properties.Settings.Default.ctrl4MouseMode = modeStatus;
                    break;
                default:
                    break;
            }            

            // Keep the option on disk
            QueueSettingsSave();
        }

        public void logMessage(string message)
        {
            string currentTime;
            currentTime = DateTime.Now.ToString("G");

            // Pre-pend the Text Box text with timestamp and new message
            appLogTextbox.Text = "[" + currentTime + "] - " + message + "\r\n" + appLogTextbox.Text;

            // Scroll to Top of Textbox
            appLogTextbox.Select(0, 0);
            appLogTextbox.ScrollToCaret();
        }
    }
}
