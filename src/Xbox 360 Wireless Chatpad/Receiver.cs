using System;

using LibUsbDotNet;
using LibUsbDotNet.Main;

namespace Xbox360WirelessChatpad
{
    class Receiver
    {
        // Tracks if the Wireless Receiver is attached
        public bool receiverAttached = false;

        // Parent Window object necessary to communicate with form controls
        private Window_Main parentWindow;

        // Xbox Controllers object necessary to communicate with each controller
        private Controller[] xboxControllers = new Controller[4];

        // USB Wireless Receiver to connect
        private IUsbDevice wirelessReceiver;

        // USB Endpoints to send/receive data from the Wireless Receiver
        private UsbEndpointWriter[] epWriters = new UsbEndpointWriter[4];
        private UsbEndpointReader[] epReaders = new UsbEndpointReader[4];        

        // Hook libusb error reports into the application log only once
        private bool usbErrorHooked = false;

        private void OnUsbErrorLog(object sender, UsbError e)
        {
            try
            {
                parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                    "  libusb error: " + e.ToString());
            }
            catch { }
        }

        public Receiver(Controller[] controller, Window_Main window)
        {
            // Stores the passed window as parentWindow for furtue use
            parentWindow = window;

            // Stores the passed Xbox controllers for future use
            xboxControllers[0] = controller[0];
            xboxControllers[1] = controller[1];
            xboxControllers[2] = controller[2];
            xboxControllers[3] = controller[3];
        }

        // UsbDevice.OpenUsbDevice(finder) only tries the FIRST matching registry entry.
        // With libusb-win32 the same receiver can also be listed through the WinUSB
        // path, which cannot be opened, so the search would give up too early.
        // This tries every matching entry (libusb entries first) until one opens.
        private IUsbDevice OpenReceiver(int vendorId, int productId)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (UsbRegistry reg in UsbDevice.AllDevices)
                {
                    if (reg.Vid != vendorId || reg.Pid != productId)
                        continue;

                    bool isLibUsb = reg.GetType().Name == "LibUsbRegistry";
                    if ((pass == 0) != isLibUsb)
                        continue;

                    UsbDevice device = null;
                    try
                    {
                        if (!reg.Open(out device))
                            continue;
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    IUsbDevice whole = device as IUsbDevice;
                    if (whole != null)
                        return whole;

                    try { device.Close(); } catch { }
                }
            }

