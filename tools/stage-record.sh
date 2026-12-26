#!/bin/zsh
# Records what the fight is reviewed by. The scripted player plays a finished Mac app in fixed steps of
# time, every frame is saved, and the frames are cut into moments. Needs a development build. The app
# opens a window behind the others and is silent; it keeps to a save folder and settings of its own.
#
#   tools/stage-record.sh [--app Fenrir.app] [--seeds "5 19 14"] [--poor-seed 1] [--hands mouse|trackpad]
#                         [--keep-raw]
#
# Everything goes to build/stage-record, which is emptied first:
#   index.txt     what was found where, and what was not seen
#   moments/      for each: frames/, sheet_*.jpg, motion.csv, hands.csv; the blows, the string and the stalk also side/ and side_sheet_*.jpg
#   blind/        twenty warnings without names, a red one, two fakes, a throw and four that begin as a blow
#                 is perfectly guarded among them; blind-key.csv beside it holds the answers
#   film-…mp4     the won fight, uncut, with the game's sound. Made from the fixed steps: it is NOT a
#                 recording in real time and hides every stutter. Those are in stage-play.sh's report
#   play/         the scripted player's own report and story for each run (its frame times mean nothing)
#
# While the game runs it holds the lock that Unity runs under too, and waits for it first: see game-lock.sh.
# Without --seeds it takes the three that stage-seeds.sh finds best, by the rules of this checkout: an app
# of other rules needs seeds of its own.
# It plays the good player with the first seed and the poor one, then further seeds only while moments are
# missing. Leaves with 0 if everything was found, 1 if something is missing, 2 if it could not record,
# as when the screen is locked.
setopt no_unset pipe_fail
SELF="$0"; ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="$ROOT/build/macos/Fenrir.app"; SEEDS=(); POOR=1; HANDS=mouse; KEEP=""
OUT="$ROOT/build/stage-record"; TOOLS="$ROOT/tools/stage-record"
OWNER_SAVE="$HOME/Library/Application Support/DefaultCompany/Fenrir/save.json"
FIGHT_SECONDS=300       # of the game's time
REAL_SECONDS=1500       # saving every frame takes longer than playing it
MOST_MB=1300            # of frames, all runs together
LEAST_MB=250            # what a run needs to be worth beginning
FREE_KB=$(( 4 * 1024 * 1024 ))

usage() { sed -n '2,/^setopt/p' "$SELF" | sed '$d; s/^# \{0,1\}//'; }
sorry() { print -u2 -r -- "$1"; exit 2; }
while (( $# )); do
  case "$1" in
    -h|--help) usage; exit 0 ;;
    --keep-raw) KEEP=1; shift ;;
    --app|--seeds|--poor-seed|--hands)
      (( $# > 1 )) || sorry "$1 needs a value. See --help."
      case "$1" in --app) APP="${2%/}" ;; --seeds) SEEDS=(${=2}) ;; --poor-seed) POOR="$2" ;; --hands) HANDS="$2" ;; esac
      shift 2 ;;
    *) sorry "'$1' is not something this script knows. See --help." ;;
  esac
