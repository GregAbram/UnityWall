#!/bin/bash
# start-wall-test.sh abr|pvlink|demo [COLS ROWS [W H]]: a whole tiled display wall
# on one Linux machine, for testing: a head node and COLS x ROWS tile
# processes in a grid of windows, all following one dm (the demo needs none).
# All tiles start at once. Stop it with stop-wall-test.sh. See WALL.md.
#
# Runs on the current $DISPLAY. Expects in this folder (each can be set):
#   abr/ABRExample.x86_64, pvlink/PVLinkExample.x86_64,
#   demo/WallDemo.x86_64                                Linux builds (APP_DIR)
#   dm                                                  the DataManager (DM)
#   store/                                              the store to show (STORE)
#   unity-runtime.sif                                   the runtime (RUNTIME; empty: run directly)
# WALL_ARGS adds options to every process, for example WALL_ARGS=-fly for the demo.
set -e
cd "$(dirname "$0")"
app=${1:-abr}; cols=${2:-3}; rows=${3:-3}
W=${4:-427}; H=${5:-240}       # tile size: Unity won't open a window much under 200 high
GX=8; GY=8                     # the gaps between windows, used as the mullions
DM=${DM-./dm}; STORE=${STORE:-store}; RUNTIME=${RUNTIME-unity-runtime.sif}
case $app in
  abr)    exe=${APP_DIR:-.}/abr/ABRExample.x86_64; title=ABRExample ;;
  pvlink) exe=${APP_DIR:-.}/pvlink/PVLinkExample.x86_64; title=PVLinkExample ;;
  demo)   exe=${APP_DIR:-.}/demo/WallDemo.x86_64; title=WallDemo; DM= ;;
  *) echo "usage: $0 abr|pvlink|demo [COLS ROWS [W H]]"; exit 1 ;;
esac
[ -n "$DISPLAY" ] || { echo "set DISPLAY"; exit 1; }
chmod +x "$exe"
# The NVIDIA driver, when there is one, for the container to render with.
gpu=""; [ -n "$RUNTIME" ] && command -v nvidia-smi > /dev/null && gpu=--nv
# An X authority file outside the home folder (a VNC session's) must be seen inside.
[ -n "$RUNTIME" ] && [ -n "$XAUTHORITY" ] && gpu="$gpu -B $(dirname "$XAUTHORITY")"

python3 - "$cols" "$rows" "$W" "$H" "$GX" "$GY" > wall-test.json <<'PY'
import json, sys
c, r, w, h, gx, gy = map(int, sys.argv[1:])
tiles = [{"host": f"t{i}_{j}", "ip": "127.0.0.1", "port": 1901 + j * c + i, "i": i, "j": j}
         for j in range(r) for i in range(c)]
print(json.dumps({"master": {"host": "head", "aspect": w / h},
                  "dimensions": {"numTilesWidth": c, "numTilesHeight": r,
                                 "screenWidth": w, "screenHeight": h,
                                 "mullionWidth": gx, "mullionHeight": gy,
                                 "aspect": w / h, "scaling": 0},
                  "processes": tiles}, indent=1))
PY

rm -f wall-pids wall-*.log
dm_arg=""
if [ -n "$DM" ]; then
  "$DM" --store "$STORE" --host 127.0.0.1 > wall-dm.log 2>&1 & echo $! >> wall-pids
  dm_arg="-dm 127.0.0.1"
  sleep 1
fi
run() {  # name [extra args]
  name=$1; shift
  ${RUNTIME:+apptainer exec $gpu "$RUNTIME"} "$exe" $dm_arg \
    -ABRConfig "$PWD" -wallConfig "$PWD/wall-test.json" -hostname "$name" \
    -screen-fullscreen 0 -screen-width "$W" -screen-height "$H" \
    -logFile "$PWD/wall-$name.log" $WALL_ARGS "$@" > /dev/null 2>&1 < /dev/null &
  echo $! >> wall-pids
}
for j in $(seq 0 $((rows - 1))); do
  for i in $(seq 0 $((cols - 1))); do run "t${i}_$j" -popupwindow; done
done
run head

# Lay the windows out: the tiles in their grid, the head node to the right.
for pass in 1 2 3 4 5 6; do
  sleep 5
  for id in $(xwininfo -root -tree | grep "\"$title\"" | awk '{print $1}'); do
    wpid=$(xprop -id "$id" _NET_WM_PID 2>/dev/null | awk '{print $NF}')
    name=$(tr '\0' ' ' < "/proc/$wpid/cmdline" 2>/dev/null | sed -n 's/.*-hostname \([^ ]*\).*/\1/p')
    case "$name" in
      head) ./movewin.py "$id" $((10 + cols * (W + GX))) 40 ;;
      t*_*) i=${name#t}; i=${i%_*}; j=${name#*_}
            ./movewin.py "$id" $((5 + i * (W + GX))) $((34 + j * (H + GY))) ;;
    esac
  done
done
echo "started a head node and $((cols * rows)) tiles; logs in wall-*.log"
