# UnityWall: one Unity app across a tiled display wall

Runs a Unity app across a tiled display wall such as TACC's Rattler or
Stallion. One copy of the app runs as the **head node**, where people drive
it; one copy runs for each **tile** of the wall. Each tile draws its own
off-axis piece of the head node's view, so together the tiles show one
picture across the whole wall, with the mullions between screens taken into
account. The head node sends its camera, the pose of the content and its clock
to the tiles every frame.

It needs no particular renderer or data source. The ABR and PVLink apps in
[GregAbram/DataManager](https://github.com/GregAbram/DataManager) use it (see
its `WALL.md`), and so does the demo here, which uses nothing else.

Adapted from ABR_Assets' `TiledDisplayManager` and `CameraModel`.

| Folder | What |
| --- | --- |
| `Packages/com.tacc.wall` | The Unity package |
| `WallDemo` | A Unity project with no data: a calibration grid and moving shapes, for setting up and checking a wall |
| `runtime` | An Apptainer runtime for Unity 6 players on Rocky/RHEL 9 |
| `scripts` | Start a whole wall on one Linux machine, for testing |

## The package

| Part | What it does |
| --- | --- |
| `TiledDisplayManager` | Reads `wall.json`, finds this process in it, and connects the head node to every tile (TCP, tagged messages down to the tiles). Connecting happens in the background, so processes start in any order. **Q** on the head node quits the whole wall |
| `WallView` | On the camera. The head node sends its camera pose, field of view, content pose and clock every frame; each tile applies them and draws its piece. Tiles cull with the whole wall's view |
| `WallClock` | `WallClock.Seconds`: the head node's time, the same on every process. Animate by it and every tile shows the same moment |
| `WallCameraNav` | Optional, on the camera: fly-through controls from CameraModel. Drag turns the view about the camera, scroll flies forward and back, **S** saves the view and **R** returns to it |
| `Configurator` | Reads the command line and an optional `svis.json` in the config folder; the command line wins |

### Using it in an app

Add it to the project's `Packages/manifest.json`:

```json
"com.tacc.wall": "https://github.com/GregAbram/UnityWall.git?path=/Packages/com.tacc.wall"
```

Then, on the camera, add `WallView` and set its `content` to the object your
app moves (or leave it empty if only the camera moves):

```csharp
using TACC.Wall;

var wall = TiledDisplayManager.Instance;   // reads -wallConfig; off a wall if none
if (wall.IsWall)
{
    Camera.main.gameObject.AddComponent<WallView>().content = myContent;
}
if (wall.IsTile)
{
    // hide on-screen controls, ignore the mouse: the head node drives
}
```

Animate with `WallClock.Seconds` instead of `Time.time`, unless your app
follows another clock shared by every process (as the DataManager apps do).
Add `WallCameraNav` to the camera for fly-through controls. Every process keeps
running when its window isn't focused (`Application.runInBackground`), which a
wall needs; set **Run In Background** in the player settings as well.

## wall.json

Every process reads the same file:

```json
{
  "master": { "host": "rattler", "aspect": 1.78 },
  "dimensions": { "numTilesWidth": 6, "numTilesHeight": 3,
                  "screenWidth": 3840, "screenHeight": 2160,
                  "mullionWidth": 45, "mullionHeight": 45,
                  "aspect": 1.78, "scaling": 0 },
  "processes": [
    { "host": "r07", "i": 0, "j": 0 },
    { "host": "r08", "i": 0, "j": 1 }
  ]
}
```

- `master` is the head node: its host name and its window's aspect ratio.
- `dimensions` describe each tile's screen, in pixels, and the mullions (the
  frame between neighbouring screens' pictures), also in pixels. `aspect` is a
  tile's width over its height.
- `processes` lists the tiles. Tile `(i, j)` counts from the left and from the
  top, starting at 0. Two optional fields per tile: `ip`, an address to
  connect to instead of the host name, and `port`, 1901 unless given. Tiles
  that share a host need different ports.
- `scaling`: with 0, the whole wall's height matches the head node camera's
  field of view, so the wall shows what the head node shows. Any other value
  sets the wall's size directly, as the older wall app did.

## Starting a wall

Start one process per tile, on its tile node, and one head node, all with the
same `wall.json`. On Rocky 9, through the runtime (below):

```
apptainer exec --nv unity-runtime.sif ./WallDemo.x86_64 \
  -wallConfig /path/to/wall.json -hostname r07 -screen-fullscreen 1 -logFile r07.log
```

| Option | Meaning |
| --- | --- |
| `-wallConfig` | The wall file: a full path, or a name in the config folder (`-ABRConfig`, else `$ABRConfig`, else your home folder). Without it, the app runs as an ordinary single window |
| `-hostname` | This process's name in `wall.json`. Defaults to the machine's host name; set it when names differ, or when one machine runs several processes |
| `-logFile` | Unity's log, where the wall's messages start with `[Wall]` |
| `-cameraCache NAME` | With `WallCameraNav`: keep every view in `NAME` (in the config folder) and start at the last |
| `-mouseRotationSensitivity`, `-mouseMovementSensitivity` | With `WallCameraNav`: degrees per pixel dragged (0.1), distance per scroll step (2) |

Each tile node's display:

- Each process needs a `DISPLAY` it may draw on, normally `:0` on its node.
- The screens must not be in power saving. With a monitor asleep, the NVIDIA
  driver and GNOME's compositor draw about one frame a second. Turn blanking
  off: `xset s off -dpms`.

