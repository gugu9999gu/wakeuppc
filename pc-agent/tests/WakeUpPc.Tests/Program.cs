using WakeUpPc.Tests;

var tests = new (string Name, Func<Task> Run)[]
{
    ("WolPacketBuilder & TokenAuthenticator", () => { WolPacketBuilderTests.RunAll(); return Task.CompletedTask; }),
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