            return null;
        }

        public void connectReceiver()
        {
            // Connect to the Xbox Wireless Receiver and register the endpoint
            // readers/writers as necessary.
            try
            {
                if (!usbErrorHooked)
                {
                    UsbDevice.UsbErrorEvent += OnUsbErrorLog;
                    usbErrorHooked = true;
                }

                // Open the Xbox Wireless Receiver as a USB device
                // VendorID 0x045e, ProductID 0x0719
                // Accept both the official PC receiver (0x0719) and the console-type receiver (0x02A9)
                int vendorId = 0x045E;
                int[] productIds = { 0x0719, 0x02A9 };

                wirelessReceiver = null;

                foreach (int pid in productIds)
                {
                    wirelessReceiver = OpenReceiver(vendorId, pid);
                    if (wirelessReceiver != null)
                    {
                        Console.WriteLine($"Xbox 360 Wireless Receiver detected (VID=0x{vendorId:X4}, PID=0x{pid:X4})");
                        break;
                    }
                }

                // If primary IDs not found attempt secondary IDs
                // VendorID 0x045e, Product ID 0x0291
                if (wirelessReceiver == null)
                    wirelessReceiver = OpenReceiver(0x045E, 0x0291);

                // If secondary IDs not found report the error
                if (wirelessReceiver == null)
                {
                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                        "ERROR: Wireless Receiver Not Found.");

                    // Diagnostics: list the USB devices visible through LibUsbDotNet
                    try
                    {
                        int count = 0;
                        foreach (UsbRegistry reg in UsbDevice.AllDevices)
                        {
                            count++;
                            parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                                "  USB device: VID=0x" + reg.Vid.ToString("X4") +
                                " PID=0x" + reg.Pid.ToString("X4") + " " + reg.Name +
                                " [" + reg.GetType().Name + "]");

                            if (reg.Vid == 0x045E)
                            {
                                // Trial open to see why OpenUsbDevice returned nothing
                                UsbDevice testDevice = null;
                                bool opened = false;
                                try
                                {
                                    opened = reg.Open(out testDevice);
                                }
                                catch (Exception ex3)
                                {
                                    parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                                        "    Open() threw " + ex3.GetType().Name + ": " + ex3.Message);
                                }

                                string detail = "    Open() = " + opened;
                                if (testDevice != null)
                                {
                                    detail += ", device type " + testDevice.GetType().Name +
                                        ", IUsbDevice = " + (testDevice is IUsbDevice);
                                    try { testDevice.Close(); } catch { }
                                }
                                parentWindow.Invoke(new logCallback(parentWindow.logMessage), detail);
                            }
                        }
                        if (count == 0)
                            parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                                "  No USB devices are visible through libusb.");
                    }
                    catch (Exception ex2)
                    {
                        parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                            "  Could not list USB devices: " + ex2.GetType().Name + ": " + ex2.Message);
                    }
                }
                else
                {
                    // Set the Configuration, Claim the Interface
                    wirelessReceiver.ClaimInterface(1);
                    wirelessReceiver.SetConfiguration(1);

                    // Log if the Wireless Receiver was connected to successfully
                    if (wirelessReceiver.IsOpen)
                    {
                        receiverAttached = true;
                        parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                            "Xbox 360 Wireless Receiver Connected.");

                        // Connect Bulk Endpoint Readers/Writers and register the receiving event handler
                        // Controller 1
                        epReaders[0] = wirelessReceiver.OpenEndpointReader(ReadEndpointID.Ep01);
                        epWriters[0] = wirelessReceiver.OpenEndpointWriter(WriteEndpointID.Ep01);
                        epReaders[0].DataReceived += new EventHandler<EndpointDataEventArgs>(xboxControllers[0].processDataPacket);
                        epReaders[0].DataReceivedEnabled = true;
                        xboxControllers[0].registerEndpointWriter(epWriters[0]);

                        // Controller 2
                        epReaders[1] = wirelessReceiver.OpenEndpointReader(ReadEndpointID.Ep03);
                        epWriters[1] = wirelessReceiver.OpenEndpointWriter(WriteEndpointID.Ep03);
                        epReaders[1].DataReceived += new EventHandler<EndpointDataEventArgs>(xboxControllers[1].processDataPacket);
                        epReaders[1].DataReceivedEnabled = true;
                        xboxControllers[1].registerEndpointWriter(epWriters[1]);

                        // Controller 3
                        epReaders[2] = wirelessReceiver.OpenEndpointReader(ReadEndpointID.Ep05);
                        epWriters[2] = wirelessReceiver.OpenEndpointWriter(WriteEndpointID.Ep05);
                        epReaders[2].DataReceived += new EventHandler<EndpointDataEventArgs>(xboxControllers[2].processDataPacket);
                        epReaders[2].DataReceivedEnabled = true;
                        xboxControllers[2].registerEndpointWriter(epWriters[2]);

                        // Controller 4
                        epReaders[3] = wirelessReceiver.OpenEndpointReader(ReadEndpointID.Ep07);
                        epWriters[3] = wirelessReceiver.OpenEndpointWriter(WriteEndpointID.Ep07);
                        epReaders[3].DataReceived += new EventHandler<EndpointDataEventArgs>(xboxControllers[3].processDataPacket);
                        epReaders[3].DataReceivedEnabled = true;
                        xboxControllers[3].registerEndpointWriter(epWriters[3]);

                        parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                            "Searching for Controllers...Press the Guide Button Now.");
                    }
                }
            }
            catch (Exception ex)
            {
                parentWindow.Invoke(new logCallback(parentWindow.logMessage),
                    "ERROR: Problem Connecting to Wireless Receiver. " +
                    ex.GetType().Name + ": " + ex.Message);
            }
        }

        public void killReceiver()
        {
            // Loop through each Controller to clean it up
            for (int i = 0; i < 4; i++)
            {
                // Turns off the Xbox controllers
                if (receiverAttached)
                {
                    if (xboxControllers[i].controllerAttached)
                    {
                        // Clean up the controller's keep-alive threads
                        xboxControllers[i].killKeepAlive();

                        // Clean up the controller's mouse mode threads
                        xboxControllers[i].killMouseMode();

                        // Clean up the controller's button combo threads
                        xboxControllers[i].killButtonCombo();

                        // Clean up the controller
                        xboxControllers[i].killController();
                    }
                }

                // Cleans up the Wireless Receiver Data
                if (epWriters[i] != null)
                {
                    epWriters[i].Abort();
                    epWriters[i].Dispose();
                }

                if (epReaders[i] != null)
                {
                    epReaders[i].Abort();
                    epReaders[i].Dispose();
                }
            }

            // Clean up the Receiver
            if (wirelessReceiver != null)
            {
                if (receiverAttached)
                    wirelessReceiver.Close();
                wirelessReceiver = null;
            }
        }
    }
}
