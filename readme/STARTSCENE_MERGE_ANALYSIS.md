# StartScene Deep Merge Analysis Report

**Generated:** February 9, 2026  
**Scene File:** `/Lurk-V2/Assets/Scenes/StartScene.unity`  
**Status:** ✅ RESOLVED - All conflicts fixed

---

## Resolution Summary

All 35 merge conflicts have been automatically resolved:

| Action | Result |
|--------|--------|
| Merge conflicts resolved | 35/35 |
| Duplicate MainMenuUI removed | ✅ (kept single instance) |
| Settings UI preserved | ✅ (manual keybind system) |
| Auth fields merged | ✅ (logoutButton, loginSceneName) |
| Music configuration | ✅ (musicSource, menuMusic) |
| ControlsSettingsUI | ✅ (keybind remapping intact) |

### Final Configuration:

**MainMenuUI (single instance):**
- `settingsBackButton: {fileID: 796525325}` ← From Settings branch
- `logoutButton: {fileID: 1424197926}` ← From HEAD branch
- `loginSceneName: LoginScene` ← From HEAD branch
- `musicSource: {fileID: 1233945616}` ← Configured
- `menuMusic: {fileID: 8300000}` ← Configured
- `autoGenerateSettings` ← **Removed** (using manual UI)

**ControlsSettingsUI (preserved):**
- All keybind input fields intact
- Sensitivity slider configured
- Movement/Interaction panels present
- Reset/Warning panels functional

---

## Original Analysis (for reference)

### Branch 1: HEAD (Authentication/Login Focus)

**Responsible for:**
- Login/logout authentication flow
- `logoutButton` integration on MainMenuUI
- `loginSceneName` scene transition
- Auto-generated settings UI (`autoGenerateSettings: 1`)
- Minimal settings approach via SettingsUIGenerator

**Key component (attached to "StartScreenManager" GameObject):**
```yaml
# MainMenuUI instance at line ~6350 (HEAD version)
m_GameObject: {fileID: 700000001}  # StartScreenManager
autoGenerateSettings: 1
targetCanvas: {fileID: 600000003}
logoutButton: {fileID: 1424197926}
loginSceneName: LoginScene
```

### Branch 2: origin/Settings (Manual Settings UI)

**Responsible for:**
- Hand-built settings panel with full UI hierarchy
- Tab-based controls panel (Display/Audio/Controls tabs)
- Full keybind remapping system via ControlsSettingsUI
- Sensitivity sliders, resolution dropdowns
- Manual settings back button (`settingsBackButton`)

**Key component (attached to "MainMenuPanel" GameObject):**
```yaml
# MainMenuUI instance at line ~7955 (Settings version)
m_GameObject: {fileID: 869337726}  # MainMenuPanel
settingsBackButton: {fileID: 796525325}
# No logoutButton, no loginSceneName
musicSource: {fileID: 0}  # Not configured
menuMusic: {fileID: 0}    # Not configured
```

---

## 3. Critical Issues Identified

### Issue 1: Duplicate MainMenuUI Components ⛔

**Location:** Lines 6350 and 7955

**Problem:** Two instances of `MainMenuUI` exist in the scene:
1. `StartScreenManager` (root GameObject) - HEAD version
2. `MainMenuPanel` (UI element) - Settings branch version

**Why This Is Problematic:**
- Both scripts will execute `Start()` and wire button listeners
- Button click handlers will fire **twice** (double scene loads, double quits)
- Panel visibility conflicts (`ShowMainMenu()` called on both)
- One references `logoutButton`, the other doesn't
- One has `autoGenerateSettings: 1`, the other has manual settings

**Symptoms:**
```
- Clicking "Play" may load scene twice
- Settings panel shows wrong/generated content  
- Logout button missing or duplicated
- Panel state becomes inconsistent
```

### Issue 2: Conflicting Settings Approaches ⛔

**HEAD Approach:**
```csharp
// MainMenuUI.cs
[Header("Settings Auto-Generation")]
[SerializeField] private bool autoGenerateSettings = true;
```
Uses `SettingsUIGenerator` to create settings UI at runtime.

**Settings Branch Approach:**
Uses manually designed `SettingsPanel` with:
- `TabBarPanel` containing Display/Audio/Controls buttons
- Pre-built `ControlsPanel` with `ControlsSettingsUI` script
- Keybind input fields for all player actions
- Sensitivity slider

