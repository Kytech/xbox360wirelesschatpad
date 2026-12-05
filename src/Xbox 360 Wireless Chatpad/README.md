# Xbox 360 Wireless Chatpad — ViGEm Edition

**[Español](#español) · [English](#english)**

---

<a name="español"></a>
# 🇪🇸 Español

## Descripción

Aplicación de escritorio para Windows que permite usar **mandos inalámbricos de Xbox 360 con el Chatpad original** a través de un receptor inalámbrico de Xbox 360 conectado por USB.

- El **Chatpad** funciona como un teclado en cualquier aplicación de Windows.
- El **mando** se presenta a Windows como un **mando Xbox 360 virtual (XInput nativo)** mediante ViGEmBus. Funciona con juegos, emuladores y herramientas como JoyXoff, con **vibración** y con el **botón Guía** (abre la Xbox Game Bar).
- Incluye un **modo ratón** para controlar el escritorio con el mando.

> ### ⚠️ Esto es una modificación de un proyecto existente
> Este repositorio es una **versión modificada** de [`Kytech/xbox360wirelesschatpad`](https://github.com/Kytech/xbox360wirelesschatpad) (antes en `code.google.com/p/xbox360wirelesschatpad`). **Casi todo el trabajo difícil —la ingeniería inversa del protocolo del Chatpad y del receptor, y la aplicación base— es de los autores originales** (ver [Créditos](#créditos)).
>
> **Qué cambia respecto al original:**
> - La salida del mando pasa de **vJoy** a **ViGEmBus** (mando Xbox 360 virtual, XInput nativo). Ya no se necesita vJoy.
> - **Vibración** (force feedback) reenviada al mando físico. El original no la soportaba.
> - **Botón Guía** disponible para Windows (Xbox Game Bar).
> - Corrección de la detección del receptor cuando libusb lo lista por dos caminos (WinUSB y libusb-win32), caso del receptor `045E:02A9`.
> - Mensajes de error de conexión más detallados.
> - Modo ratón con atajos de productividad (ver la guía de uso).

## Funcionalidades

- Hasta **4 mandos** inalámbricos por receptor (solo se ha probado con uno).
- **Mando Xbox 360 virtual** por cada mando físico, creado al conectar y retirado al desconectar.
- **Vibración** de los dos motores.
- **Botón Guía** transmitido a Windows.
- **Chatpad como teclado**: distribuciones QWERTY, QWERTZ y AZERTY, Shift, Bloq Mayús, capas Verde y Naranja, y LEDs del Chatpad.
- **Modo ratón** con cursor, clics, desplazamiento, flechas y atajos de teclado.
- **Zonas muertas** ajustables por stick y por mando.
- Opción **«Triggers as Buttons»** (gatillos digitales en lugar de analógicos).
- Los ajustes se recuerdan entre sesiones.
- Se minimiza a la bandeja del sistema.

## Requisitos

- Windows 10 u 11.
- Un **receptor inalámbrico de Xbox 360** (probado con VID `045E` / PID `02A9`; la app también acepta `0719` y `0291`).
- Un mando inalámbrico de Xbox 360 y, opcionalmente, su Chatpad.
- [**ViGEmBus**](https://github.com/nefarius/ViGEmBus/releases) (driver del mando virtual).
- Un driver **libusb-win32** instalado sobre el receptor.
- Para compilar: Visual Studio con .NET Framework 4.x, plataforma **x86**, y el paquete NuGet `Nefarius.ViGEm.Client` (1.21.x).

## Instalación (tutorial)

### 1. Instalar ViGEmBus
1. Descarga el instalador desde la página oficial de releases: <https://github.com/nefarius/ViGEmBus/releases>.
2. Ejecútalo y reinicia el equipo si lo pide.

> ViGEmBus es un proyecto retirado: ya no recibe versiones nuevas, pero sigue funcionando en Windows 10/11.

### 2. Instalar el driver libusb-win32 en el receptor
Con el receptor conectado:

**Opción A — Zadig (recomendada)**
1. Descarga [Zadig](https://zadig.akeo.ie) y ejecútalo como administrador.
2. Activa **Options → List All Devices**.
3. Elige el receptor (USB ID `045E 02A9`, o `045E 0719`). Suele llamarse «Xbox 360 Controller for Windows» o «Xbox 360 Wireless Receiver».
4. En el selector de driver (derecha) elige **libusb-win32**. No uses WinUSB ni libusbK.
5. Pulsa **Replace Driver** y espera a que termine.

**Opción B — Método del proyecto original (libusb-win32 1.2.6)**
1. Descarga libusb-win32 1.2.6 de SourceForge y extráelo.
2. Ejecuta como administrador `bin\<arquitectura>\install-filter-win.exe`.
3. Elige **Install a Device Filter**, selecciona el receptor, pulsa **Install** y, tras la confirmación, **Cancel**.
4. Ejecuta `bin\inf-wizard.exe`, elige el receptor, guarda el `.inf` y pulsa **Install Now**.

> Mientras el receptor use libusb, **Windows ya no lo ve como mando nativo**: todo pasa por esta aplicación, que debe estar abierta. Para volver al driver nativo: Administrador de dispositivos → desinstalar el dispositivo marcando «Eliminar el software del controlador» y reconectarlo.

### 3. Obtener la aplicación
Compílala desde el código fuente (o usa el ejecutable de *Releases* si se publica):
1. Abre `src/Xbox 360 Wireless Chatpad.sln` en Visual Studio.
2. Instala el paquete NuGet `Nefarius.ViGEm.Client` (Herramientas → Administrador de paquetes NuGet).
3. Selecciona **Debug/Release** y plataforma **x86**.
4. Compila con **Ctrl+Mayús+B**. Las librerías `LibUsbDotNet.dll` e `InputManager.dll` están en la carpeta `libs`.

> Si al compilar aparece un error de «archivo bloqueado», cierra la aplicación (también desde la bandeja del sistema) y vuelve a compilar.

### 4. Primer uso
1. Con el receptor conectado, ejecuta `Xbox 360 Wireless Chatpad.exe`.
2. El registro debe mostrar *«Xbox 360 Wireless Receiver Connected»* y *«Searching for Controllers...Press the Guide Button Now.»*.
3. **Mantén pulsado el botón Guía** del mando hasta que conecte (*«Xbox 360 Wireless Controller 1 Connected»*).
4. Comprueba el mando en `joy.cpl` (Win+R) y el Chatpad escribiendo en el cuadro «Test Chatpad Here».

## Guía de uso

**Ventana principal.** Hay un panel por mando con:
- **Mouse Mode**: activa o desactiva el modo ratón.
- **Triggers as Buttons**: envía los gatillos como botones digitales (0/255). **Desmárcalo para tener gatillos analógicos** en juegos de conducción o disparos.
- **Analog Deadzones**: zona muerta de cada stick (18 % por defecto). Si el juego aplica la suya, ponla en 0.
- **Keyboard Type**: QWERTY, QWERTZ o AZERTY.

**Modo juego** (modo ratón desactivado): todo lo que haces con el mando va al mando Xbox 360 virtual. El gatillo derecho **no** dispara Alt+Tab.

**Modo ratón** (activado): el mando virtual queda en reposo (solo pasa el botón Guía) y el mando controla el escritorio.

**Vibración.** Funciona automáticamente cuando un juego o emulador la solicita al mando virtual.

### Comandos especiales

| Acción | Cómo |
|---|---|
| Activar / desactivar el modo ratón | Mantén **LB + RB + Back** durante 1,5 s. El Chatpad parpadea en verde (al activar) o en naranja (al desactivar). |
| Apagar el mando (la app sigue abierta) | Mantén **LT + RT + Back** durante 3 s. Para reconectar, pulsa **Guía**. |
| Conectar un mando | Mantén **Guía**. |

### Controles del modo ratón

| Control | Acción |
|---|---|
| Stick izquierdo | Mover el cursor |
| LT (apretado) | Cursor al doble de velocidad; acelera también el desplazamiento |
| Stick derecho (arriba/abajo) | Desplazamiento vertical |
| **A** o clic del stick izquierdo | Clic izquierdo (se puede mantener) |
| **B** | Clic derecho (se puede mantener) |
| **X** | Retroceso (con repetición) |
| **Y** | Escape |
| **LB** | Ctrl (mientras se mantiene) |
| **RB** | Alt (mientras se mantiene) |
| Clic del stick derecho | Tab |
| **Start** | Enter |
| **RT** | Alt+Tab; mientras se mantiene, Alt sigue pulsado |
| Cruceta | Teclas de flecha |
| **Guía** | Botón Guía de Xbox (abre la Game Bar) |

### Chatpad

| Tecla | Efecto |
|---|---|
| **Shift** | Mayúsculas |
| **Naranja + Shift** | Alterna Bloq Mayús (se enciende su LED) |
| **Verde + 1…0** | Inicio, Fin, Re Pág, Av Pág, Insertar, Supr, Bloq Despl, Pausa, F11, F12 |
| **Naranja + 1…0** | F1 … F10 |
| **Verde / Naranja + letra** | Símbolos y letras acentuadas según la distribución (por ejemplo, Naranja + N = ñ en QWERTY) |
| **Naranja + Verde** | Alt+Tab (Naranja = Alt, Verde = Tab) |
| **Messenger** | Ctrl+Esc (menú Inicio) |

Los LEDs del Chatpad siguen el estado de Verde, Naranja, Messenger y Bloq Mayús.

## Solución de problemas

| Síntoma | Posible causa y solución |
|---|---|
| «ERROR: Wireless Receiver Not Found.» | El receptor sigue con el driver nativo de Windows. Instala libusb-win32 con Zadig. La app lista los dispositivos USB que ve para ayudarte a diagnosticar. |
| El mensaje de error de conexión trae una excepción | Anota el texto y abre un *issue*; indica el VID/PID de tu receptor. |
| «ViGEmBus no está instalado o no responde» al arrancar | Instala ViGEmBus y reinicia el equipo. |
| El mando no aparece en `joy.cpl` | Comprueba que la app está abierta y que el mando conectó. Mantén Guía. |
| Los gatillos no son analógicos | Desmarca «Triggers as Buttons». |
| No hay vibración en un emulador | Revisa la configuración de vibración del emulador. Algunos no envían vibración al mando virtual. |
| Error de «archivo bloqueado» al compilar | La app sigue abierta (mira la bandeja del sistema). Ciérrala. |

## Limitaciones conocidas

- El receptor queda bajo el control de libusb mientras uses esta aplicación; debe estar abierta para que el mando funcione.
- No hay soporte para el **headset**.
- Probado con un mando y un Chatpad, en Windows 11, con un receptor `045E:02A9`. El soporte de varios mandos viene del proyecto original y no se ha probado en esta versión.
- Los receptores de terceros pueden comportarse distinto.
- ViGEmBus es un proyecto retirado.

## Créditos

Esta versión se basa en el trabajo de:

- **Ryan** ([thepocketofresistance.wordpress.com](http://thepocketofresistance.wordpress.com)) y **Brandon** ([brandonw.net](http://brandonw.net)), cuyo código y hallazgos son la base de este proyecto.
- **SkyAG / ksbarnes** ([github.com/ksbarnes](https://github.com/ksbarnes)), que escribió y mantuvo esta base de código antes del cierre de Google Code.
- **Kytech** ([Kytech/xbox360wirelesschatpad](https://github.com/Kytech/xbox360wirelesschatpad)), actual mantenedor del proyecto original.
- La variante *«Productivity Mode»* del proyecto (modo ratón con atajos de teclado) sobre la que se construye esta versión. <!-- TODO: añadir autor y enlace de la variante Productivity Mode -->
- **Nefarius** — [ViGEmBus](https://github.com/nefarius/ViGEmBus) y `Nefarius.ViGEm.Client`.
- **LibUsbDotNet** y **libusb-win32**.

## Licencia y aviso

Consulta `license.md`, que se conserva del proyecto original. Este software es gratuito y de código abierto, se ofrece «tal cual» y se usa bajo tu propia responsabilidad. No está afiliado a Microsoft ni a Xbox.

---

<a name="english"></a>
# 🇬🇧 English

## Description

A Windows desktop application that lets you use **Xbox 360 wireless controllers together with the original Chatpad** through an Xbox 360 wireless receiver connected over USB.

- The **Chatpad** works as a keyboard in any Windows application.
- The **controller** shows up in Windows as a **virtual Xbox 360 gamepad (native XInput)** through ViGEmBus. It works with games, emulators and tools such as JoyXoff, with **rumble** and with the **Guide button** (opens the Xbox Game Bar).
- It includes a **mouse mode** to control the desktop with the controller.

> ### ⚠️ This is a modification of an existing project
> This repository is a **modified version** of [`Kytech/xbox360wirelesschatpad`](https://github.com/Kytech/xbox360wirelesschatpad) (formerly at `code.google.com/p/xbox360wirelesschatpad`). **Most of the hard work — reverse engineering the Chatpad and receiver protocol, and the base application — belongs to the original authors** (see [Credits](#credits)).
>
> **What changes compared to the original:**
> - The controller output moves from **vJoy** to **ViGEmBus** (virtual Xbox 360 gamepad, native XInput). vJoy is no longer needed.
> - **Rumble** (force feedback) is forwarded to the physical controller. The original did not support it.
> - The **Guide button** reaches Windows (Xbox Game Bar).
> - Fixed receiver detection when libusb lists it through two paths (WinUSB and libusb-win32), as happens with the `045E:02A9` receiver.
> - More detailed connection error messages.
> - Mouse mode with productivity shortcuts (see the usage guide).

## Features

- Up to **4 wireless controllers** per receiver (only tested with one).
- One **virtual Xbox 360 gamepad** per physical controller, created on connect and removed on disconnect.
- **Rumble** on both motors.
- **Guide button** passed through to Windows.
- **Chatpad as a keyboard**: QWERTY, QWERTZ and AZERTY layouts, Shift, Caps Lock, Green and Orange layers, and Chatpad LEDs.
- **Mouse mode** with cursor, clicks, scrolling, arrow keys and keyboard shortcuts.
- Adjustable **deadzones** per stick and per controller.
- **"Triggers as Buttons"** option (digital triggers instead of analog).
- Settings are remembered between sessions.
- Minimizes to the system tray.

## Requirements

- Windows 10 or 11.
- An **Xbox 360 wireless receiver** (tested with VID `045E` / PID `02A9`; the app also accepts `0719` and `0291`).
- An Xbox 360 wireless controller and, optionally, its Chatpad.
- [**ViGEmBus**](https://github.com/nefarius/ViGEmBus/releases) (virtual gamepad driver).
- A **libusb-win32** driver installed on the receiver.
- To build: Visual Studio with .NET Framework 4.x, **x86** platform, and the `Nefarius.ViGEm.Client` NuGet package (1.21.x).

## Installation (tutorial)

### 1. Install ViGEmBus
1. Download the installer from the official releases page: <https://github.com/nefarius/ViGEmBus/releases>.
2. Run it and restart your PC if asked.

> ViGEmBus is a retired project: it no longer gets new releases, but it still works on Windows 10/11.

### 2. Install the libusb-win32 driver on the receiver
With the receiver plugged in:

**Option A — Zadig (recommended)**
1. Download [Zadig](https://zadig.akeo.ie) and run it as administrator.
2. Enable **Options → List All Devices**.
3. Select the receiver (USB ID `045E 02A9`, or `045E 0719`). It is usually named "Xbox 360 Controller for Windows" or "Xbox 360 Wireless Receiver".
4. In the driver selector (right side) choose **libusb-win32**. Do not use WinUSB or libusbK.
5. Click **Replace Driver** and wait for it to finish.

**Option B — Original project method (libusb-win32 1.2.6)**
1. Download libusb-win32 1.2.6 from SourceForge and extract it.
2. Run `bin\<architecture>\install-filter-win.exe` as administrator.
3. Choose **Install a Device Filter**, select the receiver, click **Install** and, after the confirmation, **Cancel**.
4. Run `bin\inf-wizard.exe`, select the receiver, save the `.inf` and click **Install Now**.

> While the receiver uses libusb, **Windows no longer sees it as a native controller**: everything goes through this application, which must be running. To go back to the native driver: Device Manager → uninstall the device, ticking "Delete the driver software", and reconnect it.

### 3. Get the application
Build it from source (or use the executable from *Releases* if one is published):
1. Open `src/Xbox 360 Wireless Chatpad.sln` in Visual Studio.
2. Install the `Nefarius.ViGEm.Client` NuGet package (Tools → NuGet Package Manager).
3. Select **Debug/Release** and the **x86** platform.
4. Build with **Ctrl+Shift+B**. The `LibUsbDotNet.dll` and `InputManager.dll` libraries are in the `libs` folder.

> If the build fails with a "file is locked" error, close the application (also from the system tray) and build again.

### 4. First run
1. With the receiver plugged in, run `Xbox 360 Wireless Chatpad.exe`.
2. The log should show *"Xbox 360 Wireless Receiver Connected"* and *"Searching for Controllers...Press the Guide Button Now."*.
3. **Hold the Guide button** on the controller until it connects (*"Xbox 360 Wireless Controller 1 Connected"*).
4. Check the controller in `joy.cpl` (Win+R) and the Chatpad by typing in the "Test Chatpad Here" box.

## Usage guide

**Main window.** There is one panel per controller with:
- **Mouse Mode**: turns mouse mode on or off.
- **Triggers as Buttons**: sends the triggers as digital buttons (0/255). **Untick it to get analog triggers** in racing or shooting games.
- **Analog Deadzones**: deadzone of each stick (18% by default). If the game applies its own, set it to 0.
- **Keyboard Type**: QWERTY, QWERTZ or AZERTY.

**Game mode** (mouse mode off): everything you do on the controller goes to the virtual Xbox 360 gamepad. The right trigger does **not** trigger Alt+Tab.

**Mouse mode** (on): the virtual gamepad stays idle (only the Guide button passes through) and the controller drives the desktop.

**Rumble.** Works automatically when a game or emulator requests it from the virtual gamepad.

### Special commands

| Action | How |
|---|---|
| Turn mouse mode on / off | Hold **LB + RB + Back** for 1.5 s. The Chatpad flashes green (on) or orange (off). |
| Power off the controller (app stays open) | Hold **LT + RT + Back** for 3 s. Press **Guide** to reconnect. |
| Connect a controller | Hold **Guide**. |

### Mouse mode controls

| Control | Action |
|---|---|
| Left stick | Move the cursor |
| LT (pressed) | Cursor at double speed; also speeds up scrolling |
| Right stick (up/down) | Vertical scrolling |
| **A** or left stick click | Left click (can be held) |
| **B** | Right click (can be held) |
| **X** | Backspace (with repeat) |
| **Y** | Escape |
| **LB** | Ctrl (while held) |
| **RB** | Alt (while held) |
| Right stick click | Tab |
| **Start** | Enter |
| **RT** | Alt+Tab; while held, Alt stays pressed |
| D-pad | Arrow keys |
| **Guide** | Xbox Guide button (opens the Game Bar) |

### Chatpad

| Key | Effect |
|---|---|
| **Shift** | Upper case |
| **Orange + Shift** | Toggles Caps Lock (its LED turns on) |
| **Green + 1…0** | Home, End, Page Up, Page Down, Insert, Delete, Scroll Lock, Break, F11, F12 |
| **Orange + 1…0** | F1 … F10 |
| **Green / Orange + letter** | Symbols and accented letters depending on the layout (for example, Orange + N = ñ on QWERTY) |
| **Orange + Green** | Alt+Tab (Orange = Alt, Green = Tab) |
| **Messenger** | Ctrl+Esc (Start menu) |

The Chatpad LEDs follow the state of Green, Orange, Messenger and Caps Lock.

## Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| "ERROR: Wireless Receiver Not Found." | The receiver still uses the native Windows driver. Install libusb-win32 with Zadig. The app lists the USB devices it can see to help you diagnose it. |
| The connection error message includes an exception | Note the text and open an issue; include your receiver's VID/PID. |
| "ViGEmBus is not installed or is not running" at startup | Install ViGEmBus and restart your PC. |
| The controller does not show up in `joy.cpl` | Check that the app is running and the controller connected. Hold Guide. |
| Triggers are not analog | Untick "Triggers as Buttons". |
| No rumble in an emulator | Check the emulator's rumble settings. Some emulators do not send rumble to the virtual gamepad. |
| "File is locked" error when building | The app is still running (check the system tray). Close it. |

## Known limitations

- The receiver stays under libusb control while you use this application; it must be running for the controller to work.
- **Headset** is not supported.
- Tested with one controller and one Chatpad, on Windows 11, with a `045E:02A9` receiver. Multi-controller support comes from the original project and has not been tested in this version.
- Third-party receivers may behave differently.
- ViGEmBus is a retired project.

## Credits

This version builds on the work of:

- **Ryan** ([thepocketofresistance.wordpress.com](http://thepocketofresistance.wordpress.com)) and **Brandon** ([brandonw.net](http://brandonw.net)), whose source code and findings are the basis of this project.
- **SkyAG / ksbarnes** ([github.com/ksbarnes](https://github.com/ksbarnes)), who first wrote and maintained this codebase before the Google Code shutdown.
- **Kytech** ([Kytech/xbox360wirelesschatpad](https://github.com/Kytech/xbox360wirelesschatpad)), current maintainer of the original project.
- The *"Productivity Mode"* variant of the project (mouse mode with keyboard shortcuts) on which this version is built. <!-- TODO: add author and link of the Productivity Mode variant -->
- **Nefarius** — [ViGEmBus](https://github.com/nefarius/ViGEmBus) and `Nefarius.ViGEm.Client`.
- **LibUsbDotNet** and **libusb-win32**.

## License and disclaimer

See `license.md`, kept from the original project. This software is free and open source, provided "as is", and you use it at your own risk. It is not affiliated with Microsoft or Xbox.
