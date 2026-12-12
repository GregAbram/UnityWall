# Quick Start: Putting Your Unity App on a Display Wall

You have a Unity project open in the Editor, and want it to run across a tiled
display wall: one copy as the **head node**, where people drive it, and one
copy per **tile**, each drawing its piece of the head node's view. This takes
a few minutes and, for most apps, no code.

Unity 6 (6000.3) is what this has been tested with. The [README](README.md)
explains the package in full; [TACC_WALLS.md](TACC_WALLS.md) takes the result
to Rattler and Stallion.

## 1. Add the package

**Window > Package Manager**, then **+ > Add package from git URL**, and
enter:

```
https://github.com/GregAbram/UnityWall.git?path=/Packages/com.tacc.wall
```

A **Tools > Wall** menu appears.

## 2. Prepare the scene

Open your main scene and choose **Tools > Wall > Prepare Scene**. It adds
**Wall View** to the main camera and turns on **Run In Background** (a tile's
window is never focused, and Unity pauses an unfocused player).

Then, in the camera's **Wall View**:

- **Content**: drag in the object your app turns or moves to show things (the
  root of your model or data). The head node sends its pose to the tiles every
  frame. Leave it empty if only the camera moves.

Save the scene. Off a wall, Wall View does nothing: the app runs in the
Editor and on desktops exactly as before.

### Optional

- **Wall Camera Nav** (Add Component, on the camera): mouse controls on the
  head node. Drag looks around, scroll flies, **S**/**R** save and restore the
  view, right-drag turns the Content (with space held, rolls it). Skip it if
  your app has its own controls.
- **Wall Sync** (Add Component, on any other object the head node moves): its
  position, rotation and scale follow on every tile.
- **Things that animate by time**: use `WallClock.Seconds` instead of
  `Time.time`, so every tile shows the same moment.
- **On-screen controls** (buttons, menus, text): hide them on tiles. The one
  line of code this needs, in any script's `Start`:

  ```csharp
  if (TACC.Wall.TiledDisplayManager.Instance.IsTile) myControls.SetActive(false);
  ```

  Your app's own mouse and keyboard handling should likewise do nothing on a
  tile, though tiles rarely get input anyway.

## 3. Try a wall on your desktop

Before going to a wall, run one on your own machine: a head node and two tiles
side by side, each its own process.

1. **Tools > Wall > Build This Desktop** builds a player for this machine in
   `Builds/Desktop`.
2. **Tools > Wall > Write Test wall.json** writes `Builds/wall-test.json`: two
   640 × 360 tiles, `left` and `right`, with a 20-pixel gap, and a head node.
3. Start the three processes, from the project folder. Use your app's file
   name (shown in the Console after the build) instead of `MyApp`.

   **Windows** (Command Prompt):

   ```bat
   start "" Builds\Desktop\MyApp.exe -wallConfig "%CD%\Builds\wall-test.json" -hostname left -screen-fullscreen 0 -screen-width 640 -screen-height 360
   start "" Builds\Desktop\MyApp.exe -wallConfig "%CD%\Builds\wall-test.json" -hostname right -screen-fullscreen 0 -screen-width 640 -screen-height 360
   start "" Builds\Desktop\MyApp.exe -wallConfig "%CD%\Builds\wall-test.json" -hostname head -screen-fullscreen 0 -screen-width 640 -screen-height 360
   ```

   **Mac** (Terminal):

   ```bash
   for h in left right head; do
     open -n Builds/Desktop/MyApp.app --args -wallConfig "$PWD/Builds/wall-test.json" -hostname $h -screen-fullscreen 0 -screen-width 640 -screen-height 360
   done
   ```

   If Windows asks whether to let the app through the firewall, allow it on
   private networks; the processes talk to each other on ports 1901 and 1902.

4. Drag the `left` and `right` windows side by side. Drive the app in the
   `head` window: the two tiles together show its picture, each its half,
   with a gap for the mullion, and follow what you do.
5. Press **Q** in the head node's window to quit all three.

If a tile shows the whole picture instead of its half, it isn't on the wall:
its `-wallConfig` path must be the full path, and its `-hostname` one of
`left`, `right` or `head`.

## 4. Build for the wall

**Tools > Wall > Build Linux** builds the player the walls run, for Linux
x86_64 with Mono, in `Builds/Linux`. It needs **Linux Build Support (Mono)**:
in Unity Hub, **Installs**, the version's gear, **Add modules**. Copy the
whole `Builds/Linux` folder, not just the `.x86_64` file.

Then follow [TACC_WALLS.md](TACC_WALLS.md) to install and run it on Rattler
or Stallion, or the README's "Starting a wall" for another wall.

## If something goes wrong

**The Tools > Wall menu isn't there.**
The package didn't load: check the Console for errors, and that Package
Manager lists **Tiled Display Wall**.

**Build Linux says there's no Linux Build Support.**
Add the module in Unity Hub (step 4), then restart the Editor.

**A tile freezes or never shows anything when another window is focused.**
Run In Background is off: run **Prepare Scene** again, or set it in
**Player Settings > Resolution and Presentation**.

**Tiles show the head node's picture, but your model doesn't turn on them.**
Wall View's **Content** isn't the object your app turns: set it to that
object, or add **Wall Sync** to it.
