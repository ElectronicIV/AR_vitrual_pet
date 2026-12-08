# Teto Pet: Code & Project Structure Q&A

Notes for the code and project structure part of the defense. Everything here matches the code as it is now.

## 1. Two layers: rules and presentation

```mermaid
flowchart LR
    subgraph Simulation["Simulation (TetoPet.Simulation.asmdef, plain C#)"]
        PS[PetSimulation] --> N[HungerNeed / EnergyNeed / FunNeed / CleanlinessNeed]
        PS --> ST[PetState]
        PS --> CF[PetConfig]
    end
    subgraph Game["Game (MonoBehaviours)"]
        PC[PetController] --> SS[SaveSystem]
        UI[GameUI]
        PI[PetInteraction]
        V[PetView / PetFace / AudioManager / PetEffects / CrumbField]
    end
    PC -- owns, advances --> PS
    PI -- actions: Feed, Play, Pet, Scrub --> PS
    PS -- PetEvent --> PC
    PC -- PetEventRaised --> V
    UI -- reads state every frame --> PS
```

| Layer | Where | What |
| --- | --- | --- |
| **Simulation** | `Assets/Scripts/Simulation/`, own assembly `TetoPet.Simulation.asmdef` | Plain C# classes, no MonoBehaviour: `PetSimulation`, the four needs, `PetState`, `PetConfig` |
| **Game** | `Assets/Scripts/Game/` | MonoBehaviours: AR, save, input, visuals, UI, audio |

- **The simulation doesn't know the scene exists.** It lives in its own assembly, so the compiler enforces it:
  it can't reference game code. It only uses Unity's `Mathf` and `ScriptableObject`.
- **The scene never changes a need directly.** It calls actions (`Sim.Feed()`, `Sim.Play()`), reads the state,
  and listens to events.
- **Why:** the rules are testable without Unity running. There are 21 EditMode tests in
  `Assets/Tests/EditMode/PetSimulationTests.cs`, for example `Hunger_EmptiesInEightHoursAwake` and
  `Death_TotalNeglectKillsWithinADay_AndIsPermanent`.

## 2. The asymmetric decay architecture

```mermaid
classDiagram
    class PetNeed {
        <<abstract>>
        +Value 0..100
        +Normalized
        +IsEmpty
        +Tick(TickContext)*
        #Add(delta) clamped
    }
    class HungerNeed {
        +Tick() constant, half speed asleep
        +Eat() bool stuffed
    }
    class EnergyNeed {
        +Tick() drains awake, refills asleep
        +Spend(amount)
        +FallAsleep()
        +TryWake() bool
    }
    class FunNeed {
        +Tick() neglect and low-needs factors
        +Fetch() float
        +Pet() float
    }
    class CleanlinessNeed {
        +Tick() per crumb only
        +AfterMeal(stuffed) int
        +RemoveCrumb() bool
        +Scrub()
    }
    PetNeed <|-- HungerNeed
    PetNeed <|-- EnergyNeed
    PetNeed <|-- FunNeed
    PetNeed <|-- CleanlinessNeed
```

`PetNeed` holds only what all needs share: the value (0 to 100), `Add()` (which clamps it), and
`abstract Tick(in TickContext)`. `TickContext` carries the time step and whether it's night.
Each need overrides `Tick` with its own rules. They aren't the same formula with different numbers:

| Need | Drain | Recovery | What makes it different |
| --- | --- | --- | --- |
| `HungerNeed` | Constant, half speed asleep | +35 in one chunk per baguette | Eating above 90 makes her "stuffed": Fun −15 and extra crumbs |
| `EnergyNeed` | **Only awake**, ×1.5 at night (22:00–07:00 real local time) | **Only asleep**, gradually | A gate, not a killer: at 0 she passes out and can't be woken before 30. Waking her before 80 costs Fun. Never touches health directly |
| `FunNeed` | Speeds up the longer she's ignored (×1 up to ×2 after 2 h), and ×1.5 if Hunger or Energy is under 25. Paused asleep | Fetch +12, petting +3 | Fetch gets boring: each throw within 5 minutes of the last gives 30% less. Petting has a 20 s cooldown |
| `CleanlinessNeed` | **No drain over time.** Each crumb on the rug costs −4 per hour | Sponge strokes, wiping crumbs | Driven by events: eating dirties her and drops crumbs |

