# Bullet Train — guide for coding agents

The game is called **Bullet Train** (it was "Train Hell"). Only the main menu title says "BULLET TRAIN". The Unity product name stays "Train Hell" on purpose, because changing it moves PlayerPrefs and resets saved progress. The project folder and script names keep the old name too.

The Unity project is `Train Hell/` (Unity **6000.5.8f1**, URP 2D, **Input System only**). The repo root is this folder.
Human onboarding, in Russian and with more detail: `Train Hell/Docs/ONBOARDING.md`.

## The game now
A jam roguelike bullet hell set on a "digital train":
- **Player and gun.** The player is a square with a gun (`MathRun/Gun.cs`).
- **Enemies.** Enemies are geometric shapes. Their behaviour comes from the assets in `Assets/Enemies` plus `ShapeBestiary.ExtraEnemies`; their look is generated at runtime by `ShapeBestiary.Skin`.
- **Bosses.** The bosses are the six unsolved Millennium Prize Problems (`ShapeBestiary.Problems`, unique skills in `BossBrain`).
- **Upgrades.** There is no XP and no levels. 33 math bullet upgrades come only from chests (`MathUpgrades.All`, five rarities). Run state lives in `Loadout`, and the computed bullet in `Loadout.Stats`.
- **Run.** A run is 3 classes of 5 cars, chosen from 4 classes: Arithmetic, Geometry, Algebra, Calculus (`RunState`, `WagonCatalog`). The 5th car is the boss; after it comes `WagonSelectScreen`.
- **Meta.** π currency, Shop and Codex, saved in PlayerPrefs `TrainHell.Meta.*` (`MetaProgress`, `MetaMenu`).
- **Run save.** `RunSave` writes a snapshot (`TrainHell.Run.Save`) on entering each car; the main menu then shows Continue, which restarts that car with the same state. The save is cleared by `EndRun`, a new run and Restart, but not by quitting to the menu.
- **Elites.** Enemies can spawn with traits (`EliteAffixes`).
- **Control the environment.** Terminals (`FunctionTerminal`) stand on the top wall, the bottom wall or the floor. E or gamepad Y nearby switches one on for the player. An enemy bullet hitting the screen switches it on **against** the player (red): the wave hurts the square, the axis slows it, and −x turns the square's own bullets back at it. After that hostile trigger the cooldown is only 8 s. Effects are tied to the terminal, not the player. `y = sin x` is a wave across the car that damages enemies and leaves bullets alone. `x = 0` is an axis at the terminal's x that freezes enemies crossing it. `f(x) = −x` reverses enemy bullets within 4.5 of the terminal. `t' = t / 2` slows enemies and their bullets. `∇f` is a blast that hurts and pushes enemies near it. `lim x→0` pulls enemies toward it. Each car has two of the six kinds (`FunctionTerminal.AllKinds`); hacked versions hit the player. There are two per car, with a 25 s cooldown (×1.5 in boss cars). Oil barrels and steam valves are no longer placed (`WagonEnvironment`).
- **End screen.** After a win or a death, the HUD shows Restart (R / Start) and Main Menu (Esc / B) buttons; the pause menu does not open there (`GameHUD.EndScreenShown`).
- **Proc feedback.** `ProcFx` (in `MathBullet.cs`) gives each trigger its own flash, label and sound: crit, mod 3 power shot, ∂ burst, ÷2 split, λ zap.
- **Codex** has three tabs: Upgrades (plus problems), Bestiary and Terminals (your effect and the hacked effect). Enemies unlock on first kill (key `kill_<definition name>`, `ShapeBestiary.Catalog`).
- **Look.** The environment is recoloured at runtime by `DigitalSkin`, and `MathTheme` adds floating symbols. The main menu backdrop comes from `Tools/UI/make_digital_menu.py`.
- **Language.** UI text is English; code comments are Russian. Answer the user in their language.

## Where things are
- `Assets/Scripts/MathRun/`: new systems (upgrades, gun, bullets, chests, popup, shapes, bosses, elites, meta, theme, skin).
- `Assets/Scripts/Run/`: `RunState` (classes and cars, π via `EndRun`, revive), `RunDirector` (player setup, chests, solved problems), `WagonCatalog`.
- `Assets/Scripts/Enemies/`: `Enemy` (the `Spawn` hook applies the skin, elites and `BossBrain`; `Teleport`, `HoldAttacks`, `IsFree`), `EnemyBullet` (chainable `.Speed .Curve .Accel .Wave .Delay .Orbit .PassWalls .Life`), `WaveSpawner` (one fight per car, boss on car 5).
- `Assets/Scripts/UI/`: `UIKit` (code-built UI, 320×180 canvas), `GameHUD`, `WagonSelectScreen`, `PixelFont`, `PixelOutline`.
- `Assets/Editor/`: auto-setup and builders (`MenuBuilder`, `PixelFontSetup`, `ProcGenSetup`…).
- `Tools/` (Python 3 + Pillow, numpy, fontTools):
  - `UI/make_pixel_font.py`: the font. Add a glyph to dict `G`, then rebuild.
  - `UI/make_digital_menu.py`: the menu backdrop.
  - `Audio/make_math_audio.py`: new sounds.
  - `Audio/make_boss_music.py`: the boss theme `music_boss.wav` and the `boss_intro.wav` sting. `make_audio.py` overwrites `music_boss.wav` with the old track; rerun this one after it.
