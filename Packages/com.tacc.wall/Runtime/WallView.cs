// Shares the head node's view with the wall's tiles. Put it on the camera.
//
// On the head node it sends, every frame, the camera's pose and field of view
// and the pose of `content` (the object that holds the data, which the app
// may turn or move). Each tile applies them, and draws its own off-axis piece
// of that view (from CameraModel in ABR_Assets), so the tiles together show
// the head node's picture across the whole wall. The app's own controls work
// on the head node only.
//
// A tile culls with the whole wall's view, not its own piece of it, so it
// draws exactly what the head node would: a renderer whose bounds don't cover
// its geometry (ABR's surfaces) would otherwise vanish from tiles whose piece
// misses those bounds.
//
// It also sends the head node's clock: WallClock.Seconds is the same on every
// process, for apps that animate without a DataManager.
//
// The wall's height matches the head node camera's vertical field of view
// unless wall.json gives "scaling": then the wall is scaling × its size in
// tile heights at the camera's near plane, as before.
using System;
using UnityEngine;

namespace TACC.Wall
{
    [RequireComponent(typeof(Camera))]
    public class WallView : MonoBehaviour
    {
        public Transform content;
        public string messageTag = "wall view";

        private Camera cam;
        private TiledDisplayManager wall;
        private readonly float[] values = new float[19];   // camera 7 + fov 1 + content 10 + clock 1
        private byte[] buffer;
        private Matrix4x4 wallProjection;   // the whole wall, for culling

        private void Start()
        {
            cam = GetComponent<Camera>();
            wall = TiledDisplayManager.Instance;
            buffer = new byte[values.Length * sizeof(float)];
            if (wall.IsTile)
            {
                SetProjection();
            }
        }

        private void LateUpdate()
        {
            if (!wall.IsWall)
            {
                return;
            }
            if (wall.IsMaster)
            {
                if (wall.NumberOfTiles() > 0)
                {
                    Pack();
                    Buffer.BlockCopy(values, 0, buffer, 0, buffer.Length);
                    wall.messageManager.SendMessage(messageTag, buffer);
                }
                return;
            }
            var msg = wall.messageManager.GetMessage(messageTag);
            if (msg != null && msg.Length == buffer.Length)
            {
                Buffer.BlockCopy(msg, 0, values, 0, msg.Length);
                Unpack();
            }
            cam.cullingMatrix = wallProjection * cam.worldToCameraMatrix;
        }

        private void Pack()
        {
            var k = 0;
            Put(ref k, transform.position);
            Put(ref k, transform.rotation);
            values[k++] = cam.fieldOfView;
            if (content != null)
            {
                Put(ref k, content.position);
                Put(ref k, content.rotation);
                Put(ref k, content.localScale);
            }
            values[18] = (float)WallClock.Seconds;
        }

        private void Unpack()
        {
            var k = 0;
            transform.SetPositionAndRotation(V3(ref k), Q(ref k));
            var fov = values[k++];
            if (!Mathf.Approximately(fov, cam.fieldOfView))
            {
                cam.fieldOfView = fov;
                SetProjection();
            }
            if (content != null)
            {
                content.SetPositionAndRotation(V3(ref k), Q(ref k));
                content.localScale = V3(ref k);
            }
            WallClock.Received(values[18]);
        }

        private void SetProjection()
        {
            wall.GetOffset(out var l, out var r, out var b, out var t);
            var s = wall.WallScaling();
            if (s <= 0f)
            {
                s = 2f * cam.nearClipPlane * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / wall.WallHeight;
            }
            cam.projectionMatrix = PerspectiveOffCenter(s * l, s * r, s * b, s * t, cam.nearClipPlane, cam.farClipPlane);
            float w = wall.WallWidth / 2f, h = wall.WallHeight / 2f;
            wallProjection = PerspectiveOffCenter(-s * w, s * w, -s * h, s * h, cam.nearClipPlane, cam.farClipPlane);
            cam.cullingMatrix = wallProjection * cam.worldToCameraMatrix;
        }

        private void Put(ref int k, Vector3 v)
        {
            values[k++] = v.x;
            values[k++] = v.y;
            values[k++] = v.z;
        }

        private void Put(ref int k, Quaternion q)
        {
            values[k++] = q.x;
            values[k++] = q.y;
            values[k++] = q.z;
            values[k++] = q.w;
        }

        private Vector3 V3(ref int k) => new Vector3(values[k++], values[k++], values[k++]);

        private Quaternion Q(ref int k) => new Quaternion(values[k++], values[k++], values[k++], values[k++]);

        private static Matrix4x4 PerspectiveOffCenter(float left, float right, float bottom, float top, float near, float far)
        {
            var m = new Matrix4x4();
            m[0, 0] = 2f * near / (right - left);
            m[0, 2] = (right + left) / (right - left);
            m[1, 1] = 2f * near / (top - bottom);
            m[1, 2] = (top + bottom) / (top - bottom);
            m[2, 2] = -(far + near) / (far - near);
            m[2, 3] = -(2f * far * near) / (far - near);
            m[3, 2] = -1f;
            return m;
        }
    }
}
