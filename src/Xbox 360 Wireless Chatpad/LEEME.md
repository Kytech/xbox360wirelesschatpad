# Xbox 360 Wireless Chatpad — Edición ViGEm

Usa tu control inalámbrico de Xbox 360 y el Chatpad en Windows 10/11.

Esta aplicación te permite usar el Chatpad original de Xbox 360 como teclado, manteniendo todas las funciones del control para juegos y emuladores.

### Características principales

- ⌨️ **Compatibilidad con el Chatpad:** úsalo como un teclado normal de Windows.
- 🎮 **Compatibilidad con el control:** juega y usa emuladores con un control virtual de Xbox 360 (XInput).
- 🔊 **Vibración:** vibración del control en los juegos compatibles.
- 🔌 **Compatibilidad con receptores:** admite receptores inalámbricos oficiales de Xbox 360 y receptores originales de consola adaptados para PC.
- 🖱️ **Modo Mouse:** controla el escritorio de Windows con el control.
- ⚡ **Movimiento suave del mouse:** cursor y desplazamiento mejorados.
- ⌨️ **Atajos de teclado:** usa los botones del control para Ctrl, Alt, Tab, Enter y otros comandos comunes.
- 🔁 **Auto-repetición:** repite automáticamente las teclas compatibles mientras las mantienes pulsadas.
- ⚙️ **Ajustes:** configura la distribución del teclado, las zonas muertas analógicas y el comportamiento de los gatillos.
- 📋 **Menú Guía:** mantén pulsado el botón Guía 1 segundo para abrir un menú estilo Xbox 360 con categorías, un tester del control y del Chatpad, opciones de energía, selección de idioma, animación, sonidos y vibración.
- 🔋 **Indicador de batería:** nivel de batería de cada control en las notificaciones de conexión, en el menú Guía y en el texto de la bandeja del sistema.
- 🔔 **Notificaciones:** notificaciones animadas de conexión / desconexión y de modo PC / modo Juego, con sonidos personalizados opcionales.

