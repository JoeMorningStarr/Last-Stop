# Last Stop - Chapter 1 slice (market)

Unity 2022.3 project, Built-in render pipeline, legacy Input Manager, uGUI.

## Run it
1. Unity Hub > Add > select this `LastStop` folder > open with 2022.3.x.
2. The first import takes a few minutes. Setup then runs by itself and opens `Assets/LastStop/Scenes/Market.unity`.
   If it does not, use the menu **Last Stop > Build Scene**.
3. Press Play.

## Controls
Keyboard: WASD move, Shift run, Left mouse punch chain, Right mouse heavy, F combo, Q dodge, E block (tap just before a hit = parry), Space jump, Ctrl crouch (hold), 1 medkit, 2 power-up, G special (energy bar full), Esc pause.
PS4 controller: left stick move, Square punch, Triangle heavy, Circle combo, Cross jump, R2 dodge, L1 run, R1 block/parry, L2 crouch, R3 special, D-pad left medkit, D-pad right power-up, Options pause. F1 switches controller layout, F2 shows a controller test.

## What is in this slice
- The old market: rooms A to E plus the boss court, four fights, two boarded-up secret yards, a main menu.
- Basic, Fast and Heavy enemies and the Market Boss, each with its own speed, health, attacks and timing (`Scripts/Tuning.cs`).
- Health bars, score, combo counter, win and lose screens, generated sound effects.

## Known placeholders and limits
- Basic enemy = `CharacterB` model tinted orange. Fast enemy = `BoxerV2` model tinted yellow. No models were supplied for them.
- All fighters share the supplied Mixamo boxer animation set; differences come from timing and behaviour.
- Attack contact times in `Tuning.cs` are estimates and have not been checked against the clips on screen.
- Ground, kerbs and crates are simple boxes. Buildings and props come from the supplied Kenney kits.
- The street is built by code at startup (`Scripts/LevelBuilder.cs`), not hand-placed in the scene.
- Not included yet: tutorial, story, menu, pickups, breakables, music, standalone build.
- Nothing here has been compiled or played yet at the time of writing.

## Sources
Characters and Mixamo animations: supplied in the handoff. Environment: Kenney City Kit Commercial, City Kit Roads, Building Kit (CC0) and Modular Streets (see the txt files beside each kit).
