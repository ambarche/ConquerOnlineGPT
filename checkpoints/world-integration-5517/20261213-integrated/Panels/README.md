# Original HUD panels and keyboard bindings

Source immediately follows the 7120f243a7b37163146397eccb26cf2cbe15c004 travel patch. The Ambaroski world integration directory is the source root. Server, Input and ProbeProject belong to Integrated5517-20261213. All delta manifests refer to LF files with one final newline. Use the four ordered deltas or the combined diff. Do not apply both. Existing host test scripts are in the sibling HostTest directory.

The local 5517 GUI files place Dialog7 inside Dialog6, and Dialog12 at x=754 or x=530. The original NPC portrait table and script action Pic select Face1 and Face7. The bounded image loader draws real magic and inventory icons. The shown skill can be assigned to a slot while Skills is open. The ten visible quickbar keys share the mouse selection path. The platform assembly is pinned for the guest. No DDS or private runtime data is included.

The 005238-040 build log and 68 + 26 graphical checks predate the last control correction. Framebuffer inspection showed that Button41 actually displays Friend despite its ANI filename. SkillKeys corrects this and routes Skills through the selected-skill hitbox. The later 68 + 28 run 005730-348, log SHA-256 CCCDF286D122544CEE4FEDCE18ED693A575A27C7F0383B2FFC028A0169437080, is attested in docs/STATUS.md at 384664b4e644125faa166b88b0b5510d6c0beec3. The original log is on Ambaroski. No repeat is claimed. The original owner verdicts and incomplete qualification still apply.

The source application sequence used on Windows was as follows. It requires the local original resources and backup tree. These commands describe the prior execution and should not be run over an already patched workspace.

```powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261213'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Extract-Hud.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice RolePanels
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice PanelCulture
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice PanelProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice SkillKeys
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
```
Build, apply and stage scripts here are their final versions at SkillKeys. Restore the verified Before copies in reverse order for rollback. The updated host candidate remains subject to independent Sandbox and host qualification.
