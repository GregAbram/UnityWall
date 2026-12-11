// Mirrors this object's local position, rotation and scale from the head node
// to every tile: put it on anything the head node moves that the tiles must
// show moved too (WallView already does this for the camera and its content).
// From WorldRotation in ABR_Assets, which did it for one "world" object.
//
// The head node sends when the transform changes, and again every second, so a
// tile that connects late still catches up. Each object needs its own tag; by
// default it is the object's path in the hierarchy, which is the same in every
// process of one app.
//
// For anything other than a transform, send it yourself:
//   head node:  TiledDisplayManager.Instance.messageManager.SendMessage(tag, bytes)
//   tile:       var bytes = TiledDisplayManager.Instance.messageManager.GetMessage(tag)
// GetMessage returns the newest message with that tag, once, or null.
using System;
using UnityEngine;

namespace TACC.Wall
{
    public class WallSync : MonoBehaviour
    {
        [Tooltip("Empty: the object's path in the hierarchy")]
        public string syncTag = "";
        public float resendSeconds = 1f;

        private TiledDisplayManager wall;
        private readonly float[] values = new float[10];
        private readonly byte[] buffer = new byte[10 * sizeof(float)];
        private Vector3 sentPosition, sentScale;
        private Quaternion sentRotation;
        private float nextResend;
        private bool sentOnce;

        private void Start()
        {
            wall = TiledDisplayManager.Instance;
            if (string.IsNullOrEmpty(syncTag))
            {
                syncTag = "sync " + PathOf(transform);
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
                var changed = !sentOnce || transform.localPosition != sentPosition ||
                              transform.localRotation != sentRotation || transform.localScale != sentScale;
                if (changed || Time.unscaledTime >= nextResend)
                {
                    Send();
                }
                return;
            }
            var msg = wall.messageManager.GetMessage(syncTag);
            if (msg != null && msg.Length == buffer.Length)
            {
                Buffer.BlockCopy(msg, 0, values, 0, msg.Length);
                transform.localPosition = new Vector3(values[0], values[1], values[2]);
                transform.localRotation = new Quaternion(values[3], values[4], values[5], values[6]);
                transform.localScale = new Vector3(values[7], values[8], values[9]);
            }
        }

        private void Send()
        {
            sentPosition = transform.localPosition;
            sentRotation = transform.localRotation;
            sentScale = transform.localScale;
            sentOnce = true;
            nextResend = Time.unscaledTime + resendSeconds;
            if (wall.NumberOfTiles() == 0)
            {
                return;
            }
            values[0] = sentPosition.x; values[1] = sentPosition.y; values[2] = sentPosition.z;
            values[3] = sentRotation.x; values[4] = sentRotation.y; values[5] = sentRotation.z; values[6] = sentRotation.w;
            values[7] = sentScale.x; values[8] = sentScale.y; values[9] = sentScale.z;
            Buffer.BlockCopy(values, 0, buffer, 0, buffer.Length);
            wall.messageManager.SendMessage(syncTag, buffer);
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
