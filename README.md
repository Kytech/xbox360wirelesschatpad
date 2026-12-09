# Xbox 360 Wireless Chatpad — ViGEm Edition

Use your Xbox 360 wireless controller and Chatpad on Windows 10/11.

This application allows you to use the original Xbox 360 Wireless Chatpad as a keyboard while keeping full Xbox 360 controller functionality for games and emulators.

> [!NOTE]
> This is a modified version of [Kytech/xbox360wirelesschatpad](https://github.com/Kytech/xbox360wirelesschatpad), based on the work of its original authors and contributors.

## Main Features

- ⌨️ **Chatpad Support:** Use the Chatpad as a regular Windows keyboard.
- 🎮 **Controller Support:** Play games and use emulators with a virtual Xbox 360 controller (XInput).
- 🔊 **Rumble Support:** Controller vibration in compatible games.
- 🔌 **Receiver Compatibility:** Supports official Xbox 360 wireless receivers and original console receivers adapted for PC.
- 🖱️ **Mouse Mode:** Control the Windows desktop using the controller.
- ⚡ **Smooth Mouse Movement:** Improved cursor movement and scrolling.
- ⌨️ **Keyboard Shortcuts:** Use controller buttons for Ctrl, Alt, Tab, Enter and other common commands.
- 🔁 **Auto-Repeat:** Automatically repeats supported keys while holding them.
- ⚙️ **Custom Settings:** Configure keyboard layout, analog deadzones and trigger behavior.
- 📋 **Guide Menu:** Hold the Guide button for 1 second to open an Xbox 360–style menu with categories, a controller/Chatpad tester, power options, language selection, animation, sounds and vibration feedback.
- 🔋 **Battery Indicator:** Battery level of each controller in the connection notifications, the Guide menu and the system tray tooltip.
- 🌙 **Background Start:** Run the program minimized in the system tray, without showing the window.
- 🔔 **Notifications:** Animated connection / disconnection and PC mode / Game mode notifications, with sounds.
- 🎨 **Customizable:** Replace the built-in sounds and the Guide button image with your own files.

---

## Table of Contents

1. [Requirements](#1-requirements)
2. [Installation](#2-installation)
3. [Everyday Use](#3-everyday-use)
4. [Controller Commands](#4-controller-commands)
5. [Keyboard Shortcuts](#5-keyboard-shortcuts)
6. [Chatpad Special Keys](#6-chatpad-special-keys)
7. [Auto-Repeat](#7-auto-repeat)
8. [Controller Settings](#8-controller-settings)
9. [Customizing Sounds and Images](#9-customizing-sounds-and-images)
10. [Using Other Programs and Compatibility](#10-using-other-programs-and-compatibility)
11. [Troubleshooting](#11-troubleshooting)
12. [Restore the Original Receiver Driver](#12-restore-the-original-receiver-driver)
13. [Credits and License](#13-credits-and-license)

---

## 1. Requirements

| Component | Description |
|---|---|
| Windows 10 / 11 | Required operating system |
| Xbox 360 Wireless Receiver | Official receiver or console receiver adapted for PC |
| Xbox 360 Wireless Controller | Required |
| Xbox 360 Wireless Chatpad | Optional, for keyboard functionality |
| ViGEmBus | Creates the virtual Xbox 360 controller |
| Zadig | Configures the receiver driver |

---

## 2. Installation

You only need to complete these steps once.

### Step 1 — Download

1. Go to [Releases](../../releases).
2. Download the latest ZIP package.
3. Extract all files into a permanent folder, for example:

   `C:\Programs\Xbox360Chatpad`

Keep all files together. Do not move the executable separately.

### Step 2 — Install ViGEmBus

1. Download the installer from [ViGEmBus Releases](https://github.com/ViGEm/ViGEmBus/releases).
2. Run `ViGEmBus_Setup_...exe`.
3. Follow the installation instructions.
4. Restart Windows if requested.

### Step 3 — Configure the Wireless Receiver

1. Connect the wireless receiver.
2. Download and open [Zadig](https://zadig.akeo.ie/) as Administrator.
3. Open **Options → List All Devices**.
4. Select your Xbox 360 Wireless Receiver.
5. Verify its USB ID:
   - `045E:02A9`
   - `045E:0719`
6. Select **libusb-win32** as the driver.
7. Click **Replace Driver**.

> [!CAUTION]
> Select only the Xbox 360 Wireless Receiver. Installing the wrong driver may affect other devices.
>
> Do not select WinUSB or libusbK.
>
> If the receiver already uses `libusb0`, do not replace the driver again.

### Step 4 — Connect Your Controller

1. Open `Xbox 360 Wireless Chatpad.exe`.
2. Check that the log displays:

   `Xbox 360 Wireless Receiver Connected`

3. Hold the Xbox Guide button until you see:

   `Controller 1 Connected`

<p align="center">
  <img src="https://github.com/user-attachments/assets/9c11def1-0074-4083-a7e9-fcd6ca67b74f" alt="Controller 1 connected notification" width="360">
</p>

4. Test the Chatpad using the **Test Chatpad Here** box.


**Installation complete!** You can now use your controller and Chatpad.

---

## 3. Everyday Use

After installation, simply:

1. Connect the wireless receiver.
2. Open the application.
3. Press the Guide button to connect your controller.
4. Start playing or using the Chatpad.

**Keep the application running while using the controller.**

When minimized, the application moves to the Windows system tray, next to the clock. Right-click its icon to close it completely.



### Controller Modes

| Mode | Function |
|---|---|
| Game Mode | Controller works as a standard Xbox 360 controller in games and emulators. |
| Mouse Mode | Controller controls the Windows desktop instead of sending gameplay input. |
| Chatpad | Works as a keyboard in both modes. |

Every time the mode changes, a [notification](#notifications-and-battery) tells you which mode is now active.

The Guide button behaves differently depending on how long you press it:

| Press | Action |
|---|---|
| Short tap | Opens Xbox Game Bar |
| Hold for 1 second | Opens the Guide menu (the controller vibrates briefly) |

### Guide Menu

Hold the **Guide** button for 1 second. The screen dims, the panel opens with an Xbox 360–style animation and the controller gives a short vibration. While the menu is open, nothing is sent to games or to the desktop — this includes the Chatpad keys.

<table align="center">
  <tr>
    <td align="center" width="33%"><img src="https://github.com/user-attachments/assets/62930c26-92ee-4d94-b508-93d34e0eb100" alt="Guide menu - Controller category" width="280"><br><sub><b>Controller</b></sub></td>
    <td align="center" width="33%"><img src="https://github.com/user-attachments/assets/bf91fccb-c863-480f-a3a5-02da95240cfe" alt="Guide menu - System category" width="280"><br><sub><b>System</b></sub></td>
    <td align="center" width="33%"><img src="https://github.com/user-attachments/assets/4727d5ce-e580-45a8-8117-949491d9bfac" alt="Guide menu - Settings category" width="280"><br><sub><b>Settings</b></sub></td>
  </tr>
</table>

**Categories and options**

| Category | Options |
|---|---|
| Controller | Controller tester · Turn off controller · Disable controller (closes the program) · Settings (opens the program window) |
| System | Shut down · Restart · Sleep · Lock |
| Settings | Language (Spanish / English) · Controller settings (opens the program window) |

| Control | Action |
|---|---|
| D-Pad ↑ / ↓ | Move between options |
| D-Pad ← / → or LB / RB | Change category (shown on the side tabs) |
| A | Select |
| B or Guide | Close the menu |

**Controller tester**

Shows the original Xbox 360 controller (top) and the Xbox 360 Chatpad seen from the front (bottom), both drawn from template images (`Resources\controller-template.png` and `Resources\chatpad-template.png`, embedded in the executable), and lights up everything you press: buttons, D-Pad, stick clicks, stick movement and how far each trigger is pressed. If a Chatpad is attached, its keys light up too, and pressing **Green**, **Orange** or **Shift** changes the key legends to the characters assigned to them (following the keyboard layout selected for that controller). If no Chatpad has been detected, it is drawn faded.

<p align="center">
  <img src="https://github.com/user-attachments/assets/51e71e8c-e37b-4be0-8b52-fd2654ba4e15" alt="Controller tester with Xbox 360 controller and Chatpad" width="520">
</p>

Because B is one of the buttons you can test, **hold B for 1 second** to go back to the menu.

**Language**

Select **Language** and press A to switch between Spanish and English. The choice is saved and applies to the menu and to the connection and mode notifications.

The top-right corner shows the clock and the four controller slots (P1–P4): a connected controller shows its battery level and a free slot shows the Xbox logo.

The menu uses its own sounds (open, close, change option, select, back), embedded in the executable.

### Starting in the Background

Start the program with the `/minimized` argument, or enable **Start in background** in the tray menu. The window is not shown at startup and the program runs from the system tray.

### Notifications and Battery

- An animated notification appears when a controller connects or disconnects (with the player's ring quadrant, a title and a status line) and when the controller switches between PC mode and Game mode.

<table align="center">
  <tr>
    <td align="center" width="50%"><img src="https://github.com/user-attachments/assets/6f6408a0-cb46-4fad-863c-29b1b0288e84" alt="PC mode notification" width="340"><br><sub><b>PC mode</b> (Mouse Mode on)</sub></td>
    <td align="center" width="50%"><img src="https://github.com/user-attachments/assets/6a8572cf-4335-4b98-9b21-3dfb9d5b3216" alt="Game mode notification" width="340"><br><sub><b>Game mode</b> (Mouse Mode off)</sub></td>
  </tr>
  <tr>
    <td align="center" width="50%"><img src="https://github.com/user-attachments/assets/107876a9-389b-4dae-81dc-f85f57f0b8e0" alt="Controller 1 connected notification" width="340"><br><sub><b>Controller 1</b> connected</sub></td>
    <td align="center" width="50%"><img src="https://github.com/user-attachments/assets/d2410963-1ac9-481b-9269-82a759d9b4e1" alt="Controller 2 connected notification" width="340"><br><sub><b>Controller 2</b> connected</sub></td>
  </tr>
  <tr>
     <td align="center" width="50%"><img src="https://github.com/user-attachments/assets/16b9e0e8-843c-42d7-8f34-42e19de3118d" alt="Controller 1 dissconected notification" width="340"><br><sub><b>Controller 1</b> dissconected</sub></td>
  </tr>
</table>

- The controller battery level is shown in the notifications, in the Guide menu (slots P1–P4) and in the tray icon tooltip.
- In the tray menu you can enable or disable connection notifications, PC / Game mode notifications and sound. It also has test items for both types of notification.
- Every battery value is written to `battery-log.csv` next to the program, for calibration.

> [!NOTE]
> The battery level sensor still needs calibration (work in progress), so the displayed level may not always match the real charge.

---

## 4. Controller Commands

The following commands are available in Mouse Mode.

### Mouse and Navigation

| Button | Function |
|---|---|
| Left Stick | Move mouse cursor |
| Right Stick ↑ / ↓ | Scroll up / down |
| LT (Hold) | Increase cursor and scrolling speed |
| A / LS Click | Left mouse click |
| B | Right mouse click |
| D-Pad | Arrow keys |
| RS Click | Tab |

### Keyboard and Windows Shortcuts

| Button | Function |
|---|---|
| X | Backspace (Auto-Repeat) |
| Y | Escape |
| Start | Enter |
| LB (Hold) | Ctrl |
| RB (Hold) | Alt |
| RT | Alt + Tab |
| Guide (tap) | Xbox Game Bar |

### Special Controller Commands

| Combination | Action | Hold Time |
|---|---|---|
| Guide | Connect controller | Until connected |
| Guide (hold) | Open the Guide menu | 1 second |
| Back + Start | Toggle Mouse (PC) / Game Mode | 1.5 seconds |
| LT + RT + Back | Power off controller | 3 seconds |

**Mouse Mode indicators:**
- Green flashing: Mouse Mode enabled.
- Orange flashing: Mouse Mode disabled.
- Short vibration and a "PC mode" / "Game mode" notification whenever the mode changes.
- Start sends Enter when released, but not when it was part of the Back + Start combo.

---

## 5. Keyboard Shortcuts

LB and RB can act as keyboard modifier keys while Mouse Mode is active.

### LB — Ctrl (Hold)

| Combination | Action |
|---|---|
| LB + C | Copy |
| LB + V | Paste |
| LB + X | Cut |
| LB + Z | Undo |
| LB + Y | Redo |
| LB + A | Select All |
| LB + S | Save |
| LB + P | Print |
| LB + F | Find |
| LB + T | New Tab |
| LB + W | Close Tab |
| LB + Shift + T | Reopen Closed Tab |

### RB — Alt (Hold)

| Combination | Action |
|---|---|
| RB + Tab | Switch between windows |
| RB + Orange + 4 | Close Window (Alt + F4) |
| RB + Space | Open Window Menu (Alt + Space) |
| RB + Arrow Keys | Navigate menus |
| RB + Enter | Alt + Enter |

---

## 6. Chatpad Special Keys

The Green and Orange modifier keys provide additional functions on the numeric row.

### 🟢 Green Modifier

| Combination | Function |
|---|---|
| Green + 1 | F1 |
| Green + 2 | F2 |
| Green + 3 | F3 |
| Green + 4 | F4 |
| Green + 5 | F5 |
| Green + 6 | F6 |
| Green + 7 | F7 |
| Green + 8 | F8 |
| Green + 9 | F9 |
| Green + 0 | F10 |

### 🟠 Orange Modifier

| Combination | Function |
|---|---|
| Orange + 1 | Insert |
| Orange + 2 | Home |
| Orange + 3 | Page Up |
| Orange + 4 | Delete |
| Orange + 5 | End |
| Orange + 6 | Page Down |
| Orange + 7 | Print Screen |
| Orange + 8 | Pause / Break |
| Orange + 9 | F11 |
| Orange + 0 | F12 |

### Other Chatpad Commands

| Combination | Function |
|---|---|
| Shift + Letter | Capital letters |
| Orange + Shift | Toggle Caps Lock |
| Green / Orange + Letter | Additional symbols and accented characters |
| Orange + N | ñ (QWERTY layout) |
| Orange + Green | Alt + Tab |
| Messenger | Open Windows Start Menu |

The Chatpad LEDs indicate the status of Green, Orange, Messenger and Caps Lock.

---

## 7. Auto-Repeat

The following keys automatically repeat while held:

| Input | Repeated Function |
|---|---|
| Chatpad Space | Space |
| Chatpad Backspace | Backspace |
| Chatpad Left / Right | Arrow keys |
| D-Pad | Directional arrow keys |
| Controller X | Backspace / Delete command |

Useful for continuous navigation and text editing.

---

## 8. Controller Settings

Settings are saved automatically for future sessions.

| Setting | Description |
|---|---|
| Mouse Mode | Enable or disable desktop control. |
| Triggers as Buttons | Converts triggers into digital buttons. Disable for analog trigger support in games. |
| Analog Deadzones | Adjust stick deadzones (18% default). Set to 0% if the game handles deadzones itself. |
| Keyboard Type | Select QWERTY, QWERTZ or AZERTY. |

---

## 9. Customizing Sounds and Images

The `Resources` folder must stay next to the `.exe`. To change a sound or an image, replace the file with another one that has **exactly the same name** and restart the program. If a file is missing or damaged, the program uses the one embedded in the executable.

| File | Description |
|---|---|
| `guide-button.png` | Guide button image shown in the notification (square PNG, with transparency) |
| `connect.wav` | Sound played when a controller connects |
| `disconnect.wav` | Sound played when a controller disconnects |
| `mode.wav` | Alert for the PC mode / Game mode change |
| `guide_open.wav` | Open the Guide menu |
| `guide_close.wav` | Close the Guide menu |
| `guide_select.wav` | Select an option |
| `guide_change.wav` | Move the selection |
| `guide_back.wav` | Go back |
| `controller-template.png` | Controller image used by the tester (if you change it, adjust the coordinates in `GuideMenuForm.cs`) |
| `chatpad-template.png` | Chatpad image used by the tester (same note as above) |

> [!IMPORTANT]
> The `.wav` files must be 16-bit PCM (standard `.wav`).

The sounds and the logo included with the program were created for this project and do not come from any third-party product.

---

## 10. Using Other Programs and Compatibility

The virtual Xbox 360 controller is compatible with other XInput applications, including:

- JoyXoff
- Game launchers
- Emulators
- Other controller-mapping software

> [!IMPORTANT]
> When using external controller-mapping software, the virtual controller is available to that application in Game Mode. However, built-in desktop shortcuts are disabled. Mouse Mode controls and external mappings cannot be used simultaneously.

### Xbox Game Bar and the central Xbox (Guide) button

- A **short tap** on the Guide button is forwarded to Windows through the virtual Xbox 360 controller, so Xbox Game Bar can open exactly as it does with a normal controller. This also works in mouse mode.
- **Holding** the Guide button for 1 second opens this program's Guide menu instead, and the tap is not sent.
- Windows only opens Game Bar if it is configured to do so: turn on **"Open Xbox Game Bar using this button on a controller"** in *Settings > Gaming > Xbox Game Bar*. Without that option the tap reaches Windows, but nothing opens.
- While the Guide menu is open, nothing is sent to games or to the desktop.

### Other controllers

- This program only handles the **Xbox 360 Wireless Controller / Chatpad** through the Xbox 360 wireless receiver. Other controllers (USB, Bluetooth or other receivers) are not touched and keep using their own drivers.
- Each connected wireless controller appears to Windows as a **virtual Xbox 360 controller** (XInput, via ViGEmBus), so games, emulators, Game Bar and tools such as JoyXoff treat it like any other Xbox 360 controller.
- XInput supports a maximum of **four controllers in total**. The virtual controllers of this program share those four slots with any other XInput controller connected to the PC.
- The Guide button only opens this program's menu for controllers connected through this program. Other controllers keep their normal Guide / Xbox button behavior.

---

## 11. Troubleshooting

| Problem | Solution |
|---|---|
| Wireless Receiver Not Found | Check the receiver driver in Zadig. It must use libusb-win32. |
| ViGEmBus Not Installed | Install ViGEmBus and restart Windows. |
| Controller Does Not Connect | Check the receiver and hold Guide. |
| Controller Not Detected in Games | Make sure the application is running and the controller is connected. |
| Cursor Moves Instead of Controlling Games | Disable Mouse Mode by holding Back + Start for 1.5 seconds. |
| Triggers Are Not Analog | Disable Triggers as Buttons in settings. |
| No Rumble | Check the game's or emulator's vibration settings. |
| Battery Level Looks Wrong | The battery sensor is still being calibrated (work in progress). |
| Keyboard Shortcuts Do Not Work | Make sure Mouse Mode is enabled and the modifier button is held. |

---

## 12. Restore the Original Receiver Driver

To return the receiver to its normal Windows functionality:

1. Open **Device Manager**.
2. Find the Xbox 360 Wireless Receiver.
3. Right-click and select **Uninstall device**.
4. Select **Delete the driver software for this device**, if available.
5. Disconnect and reconnect the receiver.

Windows should reinstall its original driver.

> [!NOTE]
> The controller will work normally again, but the Chatpad will no longer be accessible through this application.

---

## 13. Credits and License

Based on the work of:

- Ryan
- Brandon
- SkyAG / ksbarnes
- Kytech

Libraries and dependencies:

- [ViGEmBus](https://github.com/ViGEm/ViGEmBus) by Nefarius.
- [LibUsbDotNet](https://github.com/LibUsbDotNet/LibUsbDotNet).
- [libusb-win32](https://sourceforge.net/projects/libusb-win32/).

See [LICENSE](LICENSE) for licensing information.

Provided **AS IS**, without warranty of any kind. Use at your own risk.

This project is not affiliated with, endorsed by or sponsored by Microsoft or Xbox.