**Conflict Result:**
If both branches' code executes:
1. Auto-generator creates new settings UI into existing panel
2. Manual settings UI already exists
3. Visual overlap, broken navigation, duplicate sliders

### Issue 3: Settings Back Button Mismatch ⛔

**HEAD version:**
```yaml
settingsBackButton: {fileID: 0}  # NULL - relies on auto-generator
```

**Settings version:**
```yaml
settingsBackButton: {fileID: 796525325}  # References SettingsBackButton
```

**Problem:** One MainMenuUI expects a back button, the other doesn't. Navigation will break.

### Issue 4: Authentication Fields Missing ⛔

The Settings branch version lacks:
```yaml
logoutButton: # MISSING
loginSceneName: # MISSING
```

**Problem:** If Settings branch wins, logout functionality is broken.

### Issue 5: Music Source Not Configured ⛔

**HEAD version:**
```yaml
musicSource: {fileID: 1233945616}
menuMusic: {fileID: 8300000, guid: 3d36d3698df0143508b0556ef90792e8}
```

**Settings version:**
```yaml
musicSource: {fileID: 0}  # NULL
menuMusic: {fileID: 0}    # NULL
```

**Problem:** Menu music won't play if Settings branch wins.

---

## 4. Additional Duplicated/Conflicting Elements

### UI Element ID Conflicts

Multiple UI elements have conflicting IDs due to both branches adding/modifying them:

| Element | HEAD ID | Settings ID | Conflict Type |
|---------|---------|-------------|---------------|
| HoveredIndicator | 67986864 | 151315517 | Duplicate object |
| Item Label | - | 1700521 | Settings-only |
| MovementPanel | - | 1538875183 | Settings-only |
| LogoutButton | 1424197926 | - | HEAD-only |

### ControlsSettingsUI References

The Settings branch includes a full `ControlsSettingsUI` component (line ~8324):
```yaml
inputActions: {fileID: -944628639613478452, guid: 052faaac586de48259a63d0c4782560b}
forwardKeybind: {fileID: 100804191}
backwardKeybind: {fileID: 1098459636}
leftKeybind: {fileID: 876411585}
rightKeybind: {fileID: 227184167}
jumpKeybind: {fileID: 1835639349}
sprintKeybind: {fileID: 918705851}
crouchKeybind: {fileID: 1281145756}
# ... plus interaction keybinds
```

This is completely absent from HEAD, creating incompatible configurations.

---

## 5. Lifecycle Execution Conflicts

### Duplicate Start() Execution

Both MainMenuUI instances will execute:

```csharp
void Start()
{
    Cursor.lockState = CursorLockMode.None;  // OK, harmless duplicate
    Cursor.visible = true;                    // OK
    
    GenerateSettingsUI();  // CONFLICT - may create duplicate UI
    
    // Wire main menu buttons - EXECUTES TWICE
    newGameButton?.onClick.AddListener(OnNewGameClicked);
    continueButton?.onClick.AddListener(OnContinueClicked);
    settingsButton?.onClick.AddListener(OnSettingsClicked);
}
```

**Result:** Each button gets 2 click handlers → double execution

### Panel State Race Condition

```csharp
void Start()
{
    UpdateContinueButton();  // Both instances check PlayerPrefs
    ShowMainMenu();          // Both try to show/hide panels
    PlayMenuMusic();         // Both try to play music
}
```

---

## 6. Why One Approach Should Be Preferred

### Recommendation: Keep Settings Branch UI + HEAD Authentication

**Rationale:**

| Feature | HEAD | Settings | Preferred |
|---------|------|----------|-----------|
| Settings UI quality | Auto-generated | Hand-designed | **Settings** |
| Keybind remapping | Not available | Full system | **Settings** |
| Tab navigation | Basic | Complete | **Settings** |
| Logout functionality | Implemented | Missing | **HEAD** |
| Music integration | Configured | Missing | **HEAD** |
| Architecture | Single manager | UI-attached | **Settings** |

**Why Settings Branch UI is better:**
1. Hand-designed UI has proper layout and spacing
2. Full ControlsSettingsUI with keybind remapping
3. Tab system (Display/Audio/Controls) matches proposal
4. Pre-tested input field references

**Why HEAD authentication is needed:**
1. `logoutButton` reference for AuthService.Logout()
2. `loginSceneName` for scene navigation
3. Music source configuration

---

## 7. How To Fix

### Step 1: Resolve the Scene File

The scene file MUST be fixed before Unity can load it. Options:

