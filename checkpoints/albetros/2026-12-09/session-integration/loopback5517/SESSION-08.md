# SESSION-INTEGRATION-08 — realm TLS repair
Base: 31cff5add1351e648db8d5ccb3d080c2c6c3081e.
Owner console confirms LOOPBACK_CHECK PASS and managed 5517 window opens; authenticated realm discovery rejected. Actual local source/metadata confirms existing PrivateRealmHost leaf expired 2026-11-28 16:36 local; its old CA also expired and differs from embedded client CA. Existing pinned recovery CA A06ECD6BFF1FCFAD6ED801ECFF62F42E980EFC8F valid through 2027-02-26; signing key locally available. Renewed localhost leaf E73D32FBC56B4B16E49BFB19EC29DF348468196A valid until 2027-01-08 16:07 local; new RealmTlsPublic folder under Session08-Realm-20261209, public CA copied from exact embedded certificate, SHA256 DDD405ED4FBE869515B8272C7542920F0D897B8A31670EEAF54D8AAEA14CA834. No private key export, OS root trust or validation changes. Old host/config unchanged. No new host or client run yet. Existing host generates fresh signing key on restart, so fresh authority and client build required.
Game/Login launcher: actual isolated source still contains review-only rejection, previous manifest rights/runtime trust incomplete; historical rejected runtime operation not recreated or delegated. No launcher changes/rebuild, no game startup/DB changes or repeated tests. Owner check proves hashes, not containment or runtime trust. Native 5987 remains reserve.
## Independent client-side test
Close client and stop old PrivateRealmHost with Ctrl+C in its own console. Then start the existing supported localhost catalog host using renewed certificate:
```powershell
$h = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
& "$h\dotnet\dotnet.exe" "$h\PrivateRealmHost\bin\Release\net10.0\PrivateRealmHost.dll" "$h\Session08-Realm-20261209\Realm"
```
When PRIVATE_REALM_READY, keep host open; in ordinary authorized PowerShell:
```powershell
Set-Location 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517'
.\Build-5517LocalClient.ps1 -AuthorityFile 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\Session08-Realm-20261209\Realm\authority.json'
```
Use output path from build receipt and existing --content-root / display args to check realm list. No TLS or signing bypass. No login acceptance until independent runtime disposition is established.
