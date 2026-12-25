#!/bin/zsh
# Compiles the runtime, editor and test assemblies with the Roslyn compiler bundled in the
# Unity install, without starting the Editor (no licence needed). Catches compile errors only;
# it does not run the game or the tests. Requires Library/ScriptAssemblies from a prior Editor import.
UA="/Applications/Unity/Hub/Editor/6000.4.9f1/Unity.app/Contents/Resources/Scripting"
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
pk=(-r:"$SA/Unity.InputSystem.dll" -r:"$SA/Unity.TextMeshPro.dll" -r:"$SA/Unity.AI.Navigation.dll" -r:"$SA/Unity.Cinemachine.dll" -r:"$SA/UnityEngine.UI.dll")
common=(-nologo -target:library -langversion:9.0 -nostdlib+ -nowarn:CS1701,CS1702,CS0169,CS0649,CS0414 -define:UNITY_EDITOR -define:UNITY_6000_0_OR_NEWER -define:DEVELOPMENT_BUILD -define:UNITY_EDITOR_OSX -define:ENABLE_INPUT_SYSTEM)
rt=("${(@f)$(find "$P/Assets/_Project/Scripts" -name '*.cs')}")
echo "== Runtime (${#rt} files)"; "$DOTNET" "$CSC" $common $refs $pk -out:"$OUT/Fenrir.Runtime.dll" $rt || exit 1
ed=("${(@f)$(find "$P/Assets/_Project/Editor" -name '*.cs')}")
edrefs=(); for d in "$UA/Managed/UnityEngine"/UnityEditor*.dll; do edrefs+=(-r:"$d"); done
echo "== Editor (${#ed} files)"; "$DOTNET" "$CSC" $common $refs $pk $edrefs -r:"$OUT/Fenrir.Runtime.dll" -out:"$OUT/Fenrir.Editor.dll" $ed || exit 1
ts=("${(@f)$(find "$P/Assets/Tests" -name '*.cs')}")
NU="$(find "$LIB/PackageCache" -name nunit.framework.dll | head -1)"
echo "== Tests (${#ts} files)"; "$DOTNET" "$CSC" $common $refs $pk -r:"$NU" -r:"$SA/UnityEngine.TestRunner.dll" -r:"$OUT/Fenrir.Runtime.dll" -out:"$OUT/Fenrir.Tests.dll" $ts || exit 1
echo "ALL THREE ASSEMBLIES COMPILE"
