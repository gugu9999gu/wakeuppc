using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WakeUpPc.Agent.Monitoring;

/// <summary>
/// Hidden message-only window that subscribes to asynchronous Win32 Raw Input (WM_INPUT).
/// Never intercepts/blocks OS input and never inspects or logs key codes or characters.
/// </summary>
public sealed class RawInputMessageWindow : NativeWindow, IDisposable
{
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<RawInputNative.RawInputHeader>();
    private readonly ActivityStateTracker _tracker;
    private readonly byte[] _buffer = new byte[128];
    private bool _disposed;

    public RawInputMessageWindow(ActivityStateTracker tracker)
    {
        _tracker = tracker;
        CreateHandle(new CreateParams
        {
            Caption = "WakeUpPcRawInputSink",
            Parent = new nint(-3) // HWND_MESSAGE (message-only window)
        });
        RegisterDevices();
    }

    private void RegisterDevices()
    {
        var devices = new[]
        {
            new RawInputNative.RawInputDevice
            {
                UsagePage = RawInputNative.UsagePageGenericDesktop,
                Usage = RawInputNative.UsageMouse,
                Flags = RawInputNative.RidevInputSink,
                Target = Handle
            },
            new RawInputNative.RawInputDevice
            {
                UsagePage = RawInputNative.UsagePageGenericDesktop,
                Usage = RawInputNative.UsageKeyboard,
                Flags = RawInputNative.RidevInputSink,
                Target = Handle
            }
        };

        RawInputNative.RegisterRawInputDevices(
            devices,
            (uint)devices.Length,
            (uint)Marshal.SizeOf<RawInputNative.RawInputDevice>());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == RawInputNative.WmInput)
        {
            ProcessRawInput(m.LParam);
        }

        base.WndProc(ref m);
    }

    private unsafe void ProcessRawInput(nint rawInputHandle)
    {
        uint size = (uint)_buffer.Length;
        fixed (byte* ptr = _buffer)
        {
            var bytesRead = RawInputNative.GetRawInputData(
                rawInputHandle,
                RawInputNative.RidInput,
                (nint)ptr,
                ref size,
                HeaderSize);

            if (bytesRead == unchecked((uint)-1) || bytesRead < HeaderSize)
            {
                return;
            }

            var span = new ReadOnlySpan<byte>(ptr, (int)bytesRead);
            var header = MemoryMarshal.Read<RawInputNative.RawInputHeader>(span);
            var payload = span[(int)HeaderSize..];

            if (header.Type == RawInputNative.RimTypeMouse && payload.Length >= Marshal.SizeOf<RawInputNative.RawMouse>())
            {
                HandleMousePayload(MemoryMarshal.Read<RawInputNative.RawMouse>(payload));
                return;
            }

            if (header.Type == RawInputNative.RimTypeKeyboard && payload.Length >= Marshal.SizeOf<RawInputNative.RawKeyboard>())
            {
                HandleKeyboardPayload(MemoryMarshal.Read<RawInputNative.RawKeyboard>(payload));
            }
        }
    }

    private void HandleMousePayload(RawInputNative.RawMouse mouse)
    {
        if ((mouse.ButtonFlags & RawInputNative.RiMouseButtonDownMask) != 0)
        {
            _tracker.RecordMouseClick();
        }

        if ((mouse.ButtonFlags & RawInputNative.RiMouseWheelMask) != 0)
        {
            _tracker.RecordMouseWheel();
        }

        if (mouse.LastX != 0 || mouse.LastY != 0)
        {
            _tracker.RecordMouseMove();
        }
    }

    private void HandleKeyboardPayload(RawInputNative.RawKeyboard keyboard)
    {
        // Only checks keydown message type; VKey/MakeCode are intentionally never read or persisted.
        if (keyboard.Message == RawInputNative.WmKeyDown || keyboard.Message == RawInputNative.WmSysKeyDown)
        {
            _tracker.RecordKeyboardActivity();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Handle != nint.Zero)
        {
            DestroyHandle();
        }
    }
}
