#!/usr/bin/env bash
# Builds the plugin and the two release zips into dist/.
#   GAME_DIR=/path/to/Afterplace  (the Windows/Proton install, for reference DLLs)
#   BEPINEX_DIR=/path/to/extracted/BepInEx_win_x64_5.4.23.x  (bundled into the full zip)
set -euo pipefail
cd "$(dirname "$0")/.."
GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Afterplace}"
: "${BEPINEX_DIR:?set BEPINEX_DIR to an extracted BepInEx_win_x64_5.4.23.x zip}"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/AfterplaceCursorAim.csproj)"

dotnet build src/AfterplaceCursorAim.csproj -c Release -p:GameDir="$GAME_DIR" -p:BepInExCore="$BEPINEX_DIR/BepInEx/core"
DLL=src/bin/Release/net472/AfterplaceCursorAim.dll

rm -rf dist && mkdir -p dist/stage-plugin/BepInEx/plugins/AfterplaceCursorAim dist/stage-full
cp "$DLL" dist/stage-plugin/BepInEx/plugins/AfterplaceCursorAim/
cp -a "$BEPINEX_DIR"/. dist/stage-full/
cp -a dist/stage-plugin/. dist/stage-full/
mkdir -p dist/stage-full/BepInEx/licenses
cp third_party/BepInEx-LICENSE.txt third_party/HarmonyX-LICENSE.txt dist/stage-full/BepInEx/licenses/
cp LICENSE dist/stage-plugin/BepInEx/plugins/AfterplaceCursorAim/LICENSE.txt
cp LICENSE dist/stage-full/BepInEx/plugins/AfterplaceCursorAim/LICENSE.txt

python3 - "$VERSION" <<'PY'
import os, sys, zipfile
v = sys.argv[1]
for stage, name in (("stage-full", f"AfterplaceCursorAim-v{v}-with-BepInEx.zip"), ("stage-plugin", f"AfterplaceCursorAim-v{v}-plugin-only.zip")):
    root = os.path.join("dist", stage)
    with zipfile.ZipFile(os.path.join("dist", name), "w", zipfile.ZIP_DEFLATED) as z:
        for d, _, files in os.walk(root):
            for f in files:
                full = os.path.join(d, f)
                z.write(full, os.path.relpath(full, root))
    print("dist/" + name)
PY
rm -rf dist/stage-plugin dist/stage-full
