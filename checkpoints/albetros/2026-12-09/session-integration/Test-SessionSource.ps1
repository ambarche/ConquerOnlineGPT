$ErrorActionPreference = 'Stop'
$source = 'D:\CQ GPT\Albetros1.1 source'
$validation = 'D:\CQ GPT\Albetros-Validation'
$expected = [ordered]@{
    'Albetros.Game\Kernel.cs' = '509D2BA80FE18406F1588B6BFA0A9550C13332130AE09B39A6649AB0BB859EC1'
    'Albetros.Game\Managers\UserManager.cs' = 'ADBC87119BB614427F058976BD7CCFC435DF27EEC28EFF6CAA28D7B68EB6E53F'
    'Albetros.Game\Packet\PacketHandler.cs' = 'DA67F11A4A7E04441E2B0995B1EEC32F66E18E9805B0D05F1A11994D7BB04555'
    'Albetros.Login\Player.cs' = '0F66F06766781E3CBE56E06705CE9C6261EC68A5ABEE90CC1734D5E849377DCB'
    'Albetros.Login\LoginServer.cs' = '2B4C44697EB0E298621FE49889805FD9DBDCC9838177F6833BDCFEA83E5F1EC5'
}
foreach ($entry in $expected.GetEnumerator()) {
    $actual = (Get-FileHash -LiteralPath (Join-Path $source $entry.Key) -Algorithm SHA256).Hash
    if ($actual -ne $entry.Value) { throw "Source changed: $($entry.Key)" }
    Write-Output "SOURCE PASS $($entry.Key)"
}
$patches = [ordered]@{
    'Albetros.Game' = 'SessionRegistryRegression-20261209\SessionRegistryRegression.patch'
    'Albetros.Login' = 'LoginReceiveCleanup-20261209\LoginReceiveCleanup.patch'
}
foreach ($entry in $patches.GetEnumerator()) {
    Push-Location -LiteralPath (Join-Path $source $entry.Key)
    try {
        & git apply --reverse --check (Join-Path $validation $entry.Value)
        if ($LASTEXITCODE -ne 0) { throw "Patch verification failed: $($entry.Key)" }
        Write-Output "PATCH PASS $($entry.Key)"
    } finally { Pop-Location }
}
Write-Output 'SESSION_SOURCE_VERIFICATION PASS (5 files, 2 patches; no build or runtime tests)'