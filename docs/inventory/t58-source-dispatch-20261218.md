# T58 exact-source attack dispatch - 2026-12-18
- Exact switch(packet.Action) extracted from Albetros.Game/Handlers/Attack/Handler.cs into isolated C# fixture.
- 8/8 assertions PASS for melee, magic, shoot, exact TargetId forwarding, unknown action and no cross-handler effects.
- Standalone /warnaserror+ C# build PASS; whole packet decode, live combat/cooldowns/network/runtime UNVERIFIED. No server or DB changes.
