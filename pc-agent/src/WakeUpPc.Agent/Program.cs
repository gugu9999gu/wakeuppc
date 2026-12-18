using System.Windows.Forms;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Tray;

namespace WakeUpPc.Agent;

internal static class Program
{
    private const string SingleInstanceMutexName = "Local\\WakeUpPcAgent_SingleInstance_V1";

    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "WakeUpPC Agent가 이미 시스템 트레이에서 실행 중입니다.",
                "WakeUpPC",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        var startMinimized = args.Any(arg => string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));
        var settingsStore = new AgentSettingsStore();
        Application.Run(new TrayApplicationContext(settingsStore, startMinimized));
    }
}
