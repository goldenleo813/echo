# Echo

A top-down stealth game set in pitch darkness. **You can only see what you can hear.**

Every footstep, clap and thrown pebble is a real sound wave. It spreads across the floor, bounces off walls, bends round corners and soaks into curtains. Walls show up only where sound touches them. Guards hear exactly the same waves you see.

**▶ Play in your browser: [goldenleo813.itch.io/echo](https://goldenleo813.itch.io/echo)**

![A pebble draws a guard off his post](docs/images/lure.png)

## How it plays

- **Sound is your light.** Clap to light up a room, but every guard in earshot hears it too.
- **What you walk on matters.**
  - Metal grates ring out.
  - Carpet muffles your steps.
  - Holding sneak makes your steps quieter still.
- **Throw pebbles** to make a noise somewhere else. A guard walks to where *he* thinks it came from, and leaves the door he was watching.
- **Flashlight guards** see down a beam that stops at walls and curtains.
- **Blind guards** hunt by sound alone. You see them only when they move.
- **Machines** thrum loudly enough to drown out footsteps near them.
- There are five missions. Take the drive(s) and reach the exit. Your rating:
  - **GHOST**: never heard.
  - **SHADOW**: heard but never seen.
  - **AGENT**: seen, but you got out.

## Controls

| | Keyboard & mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Sneak | Shift / Ctrl (hold) | LT / LB (hold) |
| Clap | Space / Right click | A |
| Throw pebble | Left click / F (aim with the mouse) | RT (aim with the right stick) |
| Pause | Esc / P | Start |

## How it works

- **Acoustic simulation** (`Assets/Scripts/Core/WaveField.cs`). The 2D wave equation u_tt = c²∇²u − γu_t is solved on a 180×96 grid, 6 cells per metre, with a damped leapfrog finite-difference scheme. The Courant number is 0.4, so the scheme is stable.
  - Walls are pinned to zero, so sound reflects off them.
  - A graded lossy layer along wall faces absorbs part of each bounce, so a room has a short reverb tail.
  - Curtains are high-damping cells.
- **Two fields.** One field carries every sound and is what you see. The other carries only your sounds, and that is what guards react to. Machines raise a guard's hearing threshold nearby (masking).
- **Guards localise sound like ears do.**
  - The direction comes from the acoustic energy flux: the source lies along +u_t ∇u.
  - The distance comes from triangulation. Each guard samples that direction at two "ears" a metre apart and intersects the rays.
  - A precedence window plus an onset test stop a guard from chasing the echoes of a sound it has already placed. A sound that really did bounce round a corner is still heard as coming from the corner.
- **Deterministic simulation.** The 60 Hz fixed-step simulation (`StealthSim`, `Guard`) is plain C# with no MonoBehaviours, so it is unit-tested headless. **16 edit-mode tests** check:
  - stability at game settings
  - arrival time = distance / c
  - 1/√r falloff
  - sealed rooms
  - diffraction round a wall end, which arrives on the detour path's schedule
  - source direction (within 8°)
  - curtains
  - guards: pebble lures, carpet versus grates, walls blocking sound, flashlight cones, blind guards hunting a clap
  - every mission is well formed and reachable
- **Built from code.** `Echo > Rebuild Scene` builds the whole scene from code: generated sprites, the URP post stack, views, UI and wiring. All audio is synthesized at startup.

## Build

- Unity 6.7 (6000.7.0f1), URP 2D, Input System.
- Open `Assets/Scenes/Echo.unity` and press Play.
- For the web: `Echo > Build WebGL for itch.io` builds to `Builds/WebGL` at 960×540.

| Clap | Caught | Debrief |
|---|---|---|
| ![Clap](docs/images/clap.png) | ![Caught](docs/images/caught.png) | ![Debrief](docs/images/debrief.png) |
