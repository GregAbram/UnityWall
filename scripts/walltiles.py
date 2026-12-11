#!/usr/bin/env python3
"""walltiles.py WALL_JSON: the tiles a wall.json gives, one line each:

    host display screen port i j x y

as TiledDisplayManager reads it: UnityWall's own form (one tile per process)
or DisplayCluster's (a "display" and a list of "screens" per process). A
process with several screens becomes several tiles, numbered per host from 0
(-wallScreen N); ports count up per host from 1901, or from a process's
"port". Prints a warning to stderr for every process it splits, and the head
node's host on a last line, "head HOST", if the file names one ("master").
"""
import json
import sys

DEFAULT_PORT = 1901


def tiles(wall):
    per_host = {}
    out = []
    for p in wall["processes"]:
        host = p["host"]
        screens = p.get("screens") or [{"i": p.get("i", 0), "j": p.get("j", 0), "x": 0, "y": 0}]
        n = per_host.get(host, 0)
        for k, s in enumerate(screens):
            port = p["port"] + k if p.get("port") else DEFAULT_PORT + n + k
            out.append({"host": host, "display": p.get("display") or ":0", "screen": n + k,
                        "port": port, "i": s.get("i", 0), "j": s.get("j", 0),
                        "x": s.get("x", 0), "y": s.get("y", 0), "sharing": len(screens)})
        if len(screens) > 1:
            names = ", ".join(f"screen {n + k}" for k in range(len(screens)))
            print(f"WARNING: wall.json gives {host} {len(screens)} screens in one process "
                  f"(display {p.get('display') or ':0'}).\n"
                  f"WARNING: UnityWall runs one process per screen instead: {host} {names},\n"
                  f"WARNING: each in its own window at that screen's x, y.", file=sys.stderr)
        per_host[host] = n + len(screens)
    return out


def main():
    wall = json.load(open(sys.argv[1]))
    for t in tiles(wall):
        print(t["host"], t["display"], t["screen"], t["port"], t["i"], t["j"], t["x"], t["y"])
    master = (wall.get("master") or {}).get("host")
    if master:
        print("head", master)


if __name__ == "__main__":
    main()
