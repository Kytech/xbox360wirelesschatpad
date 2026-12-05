#Xbox 360 Wireless Chatpad — ViGEm Edition

Use your Xbox 360 wireless controller with its Chatpad on a Windows PC, through an Xbox 360 wireless receiver plugged into USB.

⌨️ The Chatpad works as a keyboard in any program.
🎮 The controller works as a regular Xbox 360 controller in games and emulators, with rumble and the Guide button, which opens the Xbox Game Bar.
🔌 Compatible with other programs such as JoyXoff, because Windows sees a standard Xbox 360 controller. Some commands are lost in that case.
🖱️ Mouse mode to control Windows with the controller.

[!NOTE] This is a modified version of Kytech/xbox360wirelesschatpad. The base of the project is the work of its original authors (see Credits).

Table of contents
Quick summary
What you need
Installation
Everyday use
Using it with other programs (JoyXoff, etc.)
Settings for each controller
Special commands
Mouse mode controls
Chatpad
Common problems
Going back to normal
Credits and license
Quick summary
Download the program.
Install ViGEmBus.
Change the receiver's driver with Zadig.
Open the program and hold the Guide button on the controller.

You do steps 1 to 3 only once. After that, you just open the program and press Guide.

What you need
What	Details
A PC with Windows 10 or 11	It already includes what is needed to run the program
Xbox 360 wireless receiver	Plugged into USB
Xbox 360 wireless controller	With its Chatpad if you want to use the keyboard
Xbox 360 Wireless Chatpad	The program. Download it from Releases
ViGEmBus	Creates the virtual controller. Download
Zadig	Changes the receiver's driver. Download
Step-by-step installation
Step 1: download the program
Go to Releases and download the compressed file of the latest version.
Extract it to a permanent folder, for example C:\Programs\Xbox360Chatpad.
Keep the whole folder. The .exe needs the files next to it, so don't move it on its own.

[!TIP] If Windows shows "Windows protected your PC" when you open it, click More info and then Run anyway.

Step 2: install ViGEmBus
Go to the ViGEmBus releases page and download the ViGEmBus_Setup_...exe installer.
Open it and follow the wizard.
Restart your PC if asked.

[!NOTE] ViGEmBus no longer receives updates, but it still works on Windows 10 and 11.

Step 3: change the receiver's driver with Zadig

This step lets the program read the receiver. You only do it once.

Plug the receiver into USB.
Open Zadig as administrator (right-click → Run as administrator).
In the Options menu, enable List All Devices.
In the top list, choose the receiver. It must show the ID 045E 02A9 (or 045E 0719). It is usually named Xbox 360 Controller for Windows.
In the box on the right, choose libusb-win32.
Click Replace Driver and wait for it to finish.

[!IMPORTANT]

Choose only the Xbox receiver. If you pick another device, that device will stop working.
Do not use WinUSB or libusbK. The program does not work with them.
If Zadig already shows libusb0 as the current driver, do not click Replace Driver again.

After this step, Windows no longer sees the receiver as a regular controller. This is expected: from now on the controller works through the program.

Step 4: first connection
With the receiver plugged in, open Xbox 360 Wireless Chatpad.exe.
The log in the window should show "Xbox 360 Wireless Receiver Connected".
Hold the Guide button on the controller until "Controller 1 Connected" appears.
Test the Chatpad by typing in the "Test Chatpad Here" box.
Test the controller: press Win+R, type joy.cpl and open the properties of the Xbox 360 controller.
Everyday use
Plug in the receiver and open the program.
Hold the Guide button on the controller.
Play or work. The program must stay open.

When you minimize it, it goes to the system tray, next to the clock. To close it completely, do it from that icon.

Playing

With mouse mode off, the controller behaves like a regular Xbox 360 controller:

Games and emulators recognize it.
Rumble works on its own when the game asks for it. Some emulators don't send it; if it doesn't vibrate, check the emulator's rumble settings.
The Guide button opens the Xbox Game Bar.
Programs like JoyXoff see it as an ordinary Xbox 360 controller.

[!TIP] If the controller moves the cursor instead of controlling the game, it is in mouse mode. Hold LB + RB + Back for 1.5 seconds to turn it off.

Using it with other programs (JoyXoff, etc.)

Since Windows sees a standard Xbox 360 controller, other programs that read controllers can use it: JoyXoff, game launchers, emulators and similar tools.

