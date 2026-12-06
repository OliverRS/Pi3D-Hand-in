# Pi3D-Hand-in

<img width="256" height="352" alt="p3poster" src="https://github.com/user-attachments/assets/07b2ea92-dc67-4398-9f08-3378696ee5d1" />

https://github.com/user-attachments/assets/6c05da95-6a9c-49f5-92a1-2f7a19609b54
## Overview

The idea for the project was to translate, albeit shoddily, the starting area from the  videogame “Fear & Hunger 2: Termina (A game made in RPG Maker), into 3d. The player controls a 3d model of one of the game’s playable characters, Karin Sauer, from a 3rd person perspective. The goal of the project was to try to translate the original game’s oppressive atmosphere and general vibe into the 3rd dimension. The project doesn’t adapt the original game’s combat system or anything of the like, the goal was exclusively focused recreating the atmosphere.

## Features

- **Player** - Controlled with WASD or arrow keys.
- **Camera** - Controlled with mouse.

- **Prehevil Outskirts** - A 3d interpretation of the forest outskirts which serve as the original game’s starting area.
- **Rher** - The Moon God, One of the main antagonists in the original game, slumbering slightly above the middle of the  map.


## Running the project

1. Install Unity Editor 6000.4.2f1 or newer.
2. Clone or download the project and open it in Unity Hub.
3. Open the main scene and press Play. Use a keyboard and mouse.

## Project files and assets

### Scripts

- `ThirdPersonPlayerController` moves the character with WASD or the arrow keys, relative to the camera.
- `ThirdPersonOrbitCamera` follows the player, looks around with the mouse, zooms with the wheel, and moves closer when an obstacle blocks its view.

### Models, textures, and audio

The player character and moon model came from Sketchfab. The buildings and tree models and environment textures came from itch.io. Sound effects came from a royalty-free sound library.

## Time spent

| Task | Hours |
|---|---:|
| Researching and conceptualizing the game idea | 2 |
| Setting up Unity | 0.5 |
| Searching for 3D models: player, enemy, and other assets | 0.5 |
| Searching for environment textures and meshes | 0.5 |
| Making player controls and the third-person camera | 0.5 |
| Fixing bugs so the controls and camera work together | 0.5 |
| Learning the Terrain tools and building the world and its assets | 4 |
| Adding colliders to terrain and assets | 1 |
| Adjusting lighting and skybox, and adding fog and fog of war | 1 |
| Making idle, walking, and running cycles (initial cycle scrapped) | 1 |
| Researching a PSX-style look | 0.5 |
| Adjusting render scale and camera settings | 0.5 |
| Adding Rher, lowering the moon's resolution, adding its glow, and adding ambience | 0.5 |
| Setting up the GitHub repository | 0.5 |
| Making the README | 1.5 |
| **Total** | **15** |
