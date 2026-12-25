#!/bin/zsh
# Takes the project from a clean checkout to tested, played and built, using Unity in batch mode.
#
#   tools/unity-verify.sh                     every step, in order
#   tools/unity-verify.sh editmode macos      only these
#   tools/unity-verify.sh --windowed playthrough   watch the playthrough in the Editor
#
# Steps: import, editmode, stage, playthrough, macos, ios, simulator. The licence is always checked first.
# Logs, test results and screenshots go to build/verify, builds to build/, both git-ignored.
# FENRIR_APPLE_TEAM_ID signs the Xcode project; FENRIR_DEVELOPMENT=1 makes development builds.
#
# Refuses to run while an Editor has this project open, and only ever stops the Unity it started.
setopt no_unset pipe_fail

VERSION=6000.4.9f1
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}"
ROOT="$(cd "$(dirname "$0")/.." && pwd -P)"
PROJECT="$ROOT/src/ProjectFenrir"
BUILD="$ROOT/build"
OUT="$BUILD/verify"
LOGS="$OUT/logs"
ALL=(import editmode stage playthrough macos ios simulator)

IMPORT_MINUTES=60       # the first import of a clean checkout is by far the longest
TEST_MINUTES=15
PLAY_MINUTES=75
STAGE_MINUTES=20
BUILD_MINUTES=60

EXIT_NO_LICENCE=198     # Unity's own code for it
LICENCE_MESSAGE="No valid Unity Editor license found"

unity_pid=""
windowed=0
summary=()
failed=0

say()  { print -r -- "$*"; }
note() { summary+=("$*"); say "   $*"; }

stop_own_unity() {
  [[ -n "$unity_pid" ]] || return 0
  kill "$unity_pid" 2>/dev/null
  # A moment to close the project properly before insisting.
  for _ in {1..20}; do kill -0 "$unity_pid" 2>/dev/null || break; sleep 1; done
  kill -9 "$unity_pid" 2>/dev/null
  unity_pid=""
}
trap 'say "Interrupted."; stop_own_unity; exit 130' INT TERM

# ── Guards ──────────────────────────────────────────────────────────────────

refuse_if_open() {
  local line lock="$PROJECT/Temp/UnityLockfile"
  while IFS= read -r line; do
    # Only this exact project: another checkout's path may begin with the same words.
    if [[ "${line:l} " == *"-projectpath ${PROJECT:l} "* || "${line:l}" == *"-projectpath \"${PROJECT:l}\""* ]]; then
      say "Unity has this project open. Close it first: two Editors on one project corrupt its Library."
      exit 1
    fi
  done < <(ps -axo command= | grep -F "Unity.app/Contents/MacOS/Unity" | grep -v -F "grep -F")
  if [[ -e "$lock" ]] && lsof -- "$lock" >/dev/null 2>&1; then
    say "Something has this project open ($lock is in use). Close it first."
    exit 1
  fi
}

# ── Running Unity ───────────────────────────────────────────────────────────

# run_unity <log name> <minutes> <arguments...>
run_unity() {
  local log="$LOGS/$1.log" minutes=$2 code
  shift 2
  refuse_if_open
  "$UNITY" "$@" -logFile "$log" >/dev/null 2>&1 &
  unity_pid=$!
  local deadline=$((SECONDS + minutes * 60))
  while kill -0 "$unity_pid" 2>/dev/null; do
    if (( SECONDS > deadline )); then
      say "   Stopped after $minutes minutes."
      stop_own_unity
      return 124
    fi
    sleep 1
  done
  wait "$unity_pid"; code=$?
  unity_pid=""
  if (( code == EXIT_NO_LICENCE )) || grep -q -F "$LICENCE_MESSAGE" "$log" 2>/dev/null; then no_licence; fi
  return $code
}

no_licence() {
  say ""
  say "Unity has no licence on this Mac, so nothing can be run."
  say "Open Unity Hub, sign in, and under Settings > Licences add a licence. Then run this again."
  exit $EXIT_NO_LICENCE
}

