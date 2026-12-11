// Mouse controls from ABR_Assets' CameraModel (flying the camera) and
// WorldRotation (turning the content). Put it on the camera, beside WallView;
// it acts on the head node, or off a wall, and does nothing on a tile (WallView
// gives the tile the head node's camera and content).
//
//   drag, button `button` (left)          turns the view about the camera itself
//   scroll                                 flies forward and back
//   S / R                                  saves the view / goes back to it
//   drag, button `contentButton` (right)   turns the content
//     with space held                      rolls the content about the view axis
//
// The content is `content`, else WallView's on the same camera; without one,
// the content controls do nothing.
//
// Command line (see Configurator):
//   -cameraCache NAME              keeps every view, one per line, in NAME in
//                                  the config folder, and starts at the last
//   -worldCache NAME               the same for the content's pose
//   -mouseRotationSensitivity N    view: degrees per pixel dragged (0.1)
//   -mouseMovementSensitivity N    distance per scroll step (2)
//   -worldRotationSensitivity N    content: degrees per pixel dragged (0.3)
using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TACC.Wall
{
    public class WallCameraNav : MonoBehaviour
    {
        public int button = 0;                       // flies the camera: 0 left, 1 right, 2 middle
        public int contentButton = 1;                // turns the content; -1: never
        public Transform content;
        public float mouseRotationSensitivity = 0.1f;
        public float mouseMovementSensitivity = 2f;
        public float worldRotationSensitivity = 0.3f;

        [Serializable]
        private class Pose
        {
            public Vector3 P;
            public Quaternion R;
        }

        private TiledDisplayManager wall;
        private string cameraCache, worldCache;      // null: no cache
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private Vector2 lastPointer;
        private bool flying, turning;

        private void Start()
        {
            wall = TiledDisplayManager.Instance;
            if (content == null && TryGetComponent<WallView>(out var view))
            {
                content = view.content;
            }
            var cfg = Configurator.Instance;
            mouseRotationSensitivity = Setting(cfg, "-mouseRotationSensitivity", mouseRotationSensitivity);
            mouseMovementSensitivity = Setting(cfg, "-mouseMovementSensitivity", mouseMovementSensitivity);
            worldRotationSensitivity = Setting(cfg, "-worldRotationSensitivity", worldRotationSensitivity);
            if (!wall.IsTile)
            {
                cameraCache = CacheFile(cfg, "-cameraCache");
                worldCache = content != null ? CacheFile(cfg, "-worldCache") : null;
                LoadLast(cameraCache, transform);
                LoadLast(worldCache, content);
            }
            savedPosition = transform.position;
            savedRotation = transform.rotation;
        }

        private void Update()
        {
            if (wall.IsTile || PointerOverUI())
            {
                flying = turning = false;
                return;
            }
            if (KeyPressed('s'))
            {
                savedPosition = transform.position;
                savedRotation = transform.rotation;
            }
            else if (KeyPressed('r'))
            {
                transform.SetPositionAndRotation(savedPosition, savedRotation);
                Append(cameraCache, transform);
            }

            ReadMouse(out var position, out var flyPressed, out var turnPressed, out var roll, out var scroll);
            var delta = position - lastPointer;
            lastPointer = position;

            if (flyPressed && flying && delta != Vector2.zero)
            {
                var d = delta * mouseRotationSensitivity;
                transform.rotation = Quaternion.AngleAxis(d.y, transform.right) *
                                     Quaternion.AngleAxis(-d.x, transform.up) * transform.rotation;
            }
            else if (!flyPressed && flying)
            {
                Append(cameraCache, transform);   // a drag ended
            }
            flying = flyPressed;

            if (content != null)
            {
                if (turnPressed && turning && delta != Vector2.zero)
                {
                    var d = delta * worldRotationSensitivity;
                    var tilt = Quaternion.AngleAxis(d.y, roll ? transform.forward : transform.right);
                    content.rotation = tilt * Quaternion.AngleAxis(-d.x, transform.up) * content.rotation;
                }
                else if (!turnPressed && turning)
                {
                    Append(worldCache, content);
                }
                turning = turnPressed;
            }

            if (scroll != 0)
            {
                transform.position += Mathf.Sign(scroll) * mouseMovementSensitivity * transform.forward;
                Append(cameraCache, transform);
            }
        }

        // The mouse over on-screen controls (UGUI or IMGUI) moves nothing.
        private static bool PointerOverUI() =>
            GUIUtility.hotControl != 0 ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        private void ReadMouse(out Vector2 position, out bool fly, out bool turn, out bool roll, out float scroll)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null)
            {
                position = Vector2.zero;
                fly = turn = roll = false;
                scroll = 0;
                return;
            }
            position = mouse.position.ReadValue();
            fly = Pressed(mouse, button);
            turn = contentButton >= 0 && Pressed(mouse, contentButton);
            roll = Keyboard.current?.spaceKey.isPressed ?? false;
            scroll = mouse.scroll.ReadValue().y;
#else
            position = Input.mousePosition;
            fly = Input.GetMouseButton(button);
            turn = contentButton >= 0 && Input.GetMouseButton(contentButton);
            roll = Input.GetKey(KeyCode.Space);
            scroll = Input.mouseScrollDelta.y;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static bool Pressed(Mouse mouse, int b) =>
            (b == 1 ? mouse.rightButton : b == 2 ? mouse.middleButton : mouse.leftButton).isPressed;
#endif

        private static bool KeyPressed(char c)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            return (c == 's' ? keyboard.sKey : keyboard.rKey).wasPressedThisFrame;
#else
            return Input.GetKeyDown(c == 's' ? KeyCode.S : KeyCode.R);
#endif
        }

        private static float Setting(Configurator cfg, string key, float fallback) =>
            cfg.GetString(key, out var s) && float.TryParse(s, out var v) ? v : fallback;

        private static string CacheFile(Configurator cfg, string key)
        {
            if (!cfg.GetString(key, out var name)) return null;
            return Path.IsPathRooted(name) ? name : Path.Combine(cfg.ConfigDirectory(), name);
        }

        // The last pose in a cache file, one JSON pose per line.
        private static void LoadLast(string file, Transform t)
        {
            if (file == null || t == null) return;
            try
            {
                if (!File.Exists(file)) return;
                var lines = File.ReadAllLines(file);
                for (var k = lines.Length - 1; k >= 0; k--)
                {
                    if (lines[k].Trim().Length == 0) continue;
                    var p = JsonUtility.FromJson<Pose>(lines[k]);
                    t.SetPositionAndRotation(p.P, p.R);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Wall] can't read {file}: {e.Message}");
            }
        }

        private void Append(string file, Transform t)
        {
            if (file == null || t == null) return;
            try
            {
                File.AppendAllText(file, JsonUtility.ToJson(new Pose { P = t.position, R = t.rotation }) + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Wall] can't write {file}: {e.Message}");
                if (file == cameraCache) cameraCache = null; else worldCache = null;
            }
        }
    }
}
