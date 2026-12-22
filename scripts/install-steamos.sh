#!/usr/bin/env bash
# Installs Afterplace Cursor Aim on SteamOS / Linux (Afterplace running through Proton).
#   bash install-steamos.sh                  # downloads the latest release
#   bash install-steamos.sh path/to/zip      # uses a release zip you already have
# Afterplace's native Linux build can't load mods, so the game must use Proton (see README).
set -euo pipefail

REPO="kaioh1990/afterplace-cursor-aim"
APPID=2721530

find_game() {
  local libs=() steam
  for steam in "$HOME/.local/share/Steam" "$HOME/.steam/steam" "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam"; do
    [ -f "$steam/steamapps/libraryfolders.vdf" ] || continue
    libs+=("$steam")
    while IFS= read -r p; do libs+=("$p"); done < <(sed -n 's/^[[:space:]]*"path"[[:space:]]*"\(.*\)"/\1/p' "$steam/steamapps/libraryfolders.vdf")
  done
  for lib in "${libs[@]}"; do
    if [ -f "$lib/steamapps/appmanifest_$APPID.acf" ] && [ -d "$lib/steamapps/common/Afterplace" ]; then
      echo "$lib/steamapps/common/Afterplace"; return 0
    fi
  done
  return 1
}

GAME="$(find_game)" || { echo "Afterplace isn't installed in any Steam library I can find." >&2; exit 1; }
echo "Afterplace: $GAME"

if [ ! -f "$GAME/Afterplace.exe" ]; then
  cat >&2 <<MSG
This is Afterplace's native Linux build, which can't load mods.
In Steam: Afterplace > Properties > Compatibility > "Force the use of a specific Steam Play
compatibility tool" > Proton Experimental. Let Steam download the update, then run this again.
MSG
  exit 1
fi

ZIP="${1:-}"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
if [ -z "$ZIP" ]; then
  URL="$(curl -fsSL "https://api.github.com/repos/$REPO/releases/latest" | sed -n 's/.*"browser_download_url": *"\([^"]*AfterplaceCursorAim-v[^"]*-with-BepInEx\.zip\)".*/\1/p' | head -1)"
  [ -n "$URL" ] || { echo "Couldn't find the latest release download." >&2; exit 1; }
  echo "Downloading $URL"
  curl -fL --progress-bar -o "$TMP/mod.zip" "$URL"
  ZIP="$TMP/mod.zip"
fi

# Back up the save (it lives in the game folder) before touching anything.
if ls "$GAME"/save*.json >/dev/null 2>&1; then
  BK="$HOME/afterplace-save-backup-$(date +%Y%m%d-%H%M%S)"
  mkdir -p "$BK" && cp -p "$GAME"/save*.json "$BK"/ && echo "Save backed up to $BK"
fi

python3 - "$ZIP" "$GAME" <<'PY'
import sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
z.extractall(sys.argv[2])
print(f"Installed {len(z.namelist())} files")
PY

cat <<MSG

Done. One last step in Steam:
  Afterplace > Properties > General > Launch Options:
      WINEDLLOVERRIDES="winhttp=n,b" %command%

Then set up gyro aiming in the game's controller layout (see README, "Gyro aiming").
Settings: $GAME/BepInEx/config/io.github.kaioh1990.afterplace.cursoraim.cfg (created on first launch)
MSG
