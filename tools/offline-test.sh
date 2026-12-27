#!/bin/zsh
# Runs the engine-free EditMode tests without the Unity Editor (no licence needed).
# The game logic that does not depend on scenes is compiled together with small stand-ins
# for UnityEngine and NUnit (tools/offline/) and executed on the .NET runtime bundled with Unity.
# Tests that need the real engine (SaveManagerTests: JsonUtility) are left to Unity Test Runner.
# Usage: tools/offline-test.sh [FixtureNameFilter]
UA="/Applications/Unity/Hub/Editor/6000.4.9f1/Unity.app/Contents/Resources/Scripting"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; P="$ROOT/src/ProjectFenrir"; S="$P/Assets/_Project/Scripts"
OUT="${OUT:-$(mktemp -d)}"; mkdir -p "$OUT"
DOTNET="$UA/NetCoreRuntime/dotnet"; CSC="$UA/DotNetSdkRoslyn/csc.dll"
FW="$(ls -d "$UA/NetCoreRuntime/shared/Microsoft.NETCore.App"/*/ | tail -1)"
VER="$(basename "$FW")"
refs=(); for d in "$FW"*.dll; do refs+=(-r:"$d"); done

src=("${(@f)$(find "$S/Config" "$S/Traits" "$S/Duel" "$S/Casting" "$S/Run" -name '*.cs' ! -name 'ElementPalette.cs' 2>/dev/null)}")
src+=("$S/Evolution/EvolutionCandidate.cs" "$S/Evolution/EvolutionChecker.cs"
      "$S/Evolution/EvolutionSignatureConfig.cs" "$S/Evolution/IEvolutionChecker.cs"
      "$S/Combat/DeathClassifier.cs" "$S/Combat/AttackData.cs" "$S/Combat/AttackResolver.cs"
      "$S/Entities/Player/PlayerDeathType.cs" "$S/Awakening/ElementDistribution.cs"
      "$S/Awakening/ElementSeedService.cs" "$S/Save/KeychainBridge.cs"
      "$S/Save/ISaveManager.cs" "$S/Save/SaveData.cs" "$S/Save/SaveMigration.cs"
      "$S/Presentation/CreatureFrames.cs"
      "$S/Stage/PlaceDefinition.cs" "$S/Stage/PlaceReader.cs" "$S/Stage/IDuelStage.cs" "$S/Stage/DuelTally.cs" "$S/Stage/ICasterHands.cs"
      "$S/Stage/ActorClips.cs" "$S/Stage/DemoDuel.cs" "$S/Stage/StageDuel.cs"
      "$S"/Stage/StagePlayer{Story,Strings,Moves,Combinations,Fingers,Mind,Edges,Energy,Ledger,Duelist,Route,Report}.cs
      "$S/Presentation/FeedbackCues.cs" "$S/Presentation/DuelFeedback.cs" "$S/Presentation/StageSounds.cs" "$S/Presentation/FeedbackSettings.cs" "$S"/Presentation/{HandGesture,CasterControls,CasterPad,PracticeWords}.cs "$S/Stage/Evading.cs" "$S/Stage/BladeLine.cs")
tests=("${(@f)$(find "$P/Assets/Tests/EditMode" -name '*.cs' ! -name 'SaveManagerTests.cs')}")

"$DOTNET" "$CSC" -nologo -target:exe -langversion:9.0 -nowarn:CS1701,CS1702,CS8632 \
  -define:UNITY_EDITOR -out:"$OUT/fenrir-offline-tests.dll" $refs \
  "$ROOT"/tools/offline/*.cs $src $tests || exit 2

cat > "$OUT/fenrir-offline-tests.runtimeconfig.json" <<JSON
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "$VER" } } }
JSON
"$DOTNET" "$OUT/fenrir-offline-tests.dll" "$@"
