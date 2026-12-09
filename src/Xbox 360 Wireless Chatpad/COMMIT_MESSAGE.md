Add Xbox 360-style Guide menu, controller tester, battery indicator and notification improvements

Guide Menu

Hold the Guide button for 1 second to open the Guide menu. A short tap still opens Xbox Game Bar.

The controller vibrates briefly when the menu opens.

Opening and closing animations recreate the Xbox 360 Guide, timed from a reference video: the screen dims, a white panel grows from a translucent strip, the title, clock and controller slots appear, and the options fade in. On close the menu grows slightly and fades out.

The menu has side tabs with three categories, switched with the D-Pad (left/right) or LB/RB:

Controller: Controller tester, Turn off controller, Disable controller, Settings.

System: Shut down, Restart, Sleep, Lock.

Settings: Language, Controller settings (opens the program window).

Navigation: D-Pad up/down, A to select, B or Guide to close.

While the menu is open, controller and Chatpad input is not sent to games or to Windows. Keys held when the menu opens are released.

Guide menu sounds (open, close, change option, select, back) are embedded in the executable.

Controller Tester

New view inside the Guide menu that draws an Xbox 360 controller and an Xbox 360 Chatpad.

Shows buttons, D-Pad, stick clicks, stick movement and trigger pressure in real time.

Shows the Chatpad keys as they are pressed. Pressing Green, Orange or Shift changes the key legends to the assigned characters, following the keyboard layout selected for the controller.

If no Chatpad has been detected, it is drawn faded.

Hold B for 1 second to return to the menu, because B is one of the buttons that can be tested.

The tester now draws from two template images embedded in the executable: the original Xbox 360 controller (without callout lines or numbers) and the Chatpad seen from the front. Presses are drawn on top of the images. If an image is missing, the previous vector drawing is used.

Chatpad numeric row

Green + 1...0 now sends F1...F10. Orange + 1...0 sends Insert, Home, Page Up, Delete, End, Page Down, Print Screen, Pause/Break, F11, F12. Print Screen and Pause are sent as real key presses because SendKeys cannot send them.

Language

New Language option to switch the Guide menu and the notifications between Spanish and English.

The choice is saved in the user settings (guideLanguage).

Battery Indicator

The connection and mode notifications show the controller battery level.

The Guide menu shows the four controller slots (P1-P4) next to the clock: a connected controller shows its battery level, a free slot shows the Xbox logo.

The System Tray icon tooltip lists the battery of each connected controller.

Every battery value is written to battery-log.csv next to the program, with its raw value, to check the interpretation.

Notifications

Connection and disconnection notifications were redrawn with an animation timed from a reference video of the console notification. All graphics are drawn by the program.

New PC mode / Game mode notification when a controller switches mode, with a softer sound (optional mode.wav).

New tray menu options to enable or disable notifications, mode notifications and notification sounds.

README

Documented the Guide button behavior, the Guide menu, the controller tester, the language option and the vibration feedback.

Corrected the mode-switch shortcut: Back + Start (held for 1.5 seconds), changed in the previous commit.
