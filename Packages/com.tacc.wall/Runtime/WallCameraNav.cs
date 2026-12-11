// Fly-through camera controls, from CameraModel in ABR_Assets. Put it on the
// camera, beside WallView; it acts on the head node, or off a wall, and does
// nothing on a tile (WallView drives the tile's camera from the head node's).
//
//   drag (button 0, or `button`)   turns the view about the camera itself
//   scroll                         flies forward and back
//   S                              saves this view;  R  goes back to it
//
// Command line (see Configurator):
//   -cameraCache NAME              keeps every view, one per line, in NAME in
//                                  the config folder, and starts at the last
//   -mouseRotationSensitivity N    degrees per pixel dragged (0.1)
//   -mouseMovementSensitivity N    distance per scroll step (2)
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
        public int button = 0;                       // 0 left, 1 right, 2 middle
        public float mouseRotationSensitivity = 0.1f;
        public float mouseMovementSensitivity = 2f;

        [Serializable]
        private class View
        {
            public Vector3 P;
            public Quaternion R;
        }

        private TiledDisplayManager wall;
        private string cacheFile;                    // null: no cache
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private Vector2 lastPointer;
        private bool dragging;

        private void Start()
        {
            wall = TiledDisplayManager.Instance;
            var cfg = Configurator.Instance;
            if (cfg.GetString("-mouseRotationSensitivity", out var s) && float.TryParse(s, out var r))
            {
                mouseRotationSensitivity = r;
            }
            if (cfg.GetString("-mouseMovementSensitivity", out s) && float.TryParse(s, out var m))
            {
                mouseMovementSensitivity = m;
            }
            if (!wall.IsTile && cfg.GetString("-cameraCache", out var name))
            {
                cacheFile = Path.IsPathRooted(name) ? name : Path.Combine(cfg.ConfigDirectory(), name);
                LoadLastView();
            }
            savedPosition = transform.position;
            savedRotation = transform.rotation;
        }

        private void Update()
        {
            if (wall.IsTile || PointerOverUI())
            {
                dragging = false;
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
                CacheView();
            }

            ReadMouse(out var position, out var pressed, out var scroll);
            if (pressed && dragging)
            {
                var delta = (position - lastPointer) * mouseRotationSensitivity;
                if (delta != Vector2.zero)
                {
                    var right = Quaternion.AngleAxis(delta.y, transform.right);
                    var up = Quaternion.AngleAxis(-delta.x, transform.up);
                    transform.rotation = right * up * transform.rotation;
                }
            }
            else if (!pressed && dragging)
            {
                CacheView();   // a drag ended
            }
            dragging = pressed;
            lastPointer = position;

            if (scroll != 0)
            {
                transform.position += Mathf.Sign(scroll) * mouseMovementSensitivity * transform.forward;
                CacheView();
            }
        }

        // The mouse over on-screen controls (UGUI or IMGUI) doesn't move the view.
        private static bool PointerOverUI() =>
            GUIUtility.hotControl != 0 ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        private void ReadMouse(out Vector2 position, out bool pressed, out float scroll)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null)
            {
                position = Vector2.zero;
                pressed = false;
                scroll = 0;
                return;
            }
            position = mouse.position.ReadValue();
            pressed = (button == 1 ? mouse.rightButton : button == 2 ? mouse.middleButton : mouse.leftButton).isPressed;
            scroll = mouse.scroll.ReadValue().y;
#else
            position = Input.mousePosition;
            pressed = Input.GetMouseButton(button);
            scroll = Input.mouseScrollDelta.y;
#endif
        }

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

        private void LoadLastView()
        {
            try
            {
                if (!File.Exists(cacheFile)) return;
                var lines = File.ReadAllLines(cacheFile);
                for (var k = lines.Length - 1; k >= 0; k--)
                {
                    if (lines[k].Trim().Length == 0) continue;
                    var v = JsonUtility.FromJson<View>(lines[k]);
                    transform.SetPositionAndRotation(v.P, v.R);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Wall] can't read the camera cache {cacheFile}: {e.Message}");
            }
        }

        private void CacheView()
        {
            if (cacheFile == null) return;
            try
            {
                var json = JsonUtility.ToJson(new View { P = transform.position, R = transform.rotation });
                File.AppendAllText(cacheFile, json + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Wall] can't write the camera cache {cacheFile}: {e.Message}");
                cacheFile = null;
            }
        }
    }
}
