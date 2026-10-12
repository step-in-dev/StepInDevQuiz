using System.ComponentModel;
using System.Runtime.Versioning;

namespace StepInDev.Quiz.Desktop.Network;

[SupportedOSPlatform("windows")]
public sealed class WindowsElevatedProcessRunner : IElevatedProcessRunner
{
    public int Run(string fileName, string arguments)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
        };

        using var process = System.Diagnostics.Process.Start(startInfo);
        if (process is null)
        {
            throw new Win32Exception(1, "Failed to start the elevated process.");
        }

        process.WaitForExit();
        return process.ExitCode;
    }
}
