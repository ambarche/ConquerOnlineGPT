# The original client connects only to the login address in its Server.dat, 184.175.115.24.
# "on" gives that address to this PC, on the internal loopback interface, until the next restart.
# "off" removes it. Both ask Windows for administrator rights. Nothing else is changed.
# -Silent is only for the administrator's own hidden PowerShell: it writes nothing and answers with its exit code.
param([Parameter(Mandatory=$true)][ValidateSet('on','off','status')][string]$Action, [switch]$NoPrompt, [switch]$Silent)
$ErrorActionPreference = 'Stop'
$ip = '184.175.115.24'
$loopback = [Net.NetworkInformation.NetworkInterface]::LoopbackInterfaceIndex
function Find-Address { Get-NetIPAddress -AddressFamily IPv4 -IPAddress $ip -ErrorAction SilentlyContinue }
if ($Action -ne 'status') {
    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        # Hidden, because a click into a console window stops its output and with it the script.
        $admin = Start-Process "$PSHOME\powershell.exe" -Verb RunAs -WindowStyle Hidden -PassThru -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $Action -NoPrompt -Silent"
        # The launcher also bounds the lifetime of this helper, including consent time.
        if ($NoPrompt) { if (-not $admin.WaitForExit(130000)) { exit 1 } }
        else {
            $until = (Get-Date).AddSeconds(130)
            while (-not $admin.WaitForExit(500) -and (Get-Date) -lt $until -and [bool](Find-Address) -ne ($Action -eq 'on')) { }
        }
        if ($admin.HasExited -and $admin.ExitCode) { "Windows refused: error $($admin.ExitCode)." }
    } else {
        try {
            if ($Action -eq 'off') {
                Find-Address | Where-Object InterfaceIndex -eq $loopback | Remove-NetIPAddress -Confirm:$false -ErrorAction Stop
            } elseif (-not (Find-Address)) {
                New-NetIPAddress -InterfaceIndex $loopback -IPAddress $ip -PrefixLength 32 -SkipAsSource $true -PolicyStore ActiveStore -ErrorAction Stop | Out-Null
            }
        } catch {
            if ($Silent) {
                $code = $_.Exception.StatusCode
                if (-not $code) { $code = 1 }
                exit [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$code), 0)
            }
            # Started by an administrator: keep the window open so that the reason can be read.
            Write-Output "Windows refused: $($_.Exception.Message)"
            if (-not $NoPrompt) { Read-Host 'Press Enter to close' }
            exit 1
        }
    }
}
if ($Silent) { exit 0 }
$found = Find-Address
if ($found) { "ON: $ip belongs to this PC ($(@($found)[0].InterfaceAlias))." } else { "OFF: $ip is not on this PC." }
if (($Action -eq 'on' -and -not $found) -or ($Action -eq 'off' -and $found)) { Write-Output 'NOT DONE: Windows did not make the change.'; exit 1 }
