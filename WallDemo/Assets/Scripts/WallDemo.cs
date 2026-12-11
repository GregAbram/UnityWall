// A tiled display wall demo with no renderer and no DataManager: only the
// com.tacc.wall package. Builds its whole scene at startup.
//
//   A calibration grid behind everything, fixed to the view: lines every unit,
//     brighter every five, each crossing of the bright lines labelled with its
//     coordinates and the wall's clock. Lines that run straight and unbroken
//     across every mullion show wall.json's sizes and tile positions are right;
//     labels that all show the same time show the tiles are in step.
//   A bar that sweeps across the grid, and rings of shapes orbiting in front of
//     it: motion crossing tile boundaries shows the tiles keep up together.
//
// Drag turns the shapes, scroll zooms, on the head node or off a wall; with
// -fly, WallCameraNav's controls instead: left-drag looks around, scroll flies,
// S/R save and restore the view, right-drag turns the shapes (space: rolls).
// The arrow keys move the white cube, which WallSync mirrors on the tiles.
// All other motion follows WallClock, the head node's clock, so
// tiles agree.
using TACC.Wall;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class WallDemo : MonoBehaviour
{
    private const float GridHalfWidth = 60f, GridHalfHeight = 15f, GridDepth = 10f;
    private const float SweepSpeed = 8f;   // units a second

    private Camera view;
    private Transform content;              // what drag turns, shared with the tiles
    private Transform sweep;
    private Transform core;                 // the arrow keys move it; WallSync mirrors it
    private readonly System.Collections.Generic.List<(Transform t, float radius, float speed, float phase, float height)> orbiters
        = new System.Collections.Generic.List<(Transform, float, float, float, float)>();
    private readonly System.Collections.Generic.List<(TextMesh text, string where)> labels
        = new System.Collections.Generic.List<(TextMesh, string)>();
    private int shownTenths = -1;
    private bool isTile;
    private bool fly;                       // -fly: WallCameraNav moves the camera
    private string tileName = "";
    private Vector2 lastPointer;
    private bool dragging;
    private Material lit, unlit;
    private Font font;

    private void Awake()
    {
        Application.runInBackground = true;   // a wall's tiles are never focused
        view = Camera.main;
        view.transform.SetPositionAndRotation(new Vector3(0, 0, -14), Quaternion.identity);
        view.fieldOfView = 50f;
        view.nearClipPlane = 0.3f;
        view.farClipPlane = 200f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.06f, 0.07f, 0.09f);

        lit = Resources.Load<Material>("WallDemoLit");
        unlit = Resources.Load<Material>("WallDemoLines");
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        content = new GameObject("Content").transform;
        BuildGrid();
        BuildSweep();
        BuildOrbiters();

        fly = Configurator.Instance.Has("-fly");
        if (fly)
        {
            view.gameObject.AddComponent<WallCameraNav>().content = content;
        }

        var wall = TiledDisplayManager.Instance;
        if (wall.IsWall)
        {
            view.gameObject.AddComponent<WallView>().content = content;
            isTile = wall.IsTile;
            tileName = wall.MyTile?.Name ?? "";
        }
    }

    // ------------------------------------------------------------ the scene

    private void BuildGrid()
    {
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var vertices = new System.Collections.Generic.List<Vector3>();
        var colors = new System.Collections.Generic.List<Color>();
        var triangles = new System.Collections.Generic.List<int>();
        var minor = new Color(0.25f, 0.3f, 0.38f);
        var major = new Color(0.55f, 0.75f, 1f);
        for (int x = -(int)GridHalfWidth; x <= GridHalfWidth; x++)
        {
            bool m = x % 5 == 0;
            AddQuad(vertices, colors, triangles, new Vector3(x, 0, GridDepth),
                m ? 0.06f : 0.025f, GridHalfHeight * 2, x == 0 ? Color.white : m ? major : minor);
        }
        for (int y = -(int)GridHalfHeight; y <= GridHalfHeight; y++)
        {
            bool m = y % 5 == 0;
            AddQuad(vertices, colors, triangles, new Vector3(0, y, GridDepth),
                GridHalfWidth * 2, m ? 0.06f : 0.025f, y == 0 ? Color.white : m ? major : minor);
        }
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        var grid = new GameObject("Grid");
        grid.AddComponent<MeshFilter>().mesh = mesh;
        grid.AddComponent<MeshRenderer>().sharedMaterial = unlit;

        for (int x = -(int)GridHalfWidth; x <= GridHalfWidth; x += 5)
        {
            for (int y = -(int)GridHalfHeight; y <= GridHalfHeight; y += 5)
            {
                var text = MakeText($"Label {x},{y}", new Vector3(x + 0.15f, y - 0.15f, GridDepth - 0.01f),
                    0.06f, new Color(0.8f, 0.9f, 1f), TextAnchor.UpperLeft);
                labels.Add((text, $"{x},{y}"));
            }
        }
    }

    private void BuildSweep()
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(bar.GetComponent<Collider>());
        bar.name = "Sweep";
        bar.transform.localScale = new Vector3(0.6f, GridHalfHeight * 2, 1);
        var mesh = bar.GetComponent<MeshFilter>().mesh;
        var colors = new Color[mesh.vertexCount];
        for (int k = 0; k < colors.Length; k++) colors[k] = new Color(1f, 0.55f, 0.1f, 0.85f);
        mesh.colors = colors;
        bar.GetComponent<MeshRenderer>().sharedMaterial = unlit;
        sweep = bar.transform;
    }

    private void BuildOrbiters()
    {
        var shapes = new[] { PrimitiveType.Sphere, PrimitiveType.Cube, PrimitiveType.Capsule, PrimitiveType.Cylinder };
        for (int ring = 0; ring < 3; ring++)
        {
            int n = 8 + ring * 4;
            float radius = 3f + ring * 2.5f;
            float speed = (ring % 2 == 0 ? 1 : -1) * (0.5f - ring * 0.1f);
            for (int k = 0; k < n; k++)
            {
                var go = GameObject.CreatePrimitive(shapes[(k + ring) % shapes.Length]);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(content, false);
                go.transform.localScale = Vector3.one * (0.9f - ring * 0.15f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = lit;
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", Color.HSVToRGB((float)k / n, 0.75f - ring * 0.15f, 1f));
                r.SetPropertyBlock(block);
                orbiters.Add((go.transform, radius, speed, 2 * Mathf.PI * k / n, (ring - 1) * 1.2f));
            }
        }
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core = cube.transform;
        cube.AddComponent<WallSync>();
        Destroy(cube.GetComponent<Collider>());
        cube.name = "Core";
        core.SetParent(content, false);
        core.localScale = Vector3.one * 1.6f;
        cube.GetComponent<MeshRenderer>().sharedMaterial = lit;
    }

    private TextMesh MakeText(string name, Vector3 position, float size, Color color, TextAnchor anchor)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var text = go.AddComponent<TextMesh>();
        text.font = font;
        text.fontSize = 48;
        text.characterSize = size;
        text.color = color;
        text.anchor = anchor;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return text;
    }

    private static void AddQuad(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Color> c,
        System.Collections.Generic.List<int> t, Vector3 center, float width, float height, Color color)
    {
        int i = v.Count;
        float w = width / 2, h = height / 2;
        v.Add(center + new Vector3(-w, -h)); v.Add(center + new Vector3(-w, h));
        v.Add(center + new Vector3(w, h)); v.Add(center + new Vector3(w, -h));
        for (int k = 0; k < 4; k++) c.Add(color);
        t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    // ------------------------------------------------------------ every frame

    private void Update()
    {
        double now = WallClock.Seconds;

        float span = GridHalfWidth * 2;
        sweep.position = new Vector3((float)(now * SweepSpeed % span) - GridHalfWidth, 0, GridDepth - 0.02f);

        foreach (var o in orbiters)
        {
            float a = o.phase + (float)now * o.speed;
            o.t.localPosition = new Vector3(Mathf.Cos(a) * o.radius, o.height, Mathf.Sin(a) * o.radius);
            o.t.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg * 2, a * Mathf.Rad2Deg);
        }

        int tenths = (int)(now * 10);
        if (tenths != shownTenths)
        {
            shownTenths = tenths;
            string clock = (tenths / 10.0).ToString("0.0");
            foreach (var l in labels) l.text.text = l.where + "\n" + clock;
        }

        if (!isTile)
        {
            MoveCore();
            if (!fly)
            {
                Turn();
                Zoom();
            }
        }
    }

    private void Turn()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;
        var position = mouse.position.ReadValue();
        bool pressed = mouse.leftButton.isPressed;