### How the needs affect each other

```mermaid
flowchart LR
    H[Hunger] -- "under 25: Fun drains ×1.5" --> F[Fun]
    E[Energy] -- "under 25: Fun drains ×1.5" --> F
    E -- "asleep: no eating, no playing" --> H
    Meal((Baguette)) -- "+35" --> H
    Meal -- "−8 and crumbs" --> C[Cleanliness]
    Pear((Pear throw)) -- "+12, less when repeated" --> F
    Pear -- "−3" --> E
    H -- "at 0" --> HP{Health}
    F -- "at 0" --> HP
    C -- "under 20" --> HP
    HP -- "at 0" --> Dead([Death, permanent])
```

**Health** (`PetSimulation.TickHealth`) ties the needs together:

- It drains while Hunger is 0, Fun is 0, or Cleanliness is under 20, and the losses add up.
- It regenerates when every need is at 50 or more.
- It records how much health each cause took, so the death card can name the cause (starved, lonely, dirty).

**Every number lives in the `PetConfig` ScriptableObject** (`Assets/Configs/PetConfig.asset`), with durations in
hours. The game can be rebalanced in the Inspector without touching code.

## 3. Time and the catch-up

```mermaid
flowchart TD
    L[App launch] --> Load[SaveSystem.Load]
    Load --> Gap["elapsed = now − savedUnixSeconds (UTC), negative ignored"]
    Gap --> Adv["Sim.Advance(elapsed, now)"]
    Frame[Every frame] --> Adv2["Sim.Advance(deltaTime, now)"]
    Adv --> Steps
    Adv2 --> Steps
    Steps["Fixed 10 s steps, leftover kept for next call;<br/>each step gets its own time of day"] --> Tick[each need's Tick + TickHealth]
```

- **One entry point for time:** `PetSimulation.Advance(seconds, localTime)` moves time forward in fixed 10 s steps
  and keeps any leftover seconds for the next call.
- **The same code runs live and on load.** Live, `PetController.Update` calls it every frame; on load, it's called
  once with the time the app was closed. The result is identical (test `CatchUp_MatchesLivePlay`).
- **Each step gets its own time of day,** so an 8-hour catch-up overnight drains Energy at the night rate for the
  right steps (test `CatchUp_UsesTheTimeOfDayOfEachStep`).

## 4. Saving

- `SaveSystem` (static) turns one `SaveData` object (`PetState` plus the crumb positions) into JSON with
  `JsonUtility`, in `teto.json` under `Application.persistentDataPath`. `PetState` is plain serializable fields, so it
  saves directly.
- **Crash safety:** it writes `teto.json.tmp` first, then swaps it in with `File.Replace`. A crash while writing never
  corrupts the save.
