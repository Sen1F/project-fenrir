#!/bin/zsh
# Compiles every assembly with the Roslyn compiler bundled in the Unity install, without starting
# the Editor (no licence needed): the runtime as the Editor and as an iPhone build see it, the editor
# code with and without the iOS target, and the EditMode and PlayMode tests. Catches compile errors
# only; it does not run the game or the tests. Requires Library/ScriptAssemblies from a prior import.
UA="/Applications/Unity/Hub/Editor/6000.4.9f1/Unity.app/Contents/Resources/Scripting"
ENGINES="$UA/../../PlaybackEngines"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; P="$ROOT/src/ProjectFenrir"
OUT="${OUT:-$(mktemp -d)}"; mkdir -p "$OUT"
DOTNET="$UA/NetCoreRuntime/dotnet"; CSC="$UA/DotNetSdkRoslyn/csc.dll"
refs=(-r:"$UA/NetStandard/ref/2.1.0/netstandard.dll")
for d in "$UA/NetStandard/compat/2.1.0/shims/netstandard"/*.dll "$UA/NetStandard/compat/2.1.0/shims/netfx"/*.dll; do [ -f "$d" ] && refs+=(-r:"$d"); done
for d in "$UA/Managed/UnityEngine"/UnityEngine*.dll; do refs+=(-r:"$d"); done
# A git worktree has no Library of its own; borrow the main checkout's, read only.
LIB="$P/Library"
[ -d "$LIB/ScriptAssemblies" ] || LIB="$(dirname "$(git -C "$ROOT" rev-parse --path-format=absolute --git-common-dir)")/src/ProjectFenrir/Library"
SA="$LIB/ScriptAssemblies"
pk=(-r:"$SA/Unity.InputSystem.dll" -r:"$SA/Unity.TextMeshPro.dll" -r:"$SA/Unity.AI.Navigation.dll" -r:"$SA/Unity.Cinemachine.dll" -r:"$SA/UnityEngine.UI.dll"
    -r:"$SA/Unity.RenderPipelines.Core.Runtime.dll" -r:"$SA/Unity.RenderPipelines.Universal.Runtime.dll")
base=(-nologo -target:library -langversion:9.0 -nostdlib+ -nowarn:CS1701,CS1702,CS0169,CS0649,CS0414 -define:UNITY_6000_0_OR_NEWER -define:ENABLE_INPUT_SYSTEM)
common=($base -define:UNITY_EDITOR -define:DEVELOPMENT_BUILD -define:UNITY_EDITOR_OSX)
rt=("${(@f)$(find "$P/Assets/_Project/Scripts" -name '*.cs')}")
echo "== Runtime (${#rt} files)"; "$DOTNET" "$CSC" $common $refs $pk -out:"$OUT/Fenrir.Runtime.dll" $rt || exit 1
echo "== Runtime as an iPhone build"; mkdir -p "$OUT/ios"
"$DOTNET" "$CSC" $base -define:UNITY_IOS -define:ENABLE_IL2CPP $refs $pk -out:"$OUT/ios/Fenrir.Runtime.dll" $rt || exit 1
ed=("${(@f)$(find "$P/Assets/_Project/Editor" -name '*.cs')}")
edrefs=(); for d in "$UA/Managed/UnityEngine"/UnityEditor*.dll; do edrefs+=(-r:"$d"); done
echo "== Editor (${#ed} files)"; "$DOTNET" "$CSC" $common $refs $pk $edrefs -r:"$OUT/Fenrir.Runtime.dll" -out:"$OUT/Fenrir.Editor.dll" $ed || exit 1
# The macOS module ships the same Xcode project library as the iOS module, so the iOS-only code can
# be checked without the iOS module installed.
XCODE="$ENGINES/MacStandaloneSupport/UnityEditor.iOS.Extensions.Xcode.dll"
if [ -f "$XCODE" ]; then
  echo "== Editor with the iOS target"
  "$DOTNET" "$CSC" $common -define:UNITY_IOS $refs $pk $edrefs -r:"$XCODE" -r:"$OUT/Fenrir.Runtime.dll" -out:"$OUT/ios/Fenrir.Editor.dll" $ed || exit 1
else
  echo "== Editor with the iOS target: skipped, no Xcode project library in this install"
fi
NU="$(find "$LIB/PackageCache" -maxdepth 6 -name nunit.framework.dll | head -1)"
tests=(-r:"$NU" -r:"$SA/UnityEngine.TestRunner.dll" -r:"$OUT/Fenrir.Runtime.dll")
ts=("${(@f)$(find "$P/Assets/Tests/EditMode" -name '*.cs')}")
echo "== EditMode tests (${#ts} files)"; "$DOTNET" "$CSC" $common $refs $pk $tests -out:"$OUT/Fenrir.Tests.EditMode.dll" $ts || exit 1
pm=("${(@f)$(find "$P/Assets/Tests/PlayMode" -name '*.cs')}")
echo "== PlayMode tests (${#pm} files)"; "$DOTNET" "$CSC" $common $refs $pk $edrefs $tests -out:"$OUT/Fenrir.Tests.PlayMode.dll" $pm || exit 1
echo "ALL ASSEMBLIES COMPILE"
