# Map 2 and Map 3 Story Lore Setup

This guide covers how to add story lore entries for **Map 2 (Level2)** and **Map 3 (Level3)** using the existing lore system.

## Goal

- Map 2: reveal deeper single-monster narrative and escalation clues.
- Map 3: deliver combined/overlap narrative that connects both monster contexts and endgame mystery.

## Prerequisites

- Lore system already set up (see `readme/LORE_SYSTEM_SETUP.md`).
- Existing assets:
  - `LorePageSO`
  - `LoreCatalogSO`
  - `LorePlacement`
  - `LoreDistributionManager`

## Stage Rules

Use these required values when creating lore pages:

- **Map 2 pages**
  - `Stage`: `Level2`
  - `Required Monster Context`: `MonsterB` (or `None` for global pages)

- **Map 3 pages**
  - `Stage`: `Level3`
  - `Required Monster Context`: `Both` (or `None` for universal/endgame pages)

## Recommended Lore Count

Keep pacing readable while preserving tension:

- Map 2: `7` pages total
  - 4 `CriticalPath`
  - 2 `SideRoute`
  - 1 `HighRisk`

- Map 3: `5` pages total
  - 2 `CriticalPath`
  - 2 `SideRoute`
  - 1 `HighRisk`

## Content Design Checklist

For each lore page, define:

- `Title`: short, memorable, hint-based.
- `Body`: 1 to 3 short paragraphs (avoid long walls of text).
- `Footer/Tag`: date, author initials, station code, or distress marker.
- `Narrative Function`:
  - Worldbuilding
  - Threat foreshadowing
  - Objective clue
  - Twist/reveal

## Writing Template (Copy per page)

```text
Page ID: lore_lvl2_01
Stage: Level2
Context: MonsterB
Placement Band: CriticalPath

Title: [Short title]
Body:
[Paragraph 1: observation]
[Paragraph 2: implication or warning]
[Optional Paragraph 3: clue/twist]

Footer Tag: [timestamp / signature]
Narrative Function: [foreshadowing / clue / reveal]
```

For Map 3, switch to:

```text
Stage: Level3
Context: Both
```

## Suggested Story Arc

### Map 2 (Level2)

1. Operational logs start showing pattern anomalies.
2. Survivor notes suggest intelligence/adaptation in threat behavior.
3. Facility records contradict official mission brief.
4. Final page points toward cross-entity linkage before Map 3.

### Map 3 (Level3)

1. Combined evidence confirms shared origin or coordinated behavior.
2. Environmental logs imply active learning from player actions.
3. Final notes reframe earlier maps and set up late-game interpretation.

## Unity Authoring Steps

1. Create new `LorePageSO` assets for Map 2 and Map 3.
2. Fill fields using the stage/context rules above.
3. Add all new pages to your main `LoreCatalogSO`.
4. In Map 2 scene:
   - Place paper objects and add `LorePlacement`.
   - Set placement bands to match your planned pacing.
   - Ensure `LoreDistributionManager.Current Stage = Level2`.
5. In Map 3 scene:
   - Place paper objects and add `LorePlacement`.
   - Ensure high-risk slot is in a dangerous route.
   - Ensure `LoreDistributionManager.Current Stage = Level3`.
6. Play test both maps and verify:
   - Correct stage filtering
   - Correct context filtering
   - No duplicate-heavy distribution in critical path

## QA Pass (Fast)

- All Map 2 pages appear only in `Level2` runs.
- All Map 3 pages appear only in `Level3` runs.
- `Both` context pages do not leak into Level1/Level2-only context pools.
- Readability check: each page readable within 8 to 20 seconds.
- Tone consistency: Map 2 = investigative dread, Map 3 = convergence/revelation.

## Naming Convention

Use consistent IDs for maintenance:

- Map 2: `lore_lvl2_01` ... `lore_lvl2_07`
- Map 3: `lore_lvl3_01` ... `lore_lvl3_05`

Title examples:

- `Shift Log 14-B`
- `Audio Transcript: Bay 3`
- `Maintenance Note (Unsigned)`
- `Quarantine Addendum`

## Optional Next Upgrade

If you want stronger narrative continuity, add a lightweight `LoreChainId` field to `LorePageSO` so pages can belong to explicit story chains (for example: `origin_chain`, `widow_chain`, `final_chain`).
