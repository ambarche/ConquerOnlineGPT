# GM-INTEGRATION-01: same-host network hardening only. Run in existing Administrator PowerShell.
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Administrator required' }
if ((Get-Process -Name 'Albetros.Game','Albetros.Login','StartAlbetros*' -ErrorAction SilentlyContinue) -or (Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue)) { throw 'Keep server stopped' }
$root = 'D:\CQ GPT\Albetros1.1 source'
$planPath = 'D:\CQ GPT\Albetros-Validation\GM-INTEGRATION-01-20261205\LauncherPinReview-20261205-194625\LeastPrivilegeFirewall.review-20261205.json'
if ((Get-FileHash -LiteralPath $planPath).Hash -ne '0FCC531AD2597F06B0636BF3F605AD5D10AF580723093842495DA6CBDF5B66B3') { throw 'Plan mismatch' }
$plan = Get-Content -LiteralPath $planPath -Raw | ConvertFrom-Json
$old = @($plan.originalProgramRules)
if ($old.Count -ne 4) { throw 'Unexpected original rule count' }
$roles = @('Game','Login')
$ports = @{Game=@(5816);Login=@(9959,9960)}
$ip = '169.254.68.168'
$adapter = 'vEthernet (New Virtual Switch)'
$ranges = @('0.0.0.0-127.0.0.0','127.0.0.2-169.254.68.167','169.254.68.169-255.255.255.255')
$names = @(foreach ($role in $roles) { "CE-GM-$role-InboundTCP"; "CE-GM-$role-BlockExternalIPv4"; "CE-GM-$role-BlockIPv6" })
foreach ($name in $names) {
    if (Get-NetFirewallRule -PolicyStore ActiveStore -Name $name -ErrorAction SilentlyContinue) { throw "Existing replacement rule: $name. Inspect before retry." }
}
foreach ($x in $old) {
    $r = Get-NetFirewallRule -PolicyStore PersistentStore -Name $x.name
    $a = $r | Get-NetFirewallApplicationFilter
    $p = $r | Get-NetFirewallPortFilter
    if ($a.Program -ne $x.program -or $p.Protocol -ne $x.protocol -or $r.Direction -ne 'Inbound' -or $r.Action -ne 'Allow') { throw 'Original rule mismatch' }
}
if (@(Get-NetFirewallProfile -PolicyStore ActiveStore | Where-Object { $_.Enabled -ne 'True' -or $_.DefaultInboundAction -ne 'Block' -or $_.AllowLocalFirewallRules -ne 'True' }).Count) { throw 'Effective firewall defaults differ' }
$created = @()
try {
    foreach ($role in $roles) {
        $program = Join-Path $root "Albetros.$role\bin\Debug\Albetros.$role.exe"
        $common = @{PolicyStore='PersistentStore';Program=$program;Profile='Any';Enabled='False'}
        $name = "CE-GM-$role-InboundTCP"
        New-NetFirewallRule @common -Name $name -DisplayName $name -Direction Inbound -Action Allow -Protocol TCP -LocalAddress $ip -RemoteAddress $ip -LocalPort $ports[$role] -InterfaceAlias $adapter -EdgeTraversalPolicy Block | Out-Null
        $created += $name
        $name = "CE-GM-$role-BlockExternalIPv4"
        New-NetFirewallRule @common -Name $name -DisplayName $name -Direction Outbound -Action Block -RemoteAddress $ranges | Out-Null
        $created += $name
        $name = "CE-GM-$role-BlockIPv6"
        New-NetFirewallRule @common -Name $name -DisplayName $name -Direction Outbound -Action Block -RemoteAddress '::/0' | Out-Null
        $created += $name
    }
    foreach ($name in $created | Where-Object {$_ -like '*-Block*'}) { Enable-NetFirewallRule -PolicyStore PersistentStore -Name $name | Out-Null }
    foreach ($x in $old) { Disable-NetFirewallRule -PolicyStore PersistentStore -Name $x.name | Out-Null }
    foreach ($name in $created | Where-Object {$_ -like '*-InboundTCP'}) { Enable-NetFirewallRule -PolicyStore PersistentStore -Name $name | Out-Null }
    foreach ($x in $old) { if ((Get-NetFirewallRule -PolicyStore ActiveStore -Name $x.name).Enabled -ne 'False') { throw 'Old rule still enabled' } }
    foreach ($name in $names) { if ((Get-NetFirewallRule -PolicyStore ActiveStore -Name $name).Enabled -ne 'True') { throw 'Replacement rule not effective' } }
    'FIREWALL_CHANGES_APPLIED'
    Get-NetFirewallRule -PolicyStore ActiveStore -Name $names | Format-Table DisplayName,Enabled,Direction,Action,EdgeTraversalPolicy -AutoSize
} catch {
    foreach ($name in $created | Where-Object {$_ -like '*-InboundTCP'}) { Disable-NetFirewallRule -PolicyStore PersistentStore -Name $name -ErrorAction SilentlyContinue | Out-Null }
    Write-Warning 'Partial policy possible. Server must remain OFF. Existing broad rules are not automatically re-enabled. Inspect before retry.'
    throw
}
# This script does not deploy or launch any artifact.