#else
        Vector2 position = Input.mousePosition;
        bool pressed = Input.GetMouseButton(0);
#endif
        if (pressed && dragging)
        {
            var delta = (position - lastPointer) * 0.3f;
            content.Rotate(view.transform.up, -delta.x, Space.World);
            content.Rotate(view.transform.right, delta.y, Space.World);
        }
        dragging = pressed;
        lastPointer = position;
    }

    // Arrow keys: the white cube moves in the content's plane, two units a second.
    private void MoveCore()
    {
        var step = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        if (k.leftArrowKey.isPressed) step.x -= 1;
        if (k.rightArrowKey.isPressed) step.x += 1;
        if (k.upArrowKey.isPressed) step.y += 1;
        if (k.downArrowKey.isPressed) step.y -= 1;
#else
        if (Input.GetKey(KeyCode.LeftArrow)) step.x -= 1;
        if (Input.GetKey(KeyCode.RightArrow)) step.x += 1;
        if (Input.GetKey(KeyCode.UpArrow)) step.y += 1;
        if (Input.GetKey(KeyCode.DownArrow)) step.y -= 1;
#endif
        core.localPosition += step * (2f * Time.deltaTime);
    }

    private void Zoom()
    {
#if ENABLE_INPUT_SYSTEM
        float scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
#else
        float scroll = Input.mouseScrollDelta.y;
#endif
        if (scroll == 0) return;
        scroll = Mathf.Sign(scroll);   // one step a notch: scroll amounts differ by platform
        var p = view.transform.position;
        view.transform.position = new Vector3(p.x, p.y, Mathf.Clamp(p.z + scroll, -40f, -4f));
    }

    private void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        if (isTile)
        {
            GUI.Label(new Rect(8, 6, 400, 24), tileName, style);
            return;
        }
        GUI.Label(new Rect(10, 8, 900, 24),
            $"Wall demo   time {WallClock.Seconds:0.0} s   " +
            (fly ? "drag: look   scroll: fly   S/R: save/restore view   right-drag: turn (space: roll)"
                 : "drag: turn   scroll: zoom") + "   arrows: move the cube" +
            (TiledDisplayManager.Instance.IsWall ? $"   Q: quit the wall ({TiledDisplayManager.Instance.NumberOfTiles()} tiles)" : ""),
            style);
    }
}
