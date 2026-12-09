# SESSION-INTEGRATION-06 - existing managed 5517
Current state: server pair and previous rollback pins 3/3; live files unchanged.
Separate loopback owner compiled (see Build/LoopbackOwnerBuildReceipt.json).
No deployment or runtime acceptance: prior authoritative integration manifest still has deploymentAllowed=false, rightsComplete=false. Do not alter those values to activate a test. Exact runtime trust/installation approval and the owner's isolated DB/rollback prerequisites must be resolved first. The localhost configuration candidates are not installed. The new owner still needs its reviewed managed MySQL runtime dependencies and application configuration staged and verified before execution.
## Client preparation (normal local execution only)
PowerShell window 1, use the existing host and its normal trusted certificate configuration:
$h = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$realm = Join-Path $h 'RealmSession06-20261209'
if(Test-Path -LiteralPath $realm){throw 'Choose a new unused realm output folder'}
& (Join-Path $h 'dotnet\dotnet.exe') (Join-Path $h 'PrivateRealmHost\bin\Release\net10.0\PrivateRealmHost.dll') $realm

Expect PRIVATE_REALM_READY. Keep this same host process open. Host creates a new P-256 signing key and catalog valid 8 hours. If its TLS/private-key prerequisite fails, report the error; no trust/certificate bypass.
PowerShell window 2 (normal approved script execution):
Set-Location 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517'
.\Build-5517LocalClient.ps1 -AuthorityFile 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\RealmSession06-20261209\authority.json'

Existing HeroWalkEvaluation remains unchanged. The source project is rebuilt using its documented embedded authority property; its new output path is printed and receipt written. Client functionality of current source vs historical HeroWalk build is not yet validated. Do not publish this local authority build. No credentials in arguments. Keep host running; a restart requires a matching authority.
## After permitted installation and reviewed runtime dependency staging
Install the exact three mapped EXEs together with the two machine-specific loopback config candidates; retain the verified EXE backups and back up original configs before replacement. Never overwrite if the old hashes differ. Use the loopback owner (not the native GUI) with --loopback-check then --loopback. Expected listeners: 127.0.0.1 ports 5816, 9959, 9960, owned by the launched processes. Existing dedicated recovery DB password is entered locally, not the transactional fixture password. No DB changes by preparation script. Only start the existing client using the fresh build's printed output path and documented --content-root, --window-size, --window-mode and --presentation. Login with an authorized test account, select/create character as appropriate, enter world, record map/position and authoritative movement; exit client and request graceful stop in the same owner console. Do not force-kill Game. Preserve logs and rollback on failure only after Game save/stop confirmed.
## Reserve: 5987
Existing GUI and native startup source unchanged. Native endpoint configuration is still empty, and earlier Server.dat/hook backups do not establish a supported native contract. No substitute hook/configuration or disabled verification. Next if 5517 cannot proceed: supported 5987 endpoint source and exact compatible client/runtime provenance, then actual login.