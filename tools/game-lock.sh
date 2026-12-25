# Sourced by the scripts that run the game. One Unity or one game at a time on this Mac: two at once
# spoil each other's frame times and inputs. The lock is an empty folder that everybody makes and
# removes; whoever starts Unity by hand uses the same one.
#
#   take_turn      waits until it is free and takes it; fails after an hour
#   end_turn       gives it back, and never somebody else's
#
# FENRIR_LOCK_HELD=1 says that the caller holds it already. FENRIR_LOCK names another folder.
GAME_LOCK="${FENRIR_LOCK:-$HOME/Developer/fenrir-wt/.unity-lock}"
GAME_LOCK_MINE=""
GAME_LOCK_SECONDS=3600

take_turn() {
  [[ -z "${FENRIR_LOCK_HELD:-}" && -z "$GAME_LOCK_MINE" ]] || return 0
  # Nobody shares this Mac's folder: there is nothing to wait for.
  [[ -d "${GAME_LOCK:h}" ]] || return 0
  local began=$SECONDS told=""
  until mkdir "$GAME_LOCK" 2>/dev/null; do
    [[ -n "$told" ]] || { told=1; print -r -- "   waiting: Unity or the game is running elsewhere ($GAME_LOCK)"; }
    if (( SECONDS - began > GAME_LOCK_SECONDS )); then
      print -u2 -r -- "Waited an hour for $GAME_LOCK. If nothing is running, whoever made it did not remove it."
      return 1
    fi
    sleep 2
  done
  GAME_LOCK_MINE=1
}

end_turn() {
  [[ -n "$GAME_LOCK_MINE" ]] || return 0
  GAME_LOCK_MINE=""
  rmdir "$GAME_LOCK" 2>/dev/null
}

# What the frame times depend on besides the game, in the words the report knows.
power_state() {
  local from=battery
  pmset -g batt 2>/dev/null | head -1 | grep -q 'AC Power' && from=mains
  pmset -g 2>/dev/null | grep -qE '^ *lowpowermode +1' && from="$from, low power mode"
  print -r -- "$from"
}
