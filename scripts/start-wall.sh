#!/bin/bash
# start-wall.sh PLAYER WALL_JSON: starts a Unity app across a display wall.
#
# Starts one process for each tile in WALL_JSON (UnityWall's form or
# DisplayCluster's) on its host, over ssh: fullscreen when it is the only
# screen on its display at 0,0, else a borderless window the size of one
# screen, moved to that screen's x, y on its display; then the head node,
# here. A DisplayCluster process with several screens becomes one process per
# screen, with a warning. Stop the wall with stop-wall.sh WALL_JSON, or Q on
# the head node.
#
# Expects the same paths on every node (a shared home folder), and ssh to each
# without a password. Settings, from the environment:
#   RUNTIME        the Apptainer image to run the player in (Rocky 9); empty: run it directly
#                  (default: unity-runtime.sif beside this script, if there)
#   WALL_ARGS      more options for every process
#   HEAD_ARGS      more options for the head node only (for example its window size)
#   HEAD_DISPLAY   the head node's display (default: $DISPLAY, else :0)
#   LOG_DIR        where the logs go (default: logs/ beside this script, never the
#                  wall file's folder, which may be someone else's, like DisplayCluster's)
set -e
here=$(cd "$(dirname "$0")" && pwd)
[ $# -ge 2 ] || { sed -n '2,10s/^# \{0,1\}//p' "$0"; exit 1; }
player=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
wall=$(cd "$(dirname "$2")" && pwd)/$(basename "$2")
[ -x "$player" ] || chmod +x "$player"
RUNTIME=${RUNTIME-$( [ -f "$here/unity-runtime.sif" ] && echo "$here/unity-runtime.sif")}
LOG_DIR=${LOG_DIR:-$here/logs}
mkdir -p "$LOG_DIR"
run=""; [ -n "$RUNTIME" ] && run="apptainer exec --nv $RUNTIME"
# An X authority file outside the home folder (a VNC session's) must be seen inside.
case "$XAUTHORITY" in ""|"$HOME"/*) ;; *) [ -n "$RUNTIME" ] && run="apptainer exec --nv -B $(dirname "$XAUTHORITY") $RUNTIME" ;; esac
read -r W H < <(python3 -c 'import json,sys; d=json.load(open(sys.argv[1]))["dimensions"]; print(d["screenWidth"], d["screenHeight"])' "$wall")
me=$(hostname -s)

tiles=$(python3 "$here/walltiles.py" "$wall" 2> "$LOG_DIR/wall-warnings.txt")
if [ -s "$LOG_DIR/wall-warnings.txt" ]; then
  echo "=================================================================="
  cat "$LOG_DIR/wall-warnings.txt"
  echo "=================================================================="
  sleep 3
fi

on() {  # host command: runs here or over ssh
  if [ "$1" = localhost ] || [ "$1" = "$me" ]; then bash -c "$2"; else ssh -n "$1" "$2"; fi
}
head=$me
while read -r host display screen port i j x y; do
  if [ "$host" = head ]; then head=$display; continue; fi
  log="$LOG_DIR/wall-$host-$screen.log"
  echo "tile ($i, $j): $host screen $screen, display $display at $x,$y, port $port"
  if [ "$x" = 0 ] && [ "$y" = 0 ] && [ "$(echo "$tiles" | awk -v h="$host" -v d="$display" '$1 == h && $2 == d' | wc -l)" -eq 1 ]; then
    # The only screen on its display, at 0,0: fullscreen, nothing to place
    # (and tile nodes may lack the X tools placewin.sh uses).
    window="-screen-fullscreen 1 -screen-width $W -screen-height $H"
    place=""
  else
    window="-popupwindow -screen-fullscreen 0 -screen-width $W -screen-height $H"
    place="&& (nohup ./placewin.sh '-hostname $host -wallScreen $screen ' $x $y > /dev/null 2>&1 < /dev/null &)"
  fi
  on "$host" "cd '$here' && export DISPLAY=$display && \
    (nohup $run '$player' -wallConfig '$wall' -hostname $host -wallScreen $screen \
       $window -logFile '$log' $WALL_ARGS > /dev/null 2>&1 < /dev/null &) $place"
done <<< "$tiles"

echo "head node: $head, display ${HEAD_DISPLAY:-${DISPLAY:-:0}}"
DISPLAY=${HEAD_DISPLAY:-${DISPLAY:-:0}} nohup $run "$player" -wallConfig "$wall" -hostname "$head" \
  -logFile "$LOG_DIR/wall-head.log" $WALL_ARGS $HEAD_ARGS > /dev/null 2>&1 < /dev/null &
echo "started; logs in $LOG_DIR/wall-*.log. Stop with: $here/stop-wall.sh $wall"