As with the older wall app's `start-wall.py`, a short script can start the
tiles over ssh, then the head node. A sketch, reading an optional `"display"`
from each tile's entry (`:0` if none):

```bash
python3 -c 'import json
for p in json.load(open("wall.json"))["processes"]:
    print(p["host"], p.get("display", ":0"))' |
while read host display; do
  ssh -n "$host" "cd $PWD && DISPLAY=$display nohup apptainer exec --nv unity-runtime.sif \
      ./WallDemo.x86_64 -wallConfig $PWD/wall.json -hostname $host \
      -screen-fullscreen 1 -logFile $PWD/$host.log > /dev/null 2>&1 &"
done
DISPLAY=:0 apptainer exec --nv unity-runtime.sif ./WallDemo.x86_64 \
  -wallConfig "$PWD/wall.json" -hostname rattler -logFile rattler.log
```

This hasn't been run on Rattler or Stallion yet.

## The demo

`WallDemo` needs nothing but the package. Open it with Unity 6000.3.10f1 and
build it with **Tools > Wall Demo > Build Linux** (or **Build Windows**); a
Linux build needs Unity's **Linux Build Support (Mono)**, which builds from
Windows or Mac. Copy all of `Builds/Linux`.

- **A calibration grid** fills the background: lines every unit, brighter
  every five, each crossing of the bright lines labelled with its coordinates
  and the time. Lines that run straight and unbroken across every mullion show
  `wall.json`'s sizes and tile positions are right; labels that all show the
  same time show the tiles are in step.
- **A bar sweeps** across the grid, and rings of shapes orbit in front of it:
  motion that crosses tile boundaries.
- **Controls** on the head node: drag to turn the shapes, scroll to zoom, Q to
  quit the wall. With `-fly`, `WallCameraNav`'s controls instead. Each tile
  shows its name in its corner.

## On Rocky or RHEL 9

Unity 6's Linux player needs glibc 2.35; Rocky 9, which the TACC walls run, has
2.34, so a player started directly exits with a `GLIBC_2.35 not found` error.
`runtime` builds an Ubuntu 24.04 image holding only the libraries a player
loads; Apptainer runs the player from the host inside it, with the host's
NVIDIA driver (`--nv`) and display. See [runtime/README.md](runtime/README.md).
On Ubuntu 22.04 and newer, or Rocky 10, run players directly.

## Trying it on one machine

`scripts/start-wall-test.sh` runs a whole wall on one Linux machine, as a grid
of windows: a head node and any number of tiles, each in its own process. It
writes its own `wall.json`, using the gaps between windows as the mullions,
and lays the windows out.

Set up a folder with the scripts and what they run:

```
walltest/
  start-wall-test.sh  stop-wall-test.sh  movewin.py   from scripts
  demo/               the demo's Builds/Linux folder, all of it
  unity-runtime.sif   on Rocky 9; elsewhere set RUNTIME= to run players directly
```

Then, from the desktop it should appear on:

```bash
./start-wall-test.sh demo 3 3
```

```bash
./stop-wall-test.sh
```

The arguments are the app, the grid's columns and rows, and optionally each
tile's width and height in pixels (427 × 240 unless given). Every tile starts
at once. The script also runs DataManager's ABR and PVLink examples (`abr`,
`pvlink`), with a `dm` serving a store; see DataManager's `WALL.md`.

Things to know:

- **Window size.** Unity won't open a window much under 200 pixels tall; it
  uses a size saved from an earlier run instead. At 427 × 240, a 3 × 3 grid
  fits a 1920 × 1080 desktop. Larger grids need a larger screen.
- **Software rendering.** A VNC desktop has no GPU, so every process renders in
  software. Fine for a few tiles; 26 processes overload a 16-core machine. On
  a GPU desktop, a 5 × 5 grid used 2 GB of a 6 GB GPU.
- **Turning the view.** Drag in the head node's window. On a login screen's
  display (gdm's `:0`) the mouse may not reach the windows at all.

Tested on rattler-dev (Rocky 9.2, GTX 980 Ti), 2026-12-11: the demo with 3 × 3
tiles over VNC; ABR and PVLink with two tiles, on the GPU display and over VNC;
ABR with 5 × 5 tiles on the GPU display. The tiles started together, showed
seamless pieces, turned with the head node and kept the same time.

## If something goes wrong

**A tile window shows the whole view, or its log has no `[Wall]` lines.**
Check the process was given `-wallConfig`, and that its log says `tile <name>
(i, j)`. If it says `has no tile or head node named …`, its `-hostname` (or
host name) isn't in `wall.json`.

**`[Wall] connected to tile` never appears in the head node's log.**
The head node can't reach that tile's port (1901 unless set). Check the tile
is running, and that the firewall lets the port through.

**Tiles don't turn with the head node.**
The head node isn't connected to them; see above.

**A tile stops when another window is focused.**
The app doesn't run in the background: set **Run In Background**, or
`Application.runInBackground = true`.

**A player exits at once with `GLIBC_2.35 not found`.**
Run it through the runtime image.

**About one frame a second.**
A screen is in power saving: `xset s off -dpms`, then wake it with
`xset dpms force on`.

## What isn't included

- **Frame swap sync.** Tiles show the same time and view, but each swaps its
  picture on its own; across a wall a frame can differ by one between tiles
  during fast motion. Synchronized swapping is a separate MPI-based component.
- Running on Rattler or Stallion itself: not tried yet.
