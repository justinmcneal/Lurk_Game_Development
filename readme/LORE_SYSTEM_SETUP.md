# Lore System Setup

This project now includes a stage-aware lore paper system.

## What was added

- `LorePageSO`: single lore page definition (title/body/stage/monster context).
- `LoreCatalogSO`: list of pages available for distribution.
- `LorePlacement`: attach to each paper object in the scene.
- `LoreDistributionManager`: assigns pages to placements at runtime by level/stage.
- `LoreInteractionController`: player raycast + read interaction.
- `LoreReaderUI`: panel that displays page contents.
- `LoreProgress`: PlayerPrefs-backed discovery/read tracking.

## Files

- `Assets/_Core/Lore/LoreEnums.cs`
- `Assets/_Core/Lore/LorePageSO.cs`
- `Assets/_Core/Lore/LoreCatalogSO.cs`
- `Assets/_Core/Lore/LorePlacement.cs`
- `Assets/_Core/Lore/LoreDistributionManager.cs`
- `Assets/_Core/Lore/LoreInteractionController.cs`
- `Assets/_Core/Lore/LoreReaderUI.cs`
- `Assets/_Core/Lore/LoreProgress.cs`
- `Assets/UI/HUD/PromptUI.cs` (extended with context prompt support)

## Unity setup steps

1. Create lore assets:
- Create a `LoreCatalogSO` asset.
- Create one `LorePageSO` asset per paper entry.
- Set each page `Stage` to `Level1`, `Level2`, or `Level3`.
- Set `Required Monster Context`:
  - `None` for global lore
  - `MonsterA` for level 1 specific
  - `MonsterB` for level 2 specific
  - `Both` for level 3 dual-monster pages
- Add all pages to the catalog.

2. Place papers in each level scene:
- Add a collider to each paper object.
- Attach `LorePlacement`.
- Set `Placement Band`:
  - `CriticalPath`
  - `SideRoute`
  - `HighRisk`

3. Add manager per scene:
- Create an empty object (example: `LoreSystem`).
- Attach `LoreDistributionManager`.
- Assign the `LoreCatalogSO`.
- Set `Current Stage`:
  - Level 1 map -> `Level1`
  - Level 2 map -> `Level2`
  - Level 3 map -> `Level3`

4. Add player interaction:
- Attach `LoreInteractionController` to Player.
- Set `Lore Mask` to the layer used by lore paper colliders.
- Ensure Player has a Camera child assigned (or auto-found).

5. Add reader UI:
- Create a panel in HUD Canvas for reading.
- Attach `LoreReaderUI` and assign title/body/footer TMP fields.
- Assign this component in `LoreInteractionController`.

## Default level distribution

`LoreDistributionManager` auto-initializes defaults if none exist:

- Level 1: 5 critical, 2 side, 1 high-risk (MonsterA)
- Level 2: 4 critical, 2 side, 1 high-risk (MonsterB)
- Level 3: 2 critical, 2 side, 1 high-risk (Both)

You can override these values in Inspector per scene.

## Interaction behavior

- Look at paper -> HUD prompt: `Press E to read`.
- Press `E` -> reader opens.
- Press `E` or `Esc` again -> closes reader.
- Re-reading a page increments read count and can use repeat variants.

## Optional tuning ideas

- Keep oxygen draining while reading for risk.
- Mark rare pages as `HighRisk` placements.
- Use progressive repeat variants on Level 3 pages to imply adaptive entity learning.


Total Structure

Total pages: 20
Map 1 (Level 1, Monster A): 8 pages
Map 2 (Level 2, Monster B): 7 pages
Map 3 (Level 3, same map as Level 1, both monsters): 5 pages
Risk split target:
Critical path: 11
Side route: 6
High risk: 3
Map 1 (Level 1)
Goal: establish world, discovery, first containment failures.

ID	Title	Band	Suggested Placement	Narrative Purpose
L1-01	Expansion Charter	Critical	Spawn-adjacent corridor	Humanity arrives with optimism
L1-02	Dome Ecology Report	Critical	Terraforming control area	Moon colony systems and scale
L1-03	Subsurface Irregularity Log	Critical	Excavation access	First anomaly described scientifically
L1-04	Clearance Memo: Restricted Samples	Side	Office side room	Secrecy begins
L1-05	Specimen Handling Sheet A	Critical	Lab prep bench	Introduce perception-based behavior
L1-06	Audio Distortion Incident	Side	Comms rack alcove	“Being watched” starts
L1-07	Containment Revision 7	Critical	Security checkpoint	Protocols are failing
L1-08	Evacuation Queue Fragment	High Risk	Dead-end near noisy hazard	Facility collapse begins
Map 2 (Level 2)
Goal: contradictions, deeper experiments, Monster B rules.

ID	Title	Band	Suggested Placement	Narrative Purpose
L2-01	Parallel Site Briefing	Critical	Early hallway terminal desk	This map was a sister program
L2-02	Specimen Taxonomy Addendum	Critical	Biolab entrance	Monster classes expanded
L2-03	Optics Lab Trial Notes	Side	Observation booth	Looking behavior gets dangerous
L2-04	Noise Suppression Failure	Critical	Machinery service lane	Sound interaction escalates
L2-05	Contradictory Incident Pair (A)	Side	Admin archive shelf	Conflicting official record
L2-06	Contradictory Incident Pair (B)	Critical	Nearby secure locker	Confirms cover-up, not confusion
L2-07	Lunar Network Silence Order	High Risk	Final stretch before extraction	Official abandonment directive
Map 3 (Level 3, same as Map 1 with both monsters)
Goal: payoff, player-centric horror, adaptive hunter reveal.

ID	Title	Band	Suggested Placement	Narrative Purpose
L3-01	Reopened Corridor Marker	Critical	Familiar Level 1 route	Recontextualize known spaces
L3-02	Pursuit Correlation Sheet	Critical	Mid-map junction	Two entities reacting to one target
L3-03	Observer Profile Record	Side	Small hidden room	System is profiling the player
L3-04	Chosen Subject Annotation	Critical	Late run choke point	“It chose you” explicit reveal
L3-05	Final Directive (Redacted)	High Risk	Deep optional pocket	Endgame implication: runs are intentional
Cross-Map Story Threading Rules

Every map must answer one old question and create one new question.
Map 2 should contradict at least two Map 1 assumptions.
Map 3 should reinterpret at least three earlier pages.
Keep each page 60 to 130 words for run pacing.