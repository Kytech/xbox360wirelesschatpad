using System;
using System.Windows.Forms;

namespace Xbox360WirelessChatpad
{
    // Atajos Guide + botón: mientras se usan, el juego no recibe nada del mando
    partial class Controller
    {
        private bool guideCombo;

        // Devuelve true si el paquete pertenece a un atajo
        private bool HandleGuideShortcuts(bool guide, byte b6, byte b7, byte p6, byte p7)
        {
            if (!guide)
            {
                guideCombo = false;
                return false;
            }
            lock (guideLock)
            {
                if (!guidePressPending && !guideCombo) return false;
            }

            int d = b6 & ~p6, f = b7 & ~p7;   // botones recién presionados
            bool used = true;
            if ((f & 0x10) != 0) WindowsCommands.Send(Keys.LWin, Keys.Menu, Keys.PrintScreen);   // A
            else if ((f & 0x20) != 0) WindowsCommands.Send(Keys.LWin, Keys.Menu, Keys.R);         // B: iniciar / detener grabación
            else if ((f & 0x80) != 0) WindowsCommands.Send(Keys.LWin, Keys.Menu, Keys.G);         // Y
            else if ((f & 0x40) != 0) WindowsCommands.Send(Keys.LWin, Keys.Menu, Keys.K);         // X
            else if ((d & 0x01) != 0) WindowsCommands.Send(Keys.VolumeUp);
            else if ((d & 0x02) != 0) WindowsCommands.Send(Keys.VolumeDown);
            else if ((d & 0x04) != 0) WindowsCommands.Send(Keys.MediaPreviousTrack);
            else if ((d & 0x08) != 0) WindowsCommands.Send(Keys.MediaNextTrack);
            else if ((f & 0x01) != 0) WindowsCommands.Send(Keys.ShiftKey, Keys.Tab);              // LB
            else if ((f & 0x02) != 0) WindowsCommands.Send(Keys.Menu, Keys.Tab);                  // RB
            else used = false;

            if (used)
            {
                // Ya no es un toque ni un "mantener Guide"
                lock (guideLock) { guidePressPending = false; guideTapPulsePending = false; }
                if (guideHoldTimer != null) { guideHoldTimer.Dispose(); guideHoldTimer = null; }
                guideCombo = true;
                suppressGamepadUntilReleased = true;
            }
            return false;
        }
    }
}
