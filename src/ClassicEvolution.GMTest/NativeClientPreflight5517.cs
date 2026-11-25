using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.Protocol5517;

internal static class NativeClientPreflight5517
{
    public static int Run(string clientDirectory)
    {
        Client5517ArtifactEvidence files = ClientArtifactAttestation5517.Inspect(clientDirectory);
        string signatureStatus = files.ExactAuditedFiles
            ? InspectWindowsSignature(Path.Combine(Path.GetFullPath(clientDirectory), "Conquer.exe"))
            : "not_checked_because_artifacts_differ";
        bool activeDefaultGateway = HasActiveIpv4DefaultGateway();

        // This command can only report evidence. It cannot prove an isolated VM
        // redirect or authorize launch of an old client with an untrusted signer.
        // Those gates require separate physical, reviewed evidence.
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            status = "BLOCKED",
            artifactStatus = files.Status,
            files.ExactAuditedFiles,
            files.ClientVersion,
            authenticodeStatus = signatureStatus,
            hasActiveIpv4DefaultGateway = activeDefaultGateway,
            endpointIsolation = "not_verified",
            nativeClientExecuted = false,
            clientFilesChanged = false,
            networkConfigurationChanged = false,
            readyForNativeClientLaunch = false
        }));
        return 3;
    }

    private static bool HasActiveIpv4DefaultGateway()
    {
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            try
            {
                if (adapter.GetIPProperties().GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(gateway.Address)))
                    return true;
            }
            catch (NetworkInformationException)
            {
                // Unknown state is not proof of isolation.
                return true;
            }
        }
        return false;
    }

    private static string InspectWindowsSignature(string file)
    {
        if (!OperatingSystem.IsWindows()) return "not_windows";
        try
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(windows, "System32", "WindowsPowerShell",
                    "v1.0", "powershell.exe"),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-NonInteractive");
            start.ArgumentList.Add("-Command");
            start.ArgumentList.Add(
                "$ErrorActionPreference='Stop'; " +
                "(Get-AuthenticodeSignature -LiteralPath $env:CCE5517_PREFLIGHT_EXE).Status.ToString()");
            start.Environment["CCE5517_PREFLIGHT_EXE"] = file;
            using Process? process = Process.Start(start);
            if (process is null) return "unavailable";
            if (!process.WaitForExit(15_000))
            {
                process.Kill(entireProcessTree: true);
                return "timeout";
            }
            string status = process.StandardOutput.ReadToEnd().Trim();
            return process.ExitCode == 0 && status is
                ("Valid" or "NotSigned" or "HashMismatch" or "NotTrusted" or
                 "UnknownError" or "Incompatible")
                ? status
                : "unavailable";
        }
        catch (Exception error) when (error is IOException or InvalidOperationException
            or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return "unavailable";
        }
    }
}
