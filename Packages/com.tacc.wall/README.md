# com.tacc.wall

Runs one Unity app across a tiled display wall: a head node, where people
drive it, and one process per tile, each drawing its off-axis piece of the
head node's view.

- `TiledDisplayManager`: reads `wall.json` (`-wallConfig`) and connects the
  head node to the tiles.
- `WallView`: on the camera; shares the head node's view, content pose and
  clock with the tiles.
- `WallClock`: the head node's time, the same on every process.
- `WallCameraNav`: optional mouse controls: fly the camera (from CameraModel),
  turn the content (from WorldRotation).
- `WallSync`: optional; mirrors any object's transform on the tiles.
- `Configurator`: the command line and `svis.json`.

Needs no renderer. See the repository's [README](../../README.md) for
`wall.json`, starting a wall, and the demo.