done
[[ "$HANDS" == (mouse|trackpad) ]] || sorry "Hands are 'mouse' or 'trackpad', not '$HANDS'."
if (( ! $#SEEDS )); then
  SEEDS=(${=$("$ROOT/tools/stage-seeds.sh" 1 200 good best)})
  (( $#SEEDS > 3 )) || sorry "No seeds were found. Name some with --seeds."
  SEEDS=($SEEDS[1,3]); print -r -- "== seeds $SEEDS"
fi
for seed in $SEEDS $POOR; do [[ "$seed" == <-> ]] || sorry "'$seed' is not a seed: they are whole numbers."; done

[[ -d "$APP" ]] || sorry "There is no app at $APP yet. Build it first, or name another with --app."
NAME="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Contents/Info.plist" 2>/dev/null)" \
  && [[ -x "$APP/Contents/MacOS/$NAME" ]] || sorry "$APP is not an app that can be started."
DATA="$APP/Contents/Resources/Data"
# Without them the app would ignore the arguments and open the owner's own save.
for part in StagePlayerDuelist StageRecordSound; do
  grep -qa "$part" "$DATA/Managed/Fenrir.Runtime.dll" "$DATA/il2cpp_data/Metadata/global-metadata.dat" 2>/dev/null \
    || sorry "This app cannot record itself, so it was not started. It has to be a development build with the recorder in it."
done
(( $(df -k "$ROOT" | awk 'END { print $4 }') > FREE_KB )) || sorry "Less than 4 GB are free. Recording needs room for the raw frames."

mkdir -p "$OUT/.tool"
PICTURES="$OUT/.tool/pictures"
if [[ ! -x "$PICTURES" || "$TOOLS/pictures.swift" -nt "$PICTURES" ]]; then
  xcrun swiftc -O -suppress-warnings -o "$PICTURES" "$TOOLS/pictures.swift" || sorry "The picture tool could not be compiled. It needs Xcode's command line tools."
fi
source "$ROOT/tools/game-lock.sh"; source "$ROOT/tools/stage-app.sh"
! screen_locked || sorry "the screen is locked"
# Only what this script makes.
rm -rf "$OUT"/{raw,moments,blind,play} "$OUT"/{index.txt,blind-key.csv,jobs.json} "$OUT"/film-made-from-fixed-steps-*(N)

trap 'exit 130' INT TERM HUP
trap "stop_app; forget_app; end_turn" EXIT
owners() { stat -f '%m %z' "$OWNER_SAVE" 2>/dev/null || print none; }

runs=()
record() {      # style seed
  local room=$(( MOST_MB - $(du -sm "$OUT/raw" | cut -f1) ))
  (( room >= LEAST_MB )) || { print "No room for another run."; return 1; }
  take_turn || return 1
  local raw="$OUT/raw/$1-$2" play="$OUT/play/$1-$2" before="$(owners)" began=$SECONDS
  mkdir -p "$raw" "$play"
  print -r -- "== recording the $1 player, seed $2"
  start_app window "$play/player.log" -stageRecord "$raw" -stageRecordMost "$room" -stagePlayer "$play" -stagePlayerStyle "$1" \
    -stagePlayerHands "$HANDS" -stagePlayerSeed "$2" -stagePlayerSeconds "$FIGHT_SECONDS" -stagePlayerPower "fixed steps" \
    || { [[ -n "$LOCKED" ]] || print -u2 "The app did not start."; exit 2; }
  while still_playing; do
    (( SECONDS - began < REAL_SECONDS )) || { stop_app; print "   stopped after $REAL_SECONDS s"; break; }
    sleep 0.5
  done
  [[ -z "$LOCKED" ]] || exit 2
  PID=""
  end_turn
  [[ "$(owners)" == "$before" ]] || print "   The owner's save changed meanwhile. The app may have been open elsewhere; if not, this is serious."
  if [[ ! -f "$raw/recorded.txt" ]]; then
    print "   The app ended without closing the recording. The last it did:"
    tail -3 "$play/story.txt" 2>/dev/null | sed 's/^/      /'
    print -r -- "   log: $play/player.log"
    return 1
  fi
  runs+=("$raw")
  local size="$(du -sm "$raw" | cut -f1)" trouble="$(sed -n 's/^trouble *//p' "$raw/recorded.txt")"
  python3 -B "$TOOLS/cut.py" $runs --cull || return 1
  print -r -- "   $(sed -n 's/^frames //p' "$raw/recorded.txt") frames in $(( SECONDS - began )) s, $size MB; $(grep -c ' ended: ' "$play/story.txt") fights: $(sed -n 's/.*the fight ended: //p' "$play/story.txt" | tr '\n' ' ')"
  [[ -z "$trouble" ]] || print -r -- "   $trouble"
}

mkdir -p "$OUT/raw"
ready_app "$APP" || sorry "The app could not be copied."
record good "$SEEDS[1]" || exit 2
record poor "$POOR" || exit 2
lacking="$(python3 -B "$TOOLS/cut.py" $runs --missing)" || exit 2
for seed in ${SEEDS[2,-1]}; do
  [[ -n "$lacking" ]] || break
  print -r -- "   still missing: $lacking"
  record good "$seed" || break
  lacking="$(python3 -B "$TOOLS/cut.py" $runs --missing)" || exit 2
done

print "== cutting"
python3 -B "$TOOLS/cut.py" $runs --out "$OUT" --pictures "$PICTURES" || exit 2
[[ -n "$KEEP" ]] || rm -rf "$OUT/raw"
[[ -z "$lacking" ]] || print -r -- "NOT SEEN: $lacking"
print -r -- "$(du -sm "$OUT" | cut -f1) MB in $OUT"
[[ -z "$lacking" ]]
