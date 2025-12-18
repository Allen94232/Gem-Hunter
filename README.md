# Gem Hunter Match

A match-3 puzzle game with combat mechanics where you play as the Mermaid Queen defending her kingdom against invading monsters.

**[Play on itch.io](https://allen94232.itch.io/gem-hunter-match)**

## Game Overview

Monsters have invaded the deep-sea Mermaid Kingdom. You play as the Mermaid Queen, using the unique royal ability to match three or more gems of the same color to defeat enemies. Strategically combine gems to unleash powerful attacks and protect your kingdom!

## Project Information

- **Engine**: Unity 2022.3+
- **Language**: C#
- **Platform**: WebGL (Browser-based)
- **Genre**: Match-3 Puzzle + Combat RPG
- **Project Type**: 2D Game with URP (Universal Render Pipeline)

## Game Features

### Core Gameplay
- **Match-3 Combat System**: Match colored gems to deal damage to enemies
- **Strategic Movement**: Limited moves per turn - plan your matches carefully
- **Combo System**: Chain multiple matches in a single turn for massive damage
- **Turn-Based Combat**: Match gems → Deal damage → Enemy attacks → Next turn

### Battle Mechanics
- **Player Stats**: Health, Attack Power, Moves per Turn
- **Enemy Variety**: Multiple enemy types across 3 levels with different HP and attack patterns
- **Victory/Defeat Conditions**: Defeat all enemies to win; game over if your health reaches zero

### Progression System
- **Multiple Levels**: 3 challenging levels with increasing difficulty
- **Shop System**: Purchase upgrades between levels
  - Increase Health
  - Increase Attack Power
  - Increase Moves per Turn
  - Buy Extra Gold
- **Resource Management**: Earn and spend gold wisely

### Visual & Audio
- **2D Graphics**: Beautiful underwater theme with custom gem sprites (AI-generated)
- **Lighting Effects**: Dynamic 2D lighting and shadows using Unity URP
- **Visual Effects**: Match effects, attack animations, damage indicators
- **Sound Design**: Background music, sound effects for matching and combat
- **Character Animation**: Animated Mermaid Queen with multiple states (idle, attack, victory, defeat)

## Project Structure

- `Assets/` - Main Unity assets folder
  - `GemHunterMatch/` - Core game assets
    - `Scenes/` - Game scenes (Main menu, Level 1-3)
    - `Scripts/` - C# game logic
    - `Images/` - Sprites and textures
    - `Audio/` - Sound effects and music
    - `VFX/` - Visual effects
    - `Prefabs/` - Game object prefabs
    - `Data/` - ScriptableObjects for game data
    - `UI/` - UI Toolkit assets
  - `Scenes/` - Additional scenes
  - `Scripts/` - Additional scripts
  - `Settings/` - URP and project settings
- `ProjectSettings/` - Unity project settings
- `Packages/` - Unity package dependencies

## Development Setup

1. Clone this repository
   ```bash
   git clone https://github.com/Allen94232/Gem-Hunter.git
   ```
2. Open the project in Unity 2022.3 or later
3. Open the Main scene from `Assets/GemHunterMatch/Scenes/Main.unity`
4. Press Play to run the game

## Credits

- **Template**: Based on [Gem Hunter Match 2D Sample Project](https://assetstore.unity.com/packages/essentials/tutorial-projects/gem-hunter-match-2d-sample-project-278941) from Unity Asset Store
- **Audio**: Sound effects from [freesound.org](https://freesound.org/)
