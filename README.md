# Fake Faces (Чужие лица)

A 3D western about a bounty hunter. Runaway robots have put on the faces of the townspeople. Find them by their signs, chase them down, shoot and arrest them.

**Created by Abdulloh** ([@vosiqovabdulloh08-dev](https://github.com/vosiqovabdulloh08-dev))

![Main menu](docs/title.jpg)

## Download and play

1. Open [Releases](../../releases/latest) and download `FakeFaces-Windows.zip`.
2. Unpack the whole archive.
3. Run `FakeFaces.exe`.

Windows may show a blue "Unknown publisher" window, because the game has no paid signature. Press "More info", then "Run anyway".

The game runs on 64-bit Windows 10 and 11. The text and voices in the game are in Russian.

## Controls

| Key | Action |
|---|---|
| Arrows | Walk |
| Shift | Run, on the horse: trot and gallop |
| 1 | Accuse, shoot, arrest |
| Q | Scanner |
| 2 | Get on or off the horse |
| Space | Roll |
| Esc | Pause |

## What is inside

- **Three contracts.** A poster shows three signs of the runaway: for example, he limps, his hand sparks, he backs away from the well. The robot has all three, an ordinary person may have one. A mistake costs you money and trust.
- **A chase.** The robot runs for the gates. You have to catch up and hit it several times.
- **Nine townspeople** with their own looks, walk and voice. The lines are recordings of real people.
- **Horse riding** with four gaits: walk, trot, canter and gallop. Each one has its own order of hooves and length of step.
- **A valley outside the gates:** a race through 8 flags, a shooting range with 9 pots, 3 chests, a ranch, a camp and an oasis.

| | |
|---|---|
| ![Chase](docs/chase.jpg) | ![Gallop](docs/gallop.jpg) |
| ![Town](docs/town.jpg) | ![Valley](docs/valley.jpg) |

## How it was made

| | |
|---|---|
| Time | 2 days, 17 and 18 December 2026 |
| Engine | Unity 6 (6000.6.12f1) with the Universal Render Pipeline |
| Main language | **C#**, about 1,500 lines |
| Also | **Python** for models and movements in Blender, **UXML and USS** for the screens |
| 3D models | Blender: the hero, the horse, houses, rocks and the horse's movements |
| Townspeople | Based on MakeHuman |
| Movements | CMU Motion Capture and Mesh2Motion: recordings of real people |
| Physics | Jolt Physics through com.seep.jolt: barrels, crates and pots fall and roll |
| Path finding | Unity's navigation, used by the townspeople |
| Models, materials, sounds | Poly Haven, Kenney, Wikimedia Commons |
| Voices | Tatoeba and RESD |
| Music | Kevin MacLeod |

All authors and licences: [АВТОРЫ.md](АВТОРЫ.md) (in Russian).

### Where to look in the code

| Folder | What is inside |
|---|---|
| `Assets/Scripts/Core` | The rules, the hero, the townspeople, the horse, the valley |
| `Assets/Scripts/Crafted` | Effects, sound and on-screen hints |
| `Assets/Editor` | Builds the scene and the game |
| `Assets/Art`, `Assets/Sound`, `Assets/UI` | Models, sounds, screens |
| `Tools` | Some of the Blender scripts for models and movements, for reference |

### Open the project

Open the folder in Unity 6000.6.12f1. The game scene is `Assets/Scenes/Crafted.unity`.

The hero's model (`Assets/Art/Hero`) is not in the project, because it is a personal model of the author. To play, download the finished game from [Releases](../../releases/latest).

## Rights

The game code and the hero's model: © 2026 Abdulloh. The hero's face belongs to the author and may not be used outside the game.

Other people's materials have their own licences, listed in [АВТОРЫ.md](АВТОРЫ.md). Some of the voices are under CC BY-NC 4.0, so the game is non-commercial: it may not be sold with these voices.
