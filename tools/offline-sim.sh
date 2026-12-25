#!/bin/zsh
# Plays full runs with scripted play styles and prints the resulting hidden traits and the
# form each style reaches. No Editor needed. Usage: tools/offline-sim.sh [sloppiness 0..1]
# Other modes: tries [enemy] [fights] [rating], flow [fights] [miss], calibrate [fights] [miss], reference [runs] [miss], formfights [fights] [form], forms [runs] [miss], traits [runs] [miss] (see Sim.cs).
UA="/Applications/Unity/Hub/Editor/6000.4.9f1/Unity.app/Contents/Resources/Scripting"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; P="$ROOT/src/ProjectFenrir"; S="$P/Assets/_Project/Scripts"
OUT="${OUT:-$(mktemp -d)}"; mkdir -p "$OUT"
DOTNET="$UA/NetCoreRuntime/dotnet"; CSC="$UA/DotNetSdkRoslyn/csc.dll"
FW="$(ls -d "$UA/NetCoreRuntime/shared/Microsoft.NETCore.App"/*/ | tail -1)"
refs=(); for d in "$FW"*.dll; do refs+=(-r:"$d"); done
src=("${(@f)$(find "$S/Config" "$S/Traits" "$S/Casting" "$S/Duel" "$S/Run" -name '*.cs' ! -name 'ElementPalette.cs')}")
src+=("$S/Evolution/EvolutionCandidate.cs" "$S/Evolution/EvolutionChecker.cs"
      "$S/Evolution/EvolutionSignatureConfig.cs" "$S/Evolution/IEvolutionChecker.cs"
      "$S/Combat/DeathClassifier.cs" "$S/Entities/Player/PlayerDeathType.cs"
      "$S/Save/ISaveManager.cs" "$S/Save/SaveData.cs")
"$DOTNET" "$CSC" -nologo -target:exe -langversion:9.0 -nowarn:CS1701,CS1702,CS8632,CS0649 \
  -out:"$OUT/fenrir-sim.dll" $refs "$ROOT/tools/offline/UnityShim.cs" "$ROOT"/tools/offline/sim/*.cs $src || exit 2
print '{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "'"$(basename "$FW")"'" } } }' > "$OUT/fenrir-sim.runtimeconfig.json"
"$DOTNET" "$OUT/fenrir-sim.dll" "$P/Assets/StreamingAssets/Config" "$@"
