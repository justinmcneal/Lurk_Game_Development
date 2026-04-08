# Poto Implementation Guide (Visual Stalker, No Vents)

This guide documents how to implement and tune **Specimen 002 "Poto"** in LURK based on the current design:

- Vision-based hunter (not noise-based)
- Deaf to noise decoys
- Countered by **remote stun** only
- Teleports for ambush **without vent nodes**

---

## 1. Current Script

Core AI script:

- `Lurk-V2/Assets/Monster/POTO/PotoBrain.cs`

What it currently does:

- Uses line-of-sight + FOV + range detection
- Supports `IStaggerable` so remote attacks can stagger it
- Uses escalation phase gating (`Dormant`, `Idle`, `Hunt`)
- Teleports around player on cooldown using NavMesh sampling
- Does **not** subscribe to `NoiseBus` (deaf behavior)

---

## 2. Scene/Prefab Setup

There is no finalized Poto prefab yet, so set it up like this:

1. Create `Poto` GameObject from one of the model FBX files in:
   - `Lurk-V2/Assets/Monster/POTO/POTO/`
2. Add components:
   - `NavMeshAgent`
   - `PotoBrain`
   - Animator (optional at first, recommended after behavior works)
3. Tag player object as `Player` (already expected by script).
4. Ensure your level has a baked NavMesh (teleport and chase both rely on NavMesh).
5. Assign `EscalationManager` in `PotoBrain` (or let it auto-find).

---

## 3. PotoBrain Inspector Tuning

Recommended starting values:

- **Vision**
  - `visionRange`: `50-60`
  - `viewAngle`: `100-120`
  - `loseSightGraceSeconds`: `1.0-1.5`
- **Teleport**
  - `enableTeleportAmbush`: `true`
  - `teleportCooldown`: `9-12`
  - `minTeleportDistanceFromPlayer`: `7`
  - `maxTeleportDistanceFromPlayer`: `16`
  - `teleportProbeAttempts`: `8-12`
- **Activation**
  - `useEscalationActivation`: `true` (recommended for progression pacing)

If Poto feels unfair:

- Increase `teleportCooldown`
- Reduce `visionRange`
- Reduce `viewAngle`

If Poto feels weak:

- Lower `teleportCooldown`
- Raise `visionRange`
- Increase `loseSightGraceSeconds`

---

## 4. Counterplay Rules (Design Lock)

To keep Poto identity consistent:

- Keep Poto deaf (no `NoiseBus` reaction).
- Do not add audio lure logic.
- Keep `IStaggerable` enabled so remote remains the primary counter.

Related files:

- `Lurk-V2/Assets/_Core/IStaggerable.cs`
- `Lurk-V2/Assets/Player/Combat/WeaponItem.cs`

---

## 5. Test Checklist

Use this after adding Poto to a level:

1. Poto does not react to footsteps/throws/noise events.
2. Poto enters Hunt only on visual contact.
3. Breaking line-of-sight for grace duration drops him back to Idle.
4. Poto teleports near player after cooldown (without any vent objects).
5. Remote attack staggers Poto and interrupts movement.
6. No NavMesh errors in Console during chase/teleport.

---

## 6. Known Integration Notes

- Teleport requires valid nearby NavMesh; bad NavMesh coverage will cause fewer teleports.
- If `lineOfSightMask` blocks player detection unexpectedly, verify player layer and occluder layers.
- If Poto should always be active for testing, set `useEscalationActivation` to `false`.

---

## 7. Optional Next Improvements

- Add `PotoKillTrigger` for melee damage contact.
- Add Poto-specific UI warning (`"Poto sees you..."`).
- Add animation state driver for idle/hunt/teleport transitions.
- Add VFX/SFX burst at teleport origin/destination for readability.
