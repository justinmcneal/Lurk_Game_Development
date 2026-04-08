# Progressive Tutorial Setup (Lurk-V2)

This project now includes a progressive, gated tutorial system.
By default, it uses strict objective gating (`strictObjectiveGating = true`), so the player can only perform the action needed for the current step.

## What was added

- `Assets/Tutorial/Scripts/TutorialRuntimeGate.cs`
- `Assets/Tutorial/Scripts/TutorialProgressiveManager.cs`
- `Assets/Tutorial/Scripts/TutorialTriggerZone.cs`

Updated scripts to respect gates / emit tutorial events:

- `Assets/Player/Controller/PlayerMotor.cs`
- `Assets/Player/Controller/PlayerInputReader.cs`
- `Assets/Player/Combat/AttackController.cs`
- `Assets/Player/Inventory/PickupController.cs`
- `Assets/Player/Inventory/ThrowController.cs`
- `Assets/Player/Inventory/BackpackController.cs`
- `Assets/UI/Menus/PauseMenuUI.cs`
- `Assets/_Core/GameState/TerminalInteract.cs`
- `Assets/_Core/Oxygen/OxygenTank.cs`

## Quick scene wiring (TutorialScene)

1. Open `Assets/Scenes/TutorialScene.unity`.
2. Create an empty GameObject named `TutorialManager`.
3. Add `TutorialProgressiveManager` component.
4. Ensure Player has tag `Player`.
5. Press Play.

The manager auto-finds player systems and auto-creates tutorial UI if none is assigned.

On first start in `TutorialScene`, the game begins paused with a briefing overlay.
Press `Enter` (or Left Click) to start the tutorial and unpause gameplay.

## Default step flow

1. Move 6 meters (`W/A/S/D`)
2. Look around (mouse)
3. Jump once (`Space`)
4. Sprint 2 seconds (`Left Shift`)
5. Crouch 1.5 seconds (`Left Ctrl`)
6. Pause and resume (`Esc`, then `Esc`)
7. Force phase to `Scout` and show Scout briefing (`Enter`)
8. Scout task: pick up item (`E`)
9. Scout task: open then close backpack (`B`)
10. Force phase to `Escalate` and show Escalate briefing (`Enter`)
11. Escalate task: throw item (`G`)
12. Escalate task: sprint 2 seconds (`Left Shift`)
13. Force phase to `Chaos` and show Chaos briefing (`Enter`)
14. Chaos task: attack once (`LMB`)
15. Final task: interact with terminal (`E`)

Each step progressively unlocks actions. Locked actions are ignored until unlocked.
Phase transitions are tutorial-driven via `TutorialStepDefinition.escalationPhaseName`.

## Optional: Trigger-zone objectives

If you want a location-based step:

1. Add collider GameObject and set `Is Trigger = true`.
2. Add `TutorialTriggerZone` script.
3. Set `triggerId` (example: `reach_hallway`).
4. In `TutorialProgressiveManager`, set a step objective to `ReachTrigger` and use the same `triggerId`.

## Save/reset behavior

- Progress key: `tutorial_current_step_index` in PlayerPrefs.
- To clear progress:
  - Toggle `Reset Save On Play` on `TutorialProgressiveManager`, or
  - Use context menu `Reset Tutorial Save` on component.

