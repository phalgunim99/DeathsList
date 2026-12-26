# Blackridge

**One night to get out of a private prison, and every page you read costs time.**

![Blackridge title screen](Screenshots/Title/title_blackridge.png)

Blackridge is a 3D stealth and investigation game made in Unity 6 for the Game Development course at TU Ilmenau
(winter semester 2026/27). You play Adrian Vale, a former transport clerk serving time for his wife's murder.
He has one night to escape HMP Blackridge before he disappears into the segregation unit. On the way he finds out
that the forms he signed for eleven years helped the prison make people vanish.

There is no combat. Adrian can only hide, listen, read and run.

> **Status:** in development, due 4 February 2027. The prologue chase, the prison compound, stealth, the reading
> system and a first playable escape work. The full five-level story is planned in the
> [game design document](docs/GameDesignDocument.md).

## What is in the build

| Part | Scene | What you do |
|---|---|---|
| Title screen | `Title` | Rainy street, menu fades up from black |
| Prologue comic | `PrologueComic` | Comic panels that set up the story |
| Prologue chase | `Prologue_Chase` | Four minutes on foot through streets, gardens and scaffolding while four hunters close in |
| The prison | `HMP_Blackridge_Compound` | Start in cell A1-04, get past the guards, find the transfer papers and reach the gate |

![Inside the cell block](Screenshots/HMP_Blackridge_Compound/02_atrium_ground.png)

## How it works

**Stealth.** Each guard has an elliptical vision cone from eye height, an awareness level that rises over time and
hearing. Walls and doors block sight; railings, fences and glass only reduce it. Dark zones shorten how far guards
can see, and crouching makes the player harder to spot and quieter. Footsteps and thrown objects make noise that
guards walk over to search. Sight checks are staggered and skipped when the player is out of range, to keep the cost
low with many guards.

![Crouched in the dark while a guard sweeps a torch](Screenshots/Character/02_crouched_cover_guard_torch.png)

**Getting caught.** The first guard to reach full awareness triggers the catch. Nearby guards are alerted, everyone
freezes for a moment so the player can see what happened, then the screen fades, the player is put back at the last
checkpoint (or the cell) and every guard forgets them and returns to patrol.

**Reading.** Documents open full screen, but the game never pauses: guards keep moving and the building stays audible,
so reading can get you caught. Pages turn one at a time, and the game quietly records how long each page was open.
Forms can be signed from any page by holding the interact key. The Papers screen (Tab) is the only inventory and
never shows what you skipped.

**Distractions.** Mugs and other small objects can be picked up and thrown at the crosshair. The first hit makes one
noise, and guards in earshot go to look.

**The chase.** In the prologue, four hunters work in waves: direct pursuit, then a search of the places nearby once
line of sight is broken. Adrian has hidden stamina that you hear in his breathing. Sprint too long and he can only jog,
slower than any of them.

**The escape.** Three steps unlock in order: leave the cell house, get the transfer papers, reach the gate with them.
Steps you have finished stay finished, even after being caught.

## Tools built along the way

- **Scene builders.** Editor menus under *Tools > Blackridge* rebuild the compound, the chase route, the title screen
  and the cell spawn from code, so the scenes can be regenerated instead of edited by hand.
- **Stealth debug overlay.** F1 shows who can see the player, the highest awareness, the noise radius, the player's
  visibility and how many line-of-sight checks run per second.
- **Performance probe.** Launch a build with `-perfprobe` and every 5 seconds it writes the scene, average FPS and the
  worst frame to the player log. With `-perfprobe-autoplay` it also plays the game flow unattended, so performance
  can be measured without a tester.

  ```bash
  open "Blackridge.app" --args -perfprobe -perfprobe-autoplay
  ```

![Stealth debug overlay](Screenshots/HMP_Blackridge_Compound/14_feedback_indicator.png)

## Run it

1. Install **Unity 6000.3.10f1** with Unity Hub. Other Unity 6 versions may work but are not tested.
2. Clone this repository and add the folder in Unity Hub (*Add > Add project from disk*).
3. Open `Assets/Scenes/Title.unity` and press Play.

The project uses the Universal Render Pipeline (URP) and Cinemachine.

## Controls

| Action | Key |
|---|---|
| Move | W A S D |
| Look | Mouse |
| Sprint | Left Shift |
| Crouch | C or Left Ctrl |
| Switch first / third person | V |
| Interact, take, read | E |
| Sign a form | Hold E |
| Papers | Tab |
| Stealth debug overlay | F1 |
| Menus | Mouse, or arrow keys and Enter |

## Project layout

```
Assets/Scripts/
  Stealth/       guard perception, noise, catch and respawn
  Reading/       document viewer, signing, marks, Papers screen
  Chase/         prologue hunters, waves, stamina, chase audio and lighting
  Core/          player controller, camera, input lock, run clock
  Interaction/   doors, the interactor, throwable objects
  State/         game flags, checkpoints, escape objectives
  Level/         searchlights, stealth zones and routes
  Menu/          title screen
  Dev/           debug overlays and the performance probe
Assets/Scenes/   Title, PrologueComic, Prologue_Chase, HMP_Blackridge_Compound
docs/            game design document
Screenshots/     captures from each scene
```

## Team and credits

Group S1.A, Game Development course, TU Ilmenau, winter semester 2026/27. Lead developer: Phalguni Mishra.

The playable prisoner was assembled in Blender from two CC-BY base meshes: the body by **polyone** and the head by
**DEGUIDER**.

The repository is still called `DeathsList`, after the team's first game concept. Scripts from that prototype
(`Hazards/`, `Replay/`) are still in the project.
