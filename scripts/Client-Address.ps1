# The original client connects only to the login address in its Server.dat, 184.175.115.24.
# "on" gives that address to this PC, on the internal loopback interface, until the next restart.
# "off" removes it. Both ask Windows for administrator rights. Nothing else is changed.
param([Parameter(Mandatory=$true)][ValidateSet('on','off','status')][string]$Action, [switch]$NoPrompt)
$ErrorActionPreference = 'Stop'
$ip = '184.175.115.24'
$loopback = [Net.NetworkInformation.NetworkInterface]::LoopbackInterfaceIndex
function Find-Address { Get-NetIPAddress -AddressFamily IPv4 -IPAddress $ip -ErrorAction SilentlyContinue }
if ($Action -ne 'status') {
    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        $options = if ($NoPrompt) { "$Action -NoPrompt" } else { $Action }
        Start-Process "$PSHOME\powershell.exe" -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $options"
    } else {
        try {
            if ($Action -eq 'off') {
                Find-Address | Where-Object InterfaceIndex -eq $loopback | Remove-NetIPAddress -Confirm:$false
            } elseif (-not (Find-Address)) {
                New-NetIPAddress -InterfaceIndex $loopback -IPAddress $ip -PrefixLength 32 -SkipAsSource $true -PolicyStore ActiveStore | Out-Null
            }
        } catch {
            # Keep the administrator window open so that the reason can be read.
            Write-Output "Windows refused: $($_.Exception.Message)"
            if (-not $NoPrompt) { Read-Host 'Press Enter to close' }
            exit 1
        }
    }
}
$found = Find-Address
if ($found) { "ON: $ip belongs to this PC ($(@($found)[0].InterfaceAlias))." } else { "OFF: $ip is not on this PC." }
if (($Action -eq 'on' -and -not $found) -or ($Action -eq 'off' -and $found)) { Write-Output 'NOT DONE: Windows did not make the change.'; exit 1 }
