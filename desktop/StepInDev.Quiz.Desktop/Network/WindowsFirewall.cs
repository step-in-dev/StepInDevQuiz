using System.ComponentModel;
using System.Text;

namespace StepInDev.Quiz.Desktop.Network;

public static class WindowsFirewall
{
    public const string RuleName = "StepInDev Quiz";
    public const int UacCancelledErrorCode = 1223;
    public const string PowerShellFileName = "powershell.exe";

    public static string BuildFirewallScript(string exePath)
    {
        var escaped = exePath.Replace("'", "''", StringComparison.Ordinal);
        return
            $"$exe = '{escaped}'{Environment.NewLine}" +
            $"netsh advfirewall firewall delete rule name=all program=\"$exe\"{Environment.NewLine}" +
            $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"$exe\" protocol=TCP enable=yes profile=any{Environment.NewLine}" +
            $"exit $LASTEXITCODE{Environment.NewLine}";
    }

    public static FirewallConfigResult Configure(
        string exePath,
        IElevatedProcessRunner runner,
        Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        if (!fileExists(exePath))
        {
            return FirewallConfigResult.ExeNotFound;
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"stepindev-quiz-fw-{Guid.NewGuid():N}.ps1");
        try
        {
            File.WriteAllText(
                scriptPath,
                BuildFirewallScript(exePath),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            var arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"";
            try
            {
                var exitCode = runner.Run(PowerShellFileName, arguments);
                return exitCode == 0 ? FirewallConfigResult.Success : FirewallConfigResult.Failed;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == UacCancelledErrorCode)
            {
                return FirewallConfigResult.Cancelled;
            }
            catch (Win32Exception)
            {
                return FirewallConfigResult.Failed;
            }
        }
        finally
        {
            try
            {
                File.Delete(scriptPath);
            }
            catch (IOException)
            {
                // Temp cleanup is best-effort.
            }
            catch (UnauthorizedAccessException)
            {
                // Temp cleanup is best-effort.
            }
        }
    }
}