# The lines of a log that say why it failed, few enough to read.
explain() {
  local log="$LOGS/$1.log"
  grep -E "error CS[0-9]+|^\[Import\]|^\[Build\]|Exception: |BuildFailedException|executeMethod|Build Finished, Result: Failure|rror building" "$log" 2>/dev/null \
    | sort -u | head -15 | cut -c1-240 | sed 's/^/     /'
  say "     full log: ${log#$ROOT/}"
}

# ── Steps ───────────────────────────────────────────────────────────────────

# Unity settles its licence before it looks for the project, so a folder that does not exist answers
# the question in seconds and touches nothing.
step_licence() {
  if [[ ! -x "$UNITY" ]]; then
    say "Unity $VERSION is not installed at $UNITY."
    exit 1
  fi
  run_unity licence 5 -batchmode -nographics -quit -projectPath "$OUT/no-such-project"
  note "licence      ok"
}

step_import() {
  run_unity import $IMPORT_MINUTES -batchmode -nographics -quit -projectPath "$PROJECT" \
    -executeMethod Fenrir.Editor.ImportCheck.Report
}

# run_tests <step> <platform> <assembly> <minutes> <extra arguments...>
run_tests() {
  local step=$1 platform=$2 assembly=$3 minutes=$4 results="$OUT/$1.xml" code
  shift 4
  rm -f "$results"
  # Never with -quit, which ends Unity before the tests do.
  run_unity "$step" $minutes "$@" -projectPath "$PROJECT" -runTests -testPlatform "$platform" \
    -assemblyNames "$assembly" -testResults "$results"
  code=$?
  if [[ ! -f "$results" ]]; then
    say "   No results were written."
    return $(( code == 0 ? 1 : code ))
  fi
  python3 - "$results" <<'PY'
import sys, xml.etree.ElementTree as tree
run = tree.parse(sys.argv[1]).getroot()
print(f"   {run.get('passed')} passed, {run.get('failed')} failed, {run.get('skipped')} skipped in {float(run.get('duration', 0)):.0f} s")
for case in run.iter('test-case'):
    if case.get('result') == 'Failed':
        message = (case.findtext('failure/message') or '').strip().splitlines()
        print(f"     {case.get('fullname')}")
        for line in message[:4]: print(f"       {line[:220]}")
sys.exit(0 if int(run.get('failed', 1)) == 0 and int(run.get('passed', 0)) > 0 else 1)
PY
  local verdict=$?
  return $(( code != 0 ? code : verdict ))
}

step_editmode() { run_tests editmode EditMode Fenrir.Tests.EditMode $TEST_MINUTES -batchmode -nographics; }

# With graphics: the screenshots have to be drawn.
step_playthrough() {
  local mode=(-batchmode)
  (( windowed )) && mode=()
  rm -rf "$OUT/screenshots" "$OUT/playthrough.txt"
  FENRIR_VERIFY_OUT="$OUT" run_tests playthrough PlayMode Fenrir.Tests.PlayMode $PLAY_MINUTES $mode -testFilter PlaythroughTests
  local code=$?
  if [[ -f "$OUT/playthrough.txt" ]]; then
    grep -A3 "^RESULT" "$OUT/playthrough.txt" | sed 's/^/   /'
    say "     story: ${OUT#$ROOT/}/playthrough.txt, pictures: ${OUT#$ROOT/}/screenshots"
  fi
  return $code
}

# The 3D place and its duel, walked and played by script. Pictures again, so with graphics.
step_stage() {
  local mode=(-batchmode)
  (( windowed )) && mode=()
  rm -rf "$OUT/stage" "$OUT/stage-fight"
  FENRIR_VERIFY_OUT="$OUT" run_tests stage PlayMode Fenrir.Tests.PlayMode $STAGE_MINUTES $mode -testFilter "${FENRIR_STAGE_TESTS:-StageTests;StageFightTests;BladeTimingTests;StageLookTests;CasterKeysTests}"
  local code=$?
  for report in "$OUT"/stage/report.txt(N) "$OUT"/stage-fight/report.txt(N); do sed 's/^/     /' "$report"; done
  say "     pictures: ${OUT#$ROOT/}/stage, stage-fight and stage-look"
  return $code
}

