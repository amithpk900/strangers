# Strangers

A short first-person story in four chapters, about a woman with dementia, the son who looks after her, and the paper she wrote while she still knew her own mind.

![Title screen](docs/images/title.png)

> **Content note:** this story is about dementia, the end of a life, feeding tubes, and a choice about dying. It has no graphic detail. You can pause at any time with Esc.

## The game

You see the house through her eyes. The picture is drawn like an ink print, and as her memory fails, the layers of the print drift out of line and the words lose letters.

| Chapter | When |
| --- | --- |
| 1. The paper | Years before |
| 2. The spoon | Years later |
| 3. The tube | The next day |
| 4. The clear moment | That night |

There are two endings. The game saves your progress between chapters.

![Her son at the table](docs/images/table.png)
![Writing the paper](docs/images/paper.png)

## Controls

| Action | Keys |
| --- | --- |
| Look | Mouse or arrow keys |
| Walk | W A S D, or click the floor |
| Use | E, Space, Enter or left click |
| Hum | Hold H or the right mouse button |
| Pause | Esc |

The title screen has settings for always showing full words, spoken voices, reduced motion, text size and volume.

## Build and run

The game is for Windows and is made with **Unity 6000.7.1f1**. The built game is not in this repository.

1. Clone the repository and open the folder in Unity.
2. Close the editor, then build from the project folder:

   ```
   Unity.exe -batchmode -quit -projectPath . -executeMethod Build.Game
   ```

3. Play `Build/Strangers.exe`.

## For developers

- **Test:** `Build/Strangers.exe -batchmode -selftest -logFile test.log` plays every chapter and both endings. Add `-part 1` to `-part 4` for one chapter, `-real` for sound and keys, or `-shots <folder>` for pictures.
- **Jump to a scene:** `Build/Strangers.exe -jump 2 hair`
- **Script:** the words are in `Assets/Resources/Ink/chapter-N.txt`. The `quiet_<section>` knots at the end of each file are her thoughts when nobody is speaking. They have no recordings yet; an mp3 named `Voice/quiet_<section>-<line>.mp3` plays by itself.
- **Models:** the house, furniture and people come from an earlier browser version (Three.js), which is not in this repository. `tools/export_models.py` exports them; the exported models are already in `Assets/Resources/Models`.

## Credits

- Voices made with [ElevenLabs](https://elevenlabs.io), free plan: **not for commercial use**.
- The font licence is in [Assets/Resources/Fonts/LICENSE.txt](Assets/Resources/Fonts/LICENSE.txt).
