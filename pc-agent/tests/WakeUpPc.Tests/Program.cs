using WakeUpPc.Tests;

var renderIndex = Array.IndexOf(args, "--render-dashboard");
if (renderIndex >= 0 && renderIndex + 1 < args.Length)
{
    DashboardPreview.Render(args[renderIndex + 1]);
    return 0;
}

var tests = new (string Name, Func<Task> Run)[]
{
    ("WolPacketBuilder & TokenAuthenticator", () => { WolPacketBuilderTests.RunAll(); return Task.CompletedTask; }),
    ("QR Code Encoder & Pairing URI (fixtures decoded by ZXing in the Android tests)", () => { QrPairingTests.RunAll(args.Contains("--write-qr-fixtures")); return Task.CompletedTask; }),
    ("ActivityStateTracker, Lock, Hardware & SettingsStore", () => { ActivityStateTrackerTests.RunAll(); return Task.CompletedTask; }),
    ("RelayHub Security & AgentWebHost Live HTTP/WebSocket Integration", RelayAndWebHostIntegrationTests.RunAllAsync)
};

var passed = 0;
var failed = 0;

foreach (var (name, run) in tests)
{
    try
    {
        await run();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[FAIL] {name}: {ex}");
        failed++;
    }
}

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
