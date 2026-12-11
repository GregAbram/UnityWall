// Runs one app across a tiled display wall, from ABR_Assets' TiledDisplayManager.
//
// One process is the head node (the "master"), where people drive the app;
// each tile of the wall runs another copy. All read the same wall.json, given
// with -wallConfig (a path, absolute or in the config folder; see
// Configurator). Without -wallConfig the app isn't on a wall: it is its own
// head node with no tiles.
//
// Each process finds itself in wall.json by its host name, or by -hostname,
// and on a host with several tiles by -wallScreen N (its number among that
// host's tiles, in file order, from 0). Tiles listen on their port (1901 up,
// per host, or from "port" in their entry); the head node connects to each,
// and sends tagged messages down to them (MessageManager). Nothing waits on Unity's main
// thread (ABR's loading breaks if it does): tiles accept the head node in the
// background, and the head node keeps trying each tile in the background,
// sending to it once connected. Start them in any order.
//
// wall.json, UnityWall's own form (DisplayCluster's also works: a process
// with a "display" and a list of "screens", each { x, y, i, j }; one Unity
// process runs per screen, with a warning; with no "master", the head node is
// the process that isn't a tile):
//   { "master": { "host": "rattler", "aspect": 1.78 },
//     "dimensions": { "numTilesWidth": 6, "numTilesHeight": 3,
//                     "screenWidth": 3840, "screenHeight": 2160,
//                     "mullionWidth": 45, "mullionHeight": 45,
//                     "aspect": 1.78, "scaling": 0 },
//     "processes": [ { "host": "r07", "i": 0, "j": 0 }, ... ] }
// Tile (i, j) counts from the left and from the top. "ip" (instead of the
// host name, to connect) and "port" are optional. With "scaling" 0, WallView
// makes the whole wall's height match the head node camera's field of view.
//
// The head node's clock goes to the tiles with the view (WallView, WallClock).
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TACC.Wall
{
    public class TiledDisplayManager
    {
        public const int DefaultPort = 1901;

        public class MessageManager
        {
            private readonly int port;
            private readonly List<MessageRecipient> recipients = new List<MessageRecipient>();
            private readonly Dictionary<string, byte[]> messages = new Dictionary<string, byte[]>();

            public class MessageRecipient
            {
                private volatile NetworkStream stream;
                public bool Connected => stream != null;

                // Connects in the background, trying every half second.
                public MessageRecipient(string host, int port)
                {
                    Task.Run(() =>
                    {
                        while (true)
                        {
                            try
                            {
                                var client = new TcpClient(host, port) { NoDelay = true };
                                stream = client.GetStream();
                                Debug.Log($"[Wall] connected to tile {host}:{port}");
                                return;
                            }
                            catch (SocketException)
                            {
                                Thread.Sleep(500);
                            }
                        }
                    });
                }

                public void SendInt(int n)
                {
                    var bytes = BitConverter.GetBytes(n);
                    stream.Write(bytes, 0, bytes.Length);
                }

                public void SendBytes(byte[] bytes)
                {
                    SendInt(bytes.Length);
                    stream.Write(bytes, 0, bytes.Length);
                }

                public void SendString(string str) => SendBytes(Encoding.UTF8.GetBytes(str));
            }

            public MessageManager(int port)
            {
                this.port = port;
            }

            public void AddRecipient(string host, int port) =>
                recipients.Add(new MessageRecipient(host, port));

            // The latest message with this tag, once; null if none came since.
            public byte[] GetMessage(string tag)
            {
                lock (messages)
                {
                    if (messages.TryGetValue(tag, out var msg))
                    {
                        messages.Remove(tag);
                        return msg;
                    }
                }
                return null;
            }

            public void SendMessage(string tag) => Send(tag, null);

            public void SendMessage(string tag, byte[] msg) => Send(tag, msg);

            // A tile that has gone away is dropped, so the rest carry on.
            private void Send(string tag, byte[] msg)
            {
                for (var k = recipients.Count - 1; k >= 0; k--)
                {
                    var recipient = recipients[k];
                    if (!recipient.Connected)
                    {
                        continue;
                    }
                    try
                    {
                        lock (recipient)
                        {
                            recipient.SendString(tag);
                            if (msg != null)
                            {
                                recipient.SendBytes(msg);
                            }
                        }
                    }
                    catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                    {
                        Debug.LogWarning($"[Wall] lost a tile: {e.Message}");
                        recipients.RemoveAt(k);
                    }
                }
            }

            private static byte[] ReadBytes(NetworkStream stream)
            {
                var lbuf = new byte[4];
                ReadFully(stream, lbuf);
                var bytes = new byte[BitConverter.ToInt32(lbuf, 0)];
                ReadFully(stream, bytes);
                return bytes;
            }

            private static void ReadFully(NetworkStream stream, byte[] buf)
            {
                for (int k = 0; k < buf.Length;)
                {
                    var m = stream.Read(buf, k, buf.Length - k);
                    if (m <= 0)
                    {
                        throw new IOException("the head node disconnected");
                    }
                    k += m;
                }
            }

            // Set by the socket thread when the head node says to quit, or goes away.
            public volatile bool QuitRequested = false;

            private void Handler(TcpClient client)
            {
                var stream = client.GetStream();
                try
                {
                    while (true)
                    {
                        var tag = Encoding.UTF8.GetString(ReadBytes(stream));
                        if (tag == "quit")
                        {
                            QuitRequested = true;
                            return;
                        }
                        var msg = ReadBytes(stream);
                        lock (messages)
                        {
                            messages[tag] = msg;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.Log($"[Wall] {e.Message}");
                    QuitRequested = true;
                }
            }

            // Accepts the head node in the background, then reads its messages.
            public void StartServer()
            {
                var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Task.Run(() =>
                {
                    var client = listener.AcceptTcpClient();
                    client.NoDelay = true;
                    listener.Stop();
                    Debug.Log("[Wall] head node connected");
                    Handler(client);
                });
            }
        }

        [Serializable]
        public class Master
        {
            public string host;
            public string ip;
            public float aspect;
        }

        [Serializable]
        public class Dimensions
        {
            public int numTilesHeight;
            public int numTilesWidth;
            public int screenWidth;
            public int screenHeight;
            public int mullionHeight;
            public int mullionWidth;
            public float aspect;
            public float scaling;
        }

        // One of a DisplayCluster process's screens: where it is in the
        // process's X display (x, y) and which tile of the wall it shows (i, j).
        [Serializable]
        public class WallScreen
        {
            public int x;
            public int y;
            public int i;
            public int j;
        }

        // A process: UnityWall's own (one tile: i, j) or DisplayCluster's
        // (a display and a list of screens).
        [Serializable]
        public class Process
        {
            public string host;
            public string ip;
            public string display;
            public int port;
            public int i;
            public int j;
            public WallScreen[] screens;
        }

        [Serializable]
        public class Wall
        {
            public Master master;
            public Dimensions dimensions;
            public Process[] processes;
        }

        // One tile: one screen of the wall, drawn by one Unity process.
        public class Tile
        {
            public string host;      // the host it runs on, as in wall.json
            public string address;   // to connect to: ip, else host
            public string display;
            public int screen;       // its number among this host's tiles, from 0 (-wallScreen)
            public int port;
            public int i, j;         // its place on the wall
            public int x, y;         // its window's place in the display
            public int sharing;      // how many screens its wall.json process has

            public string Name => screen == 0 && sharing <= 1 ? host : $"{host} screen {screen}";
        }

        // Every tile in wall.json, in file order. A process with several
        // screens (DisplayCluster's format) becomes several tiles, numbered
        // per host; ports count up per host from 1901, or from a process's
        // "port".
        public static List<Tile> TilesOf(Wall wall)
        {
            var tiles = new List<Tile>();
            var perHost = new Dictionary<string, int>();
            foreach (var p in wall.processes)
            {
                var screens = p.screens != null && p.screens.Length > 0
                    ? p.screens
                    : new[] { new WallScreen { i = p.i, j = p.j } };
                perHost.TryGetValue(p.host ?? "", out var n);
                for (var k = 0; k < screens.Length; k++)
                {
                    var sc = screens[k];
                    tiles.Add(new Tile
                    {
                        host = p.host,
                        address = string.IsNullOrEmpty(p.ip) ? p.host : p.ip,
                        display = p.display,
                        screen = n + k,
                        port = p.port > 0 ? p.port + k : DefaultPort + n + k,
                        i = sc.i, j = sc.j, x = sc.x, y = sc.y,
                        sharing = screens.Length,
                    });
                }
                perHost[p.host ?? ""] = n + screens.Length;
            }
            return tiles;
        }

        private static TiledDisplayManager instance;
        public static TiledDisplayManager Instance => instance ??= new TiledDisplayManager();

        public MessageManager messageManager;

        // On a wall at all (-wallConfig given and read).
        public bool IsWall { get; private set; }
        public bool IsMaster { get; private set; } = true;
        public bool IsTile => IsWall && !IsMaster;

        // This process's tile, on a tile; null on the head node or off a wall.
        public Tile MyTile { get; private set; }

        private int numberOfTiles;
        private float left = -0.5f, right = 0.5f, bottom = -0.5f, top = 0.5f;
        private float wallScaling;
        private float wallHeight = 1f;
        private float wallWidth = 1f;

        public int NumberOfTiles() => numberOfTiles;
        public float WallScaling() => wallScaling;
        public float GetWallScaling() => wallScaling;

        // The whole wall's size, in tile heights (mullions included), centered.
        public float WallHeight => wallHeight;
        public float WallWidth => wallWidth;

        // This tile's part of the wall, in tile heights, centered on the wall.
        public void GetOffset(out float l, out float r, out float b, out float t)
        {
            l = left;
            r = right;
            b = bottom;
            t = top;
        }

        private TiledDisplayManager()
        {
            var cfg = Configurator.Instance;
            if (!cfg.GetString("-wallConfig", out var wallFile))
            {
                return;
            }
            if (!Path.IsPathRooted(wallFile))
            {
                wallFile = Path.Combine(cfg.ConfigDirectory(), wallFile);
            }
            if (!File.Exists(wallFile))
            {
                Debug.LogWarning($"[Wall] no wall config {wallFile}: not on a wall");
                return;
            }

            Wall wall;
            try
            {
                wall = JsonUtility.FromJson<Wall>(File.ReadAllText(wallFile));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Wall] can't read {wallFile}: {e.Message}");
                return;
            }
            if (wall?.dimensions == null || wall.processes == null || wall.processes.Length == 0)
            {
                Debug.LogWarning($"[Wall] {wallFile} needs dimensions and processes");
                return;
            }

            if (!cfg.GetString("-hostname", out var me))
            {
                me = SystemInfo.deviceName.Split('.')[0];
            }
            var myScreen = cfg.GetString("-wallScreen", out var sn) && int.TryParse(sn, out var n) ? n : 0;

            var tiles = TilesOf(wall);
            numberOfTiles = tiles.Count;
            var hasMaster = !string.IsNullOrEmpty(wall.master?.host);
            MyTile = tiles.Find(t => t.host == me && t.screen == myScreen);
            if (hasMaster && me == wall.master.host)
            {
                MyTile = null;
            }
            else if (MyTile == null)
            {
                if (hasMaster)
                {
                    Debug.LogWarning($"[Wall] {wallFile} has no tile or head node named {me}" +
                                     (myScreen > 0 ? $" screen {myScreen}" : "") + ": not on a wall");
                    return;
                }
                // DisplayCluster's files name no head node: it is the process
                // that isn't a tile.
                cfg.Log($"{me} isn't a tile in {wallFile}: acting as the head node");
            }
            IsWall = true;
            IsMaster = MyTile == null;
            // Every process keeps running when its window isn't focused: only
            // one window on a machine can have focus.
            Application.runInBackground = true;

            var dims = wall.dimensions;
            var aspect = dims.aspect > 0 ? dims.aspect
                : dims.screenWidth > 0 && dims.screenHeight > 0 ? (float)dims.screenWidth / dims.screenHeight : 1f;
            wallScaling = dims.scaling;
            float ntw = Math.Max(1, dims.numTilesWidth);
            float nth = Math.Max(1, dims.numTilesHeight);
            // The gap between neighboring screens' pictures (the mullions),
            // in the same units as a tile: a tile is aspect wide and 1 high.
            var gapW = dims.screenWidth > 0 ? aspect * dims.mullionWidth / dims.screenWidth : 0f;
            var gapH = dims.screenHeight > 0 ? (float)dims.mullionHeight / dims.screenHeight : 0f;
            var wallW = ntw * aspect + (ntw - 1) * gapW;
            wallWidth = wallW;
            wallHeight = nth + (nth - 1) * gapH;

            if (IsMaster)
            {
                WarnSplit(tiles, null);
                var a = wall.master != null && wall.master.aspect > 0 ? wall.master.aspect : aspect;
                left = -a / 2;
                right = a / 2;
                cfg.Log($"head node of {numberOfTiles} tiles ({wallFile})");
                messageManager = new MessageManager(DefaultPort);
                foreach (var t in tiles)
                {
                    messageManager.AddRecipient(t.address, t.port);
                    cfg.Log($"tile {t.Name} ({t.i}, {t.j}) at {t.address}:{t.port}");
                }
            }
            else
            {
                WarnSplit(tiles, MyTile);
                left = -wallW / 2 + MyTile.i * (aspect + gapW);
                right = left + aspect;
                top = wallHeight / 2 - MyTile.j * (1 + gapH);
                bottom = top - 1;
                cfg.Log($"tile {MyTile.Name} ({MyTile.i}, {MyTile.j}), listening for the head node on port {MyTile.port}");
                messageManager = new MessageManager(MyTile.port);
                messageManager.StartServer();
            }

            var driver = new GameObject("TiledDisplayDriver");
            UnityEngine.Object.DontDestroyOnLoad(driver);
            driver.AddComponent<TiledDisplayDriver>();
        }

        // A DisplayCluster process with several screens runs here as one Unity
        // process per screen; say so, loudly. The head node warns about every
        // such process, a tile about its own.
        private static void WarnSplit(List<Tile> tiles, Tile mine)
        {
            foreach (var group in SplitProcesses(tiles))
            {
                var first = group[0];
                if (mine != null && !group.Contains(mine)) continue;
                var names = string.Join(", ", group.ConvertAll(t => $"screen {t.screen}"));
                Debug.LogWarning($"[Wall] WARNING: wall.json gives {first.host} {group.Count} screens in one process" +
                                 (string.IsNullOrEmpty(first.display) ? "" : $" (display {first.display})") + ".");
                Debug.LogWarning($"[Wall] WARNING: UnityWall runs one process per screen instead: {first.host} {names},");
                Debug.LogWarning("[Wall] WARNING: each in its own window at that screen's x, y. Start one process for each, with -wallScreen N.");
            }
        }

        // The tiles of each wall.json process that has several screens.
        private static List<List<Tile>> SplitProcesses(List<Tile> tiles)
        {
            var groups = new List<List<Tile>>();
            for (var k = 0; k < tiles.Count;)
            {
                var n = Math.Max(1, tiles[k].sharing);
                if (n > 1) groups.Add(tiles.GetRange(k, n));
                k += n;
            }
            return groups;
        }

        // Once a frame, from TiledDisplayDriver. Q on the head node quits the
        // whole wall; a tile quits when told to, or when the head node goes.
        public void Tick()
        {
            if (IsMaster)
            {
#if ENABLE_INPUT_SYSTEM
                var q = Keyboard.current?.qKey.wasPressedThisFrame ?? false;
#else
                var q = Input.GetKeyDown(KeyCode.Q);
#endif
                if (q)
                {
                    if (numberOfTiles > 0)
                    {
                        messageManager.SendMessage("quit");
                    }
                    Application.Quit();
                }
            }
            else if (messageManager != null && messageManager.QuitRequested)
            {
                Application.Quit();
            }
        }
    }

    // Calls TiledDisplayManager.Tick() every frame. Created by the manager on a wall.
    public class TiledDisplayDriver : MonoBehaviour
    {
        private void Update() => TiledDisplayManager.Instance.Tick();
    }
}