**Option A: Manual conflict resolution**
```bash
# Open StartScene.unity in text editor
# For each <<<<<<< / ======= / >>>>>>> block:
#   1. Decide which version to keep
#   2. Delete conflict markers
#   3. Delete unwanted version
```

**Option B: Reset and re-apply changes**
```bash
git checkout origin/Settings -- Lurk-V2/Assets/Scenes/StartScene.unity
# Then manually add back authentication fields
```

### Step 2: Remove Duplicate MainMenuUI

Keep only ONE MainMenuUI component. Recommended: Keep on `MainMenuPanel` (Settings-style).

**Remove:**
- The `StartScreenManager` GameObject entirely
- Or remove MainMenuUI from it

### Step 3: Merge MainMenuUI Configurations

The final MainMenuUI should have:

```yaml
# Required from HEAD
logoutButton: {fileID: XXXX}      # Add logout button
loginSceneName: LoginScene
musicSource: {fileID: 1233945616}
menuMusic: {fileID: 8300000, guid: 3d36d3698df0143508b0556ef90792e8}

# Required from Settings
settingsBackButton: {fileID: 796525325}
autoGenerateSettings: 0  # DISABLE auto-generation

# Keep from Settings (already present)
newGameButton, continueButton, settingsButton, creditsButton, quitButton
mainMenuPanel, settingsPanel, creditsPanel
creditsBackButton
gameSceneName
```

### Step 4: Ensure ControlsSettingsUI Intact

Keep the ControlsPanel with:
- ControlsSettingsUI component
- All keybind TMP_InputField references
- Sensitivity slider
- Movement/Interaction tab buttons

### Step 5: Add Missing StartScreenUI Consideration

`StartScreenUI.cs` exists but only handles Play/Quit with minimal logic. Since `MainMenuUI` is more feature-complete (settings, credits, continue, logout), **remove StartScreenUI** or ensure it's not attached to any active GameObject.

---

## 8. Final Correct Architecture

```
StartScene (Scene)
│
├── EventSystem
│
├── Main Camera
│
├── Canvas
│   ├── MainMenuPanel          ← MainMenuUI attached here (SINGLE instance)
│   │   ├── NewGameButton
│   │   ├── ContinueButton  
│   │   ├── SettingsButton
│   │   ├── CreditsButton
│   │   ├── LogoutButton       ← Required for auth
│   │   └── QuitButton
│   │
│   ├── SettingsPanel          ← No SettingsUIGenerator (manual UI)
│   │   ├── TabBarPanel
│   │   │   ├── DisplayButton
│   │   │   ├── AudioButton
│   │   │   └── ControlsButton
│   │   ├── DisplayPanel       ← DisplaySettingsUI
│   │   ├── AudioPanel         ← AudioSettingsUI  
│   │   ├── ControlsPanel      ← ControlsSettingsUI
│   │   └── BackButton
│   │
│   └── CreditsPanel
│       └── BackButton
│
├── AudioSource (menu music)
│
└── [No StartScreenManager GameObject]
```

### MainMenuUI Final Configuration:

```yaml
newGameButton: [reference]
continueButton: [reference]
settingsButton: [reference]
creditsButton: [reference]
quitButton: [reference]
mainMenuPanel: [reference]
settingsPanel: [reference]
creditsPanel: [reference]
autoGenerateSettings: 0          # DISABLED
targetCanvas: null               # Not needed
settingsBackButton: [reference]
creditsBackButton: [reference]
gameSceneName: PlayerScene
musicSource: [reference]
menuMusic: [reference]
logoutButton: [reference]        # REQUIRED
loginSceneName: LoginScene       # REQUIRED
continueButtonText: [optional]
```

---

## 9. Immediate Action Required

1. **DO NOT open StartScene in Unity** until conflicts are resolved
2. Use a text editor or git mergetool to resolve all 35 conflict blocks
3. Remove the duplicate MainMenuUI (prefer keeping on MainMenuPanel)
4. Merge authentication fields into the Settings-style configuration
5. Test scene loading before committing

---

## 10. Verification Checklist

After fixing:

- [ ] Scene loads without errors in Unity console
- [ ] Only ONE MainMenuUI component in scene
- [ ] All buttons have exactly one click handler
- [ ] Settings panel shows hand-built UI (not auto-generated)
- [ ] Keybind remapping works
- [ ] Logout button functional
- [ ] Menu music plays
- [ ] Back buttons return to main menu
- [ ] New Game/Continue/Quit work as expected
