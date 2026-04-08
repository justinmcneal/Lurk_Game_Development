# 🎵 Audio Mixer Implementation Guide

## Overview
This project uses Unity's **AudioMixer** system for centralized audio control. All audio volumes are controlled through the **GlobalAudioMixer** asset located in `Assets/_Core/Audio/`.

---

## 📋 Mixer Groups Structure

```
GlobalAudioMixer
├── Master (controls overall volume)
│   ├── Background (music, ambient loops)
│   ├── SFX (UI sounds, interactions, effects)
│   └── Specimen (monster sounds, horror effects)
```

### Exposed Parameters (User-Controllable)
- **MasterVolume** → Master group
- **BackgroundVolume** → Background group
- **SFXVolume** → SFX group
- **SpecimenVolume** → Specimen group

---

## 🎯 How to Add New Audio

### Method 1: Direct Assignment (Simplest)
For any GameObject with an **AudioSource**:

1. Select the GameObject
2. In **AudioSource** component → Find **Output** field
3. Click dropdown → Select mixer group:
   - **Background** → For music, ambient sounds
   - **SFX** → For UI sounds, player actions, general effects
   - **Specimen** → For monster sounds, horror effects
4. Done! Volume now controlled by settings

**Example: Adding Footstep Sounds**
```
Player GameObject
└── AudioSource
    └── Output: GlobalAudioMixer/SFX
```

---

### Method 2: Script-Based Routing
For AudioSources created or controlled by scripts:

```csharp
using UnityEngine;
using UnityEngine.Audio;

public class MyAudioScript : MonoBehaviour
{
    [SerializeField] private AudioMixerGroup mixerGroup; // Assign in Inspector
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        
        // Route to mixer
        if (mixerGroup != null)
        {
            audioSource.outputAudioMixerGroup = mixerGroup;
        }
    }

    public void PlaySound(AudioClip clip)
    {
        audioSource.PlayOneShot(clip);
    }
}
```

**In Inspector:** Assign `GlobalAudioMixer/SFX` (or appropriate group) to `mixerGroup` field.

---

### Method 3: Using AudioVolumeApplier Component
For automatic routing with category-based logic:

1. Select GameObject with AudioSource
2. **Add Component** → Search for **"AudioVolumeApplier"**
3. Set **Category**: SFX, Specimen, or Background
4. In **Mixer Groups** field → Assign corresponding mixer group:
   - SFX → `GlobalAudioMixer/SFX`
   - Specimen → `GlobalAudioMixer/Specimen`
   - Background → `GlobalAudioMixer/Background`

**When to use:** Good for prefabs or when you want consistent category-based routing.

---

## 📂 Audio Categories Guide

### 🎵 Background
**Use for:**
- Menu music
- In-game background music
- Ambient loops (wind, rain, environmental sounds)

**Examples:**
- MainMenuUI music
- Level background music
- Ambient room tones

### 🔊 SFX
**Use for:**
- UI sounds (button clicks, hovers)
- Player actions (footsteps, jumping, landing)
- Object interactions (doors, pickups, switches)
- General game effects (explosions, impacts)

**Examples:**
- Button hover/click sounds
- Footstep sounds
- Door opening/closing
- Item pickup sounds

### 👻 Specimen
**Use for:**
- Monster/creature sounds
- Horror effects
- Panic/stress audio (breathing, heartbeat)
- Jump scares

**Examples:**
- Monster growls, roars
- Chase music stingers
- Player panic breathing
- Footsteps of creatures

---

## 🔧 Existing Audio Setup (Reference)

### Already Configured:
✅ **MainMenuUI** → Background music routing  
✅ **ButtonHoverEffect** → SFX routing for UI sounds  
✅ **PanicFeedbackController** → Specimen routing for horror sounds  
✅ **AudioCueManager** → Specimen routing for 3D audio cues  

### New Audio Implementations:
When adding audio to these systems, ensure they follow the same mixer routing pattern.

---

## ⚙️ Settings Integration

The **SettingsManager** automatically controls the mixer volumes via exposed parameters:

```csharp
// SettingsManager handles this automatically:
audioMixer.SetFloat("MasterVolume", volumeInDecibels);
audioMixer.SetFloat("SFXVolume", volumeInDecibels);
audioMixer.SetFloat("SpecimenVolume", volumeInDecibels);
audioMixer.SetFloat("BackgroundVolume", volumeInDecibels);
```

**You don't need to write volume control code** - just route your AudioSources to the correct mixer group and the settings system handles the rest!

---

## 🚨 Common Issues & Solutions

### Issue: Audio not affected by settings sliders
**Solution:** Check that AudioSource **Output** is set to the correct mixer group (not "Master" or "None")

### Issue: Audio too quiet or distorted
**Solution:** Check the mixer group's attenuation level in AudioMixer window. Should typically be at 0dB.

### Issue: Multiple AudioSources interfering
**Solution:** Each AudioSource should route to only ONE mixer group. Don't stack multiple routing components.

### Issue: 3D spatial audio not working
**Solution:** Mixer groups work with spatial audio. Check AudioSource **Spatial Blend** (1 = full 3D).

---

## 📝 Quick Reference Checklist

When adding new audio:

- [ ] Identify audio category (Background, SFX, or Specimen)
- [ ] Add AudioSource component to GameObject
- [ ] Set AudioSource **Output** to appropriate mixer group
- [ ] Test in Play mode - check if volume slider affects it
- [ ] Verify audio plays at appropriate volume levels

---

## 🎓 Best Practices

1. **Always route to a mixer group** - Never leave Output as "None" or "Master" directly
2. **Use Background for music** - Separates music from gameplay sounds
3. **Use SFX for player actions** - Keeps UI and gameplay sounds consistent
4. **Use Specimen for horror** - Allows players to adjust scare intensity
5. **Test with settings at 0%** - Ensure audio is properly routed by muting each category
6. **Prefabs should include routing** - Set mixer groups on prefabs, not instances

---

## 📚 Additional Resources

- **AudioMixer Asset:** `Assets/_Core/Audio/GlobalAudioMixer.asset`
- **SettingsManager:** `Assets/_Core/Settings/SettingsManager.cs`
- **AudioSettingsUI:** `Assets/_Core/Settings/AudioSettingsUI.cs`
- **AudioVolumeApplier:** `Assets/_Core/Settings/AudioVolumeApplier.cs`

---

**Last Updated:** Settings refactor - February 2026  
**Maintained by:** Development Team
