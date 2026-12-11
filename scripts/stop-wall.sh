#!/bin/bash
# stop-wall.sh WALL_JSON: stops every process start-wall.sh started for
# WALL_JSON, on every tile's host and here (like the older kill-wall.py).
here=$(cd "$(dirname "$0")" && pwd)
[ $# -ge 1 ] || { echo "usage: $0 WALL_JSON"; exit 1; }
wall=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
me=$(hostname -s)
# [-] keeps the pattern from matching this command's own shell.
pattern="[-]wallConfig $wall"
for host in $(python3 "$here/walltiles.py" "$wall" 2> /dev/null | awk '$1 != "head" {print $1}' | sort -u); do
  if [ "$host" = localhost ] || [ "$host" = "$me" ]; then continue; fi
  echo "stopping on $host"
  ssh -n "$host" "pkill -f -- '$pattern'; pkill -f -- '[p]lacewin.sh -hostname'; sleep 2; pkill -9 -f -- '$pattern'" || true
done
echo "stopping here ($me)"
pkill -f -- "$pattern"; sleep 2; pkill -9 -f -- "$pattern"
pkill -f -- "[p]lacewin.sh -hostname" 2> /dev/null
echo stopped
