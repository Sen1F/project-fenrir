#!/bin/zsh
# Lets the scripted player play a finished Mac app, title to duel, by keyboard and mouse events alone,
# and prints its report. Needs a development build. The app opens a window behind the others; it is muted,
# keeps to a save folder and settings of its own, and takes no notice of the Mac's keyboard and mouse.
#
#   tools/stage-play.sh [--app Fenrir.app] [--style good|poor|frantic|idle|edges|practice|all]
#                       [--hands mouse|trackpad] [--seed 1] [--seconds 260] [--out folder] [--to-the-end] [--frames]
#
# --frames measures the frame times: full screen, in front, and best with nobody at the Mac. Only then,
# and on mains power without low power mode, are they judged.
# --to-the-end plays one fight until somebody falls, however long that takes (ten minutes at most).
# While the game runs it holds the lock that Unity runs under too, and waits for it first: see game-lock.sh.
# "all" plays good with the mouse, good with a trackpad, then poor, frantic, idle and edges.
# "practice" chooses practice on the title instead, and goes through what it teaches.
# Leaves with 0 if every run passed, 1 if one failed, 2 if the app could not be played at all, as when
# the screen is locked: nothing is shown then, and the app stands still.
setopt no_unset pipe_fail
SELF="$0"; ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="$ROOT/build/macos/Fenrir.app"; STYLE=good; HANDS=mouse; SEED=1; SECONDS_MOST=260; OUT=""; ENDLESS=(); HOW=window
OWNER_SAVE="$HOME/Library/Application Support/DefaultCompany/Fenrir/save.json"

usage() { sed -n '2,/^setopt/p' "$SELF" | sed '$d; s/^# \{0,1\}//'; }
sorry() { print -u2 -r -- "$1"; exit 2; }
while (( $# )); do
  case "$1" in
    -h|--help) usage; exit 0 ;;
    --frames) HOW=full; shift ;;
    --to-the-end) ENDLESS=(-stagePlayerToTheEnd); SECONDS_MOST=900; shift ;;
    --app|--style|--hands|--seed|--seconds|--out)
      (( $# > 1 )) || sorry "$1 needs a value. See --help."
      case "$1" in
        --app) APP="${2%/}" ;; --style) STYLE="$2" ;; --hands) HANDS="$2" ;;
        --seed) SEED="$2" ;; --seconds) SECONDS_MOST="$2" ;; --out) OUT="$2" ;;
      esac
      shift 2 ;;
    *) sorry "'$1' is not something this script knows. See --help." ;;
  esac
done
[[ "$STYLE" == (good|poor|frantic|idle|edges|practice|all) ]] || sorry "There is no player called '$STYLE'. See --help."
[[ "$HANDS" == (mouse|trackpad) ]] || sorry "Hands are 'mouse' or 'trackpad', not '$HANDS'."
[[ "$SEED" == <-> && "$SECONDS_MOST" == <1-> ]] || sorry "The seed and the seconds are whole numbers."

[[ -d "$APP" ]] || sorry "There is no app at $APP yet. Build it first, or name another with --app."
NAME="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Contents/Info.plist" 2>/dev/null)" \
  && [[ -x "$APP/Contents/MacOS/$NAME" ]] || sorry "$APP is not an app that can be started."
# Without the player inside, the app would ignore the arguments and open the owner's own save.
DATA="$APP/Contents/Resources/Data"
grep -qa StagePlayerDuelist "$DATA/Managed/Fenrir.Runtime.dll" "$DATA/il2cpp_data/Metadata/global-metadata.dat" 2>/dev/null \
  || sorry "This app has no scripted player in it, so it was not started. It has to be a development build."

[[ -n "$OUT" ]] || OUT="$ROOT/build/stage-play/$(date +%Y%m%d-%H%M%S)"
mkdir -p "$OUT" && OUT="$(cd "$OUT" && pwd)" || sorry "The folder for the report could not be made."

source "$ROOT/tools/game-lock.sh"; source "$ROOT/tools/stage-app.sh"
trap 'exit 130' INT TERM HUP
trap "stop_app; forget_app; end_turn" EXIT

owners() { stat -f '%m %z' "$OWNER_SAVE" 2>/dev/null || print none; }

play() {
  local style="$1" hands="$2" dir="$OUT/$1-$2-$SEED" before code verdict
  [[ ! -e "$dir" ]] || sorry "$dir is already there. Choose another --out."
  mkdir -p "$dir"
  take_turn || return 2
  before="$(owners)"
  local power="$(power_state)" how
  print -r -- "== $style, $hands, seed $SEED"
  [[ "$HOW" == full ]] && how="$power" || how="$power, in a window"
  start_app $HOW "$dir/player.log" -stagePlayer "$dir" -stagePlayerStyle "$style" \
    -stagePlayerHands "$hands" -stagePlayerSeed "$SEED" -stagePlayerSeconds "$SECONDS_MOST" -stagePlayerPower "$how" $ENDLESS \
    || { [[ -n "$LOCKED" ]] || print -u2 "The app did not start."; exit 2; }
  # The app has its own limits; this one is for when they do not work either.
  local most=$(( SECONDS + SECONDS_MOST + 45 )) late=""
  while still_playing; do
    (( SECONDS < most )) || { late=1; stop_app; break; }
    sleep 0.5
  done
  [[ -z "$LOCKED" ]] || exit 2
  code="$(sed -nE 's/.*"leftWith": *([0-9]+).*/\1/p' "$dir/report.json" 2>/dev/null | head -1)"
  : ${code:=1}
  PID=""
  end_turn

  if [[ -f "$dir/report.txt" ]]; then cat "$dir/report.txt"
  else
    print "RESULT  FAIL"
    print "  - The app ended without a report. The last it did:"
    tail -5 "$dir/story.txt" 2>/dev/null | sed 's/^/      /'
  fi
  [[ -z "$late" ]] || print "  - It had to be stopped after $(( SECONDS_MOST + 45 )) s."
  [[ "$(power_state)" == "$power" ]] || print -r -- "  ? the power changed during the run, from '$power' to '$(power_state)': the frame times are of both"
  if [[ "$(owners)" != "$before" ]]; then
    print "  - The owner's save changed during the run. The app may have been open elsewhere; if not, this is serious."
    (( code )) || code=1
  fi
  print -r -- "files: $dir"
  print
  # A report that says fail is a failure, whatever the app left with.
  verdict="$(head -1 "$dir/report.txt" 2>/dev/null)"
  [[ "$verdict" == "RESULT  pass" ]] || (( code )) || code=1
  (( code <= 2 )) || code=1
  return $code
}

take_turn || exit 2
ready_app "$APP" || sorry "The app could not be copied."
if [[ "$STYLE" == all ]]; then runs=(good:mouse good:trackpad poor:mouse frantic:mouse idle:mouse edges:mouse)
else runs=("$STYLE:$HANDS"); fi
worst=0; lines=()
for run in $runs; do
  play "${run%:*}" "${run#*:}"; code=$?
  (( code > worst )) && worst=$code
  lines+=("$( (( code )) && print FAIL || print pass )  ${run%:*}, ${run#*:}")
done
(( $#runs > 1 )) && print -l -- $lines
exit $worst
