## 2026-12-03 - Native5987 BasicMovement live verification

- Active Game SHA256 C9DF736E289E8D15A847B43907FAF9DE0869E5FF163769780985664CA184C86A verified through Desktop Commander.
- Session at 20:51 UTC: DH and handoff accepted; native actions 74-78 and 96 processed. Five consecutive native_ping_reply 27/100 markers approximately 10 seconds apart. Screenshot shows character test, CentralPlain terrain, minimap and nonzero ping. Main HUD incomplete.
- No native_walk_accepted marker in inspected session; actual walking is UNVERIFIED. Jump still unsupported; screenshot shows client message You can't jump that far. 1151, item locations 13/14 and string request None remain unresolved.
- Client and both server processes responding when checked. No binary, credentials or config changes. Next: normal single left-click on adjacent tile without Ctrl, then inspect accepted walk marker and coordinates; qualify exact jump and remaining UI contracts independently.
