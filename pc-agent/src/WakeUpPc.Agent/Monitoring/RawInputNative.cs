using System.Runtime.InteropServices;

namespace WakeUpPc.Agent.Monitoring;

internal static class RawInputNative
{
    internal const int WmInput = 0x00FF;
    internal const uint RidInput = 0x10000003;
    internal const uint RidevInputSink = 0x00000100;
    internal const uint RimTypeMouse = 0;
    internal const uint RimTypeKeyboard = 1;

    internal const ushort UsagePageGenericDesktop = 0x01;
    internal const ushort UsageMouse = 0x02;
    internal const ushort UsageKeyboard = 0x06;

    internal const ushort RiMouseButtonDownMask = 0x0001 | 0x0004 | 0x0010 | 0x0040 | 0x0100;
    internal const ushort RiMouseWheelMask = 0x0400 | 0x0800;

    internal const uint WmKeyDown = 0x0100;
    internal const uint WmSysKeyDown = 0x0104;

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nint WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawMouse
    {
        public ushort Flags;
        public ushort AlignmentPadding;
        public ushort ButtonFlags;
        public ushort ButtonData;
        public uint RawButtons;
        public int LastX;
        public int LastY;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawKeyboard
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VKey; // Intentionally never read or logged for privacy.
        public uint Message;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct LastInputInfo
    {
        public uint CbSize;
        public uint DwTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterRawInputDevices(
        [In] RawInputDevice[] devices,
        uint deviceCount,
        uint size);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetRawInputData(
        nint rawInputHandle,
        uint command,
        nint data,
        ref uint size,
        uint headerSize);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetLastInputInfo(ref LastInputInfo lastInputInfo);

    internal static TimeSpan? GetSystemIdleDuration()
    {
        var info = new LastInputInfo { CbSize = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref info))
        {
            return null;
        }

        var currentTicks = unchecked((uint)Environment.TickCount);
        var elapsedMs = unchecked(currentTicks - info.DwTime);
        return TimeSpan.FromMilliseconds(elapsedMs);
    }
}