[!WARNING] The trade-off is that some of this program's own commands are lost when you combine it with another program. The program's desktop shortcuts and another program's mapping cannot control the same controller at the same time.

Mode	What this program does	What other programs receive
Game mode (Mouse Mode off)	Sends the whole controller to the virtual Xbox 360. Its desktop shortcuts are off, including RT = Alt+Tab	The full controller
Mouse mode (on)	Controls the desktop with its own shortcuts. The virtual controller stays idle	Nothing, except the Guide button
Chatpad (either mode)	Works as a keyboard	Not affected

The special commands (turn mouse mode on/off and power off the controller) work in both modes. In game mode, the buttons you hold for them also reach the game.

[!IMPORTANT] Recommended: use it on its own. The best experience is to use the program independently:

Mouse mode for the desktop, with the built-in shortcuts (Ctrl, Alt, Backspace, Escape, Tab, Enter, Alt+Tab and arrow keys).
Chatpad as the keyboard.
Game mode for games and emulators.

Use another program like JoyXoff only when you need its own mapping, and keep in mind that the mouse mode controls will not be available while you do.

Settings for each controller
Setting	What it does
Mouse Mode	Turns mouse mode on or off
Triggers as Buttons	Sends the triggers as all-or-nothing buttons. Untick it if the game needs analog triggers, such as in racing or shooting games
Analog Deadzones	Deadzone of each stick (18% by default). If the game already applies its own, set it to 0
Keyboard Type	Chatpad layout: QWERTY, QWERTZ or AZERTY

Your settings are saved for next time.

Special commands
Action	How
Connect the controller	Hold Guide
Turn mouse mode on or off	Hold LB + RB + Back for 1.5 s. The Chatpad flashes green when turned on and orange when turned off
Power off the controller (the program stays open)	Hold LT + RT + Back for 3 s. To reconnect, press Guide
Mouse mode controls

Use it to control Windows without a keyboard or mouse. While it is active, the controller does not act in games.

Control	Action
Left stick	Move the cursor
LT pressed	Cursor at double speed and faster scrolling
Right stick (up/down)	Scroll the page up and down
A or left stick click	Left click (can be held)
B	Right click (can be held)
X	Backspace, with repeat
Y	Escape
LB / RB	Ctrl / Alt while held
Right stick click	Tab
Start	Enter
RT	Alt+Tab to switch windows. While held, Alt stays pressed
D-pad	Arrow keys
Guide	Xbox Guide button (opens the Game Bar)
Chatpad
Key	Effect
Shift	Capital letters
Orange + Shift	Turns Caps Lock on or off (its LED lights up)
Green + 1…0	Home, End, Page Up, Page Down, Insert, Delete, Scroll Lock, Break, F11, F12
Orange + 1…0	F1 … F10
Green / Orange + letter	Symbols and accented letters depending on the layout (for example, Orange + N = ñ on QWERTY)
Orange + Green	Alt+Tab
Messenger	Opens the Start menu

The Chatpad LEDs follow the state of Green, Orange, Messenger and Caps Lock.

Common problems
<details> <summary><b>Click to expand the troubleshooting table</b></summary>
What happens	What to do
"Wireless Receiver Not Found" appears	The receiver still uses the Windows driver. Repeat step 3 with Zadig
A warning says ViGEmBus is not installed or not running	Repeat step 2 and restart your PC
The controller doesn't connect	Hold Guide longer and check that the program is open
The controller doesn't show up in joy.cpl	Check that the controller connected and the program didn't close
In a game, the triggers are not analog	Untick "Triggers as Buttons"
The controller moves the cursor and doesn't control the game	It is in mouse mode: hold LB + RB + Back for 1.5 s
No rumble in an emulator	Check the emulator's rumble settings
</details>
Going back to normal

If you stop using the program and want the receiver to work with Windows again:

Open Device Manager.
Find the receiver, right-click it and choose Uninstall device.
Tick Delete the driver software for this device and confirm.
Unplug the receiver and plug it back in.

The controller will work as before with Windows, but the Chatpad will stop being read.

Credits and license

Based on the work of Ryan, Brandon, SkyAG / ksbarnes and Kytech. Uses ViGEmBus by Nefarius, LibUsbDotNet and libusb-win32.

<!-- TODO: add the author and link of the "Productivity Mode" variant this version is built on -->

See license.md. Free and open-source software, provided "as is" and used at your own risk. Not affiliated with Microsoft or Xbox.
