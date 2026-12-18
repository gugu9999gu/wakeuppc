using System.Runtime.InteropServices;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Monitoring;

/// <summary>
/// Ultra-lightweight hardware usage calculator and Win32 sampler.
/// Uses GetSystemTimes + GlobalMemoryStatusEx directly (zero WMI, zero PerformanceCounter).
/// </summary>
public static class HardwareCpuCalculator
{
    public static double CalculateCpuPercent(
        ulong prevIdle, ulong prevKernel, ulong prevUser,
        ulong currIdle, ulong currKernel, ulong currUser)
    {
        var idleDelta = currIdle >= prevIdle ? currIdle - prevIdle : 0UL;
        var kernelDelta = currKernel >= prevKernel ? currKernel - prevKernel : 0UL;
        var userDelta = currUser >= prevUser ? currUser - prevUser : 0UL;

        // In Win32 GetSystemTimes, kernel time includes idle time.
        var total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0.0;
        }

        var busy = total > idleDelta ? total - idleDelta : 0UL;
        var percent = (double)busy / total * 100.0;
        return Math.Round(Math.Clamp(percent, 0.0, 100.0), 1);
    }
}

public sealed class LightweightHardwareSampler
{
    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider;
    private bool _hasBaseline;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;

    public LightweightHardwareSampler(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public void ResetBaseline()
    {
        lock (_gate)
        {
            _hasBaseline = false;
        }
    }

    public HardwareMetrics? Sample()
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            return null;
        }

        var memStatus = new MemoryStatusEx { DwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref memStatus))
        {
            return null;
        }

        var idle = ToUInt64(idleFt);
        var kernel = ToUInt64(kernelFt);
        var user = ToUInt64(userFt);

        double cpuPercent;
        lock (_gate)
        {
            if (!_hasBaseline)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasBaseline = true;
                cpuPercent = 0.0;
            }
            else
            {
                cpuPercent = HardwareCpuCalculator.CalculateCpuPercent(
                    _prevIdle, _prevKernel, _prevUser,
                    idle, kernel, user);
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
            }
        }

        var totalBytes = memStatus.UllTotalPhys;
        var availBytes = memStatus.UllAvailPhys;
        var usedBytes = totalBytes > availBytes ? totalBytes - availBytes : 0UL;

        var totalMb = (long)(totalBytes / (1024UL * 1024UL));
        var usedMb = (long)(usedBytes / (1024UL * 1024UL));
        var memPercent = totalBytes > 0
            ? Math.Round((double)usedBytes / totalBytes * 100.0, 1)
            : 0.0;

        return new HardwareMetrics(
            CpuUsagePercent: cpuPercent,
            MemoryUsedMb: usedMb,
            MemoryTotalMb: totalMb,
            MemoryUsagePercent: memPercent,
            SampledAtUtc: _timeProvider.GetUtcNow());
    }

    private static ulong ToUInt64(FileTime ft) => ((ulong)ft.DwHighDateTime << 32) | ft.DwLowDateTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint DwLowDateTime;
        public uint DwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint DwLength;
        public uint DwMemoryLoad;
        public ulong UllTotalPhys;
        public ulong UllAvailPhys;
        public ulong UllTotalPageFile;
        public ulong UllAvailPageFile;
        public ulong UllTotalVirtual;
        public ulong UllAvailVirtual;
        public ulong UllAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
