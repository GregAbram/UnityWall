# Building and Installing a Wall App on Rattler and Stallion

How to take a Unity app that uses `com.tacc.wall` from your desktop to TACC's
display walls. The [README](README.md) explains the package, `wall.json` and
the scripts; this page is the procedure for these two walls.

**Status (2026-12-11):** run on Rattler, across all 18 tiles, from
DisplayCluster's live wall file, with the head node on a VNC desktop on
`rattler`:

- the wall demo: the grid ran unbroken across every mullion, and all tiles
  kept the same time;
- DataManager's ABR and PVLink examples, with a `dm` on `rattler`
  (`WALL_ARGS="-dm rattler"`): every tile loaded its data, all 18 ABR
  processes starting at once and sharing one media folder, and the surface
  ran seamlessly across the mullion between the tiles it spanned.

Each run was checked from `ffmpeg` screenshots of every tile, stitched by the
tiles' places in the wall file. Not yet run on Stallion: its facts below come
from DisplayCluster's configuration and are marked unverified.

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
| Head node | `rattler`. Its own screen is `vislab`'s desktop, `:2`; it has no `:0`. Use a VNC desktop for the head node (step 4.1) | `stallion-manager`, from its DisplayCluster setup |
| Tiles | 18: 6 × 3 screens of 3840 × 2160, 45-pixel mullions | 18: 6 × 3 screens of 7680 × 4320, no mullions |
| Tile nodes | `r01`–`r18`, one screen each on `:0`, which any local account may draw on (no access control). They have no X tools (`xdpyinfo`, `xset`, `xwininfo`), but have `ffmpeg` | `nso-stallion01`…, two screens each, on separate X screens (`:0` and `:0.1`): two processes per node |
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
   its format. Check what it gives, without## 4. Run on Rattler

The wall is shared: agree a time with whoever runs it, since DisplayCluster
has to stop while your app runs. Your own account is enough: the tile nodes'
screens take any local user. (On the tile nodes `xdpyinfo` isn't installed,
so it can't tell you whether a display opens; it fails either way.)

1. **A desktop for the head node.** `rattler` has no `:0`, and its monitor's
   desktop (`:2`) belongs to `vislab`. Start a VNC desktop for yourself, kept
   off the network, with Xfce (GNOME won't start a second session for an
   account already logged in to GNOME). In `~/.vnc/config`:

   ```
   session=xfce
   geometry=1920x1280
   localhost
   alwaysshared
   ```

   Then `vncserver` (or root's `systemctl enable --now vncserver@:N` with
   `:N=you` in `/etc/tigervnc/vncserver.users`). It says which display it
   got, `:N`; connect from your desktop through a tunnel, with a VNC viewer
   on `localhost:590N`:

   ```bash
   ssh -N -L 590N:localhost:590N rattler.tacc.utexas.edu
   ```

2. **Stop DisplayCluster** the usual way (as `vislab`). Its windows cover the
   screens, and its processes use the GPUs.
3. **Start**, from `rattler`, with the head node on your VNC desktop:

   ```bash
   cd ~/walls/scripts
   HEAD_DISPLAY=:N ./start-wall.sh ~/walls/myapp/MyApp.x86_64 /home/vislab/DisplayCluster/configuration.json
   ```

   Each tile starts fullscreen on its node's `:0`; the head node opens on
   your VNC desktop, where you drive it. Logs go to `~/walls/scripts/logs/`:
   `wall-<node>-0.log` for each tile and `wall-head.log`.
4. **Check.** `wall-head.log` should list 18 `connected to tile` lines, and
   each tile's log `head node connected`. To see the wall without standing at
   it, capture a tile's screen with `ffmpeg`:

   ```bash
   ssh -n r05 'ffmpeg -loglevel error -y -f x11grab -video_size 3840x2160 -i :0 -frames:v 1 -vf scale=480:-1 ~/walls/r05.png'
   ```

   With the demo, the grid should run straight across every mullion, and all
   the clocks should agree.
5. **Stop**, then restart DisplayCluster as usual:

   ```bash
   ./stop-wall.sh /home/vislab/DisplayCluster/configuration.json
   ```

   **Q** on the head node also quits the whole wall.

The screens stayed awake through the first run. If a tile drops to about one
frame a second, its monitor has gone to power saving; the tile nodes have no
`xset` to wake it, so restart DisplayCluster's usual way of waking them, or
ask an administrator.

and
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
WALL_ARGS="-dm rattler" HEAD_DISPLAY=:N ./start-wall.sh ~/walls/abr/ABRExample.x86_64 /home/vislab/DisplayCluster/configuration.json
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

**The head node won't open its window: `Invalid MIT-MAGIC-COOKIE-1 key`.**
Its display belongs to another account (`rattler`'s `:2` is `vislab`'s). Use
your own VNC desktop (step 4.1).

**Some tiles show DisplayCluster's content.**
DisplayCluster is still running on those nodes: stop it first.

**A VNC desktop starts and is gone at once.**
Its log (`~/.vnc/*.log`) says the session couldn't start: use `session=xfce`.

**The VNC viewer's connection is refused.**
With `localhost` in the config, the desktop is only reachable through the
ssh tunnel (step 4.1).