- **Intro and boss entrance.** `IntroCutscene` plays once per session before the first run (any key advances, Esc skips). `BossIntro` shows the "MILLENNIUM PROBLEM" banner with the boss figure standing on it when a boss spawns; the boss bar in `GameHUD` fills after it, framed by a per-problem ornament drawn at runtime by `BossBarArt` (wings plus a medallion with the mini boss), and the boss music starts with it (`AudioDirector`).
  - **Tutorial and ending.** `Tutorial.Offer` asks once before the first run whether to show tips (PlayerPrefs `TrainHell.Meta.TutorialChoice`); if yes, `Tutorial` shows four bottom tips in the first car (`TrainHell.Meta.TutorialDone`; delete both keys to be asked again). `VictoryEnding` plays after the third solved problem (solved cards, run summary), then the HUD end buttons appear.
  - **Never run `UI/make_train_hell_cinematic.py`**: it overwrites the menu backdrop.
- Legacy that is still present: `Spells/`, `SpellCaster`, elements, `Wagon_Engine`, `conductor`. The player's `SpellCaster` is destroyed at runtime. Enemy elements are still used.

## Recipes
- **New upgrade:**
  1. Add an entry to `MathUpgrades.All`.
  2. Add a field to `BulletStats` if needed.
  3. Map stacks to the field in `Loadout.Compute()`.
  4. Put the behaviour in `Gun.Fire` or `MathBullet`.
  5. Add any new glyph to the font.
- **New enemy:** add `New(...)` + `Cost(...)` in `ShapeBestiary.ExtraEnemies`, or an asset plus a `ProcGen.asset` entry plus a `ShapeBestiary.Skins` entry.
- **New boss:** add an entry to `ShapeBestiary.Problems` and two skills in `BossBrain.Skill`.
- **New shop item:** add it to `MetaProgress.Shop` and apply it in `RunDirector`, `Loadout.Compute` or `RunState`.
- **Sound:** generate it with `make_math_audio.py`, then call `Sfx.Play("name")`.

## Rules (each one learned from a real breakage)
1. **Before any commit**, `git grep -n "^<<<<<<< \|^>>>>>>> " -- .` must be empty. A `stash pop` conflict once shipped markers in 118 files.
2. `grep -rl "textureShape: 2" --include=*.meta "Train Hell/Assets"` must be empty. That value makes PNGs invisible as sprites (it caused missing floors and walls). If it appears, restore those metas from a good commit.
3. Do not restyle art on disk. Visual theming happens at runtime (`DigitalSkin`, `ShapeBestiary.Skin`). Enemy assets keep balance only.
4. The pixel font uses sizes 8, 16 and 24 only (`PixelFont.Snap`). Use `PixelOutline`, not `Outline`. The UI canvas is 320×180.
5. Files use CRLF; keep the line endings when editing with scripts.
6. Static caches must reset in `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`, because domain reload may be off.
7. A scene open in the Unity editor may be a stale in-memory copy after a pull. Reopen it with "Don't Save", never Ctrl+S over it.
8. Commit or push only when the user asks. Do not merge into `main` without the user.

## Checking work without Unity
Compile all scripts with Unity's bundled Roslyn (from Git Bash):
```
E="C:/Program Files/Unity/Hub/Editor/6000.5.8f1/Editor/Data"; P="<repo>/Train Hell"
R=""; for f in "$E/Managed/UnityEngine/"*.dll "$E/NetStandard/ref/2.1.0/netstandard.dll" "$P/Library/ScriptAssemblies/Unity.InputSystem.dll" "$P/Library/ScriptAssemblies/UnityEngine.UI.dll"; do R="$R -r:\"$f\""; done
eval "\"$E/DotNetSdk/dotnet.exe\" \"$E/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll\" -nologo -noconfig -nostdlib -target:library -langversion:9 -define:UNITY_EDITOR -out:check.dll $R $(find "$P/Assets/Scripts" "$P/Assets/Editor" -name '*.cs' | sed 's/.*/"&"/' | tr '\n' ' ')" 2>&1 | grep -v "CS1701\|CS1702"
```
The SDK path (`sdk/8.0.318`) may differ; look under `$E/DotNetSdk/sdk/`. The Unity log is at `Train Hell/Logs/Editor.log`.

Debug keys work only in the editor:
- in a car: **F11** spawns a random chest, **F12** a mythic chest, **PageDown** kills all enemies, **L** jumps to this class's boss car, **F1–F10** spawn the debug enemies;
- in the Shop window: **F12** gives +100π.
