using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Agent.Tray;
using WakeUpPc.Protocol;

namespace WakeUpPc.Tests;

/// <summary>
/// `--render-dashboard out.png`: draws the status window with sample data to an image for design review.
/// Starts no servers and reads no saved settings.
/// </summary>
internal static class DashboardPreview
{
    public static void Render(string outputPath)
    {
        var thread = new Thread(() =>
        {
            var settings = new AgentSettings { DeviceId = "a1b2c3d4e5f6", HostNameOverride = "OFFICE-PC", AuthToken = "Zx9_Qw-7Lm2Np4Rs6Tu8Vy0AbCdEfGhI" };
            var tracker = new ActivityStateTracker(settings.DeviceId, settings.EffectiveHostName, hardwareMonitoringEnabled: true);
            tracker.RecordMouseMove();
            tracker.RecordMouseClick();
            tracker.UpdateHardwareMetrics(new HardwareMetrics(23.4, 9830, 16384, 60.0, DateTimeOffset.UtcNow));

            using var lockWatcher = new SessionLockWatcher(tracker, () => true);
            var broadcaster = new ActivityBroadcaster(tracker, new LightweightHardwareSampler());
            var executor = new RemoteCommandExecutor(lockWatcher, tracker);
            var relay = new RelayBridgeClient(() => settings, broadcaster, executor);

            using var form = new StatusForm(() => settings, _ => { }, broadcaster, tracker, relay);
            form.Show();
            Application.DoEvents();
            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
            bitmap.Save(outputPath, ImageFormat.Png);
            form.Dispose();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Console.WriteLine($"Dashboard preview written: {outputPath}");
    }
}
