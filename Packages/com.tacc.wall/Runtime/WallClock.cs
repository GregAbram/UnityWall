// One clock for the whole wall: seconds since the head node started.
//
// On the head node, or off a wall, it is Unity's own time. On a tile it is the
// head node's, as WallView last received it, carried forward by the tile's own
// clock until the next message, so animation stays smooth between messages.
// Animate with this instead of Time.time and every tile shows the same moment.
// (Apps that follow a DataManager get their time from it instead.)
using UnityEngine;

namespace TACC.Wall
{
    public static class WallClock
    {
        private static double received = double.NaN;   // the head node's time, last message
        private static double receivedAt;               // this process's time then

        public static double Seconds
        {
            get
            {
                if (!TiledDisplayManager.Instance.IsTile)
                {
                    return Time.timeAsDouble;
                }
                if (double.IsNaN(received))
                {
                    return 0;   // nothing from the head node yet
                }
                return received + (Time.realtimeSinceStartupAsDouble - receivedAt);
            }
        }

        internal static void Received(double headSeconds)
        {
            received = headSeconds;
            receivedAt = Time.realtimeSinceStartupAsDouble;
        }
    }
}
