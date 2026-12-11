#!/bin/bash
# placewin.sh PATTERN X Y: waits for the window of the process whose command
# line matches PATTERN (pgrep -f), and moves it to X, Y on $DISPLAY. Used by
# start-wall.sh on each tile node; gives up after two minutes.
cd "$(dirname "$0")"
pattern=$1; x=$2; y=$3
for k in $(seq 60); do
  sleep 2
  pids=" $(pgrep -f -- "$pattern" | grep -v "^$$\$" | tr '\n' ' ')"
  for id in $(xwininfo -root -tree 2>/dev/null | grep -E '^ +0x[0-9a-f]+ "' | awk '{print $1}'); do
    wpid=$(xprop -id "$id" _NET_WM_PID 2>/dev/null | awk '{print $NF}')
    case "$pids" in *" $wpid "*)
      ./movewin.py "$id" "$x" "$y"
      sleep 3; ./movewin.py "$id" "$x" "$y"   # again, after the window manager settles
      exit 0 ;;
    esac
  done
done
echo "placewin: no window for '$pattern'" >&2
exit 1
