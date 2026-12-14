# 5517 portal entry and cleanup

Apply on top of fc255910 with powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Apply-Integrated5517.ps1 -Slice Portal from Integrated5517-20261214. Use the same Build-Integrated5517.ps1 and Stage-Integrated5517.ps1 -Run as Phoenix. Backups in Before\Portal.

Map arrivals after accepted jumps or steps consult the current map's PortalEnter records and resolve destinations via Handlers.Portal.FindPortal. The authenticated owner revalidates the map, position, registration, DMap and destination before ChangeMapCore. Explicit portal requests retain the original distance limit. Invalid requests no longer teleport a player to a fallback town. Terminal receives route through the one-shot session owner cleanup. Map object DXT3 decoding now uses the existing compatibility flag directly in the map-object path. No error-and-retry on every grass frame.

Source Misc\Portals.ini SHA-256 39648DF8EAF42A48EFD3AA543DAC84AD5A386FC80E1654CDA48FD64ED748BDCC. Verified 1011 entrance 5,376 to 1002 exit 958,555 after the real NPC approach and a DB restart. Other entries, including the bidirectional Phoenix and Ape portals, share that path but have no individual graphical receipt yet. No reverse routes generated. In particular, the 1002 to desert gate uses NPC 10054 instead of an inferred reverse portal. No additional city links or prices asserted.

The two fresh UI runs produced 18 and 15 checks with guest exit zero. See PortalReceipt.json and PortalBuild.log. The staged build has no host acceptance.