- **When it saves:** every 10 s, on `OnApplicationPause(true)` (the reliable signal on Android, where
  `OnApplicationQuit` often doesn't run), and immediately on birth and on death.
- **On load:** it computes the time passed since `savedUnixSeconds` (UTC), ignores negative time (clock moved back),
  and simulates the gap with the same `Advance`.
- **Before birth nothing is saved,** so closing the app brings the closed box back.
- **Death is permanent** because the dead stage is saved. "Adopt a new Teto" deletes the file.
- **Crumbs:** the controller's `Saving` event lets `CrumbField` write their positions in the rug's local space, so
  they come back in the same spots.

> [!WARNING]
> Actions are **not** saved instantly: they're saved by the next 10 s autosave or when the app goes to the background.
> In the defense, say "every 10 seconds and when the app is backgrounded".

## 5. Scene hierarchy (one scene: `Assets/Scenes/Teto.unity`)

```text
AR Session          ARSession                        (template)
Directional Light   ARLightEstimation                real room light drives the virtual light
XR Origin           ARPlaneManager, ARRaycastManager, ARAnchorManager,
                    HabitatPlacement, FloorGrid      everything about the real surface
  Main Camera       ARCameraManager, ARCameraBackground, ShadowDistanceFit
Game                PetController, PetLifecycle, PetInteraction, AudioManager, PetEffects
                    the logic, in one place, no visuals
Habitat             the rug and everything on it, parented to the AR anchor once placed
  Rug, Shadow Catcher, Bed, Box, Halo, Bed Spot, Pear Walls
  Teto              PetView (movement, hops, squash), PetFace (eye and mouth textures)
  Glove             the player's hand, with the held baguette and sponge
  Pear              PearToy
  Crumbs            CrumbField
  Effects           particle systems (hearts, bubbles, Zzz, confetti, sparkles, crumbs)
Placement Preview   see-through rug shown before placing
UI                  GameUI: HUD, toolbar, hint, tracking banner, naming, death and settings panels
```

**Why it's organized this way:**

- **Everything that lives in the real world sits under `Habitat`.** Once placed, the habitat becomes a child of the
  `ARAnchor`, so Teto, the bed, the crumbs and the pear stay pinned together. "Move rug" moves one object, and the ×2
  scale applies to everything at once.
- **`Game` holds the logic and no visuals**, `Habitat` holds the visuals, `UI` holds the screen. Display components
  listen to the controller; they don't drive it.
- **AR components stay on the AR objects:** placement on the XR Origin, light estimation on the light, shadow fitting
  on the camera.

## 6. How a player action flows

```mermaid
sequenceDiagram
    actor Player
    participant PI as PointerInput
    participant INT as PetInteraction
    participant SIM as PetSimulation
    participant PC as PetController
    participant V as PetView / PetFace / AudioManager / PetEffects / CrumbField
    participant UI as GameUI
    Player->>PI: finger down (Input System, mouse in the Editor)
    PI->>INT: press position
    INT->>INT: move the glove, baguette tip reaches the mouth
    INT->>SIM: Feed()
    SIM->>SIM: Hunger +35, Cleanliness −8, crumbs
    SIM-->>PC: PetEvent.Ate
    PC-->>V: PetEventRaised(Ate)
    V->>V: squash, chewing mouth, munch sound, crumb particles, crumbs on the rug
    UI->>SIM: next frame, reads the bars
```

Events are for one-off feedback; continuous values (bars, mood, the dirt tint) are read every frame.

## 7. Lifecycle

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Unborn: no save
    Unborn --> Naming: 3 taps, flaps open
    Naming --> Alive: "Hello!" (Sim.Hatch, saved)
    Alive --> Dead: health reaches 0 (saved)
    Dead --> Unborn: "Adopt a new Teto" deletes the save
```

`PetLifecycle` is a small state machine that starts from the saved `LifeStage` on launch, so it resumes correctly
after a restart. The simulation only knows `Unborn`, `Alive` and `Dead`; `Naming` is a presentation phase.

## 8. Likely questions

**Why plain C# instead of MonoBehaviours for the needs?**
Testable without Unity running, the same code runs live and offline, and the rules don't depend on the frame rate.

**Why fixed steps?**
A 10-hour catch-up and 10 hours of live play give exactly the same result, and night crossings are handled per step.

**Why `JsonUtility` and not PlayerPrefs?**
The save is one structured object (pet plus crumbs). PlayerPrefs only holds the settings (volumes, floor grid).

**What if the user changes the phone's clock?**
Moving it back is ignored. Moving it forward counts as time passed, like a real Tamagotchi.

**How would you add a fifth need?**
A new `PetNeed` subclass with its own `Tick`, its fields in `PetState`, its numbers in `PetConfig`, and an entry in
the `Needs` array.

**Why one scene?**
AR keeps a single session and anchor. Panels are cards over the camera view, so there's nothing to load between
screens.
