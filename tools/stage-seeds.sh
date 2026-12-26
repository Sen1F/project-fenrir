#!/bin/zsh
# Plays the scripted player's fights without the game, one for each seed, and says what is in them: how
# often each string came, whether they repeat themselves, and red blows, fakes and throws. No Editor needed.
# It is how to choose the seeds worth recording: see stage-record.sh.
#
#   tools/stage-seeds.sh [first] [last] [good|poor|frantic] [best]
#
# "best" prints only the five seeds whose fight most surely holds all that a review of the warnings needs:
# a red blow of last_rites, two fakes, a throw, and four warnings that begin as a blow is perfectly guarded.
setopt no_unset
UA="/Applications/Unity/Hub/Editor/6000.4.9f1/Unity.app/Contents/Resources/Scripting"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; P="$ROOT/src/ProjectFenrir"; S="$P/Assets/_Project/Scripts"
OUT="$(mktemp -d)"; trap 'rm -rf "$OUT"' EXIT
DOTNET="$UA/NetCoreRuntime/dotnet"; CSC="$UA/DotNetSdkRoslyn/csc.dll"
FW="$(ls -d "$UA/NetCoreRuntime/shared/Microsoft.NETCore.App"/*/ | tail -1)"
refs=(); for d in "$FW"*.dll; do refs+=(-r:"$d"); done
src=("${(@f)$(find "$S/Config" "$S/Traits" "$S/Casting" "$S/Duel" "$S/Run" -name '*.cs' ! -name 'ElementPalette.cs')}")
src+=("$S/Evolution/EvolutionCandidate.cs" "$S/Evolution/EvolutionChecker.cs"
      "$S/Evolution/EvolutionSignatureConfig.cs" "$S/Evolution/IEvolutionChecker.cs"
      "$S/Combat/DeathClassifier.cs" "$S/Entities/Player/PlayerDeathType.cs"
      "$S/Save/ISaveManager.cs" "$S/Save/SaveData.cs"
      "$S/Presentation/HandGesture.cs"
      "$S"/Stage/StagePlayer{Story,Strings,Moves,Combinations,Fingers,Mind,Edges,Energy,Ledger,Duelist}.cs)
"$DOTNET" "$CSC" -nologo -target:exe -langversion:9.0 -optimize -define:UNITY_EDITOR -nowarn:CS1701,CS1702,CS8632,CS0649 \
  -out:"$OUT/seeds.dll" $refs "$ROOT/tools/offline/UnityShim.cs" "$ROOT"/tools/offline/seeds/*.cs $src || exit 2
print '{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "'"$(basename "$FW")"'" } } }' > "$OUT/seeds.runtimeconfig.json"
"$DOTNET" "$OUT/seeds.dll" "$P/Assets/StreamingAssets/Config" "${1:-1}" "${2:-20}" "${3:-good}" ${4:+"$4"}
