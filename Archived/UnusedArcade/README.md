# Unused arcade mission code

These scripts and their Unity metadata were moved out of `Shooting_Game/Assets`
to preserve them without compiling them. They require gameplay APIs absent from
the current game (including `CompleteFinalBattle`, `ConfigureArcade`, and
`CreateMissionEnemy`). `Editor/ArcadeSmokeTest.cs` depends on the same feature.

The active HUD is `Shooting_Game/Assets/_project/Scripts/Game/MainPlayHud.cs`,
created by `GameManager.CreatePlayHuds()` for all three displays. The existing
gameplay and HUD code were left intact.

Do not move these scripts back into Assets without integrating their dependencies.