> [!NOTE]
> Esta es una versión modificada de [Kytech/xbox360wirelesschatpad](https://github.com/Kytech/xbox360wirelesschatpad), basada en el trabajo de sus autores y colaboradores originales.

---

## 1. Requisitos

| Componente | Descripción |
|---|---|
| Windows 10 / 11 | Sistema operativo necesario |
| Receptor inalámbrico Xbox 360 | Receptor oficial o receptor de consola adaptado para PC |
| Control inalámbrico Xbox 360 | Necesario |
| Chatpad inalámbrico Xbox 360 | Opcional, para usar el teclado |
| ViGEmBus | Crea el control virtual de Xbox 360 |
| Zadig | Configura el driver del receptor |

---

## 2. Instalación

Solo necesitas hacer estos pasos una vez.

### Paso 1 — Descarga

1. Ve a [Releases](../../releases).
2. Descarga el último paquete ZIP.
3. Extrae todos los archivos en una carpeta permanente, por ejemplo:

   `C:\Programas\Xbox360Chatpad`

Mantén todos los archivos juntos. No muevas el ejecutable por separado.

### Paso 2 — Instala ViGEmBus

1. Descarga el instalador desde [ViGEmBus Releases](https://github.com/ViGEm/ViGEmBus/releases).
2. Ejecuta `ViGEmBus_Setup_...exe`.
3. Sigue las instrucciones de instalación.
4. Reinicia Windows si te lo pide.

### Paso 3 — Configura el receptor inalámbrico

1. Conecta el receptor inalámbrico.
2. Descarga y abre [Zadig](https://zadig.akeo.ie/) como administrador.
3. Abre **Options → List All Devices**.
4. Selecciona tu receptor inalámbrico Xbox 360.
5. Verifica su ID USB:
   - `045E:02A9`
   - `045E:0719`
6. Selecciona **libusb-win32** como driver.
7. Haz clic en **Replace Driver**.

> [!CAUTION]
> Selecciona solo el receptor inalámbrico Xbox 360. Instalar el driver equivocado puede afectar a otros dispositivos.
>
> No selecciones WinUSB ni libusbK.
>
> Si el receptor ya usa `libusb0`, no vuelvas a reemplazar el driver.

### Paso 4 — Conecta tu control

1. Abre `Xbox 360 Wireless Chatpad.exe`.
2. Comprueba que el registro muestre:

   `Xbox 360 Wireless Receiver Connected`

3. Mantén pulsado el botón Guía de Xbox hasta que veas:

   `Controller 1 Connected`

4. Prueba el Chatpad en el recuadro **Test Chatpad Here**.

**¡Instalación completa!** Ya puedes usar tu control y tu Chatpad.

---

## 3. Uso diario

Después de la instalación, solo tienes que:

1. Conectar el receptor inalámbrico.
2. Abrir la aplicación.
3. Pulsar el botón Guía para conectar tu control.
4. Empezar a jugar o a usar el Chatpad.

**Mantén la aplicación abierta mientras uses el control.**

Al minimizarla, la aplicación pasa a la bandeja del sistema de Windows, junto al reloj. Haz clic derecho en su icono para cerrarla por completo.

### Modos del control

| Modo | Función |
|---|---|
| Modo Juego | El control funciona como un control estándar de Xbox 360 en juegos y emuladores. |
| Modo Mouse | El control maneja el escritorio de Windows en lugar de enviar entradas de juego. |
| Chatpad | Funciona como teclado en ambos modos. |

El botón Guía se comporta de forma distinta según cuánto tiempo lo pulses:

| Pulsación | Acción |
|---|---|
| Toque corto | Abre la Xbox Game Bar |
| Mantener 1 segundo | Abre el menú Guía (el control vibra brevemente) |

### Menú Guía

Mantén pulsado el botón **Guía** 1 segundo. La pantalla se oscurece, el panel se abre con una animación estilo Xbox 360 y el control vibra brevemente. Mientras el menú está abierto, no se envía nada a los juegos ni al escritorio, incluidas las teclas del Chatpad.

| Control | Acción |
|---|---|
| Cruceta ↑ / ↓ | Moverse entre opciones |
| Cruceta ← / → o LB / RB | Cambiar de categoría (se muestran en las pestañas laterales) |
| A | Seleccionar |
| B o Guía | Cerrar el menú |

**Categorías y opciones**

| Categoría | Opciones |
|---|---|
| Control | Tester del control · Apagar control · Desactivar control (cierra el programa) · Configuración (abre la ventana del programa) |
| Sistema | Apagar · Reiniciar · Suspender · Bloquear |
| Configuración | Idioma (español / inglés) · Configuración del control (abre la ventana del programa) |

**Tester del control**

Muestra el control original de Xbox 360 (arriba) y el Chatpad de Xbox 360 visto de frente (abajo), ambos dibujados a partir de imágenes de plantilla (`Resources\controller-template.png` y `Resources\chatpad-template.png`, incrustadas en el ejecutable), e ilumina todo lo que pulsas: botones, cruceta, clic de los sticks, movimiento de los sticks y cuánto se presiona cada gatillo. Si hay un Chatpad conectado, sus teclas también se iluminan, y al pulsar **Verde**, **Naranja** o **Shift** las leyendas de las teclas cambian a los caracteres asignados (según la distribución de teclado elegida para ese control). Si no se detecta un Chatpad, se dibuja atenuado.

Como B es uno de los botones que puedes probar, **mantén pulsado B 1 segundo** para volver al menú.

**Idioma**

Selecciona **Idioma** y pulsa A para cambiar entre español e inglés. La elección se guarda y se aplica al menú y a las notificaciones de conexión y de modo.

La esquina superior derecha muestra el reloj y las cuatro ranuras de control (P1–P4): un control conectado muestra su nivel de batería y una ranura libre muestra el logo de Xbox.

El menú usa sus propios sonidos (abrir, cerrar, cambiar opción, seleccionar, volver), incrustados en el ejecutable como valores por defecto.

#### Reemplazar el logo y los sonidos (opcional)

El logo de Xbox 360 y todos los sonidos tienen valores por defecto incorporados. Para reemplazar cualquiera, copia un archivo con **exactamente el mismo nombre** en la carpeta de compilación (la que contiene `Xbox 360 Wireless Chatpad.exe`, por ejemplo `bin\Debug` o `bin\Release`). Si el archivo no está (o no es válido), se usa el valor por defecto. Reinicia el programa después de añadir o quitar un archivo.

| Archivo | Reemplaza |
|---|---|
| `xbox360-guide.png` | Logo de Xbox 360 (botón Guía) de las notificaciones |
| `connect.wav` | Sonido de mando conectado |
| `disconnect.wav` | Sonido de mando desconectado |
| `mode.wav` | Sonido de modo PC / modo Juego |
| `guide_open.wav`, `guide_close.wav`, `guide_select.wav`, `guide_change.wav`, `guide_back.wav` | Sonidos del menú Guía |

Los sonidos deben ser archivos `.wav` PCM.

---

## 4. Comandos del control

Los siguientes comandos están disponibles en Modo Mouse.

### Mouse y navegación

| Botón | Función |
|---|---|
| Stick izquierdo | Mover el cursor del mouse |
| Stick derecho ↑ / ↓ | Desplazar arriba / abajo |
| LT (mantener) | Aumentar la velocidad del cursor y del desplazamiento |
| A / clic en LS | Clic izquierdo del mouse |
| B | Clic derecho del mouse |
| Cruceta | Teclas de flecha |
| Clic en RS | Tab |

### Atajos de teclado y de Windows

| Botón | Función |
|---|---|
| X | Retroceso (con auto-repetición) |
| Y | Escape |
| Start | Enter |
| LB (mantener) | Ctrl |
| RB (mantener) | Alt |
| RT | Alt + Tab |
| Guía (toque) | Xbox Game Bar |

### Comandos especiales del control

| Combinación | Acción | Tiempo |
|---|---|---|
| Guía | Conectar el control | Hasta que conecte |
| Guía (mantener) | Abrir el menú Guía | 1 segundo |
| Back + Start | Alternar Modo Mouse (PC) / Modo Juego | 1,5 segundos |
| LT + RT + Back | Apagar el control | 3 segundos |

**Indicadores del Modo Mouse:**
- Parpadeo verde: Modo Mouse activado.
- Parpadeo naranja: Modo Mouse desactivado.
- Vibración corta y una notificación de "Modo PC" / "Modo Juego" cada vez que cambia el modo.

---

## 5. Atajos de teclado

LB y RB pueden actuar como teclas modificadoras mientras el Modo Mouse está activo.

### LB — Ctrl (mantener)

| Combinación | Acción |
|---|---|
| LB + C | Copiar |
| LB + V | Pegar |
| LB + X | Cortar |
| LB + Z | Deshacer |
| LB + Y | Rehacer |
| LB + A | Seleccionar todo |
| LB + S | Guardar |
| LB + P | Imprimir |
| LB + F | Buscar |
| LB + T | Nueva pestaña |
| LB + W | Cerrar pestaña |
| LB + Shift + T | Reabrir pestaña cerrada |

### RB — Alt (mantener)

| Combinación | Acción |
|---|---|
| RB + Tab | Cambiar entre ventanas |
| RB + Naranja + 4 | Cerrar ventana (Alt + F4) |
| RB + Espacio | Abrir el menú de la ventana (Alt + Espacio) |
| RB + flechas | Navegar por los menús |
| RB + Enter | Alt + Enter |

---

## 6. Teclas especiales del Chatpad

Las teclas modificadoras Verde y Naranja ofrecen funciones adicionales en la fila numérica.

### 🟢 Modificador Verde

| Combinación | Función |
|---|---|
| Verde + 1 | F1 |
| Verde + 2 | F2 |
| Verde + 3 | F3 |
| Verde + 4 | F4 |
| Verde + 5 | F5 |
| Verde + 6 | F6 |
| Verde + 7 | F7 |
| Verde + 8 | F8 |
| Verde + 9 | F9 |
| Verde + 0 | F10 |

### 🟠 Modificador Naranja

| Combinación | Función |
|---|---|
| Naranja + 1 | Insert |
| Naranja + 2 | Inicio (Home) |
| Naranja + 3 | Re Pág (Page Up) |
| Naranja + 4 | Supr (Delete) |
| Naranja + 5 | Fin (End) |
| Naranja + 6 | Av Pág (Page Down) |
| Naranja + 7 | Impr Pant (Print Screen) |
| Naranja + 8 | Pausa / Interrumpir (Pause / Break) |
| Naranja + 9 | F11 |
| Naranja + 0 | F12 |

### Otros comandos del Chatpad

| Combinación | Función |
|---|---|
| Shift + letra | Letras mayúsculas |
| Naranja + Shift | Activar / desactivar Bloq Mayús |
| Verde / Naranja + letra | Símbolos adicionales y caracteres acentuados |
| Naranja + N | ñ (distribución QWERTY) |
| Naranja + Verde | Alt + Tab |
| Messenger | Abrir el menú Inicio de Windows |

Los LED del Chatpad indican el estado de Verde, Naranja, Messenger y Bloq Mayús.

---

## 7. Auto-repetición

Las siguientes teclas se repiten automáticamente mientras las mantienes pulsadas:

| Entrada | Función repetida |
|---|---|
| Espacio del Chatpad | Espacio |
| Retroceso del Chatpad | Retroceso |
| Izquierda / Derecha del Chatpad | Teclas de flecha |
| Cruceta | Teclas de flecha direccionales |
| X del control | Comando de retroceso / suprimir |

Útil para la navegación continua y la edición de texto.

---

## 8. Ajustes del control

Los ajustes se guardan automáticamente para las próximas sesiones.

| Ajuste | Descripción |
|---|---|
| Modo Mouse | Activa o desactiva el control del escritorio. |
| Gatillos como botones | Convierte los gatillos en botones digitales. Desactívalo para tener gatillos analógicos en los juegos. |
| Zonas muertas analógicas | Ajusta las zonas muertas de los sticks (18 % por defecto). Ponlo en 0 % si el juego ya gestiona las zonas muertas. |
| Tipo de teclado | Elige QWERTY, QWERTZ o AZERTY. |

---

## 9. Uso con otros programas y compatibilidad

El control virtual de Xbox 360 es compatible con otras aplicaciones XInput, entre ellas:

- JoyXoff
- Lanzadores de juegos
- Emuladores
- Otros programas de mapeo de controles

> [!IMPORTANT]
> Al usar un programa externo de mapeo, el control virtual está disponible para esa aplicación en Modo Juego. Sin embargo, los atajos de escritorio integrados quedan desactivados. Los controles del Modo Mouse y los mapeos externos no pueden usarse a la vez.

### Xbox Game Bar y el botón central de Xbox (Guía)

- Un **toque corto** en el botón Guía se envía a Windows a través del control virtual de Xbox 360, de modo que la Xbox Game Bar puede abrirse igual que con un control normal. Esto también funciona en Modo Mouse.
- **Mantenerlo pulsado** 1 segundo abre el menú Guía de este programa en su lugar, y el toque no se envía.
- Windows solo abre la Game Bar si está configurado para hacerlo: activa **"Abrir Xbox Game Bar con este botón del control"** en *Configuración > Juegos > Xbox Game Bar*. Sin esa opción, el toque llega a Windows pero no se abre nada.
- Mientras el menú Guía está abierto, no se envía nada a los juegos ni al escritorio.

### Otros controles

- Este programa solo maneja el **control y Chatpad inalámbricos de Xbox 360** a través del receptor inalámbrico de Xbox 360. Los demás controles (USB, Bluetooth u otros receptores) no se tocan y siguen usando sus propios drivers.
- Cada control inalámbrico conectado aparece en Windows como un **control virtual de Xbox 360** (XInput, mediante ViGEmBus), por lo que los juegos, los emuladores, la Game Bar y herramientas como JoyXoff lo tratan como cualquier otro control de Xbox 360.
- XInput admite un máximo de **cuatro controles en total**. Los controles virtuales de este programa comparten esas cuatro ranuras con cualquier otro control XInput conectado al PC.
- El botón Guía solo abre el menú de este programa en los controles conectados a través de este programa. Los demás controles conservan el comportamiento normal de su botón Guía / Xbox.

---

## 10. Solución de problemas

| Problema | Solución |
|---|---|
| No se encuentra el receptor inalámbrico | Revisa el driver del receptor en Zadig. Debe usar libusb-win32. |
| ViGEmBus no está instalado | Instala ViGEmBus y reinicia Windows. |
| El control no se conecta | Revisa el receptor y mantén pulsado Guía. |
| El control no se detecta en los juegos | Comprueba que la aplicación esté abierta y el control conectado. |
| El cursor se mueve en vez de controlar los juegos | Desactiva el Modo Mouse manteniendo Back + Start durante 1,5 segundos. |
| Los gatillos no son analógicos | Desactiva "Gatillos como botones" en los ajustes. |
| No hay vibración | Revisa los ajustes de vibración del juego o del emulador. |
| Los atajos de teclado no funcionan | Comprueba que el Modo Mouse esté activado y que mantengas pulsado el botón modificador. |

---

## 11. Restaurar el driver original del receptor

Para devolver el receptor a su funcionamiento normal en Windows:

1. Abre el **Administrador de dispositivos**.
2. Busca el receptor inalámbrico Xbox 360.
3. Haz clic derecho y elige **Desinstalar dispositivo**.
4. Marca **Eliminar el software del controlador de este dispositivo**, si está disponible.
5. Desconecta y vuelve a conectar el receptor.

Windows debería reinstalar su driver original.

> [!NOTE]
> El control volverá a funcionar con normalidad, pero el Chatpad ya no será accesible desde esta aplicación.

---

## 12. Créditos y licencia

Basado en el trabajo de:

- Ryan
- Brandon
- SkyAG / ksbarnes
- Kytech

Bibliotecas y dependencias:

- [ViGEmBus](https://github.com/ViGEm/ViGEmBus) de Nefarius.
- [LibUsbDotNet](https://github.com/LibUsbDotNet/LibUsbDotNet).
- [libusb-win32](https://sourceforge.net/projects/libusb-win32/).

Consulta [LICENSE](LICENSE) para la información de licencia.

Se proporciona **TAL CUAL**, sin garantía de ningún tipo. Úsalo bajo tu propia responsabilidad.

Este proyecto no está afiliado, respaldado ni patrocinado por Microsoft ni Xbox.
