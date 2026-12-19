# Hawks's DP-12

The Standard Manufacturing DP-12 is a twin-barrel, pump-action 12-gauge shotgun for SPT 4.1.6. Each trigger press fires one shell. With both chambers loaded, you get two shots before you need to pump. The twin magazine tubes hold 14 shells, with room for two more in the chambers.

Prapor sells the black and flat dark earth builds at loyalty level 1 for 75,000 rubles each. Both come with the standard barrel assembly, a matching handguard and the 14-round magazine.

## Parts

- Four barrel assemblies and two pairs of chokes
- Four handguards in black and FDE
- Left and right M-LOK rail sections in three lengths and both finishes

The chokes mount on the barrel assembly. The foregrip follows the moving handguard.

## Code

The server registers the weapon, parts, trader offers and bot pools. The client handles the two chambers, pump cycle and inventory operations. UI Fixes integration is optional.

- Server GUID — `team.aminus.dp12`
- Client GUID — `team.aminus.dp12.cycle`

The build script reads SPTRoot and compiles the server and client projects against the local SPT assemblies. The game assets are packaged separately in the release ZIP. Third-party assets remain the property of their respective owners.
