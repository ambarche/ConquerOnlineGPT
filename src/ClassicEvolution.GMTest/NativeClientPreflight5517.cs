using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.Protocol5517;

public static class NativeClientPreflight5517
{
    public static int Run(string clientDirectory)
    {
        Client5517ArtifactEvidence files = ClientArtifactAttestation5517.Inspect(clientDirectory);
        SignatureInspection signature = files.ExactAuditedFiles
            ? InspectWindowsSignature(Path.Combine(Path.GetFullPath(clientDirectory), "Conquer.exe"))
            : new SignatureInspection("not_checked_because_artifacts_differ",
                "signature_not_verified");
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
            authenticodeStatus = signature.Status,
            authenticodeDiagnostic = signature.Diagnostic,
            pinnedServerDatExternalIpv4 = files.ExactAuditedFiles ? "208.96.34.46" : null,
            originalClientEndpointIsPrivateGmtest = false,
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

    /// <summary>
    /// Classifies OS-provided signature evidence without overriding Windows trust.
    /// A "Valid" signature would not make an external 5517 endpoint safe.
    /// </summary>
    public static string ClassifyAuthenticodeDiagnostic(string status, string message)
    {
        if (message.Contains("revok", StringComparison.OrdinalIgnoreCase))
            return "certificate_revoked";
        return status switch
        {
            "Valid" => "signature_valid",
            "not_windows" or "unavailable" or "timeout" => "signature_not_verified",
            _ => "signature_untrusted"
        };
    }

    private sealed record SignatureInspection(string Status, string Diagnostic);

    private static SignatureInspection InspectWindowsSignature(string file)
    {
        if (!OperatingSystem.IsWindows())
            return new SignatureInspection("not_windows", "signature_not_verified");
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
                "$s=Get-AuthenticodeSignature -LiteralPath $env:CCE5517_PREFLIGHT_EXE; " +
                "[Console]::Out.WriteLine($s.Status.ToString()); " +
                "[Console]::Out.WriteLine($s.StatusMessage)");
            start.Environment["CCE5517_PREFLIGHT_EXE"] = file;
            using Process? process = Process.Start(start);
            if (process is null)
                return new SignatureInspection("unavailable", "signature_not_verified");
            if (!process.WaitForExit(15_000))
            {
                process.Kill(entireProcessTree: true);
                return new SignatureInspection("timeout", "signature_not_verified");
            }
            string[] lines = process.StandardOutput.ReadToEnd()
                .Split(Environment.NewLine.ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
            string status = lines.FirstOrDefault() ?? "unavailable";
            if (process.ExitCode != 0 || status is not
                ("Valid" or "NotSigned" or "HashMismatch" or "NotTrusted" or
                 "UnknownError" or "Incompatible"))
                return new SignatureInspection("unavailable", "signature_not_verified");
            string message = string.Join(" ", lines.Skip(1));
            return new SignatureInspection(status,
                ClassifyAuthenticodeDiagnostic(status, message));
        }
        catch (Exception error) when (error is IOException or InvalidOperationException
            or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return new SignatureInspection("unavailable", "signature_not_verified");
        }
    }
}
