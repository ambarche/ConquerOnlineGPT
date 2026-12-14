# Eight channels on the graphical E client

F is a separate test directory for the pinned binaries from c7336a4d555b7496b9b3728c22d994ff963b2c94. The only edits are the guest and probe. Prepare-Channels5517.ps1 records the preparation body run inline on Ambaroski. It reads the locally pinned ChatRealmRegression/Program.cs and reuses only the original participants, authentication, observation and team helpers. No new login implementation, account access or game command. No new production client, Game, launcher, database, trust or server configuration.

The original 5517 client and the copied runtime passed all six binary pins, plus both server files and the scripts. Graphical probe build clean. TLS and catalog signature verified 1797280349. Guest Run-20261214-213232-142 authenticated one graphical client and three protocol peers per viewport, using only isolated test characters. Actual pointer selections in Chat, keyboard text and Enter. Team formed via the previous verified exchange, with disposable Friend, Guild and Clan memberships. Gameplay position and money stayed the same.

| Test | Result |
|---|---|
| 1024×768 and 800×600 | 71 + 71 graphical assertions PASS. Counts include setup and repeated viewport checks |
| Talk | Real sender replaced the untrusted alias on both receiving sessions |
| Whisper, Team, Guild, Clan, Friend | Intended peer received. Outsider and Service accounts excluded |
| World | Both observers received |
| Service | The isolated authorized recipient received a Whisper. Other peers excluded. The graphical client displayed server confirmation |
| Restart | Service audit persisted after isolated DB and realm restart, second audit then verified, all four accounts signed back in |
| Shutdown | Eight session cleanups, two graceful stops, zero guest listeners after each, exit 0 |

**Visual FAIL despite successful routing.** Inspecting both captures at x=254, y=height-67, size 46×19 exposed three incorrect captions. The default 2000 sprite H actually reads Friend. The 2009 sprite F reads Service. The 2014 sprite G reads Talk. Whisper, Team and Guild match. Clan and World show text. ModeReadback.bmp SHA256 AFF8049AB5C88015ACB8B6417823A7D07B2356BAAE607620BB1D85E6B82E5D89 remains on the machine, as do all 16 screenshots. Each source frame is hashed in Channels-Evidence.log. ChannelReadback.csv records the received overlay, no assertion of caption correctness. Resolve the mapping in the existing artwork owner and check the affected normal, pressed and menu states. No owner QA change or host activation.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214F'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice ChannelView
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Channels5517.ps1" -Run
# After SANDBOX_EXIT
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-IntegratedChannels5517.ps1"
~~~

Rollback is limited to the isolated F workspace and launcher. Backups of both patched input files were checked against the before-hashes. The independent E launcher and test inputs are unchanged. All evidence is normalized text.