# build_player <step> <Unity target> <method>
build_player() {
  FENRIR_BUILD_OUT="$BUILD" run_unity "$1" $BUILD_MINUTES -batchmode -nographics -quit -projectPath "$PROJECT" \
    -buildTarget "$2" -executeMethod "Fenrir.Editor.PlayerBuilds.$3"
}

step_macos() {
  build_player macos StandaloneOSX BuildMac || return $?
  say "     open \"${BUILD#$ROOT/}/macos/Fenrir.app\""
}

need_ios_module() {
  local editor="${UNITY%/Unity.app/*}"
  [[ -d "$editor/PlaybackEngines/iOSSupport" || -d "$editor/Unity.app/Contents/PlaybackEngines/iOSSupport" ]] && return 0
  say "   iOS Build Support is not installed. Add it in Unity Hub: Installs > $VERSION > Add modules."
  return 1
}

step_ios() {
  need_ios_module || return 1
  build_player ios iOS BuildIosDevice || return $?
  say "     open \"${BUILD#$ROOT/}/ios-device/Unity-iPhone.xcodeproj\""
}

step_simulator() {
  need_ios_module || return 1
  build_player simulator iOS BuildIosSimulator || return $?
  local log="$LOGS/xcodebuild.log" derived="$BUILD/ios-simulator-derived"
  xcodebuild -project "$BUILD/ios-simulator/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Release \
    -sdk iphonesimulator -destination "generic/platform=iOS Simulator" -derivedDataPath "$derived" \
    ARCHS=arm64 ONLY_ACTIVE_ARCH=NO CODE_SIGNING_ALLOWED=NO build >"$log" 2>&1
  local code=$?
  if (( code != 0 )); then
    grep -E "error: |BUILD FAILED" "$log" | sort -u | head -15 | cut -c1-240 | sed 's/^/     /'
    say "     full log: ${log#$ROOT/}"
    return $code
  fi
  say "     app: $(cd "$ROOT" && print -r -- ${derived#$ROOT/}/Build/Products/Release-iphonesimulator/*.app(N))"
}

# ── Main ────────────────────────────────────────────────────────────────────

steps=()
for argument in "$@"; do
  case "$argument" in
    --windowed) windowed=1 ;;
    all)        steps=($ALL) ;;
    licence|license) steps+=(licence) ;;
    -h|--help)  sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) if (( ${ALL[(Ie)$argument]} )); then steps+=("$argument"); else say "Unknown step '$argument'. Steps: $ALL"; exit 2; fi ;;
  esac
done
(( ${#steps} )) || steps=($ALL)

mkdir -p "$LOGS"
refuse_if_open
say "== licence"
step_licence

for step in $steps; do
  [[ "$step" == licence ]] && continue
  say "== $step"
  started=$SECONDS
  "step_$step"; code=$?
  took=$((SECONDS - started))
  if (( code == 0 )); then
    note "$(printf '%-12s ok      %4d s' "$step" $took)"
  else
    (( code == 124 )) || explain "$step"
    note "$(printf '%-12s FAILED  %4d s  (exit %d)' "$step" $took $code)"
    failed=1
    # Nothing after a failed import can tell us anything.
    [[ "$step" == import ]] && break
  fi
done

say ""
say "Summary"
for line in "${summary[@]}"; do say "  $line"; done
created=("${(@f)$(git -C "$ROOT" status --porcelain -- src/ProjectFenrir 2>/dev/null | grep -E '^\?\? .*\.meta"?$')}")
[[ -n "${created[1]:-}" ]] && say "  Unity made ${#created} new .meta files. Commit them: they hold the ids other files refer to."
exit $failed
