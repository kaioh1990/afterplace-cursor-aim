# Afterplace Cursor Aim

A small [BepInEx](https://github.com/BepInEx/BepInEx) mod for **Afterplace** that aims your sword slash at the mouse cursor, so you can aim with **gyro** (Steam Input "gyro to mouse") or a mouse. Projectiles your slash deflects follow it too.

- A pixel crosshair shows where you're aiming.
- Hands-off fallback: when the cursor hasn't moved for 5 seconds, the crosshair hides and the game's normal aiming (movement direction + aim assist) takes over again.
- Nothing runs next to the game. It's a patch in the game folder that loads with it.

## Install

Download **`AfterplaceCursorAim-vX.Y.Z-with-BepInEx.zip`** from [Releases](https://github.com/kaioh1990/afterplace-cursor-aim/releases). It contains BepInEx 5 and the mod. If you already use BepInEx 5 in Afterplace, grab `-plugin-only.zip` instead.

### Steam Deck / SteamOS / Linux

Afterplace's **native Linux build can't load mods** (it's compiled with IL2CPP, and BepInEx's Linux IL2CPP support crashes on it). The Windows build is regular Mono and mods cleanly, so run that one through Proton:

1. Steam: **Afterplace > Properties > Compatibility >** tick *Force the use of a specific Steam Play compatibility tool* and pick **Proton Experimental**. Steam downloads the Windows version (~35 MB). Your save is a file in the game folder that both versions use.
2. Install the mod, either way works:
   - **Script:** `bash scripts/install-steamos.sh` (downloads the latest release, backs up your save, unpacks into the game folder), or
   - **By hand:** unzip the release into the Afterplace folder (*Manage > Browse local files*).
3. **Properties > General > Launch Options:**
   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

### Windows

Unzip the release into the Afterplace folder (*Manage > Browse local files*). No launch option needed.

## Gyro aiming

The mod aims at the cursor; Steam Input turns gyro into mouse movement:

1. Launch Afterplace, open the controller layout (**Steam button > Controller settings** / *Edit Layout*).
2. **Gyro Behavior > As Mouse** (on Steam Deck: *Gyro Behavior* in the layout, "Gyro to Mouse").
3. Pick how gyro turns on: *Always on*, or *While touching the right trackpad / holding a button* if you want a ratchet.
4. Tune sensitivity to taste. Aim with the gyro, attack with your usual button.

Any mouse or touchpad works too.

## Settings

`BepInEx/config/io.github.kaioh1990.afterplace.cursoraim.cfg` (created on the first launch):

| Setting | Default | |
|---|---|---|
| `Aim.Enabled` | `true` | Aim attacks at the cursor. |
| `Aim.IdleSeconds` | `5` | Cursor aiming stays on this long after the cursor last moved. `0` = always. |
| `Aim.SnapToEnemies` | `false` | Light aim assist: aim at an enemy right under the crosshair. |
| `Aim.SnapRadius` | `0.6` | How close (world units) an enemy must be to the crosshair to snap. |
| `Crosshair.Show` | `true` | Draw the crosshair. |
| `Crosshair.Size` | `0.025` | Size as a fraction of the screen height. |
| `Crosshair.Color` | `FFFFFFE6` | RGBA hex. It always gets a dark outline. |
| `Debug.Log` | `false` | Log cursor/player state every 2 s (troubleshooting). |

## Uninstall

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` and the `BepInEx` folder from the game folder, and clear the launch option. Or use *Properties > Installed Files > Verify integrity*, which also restores anything changed. To go back to the native Linux build, untick the Proton setting.

## How it works

`PlayerControl.attack()` runs `UpdateDirection()` then `TargetAssist()` (the game's aim assist) and creates the slash along the resulting `direction`. While the cursor is in use, a Harmony prefix replaces `TargetAssist` with `FacePosition(cursor in world space)`, the same call the game's mobile touch aiming uses, so animation, lunge and deflection all follow. The cursor is projected onto the player's plane, so it also works where the camera tilts. Everything else is untouched.

## Building

Needs the .NET SDK (8+) and an Afterplace **Windows/Proton** install (for reference DLLs; nothing from the game is in this repo).

```sh
dotnet build src/AfterplaceCursorAim.csproj -c Release \
  -p:GameDir="/path/to/Afterplace" -p:BepInExCore="/path/to/BepInEx/core"
# release zips:
BEPINEX_DIR=/path/to/BepInEx_win_x64_5.4.23.6 scripts/package.sh
```

## Credits and licences

- This mod: MIT ([LICENSE](LICENSE)).
- Bundled in the release zip, unmodified: [BepInEx 5](https://github.com/BepInEx/BepInEx) (LGPL-2.1) with [HarmonyX](https://github.com/BepInEx/HarmonyX) (MIT). Their licences are in `third_party/` and in the zip under `BepInEx/licenses/`.
- Afterplace is by Evan Kice. This is an unofficial fan mod, not affiliated with or endorsed by the developer.
