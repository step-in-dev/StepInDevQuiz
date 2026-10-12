using System.ComponentModel;
using NUnit.Framework;
using StepInDev.Quiz.Desktop.Network;

namespace StepInDev.Quiz.Desktop.Tests.Network;

[TestFixture]
public class WindowsFirewallTests
{
    [Test]
    public void Configure_WhenExeMissing_DoesNotRunElevatedProcess()
    {
        var runner = new FakeElevatedProcessRunner();

        var result = WindowsFirewall.Configure(
            Path.Combine("C:", "missing", "StepInDev.Quiz.Desktop.exe"),
            runner,
            _ => false);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(FirewallConfigResult.ExeNotFound));
            Assert.That(runner.CallCount, Is.EqualTo(0));
        });
    }

    [Test]
    public void BuildFirewallScript_IncludesProgramOnBothNetshCommands()
    {
        var exePath = Path.Combine("C:", "Users", "Андрей", "My App", "bin", "StepInDev.Quiz.Desktop.exe");
        var script = WindowsFirewall.BuildFirewallScript(exePath);
        var lines = SplitNonEmptyLines(script);
        var netshLines = lines.Where(line => line.StartsWith("netsh ", StringComparison.Ordinal)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain(exePath));
            Assert.That(netshLines, Has.Length.EqualTo(2));
            Assert.That(netshLines, Has.All.Contain("program="));
            Assert.That(netshLines[0], Does.Contain("delete rule"));
            Assert.That(netshLines[0], Does.Contain("name=all"));
            Assert.That(netshLines[0], Does.Contain("program="));
            Assert.That(netshLines[1], Does.Contain("add rule"));
            Assert.That(netshLines[1], Does.Contain("protocol=TCP"));
            Assert.That(netshLines[1], Does.Contain("profile=any"));
            Assert.That(netshLines[1], Does.Contain(WindowsFirewall.RuleName));
            Assert.That(
                lines.Where(line => line.Contains("name=all", StringComparison.Ordinal)),
                Has.All.Contain("program="));
        });
    }

    [Test]
    public void Configure_WhenExeExists_RunsPowerShellFile()
    {
        var runner = new FakeElevatedProcessRunner { ExitCode = 0 };

        var result = WindowsFirewall.Configure(
            Path.Combine("C:", "app", "bin", "StepInDev.Quiz.Desktop.exe"),
            runner,
            _ => true);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(FirewallConfigResult.Success));
            Assert.That(runner.CallCount, Is.EqualTo(1));
            Assert.That(runner.FileName, Is.EqualTo(WindowsFirewall.PowerShellFileName));
            Assert.That(runner.Arguments, Does.Contain("-File"));
        });
    }

    [Test]
    public void Configure_WhenExitCodeIsNonZero_ReturnsFailed()
    {
        var runner = new FakeElevatedProcessRunner { ExitCode = 1 };

        var result = WindowsFirewall.Configure(
            Path.Combine("C:", "app", "bin", "StepInDev.Quiz.Desktop.exe"),
            runner,
            _ => true);

        Assert.That(result, Is.EqualTo(FirewallConfigResult.Failed));
    }

    [Test]
    public void Configure_WhenUacCancelled_ReturnsCancelled()
    {
        var runner = new FakeElevatedProcessRunner
        {
            ExceptionToThrow = new Win32Exception(WindowsFirewall.UacCancelledErrorCode)
        };

        var result = WindowsFirewall.Configure(
            Path.Combine("C:", "app", "bin", "StepInDev.Quiz.Desktop.exe"),
            runner,
            _ => true);

        Assert.That(result, Is.EqualTo(FirewallConfigResult.Cancelled));
    }

    [Test]
    public void Configure_WhenOtherWin32Exception_ReturnsFailed()
    {
        var runner = new FakeElevatedProcessRunner
        {
            ExceptionToThrow = new Win32Exception(5)
        };

        var result = WindowsFirewall.Configure(
            Path.Combine("C:", "app", "bin", "StepInDev.Quiz.Desktop.exe"),
            runner,
            _ => true);

        Assert.That(result, Is.EqualTo(FirewallConfigResult.Failed));
    }

    private static string[] SplitNonEmptyLines(string script)
    {
        return script.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
    }

    private sealed class FakeElevatedProcessRunner : IElevatedProcessRunner
    {
        public string? FileName { get; private set; }
        public string? Arguments { get; private set; }
        public int CallCount { get; private set; }
        public int ExitCode { get; init; }
        public Exception? ExceptionToThrow { get; init; }

        public int Run(string fileName, string arguments)
        {
            CallCount++;
            FileName = fileName;
            Arguments = arguments;
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            return ExitCode;
        }
    }
}
