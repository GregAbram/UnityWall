# Building and Installing a Wall App on Rattler and Stallion

How to take a Unity app that uses `com.tacc.wall` from your desktop to TACC's
display walls. The [README](README.md) explains the package, `wall.json` and
the scripts; this page is the procedure for these two walls.

**Status (2026-12-11):** the procedure has been tested end to end on
rattler-dev, a single machine. It hasn't been run on Rattler or Stallion yet;
the facts about Rattler below were checked on the machines, the facts about
Stallion come from DisplayCluster's configuration and are marked unverified.

## 1. Build the app

On Windows or a Mac with **Unity 6000.3.10f1** and **Linux Build Support
(Mono)** (Unity Hub > Installs > the version's gear > Add modules):

1. Add the package to `Packages/manifest.json`:

   ```json
   "com.tacc.wall": "https://github.com/GregAbram/UnityWall.git?path=/Packages/com.tacc.wall"
   ```

2. At startup, add `WallView` to the camera with the object your app moves as
   its `content`, and on a tile, hide your on-screen controls (see "Using it
   in an app" in the README). Animate with `WallClock.Seconds` unless every
   process follows another shared clock (a DataManager). Add `WallSync` to
   anything else the head node moves.
3. In **Player Settings**, turn on **Run In Background**. A tile's window is
   never focused, and Unity pauses an unfocused player: a tile that starts
   unfocused never finishes loading.
4. Build for **Linux, x86_64, Mono** (File > Build Profiles, or a build
   script like the demo's `Tools > Wall Demo > Build Linux`).

The result is `<name>.x86_64` with `UnityPlayer.so`, `<name>_Data/` and two
`libdecor` libraries beside it. Copy all of them; the player needs them all.

For a first run on a wall, use the demo (`WallDemo`) instead of your own app:
its calibration grid shows at once whether `wall.json` and the window
positions are right.

## 2. What the walls are

| | Rattler | Stallion (unverified) |
| --- | --- | --- |
| Head node | `rattler` | `stallion-manager`, from its DisplayCluster setup |
| Tiles | 18: 6 × 3 screens of 3840 × 2160, 45-pixel mullions | 18: 6 × 3 screens of 7680 × 4320, no mullions |
| Tile nodes | `r01`–`r18`, one screen each on `:0` | `nso-stallion01`…, two screens each, on separate X screens (`:0` and `:0.1`): two processes per node |
| OS | Rocky Linux 9.7 (head), 9.5 (tiles): glibc 2.34, so players run through the runtime image | Probably Rocky 9 as well |
| GPU | GTX 980 Ti, NVIDIA driver 570 | |
| Home folder | Shared: the tiles mount `rattler:/home` | |
| Apptainer | On the head node and the tiles | |
| DisplayCluster | Runs as `vislab`, with its wall file at `/home/vislab/DisplayCluster/configuration.json` | Runs as `vislab` |
| Logging in | `ssh rattler`, then `ssh r01` … without a password | Interactive (keyboard) sign-in; passwordless ssh between its nodes not yet checked |

The repository copy of DisplayCluster's Rattler file
(`config/configure_rattler.json`, 7 × 3 with 75-pixel mullions) isn't what
Rattler runs; use the live file above.

## 3. Install on Rattler

Everything goes in your home folder on `rattler`, which every tile node sees
at the same path.

1. **The player.** Copy the whole `Builds/Linux` folder:

   ```bash
   rsync -a Builds/Linux/ rattler:walls/myapp/
   ```

2. **The runtime image**, once, shared by every app: build `unity-runtime.sif`
   as in [runtime/README.md](runtime/README.md) (Docker on any machine, then
   `apptainer build` on Rattler), or copy one already built, and put it beside
   the scripts.
3. **The scripts**, once: copy this repository's `scripts` folder to
   `rattler:walls/scripts/`.
4. **The wall file.** Use DisplayCluster's live one directly; UnityWall reads
   its format. Check what it gives, without starting anything:

   ```bash
   ~/walls/scripts/walltiles.py /home/vislab/DisplayCluster/configuration.json
   ```

   It lists 18 tiles, `r01`–`r18`, each on `:0` and port 1901, from `r07` at
   the top left. (The head node is the machine you start from, which isn't in
   the list.)

## 4. Run on Rattler

The wall is shared: agree a time with whoever runs it, since DisplayCluster
has to stop while your app runs.

1. **Stop DisplayCluster** the usual way (as `vislab`). Its windows cover the
   screens, and its processes use the GPUs.
2. **Screen access.** The tile nodes' X servers let `vislab` draw, not other
   accounts: as `gda`, `DISPLAY=:0` on `r01` is refused. Either run the wall
   app as `vislab`, or have `vislab` allow your account on every node and on
   the head node, before you start:

   ```bash
   for n in rattler r01 r02 r03 r04 r05 r06 r07 r08 r09 r10 r11 r12 r13 r14 r15 r16 r17 r18; do
     ssh $n 'DISPLAY=:0 xhost +si:localuser:gda'
   done
   ```

3. **Screens awake.** A monitor in power saving drops a player to about one
   frame a second:

   ```bash
   for n in r01 r02 r03 r04 r05 r06 r07 r08 r09 r10 r11 r12 r13 r14 r15 r16 r17 r18; do
     ssh $n 'DISPLAY=:0 xset s off -dpms; DISPLAY=:0 xset dpms force on'
   done
   ```

4. **Start**, from `rattler`:

   ```bash
   cd ~/walls/scripts
   HEAD_DISPLAY=:0 ./start-wall.sh ~/walls/myapp/MyApp.x86_64 /home/vislab/DisplayCluster/configuration.json
   ```

   It starts a borderless 3840 × 2160 window on each tile node, places it, and
   starts the head node on `rattler`'s own display. DisplayCluster's folder
   isn't writable by other accounts, so the logs go to `~/walls/scripts/logs/`:
   `wall-<node>-0.log` for each tile and `wall-head.log`.
5. **Check:** the demo's grid should run straight across every mullion, and
   each tile's corner names its node. The head node's log lists every tile it
   connected to.
6. **Stop**, then restart DisplayCluster as usual:

   ```bash
   ./stop-wall.sh /home/vislab/DisplayCluster/configuration.json
   ```

   **Q** on the head node also quits the whole wall.

### ABR and PVLink on Rattler

Build them from the DataManager repository's examples (**Tools > Example >
Build Linux**). Every process must follow one DataManager: run a `dm` on
`rattler` with the store, and add it to every process:

```bash
~/walls/dm --store ~/walls/store &
WALL_ARGS="-dm rattler" HEAD_DISPLAY=:0 ./start-wall.sh ~/walls/abr/ABRExample.x86_64 /home/vislab/DisplayCluster/configuration.json
```

`scripts/build-linux.sh` in the DataManager repository builds `dm` for Rocky 9.

## 5. Stallion

The same procedure should apply, with these differences, all unverified until
the first run:

- **Two processes per tile node.** Stallion's DisplayCluster file has two
  processes on each node, one per X screen (`:0` and `:0.1`). UnityWall runs
  them as two tiles of that node (`-wallScreen 0` and `1`, ports 1901 and
  1902); `start-wall.sh` does this from the file. Nothing is split, so no
  warning.
- **8K screens.** Each tile is 7680 × 4320; check the GPUs keep up with your
  app at that size before relying on it.
- **Logging in.** Stallion's nodes ask for an interactive sign-in from
  outside. `start-wall.sh` needs ssh from the head node to each tile node
  without a password; check that first (`ssh nso-stallion01 hostname` from the
  head node).
- **The wall file, home folder, Apptainer and screen access** need the same
  checks as on Rattler: find DisplayCluster's live file, run `walltiles.py`
  on it, and check `apptainer` and `DISPLAY=:0` on a tile node.

## If something goes wrong

Besides the README's list:

**`gda can't open display :0`, or tiles exit at once with an X error.**
Your account may not draw on that node's screen: see step 4.2.

**Some tiles show DisplayCluster's content.**
DisplayCluster is still running on those nodes: stop it first.

**A tile window sits at the wrong place or size.**
`placewin.sh` couldn't find it within two minutes (look for `placewin: no
window` in the tile node's output), or the X screen is larger than one tile.
Check the node's `x`, `y` in the wall file with `walltiles.py`.
