# Sourced by the scripts that let the game play itself; after game-lock.sh.
#
# They play a copy of the app that has a name of its own, so that it keeps settings of its own: window
# size, sound and progress of the game as its owner plays it stay as they are. The copy shares its data
# with the original on the disk and takes no room.
#
#   ready_app APP            makes the copy; sets NAME
#   start_app window|full LOG arg…   starts it; sets PID. A window opens behind whatever is in front.
#   stop_app                 stops the one that was started, and nothing else
PLAYED_ID=com.fenrir.projectfenrir.stageplayer
PLAYED="$ROOT/build/stage-app/Fenrir.app"
LSREGISTER=/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister
WINDOW=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720)
PID=""

ready_app() {
  local plist="$PLAYED/Contents/Info.plist"
  rm -rf "$PLAYED" && mkdir -p "${PLAYED:h}" && cp -Rc "$1" "$PLAYED" 2>/dev/null || cp -R "$1" "$PLAYED" || return 1
  /usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $PLAYED_ID" "$plist" || return 1
  # No place in the Dock, and nothing that makes it step in front.
  /usr/libexec/PlistBuddy -c 'Add :LSUIElement bool true' "$plist" 2>/dev/null
  codesign --force --sign - "$PLAYED" 2>/dev/null || return 1
  NAME="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$plist")"
}

start_app() {
  local how="$1" log="$2" front=""; shift 2
  # Unity remembers the last window; each run begins without one. A covered window must not be put to sleep.
  defaults delete "$PLAYED_ID" >/dev/null 2>&1
  defaults write "$PLAYED_ID" NSAppSleepDisabled -bool YES
  local place=()
  [[ "$how" == window ]] && { place=($WINDOW); front=-g; }
  open -n $front "$PLAYED" --args -logFile "$log" $place "$@" || return 1
  # "open" does not say which process it was. The lock sees to it that there is only this one.
  for i in {1..100}; do
    PID="$(pgrep -f "^$PLAYED/Contents/MacOS/$NAME " | head -1)"
    [[ -n "$PID" ]] && return 0
    sleep 0.1
  done
  return 1
}

stop_app() {
  [[ -n "$PID" ]] && kill -0 "$PID" 2>/dev/null || return 0
  kill "$PID" 2>/dev/null
  for i in {1..50}; do kill -0 "$PID" 2>/dev/null || return 0; sleep 0.1; done
  kill -9 "$PID" 2>/dev/null
}

# Its settings and its place among the known apps go again.
forget_app() {
  defaults delete "$PLAYED_ID" >/dev/null 2>&1
  rm -f "$HOME/Library/Preferences/$PLAYED_ID.plist"
  [[ -d "$PLAYED" ]] && "$LSREGISTER" -u "$PLAYED" >/dev/null 2>&1
  rm -rf "$PLAYED"
}
