#!/bin/bash
# Stops what start-wall-test.sh started: every tile, the head node and the dm.
cd "$(dirname "$0")"
[ -f wall-pids ] || { echo "nothing running"; exit 0; }
kill $(cat wall-pids) 2>/dev/null
sleep 2
kill -9 $(cat wall-pids) 2>/dev/null
rm -f wall-pids
echo stopped
