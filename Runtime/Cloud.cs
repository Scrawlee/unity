using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace Scrawlee
{
    /// <summary>
    /// Cloud data, the cloud part of the Scrawlee SDK: values saved and shared
    /// through Scrawlee, and rooms. For WebGL builds. Every call
    /// returns a <c>Task</c> and throws a <see cref="CloudException"/> when
    /// refused:
    /// <code>
    /// try { await Cloud.Data("best").Set(1200); }
    /// catch (CloudException e) when (e.Code == "rule") { Debug.Log("not a new best"); }
    /// </code>
    /// Outside a WebGL build (the editor, other platforms) nothing connects:
    /// <see cref="Ready"/> gives the mode <c>unavailable</c> and the other calls
    /// throw with the code <c>unavailable</c>.
    /// </summary>
    public static class Cloud
    {
        /// <summary><c>online</c>, <c>offline</c> (reconnecting by itself), <c>read-only</c>, <c>unavailable</c>.</summary>
        public static event Action<string> StatusChanged;
        /// <summary>The person changed their choices (<see cref="Me"/>).</summary>
        public static event Action<Me> AccessChanged;
        /// <summary>The person erased their data in this Scrawl.</summary>
        public static event Action Erased;
        /// <summary>An error that answers no call (a refused room message, a watch that failed).</summary>
        public static event Action<CloudException> Error;

        /// <summary>What <see cref="Ready"/> gave, kept up to date (<c>null</c> before).</summary>
        public static Me Me { get; private set; }
        public static string Status { get; private set; } = "connecting";

        /// <summary>True in a WebGL build, where the package can run.</summary>
        public static bool IsAvailable
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        static CloudOptions options;
        static bool started;
        static int next = 1;
        static readonly Dictionary<int, TaskCompletionSource<object>> pending = new Dictionary<int, TaskCompletionSource<object>>();
        static readonly Dictionary<int, Action<object, object>> watches = new Dictionary<int, Action<object, object>>();
        static readonly Dictionary<int, Room> rooms = new Dictionary<int, Room>();
        static readonly Dictionary<string, Data> data = new Dictionary<string, Data>();

        /// <summary>Changes how the package connects. Call it before anything else.</summary>
        public static void Configure(CloudOptions o)
        {
            if (started) throw new InvalidOperationException("Cloud.Configure() must come before the first call");
            options = o;
        }

        /// <summary>Who is here and what they allowed. Connects on the first call; never opens a panel by itself.</summary>
        public static async Task<Me> Ready()
        {
            if (!IsAvailable)
            {
                Me = Me.Unavailable();
                SetStatus("unavailable");
                return Me;
            }
            Me = Me.From(await Call(new Dictionary<string, object> { ["op"] = "ready" }));
            return Me;
        }

        /// <summary>Opens Scrawlee's consent panel now (writing opens it by itself the first time).</summary>
        public static async Task<Me> Ask()
        {
            Me = Me.From(await Call(new Dictionary<string, object> { ["op"] = "ask" }));
            return Me;
        }

        /// <summary>A value declared under <c>cloud.data</c> in scrawlee.yml.</summary>
        public static Data Data(string name)
        {
            if (!data.TryGetValue(name, out var d)) data[name] = d = new Data(name);
            return d;
        }

        /// <summary>Joins a room of a kind declared under <c>cloud.rooms</c>: one with space left, or the one <paramref name="code"/> names.</summary>
        public static async Task<Room> JoinRoom(string kind, string code = null)
        {
            var cmd = new Dictionary<string, object> { ["op"] = "join", ["kind"] = kind };
            if (!string.IsNullOrEmpty(code)) cmd["code"] = code;
            var snapshot = await Call(cmd) as Dictionary<string, object>;
            var room = new Room(snapshot);
            rooms[room.Handle] = room;
            return room;
        }

        /// <summary>Local mode only: erases what every tab stored.</summary>
        public static Task ResetLocalData() => Call(new Dictionary<string, object> { ["op"] = "reset_local" });

        // ------------------------------------------------------------ inside

#if UNITY_WEBGL && !UNITY_EDITOR
        delegate void JsCallback(string json);

        [DllImport("__Internal")]
        static extern void ScrawleeStart(JsCallback callback);

        [DllImport("__Internal")]
        static extern void ScrawleePost(string json);

        [AOT.MonoPInvokeCallback(typeof(JsCallback))]
        static void OnJs(string json)
        {
            try
            {
                Receive(json);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
#endif

        static bool Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (started) return true;
            started = true;
            ScrawleeStart(OnJs);
            if (options != null) ScrawleePost(Json.Write(new Dictionary<string, object> { ["id"] = 0, ["op"] = "configure", ["options"] = options.ToWire() }));
            return true;
#else
            return false;
#endif
        }

        internal static Task<object> Call(Dictionary<string, object> cmd)
        {
            if (!Start())
                return Task.FromException<object>(new CloudException("unavailable", "Cloud data works in a WebGL build only: open the Scrawl on Scrawlee, or use Build and Run."));
            var id = next++;
            cmd["id"] = id;
            cmd["op"] = "cloud." + cmd["op"];
            var tcs = new TaskCompletionSource<object>();
            pending[id] = tcs;
            Post(cmd);
            return tcs.Task;
        }

        internal static void Post(Dictionary<string, object> cmd)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!cmd.ContainsKey("id")) cmd["id"] = 0;
            cmd["op"] = "cloud." + cmd["op"];
            ScrawleePost(Json.Write(cmd));
#endif
        }

        internal static IDisposable Watch(Dictionary<string, object> cmd, Action<object, object> cb)
        {
            var w = next++;
            var handle = new WatchHandle(w);
            if (!Start())
            {
                Error?.Invoke(new CloudException("unavailable", "Cloud data works in a WebGL build only."));
                return handle;
            }
            watches[w] = cb;
            cmd["op"] = "watch";
            cmd["w"] = w;
            Post(cmd);
            return handle;
        }

        internal static void Unwatch(int w)
        {
            if (watches.Remove(w)) Post(new Dictionary<string, object> { ["op"] = "unwatch", ["w"] = w });
        }

        internal static void Forget(Room room) => rooms.Remove(room.Handle);

        sealed class WatchHandle : IDisposable
        {
            int w;
            public WatchHandle(int w) { this.w = w; }
            public void Dispose()
            {
                if (w == 0) return;
                Unwatch(w);
                w = 0;
            }
        }

        static void SetStatus(string s)
        {
            if (Status == s) return;
            Status = s;
            StatusChanged?.Invoke(s);
        }

        static int Int(object v) => v == null ? 0 : Convert.ToInt32(v);

        static void Receive(string json)
        {
            if (!(Json.Parse(json) is Dictionary<string, object> m)) return;
            m.TryGetValue("ev", out var ev);
            switch (ev as string)
            {
                case "result":
                {
                    var id = Int(Json.Field(m, "id"));
                    if (!pending.TryGetValue(id, out var tcs)) return;
                    pending.Remove(id);
                    if (Json.Field(m, "ok") is bool ok && ok) tcs.SetResult(Json.Field(m, "value"));
                    else tcs.SetException(CloudException.FromWire(Json.Field(m, "error")));
                    return;
                }
                case "cloud.watch":
                    if (watches.TryGetValue(Int(Json.Field(m, "w")), out var cb)) cb(Json.Field(m, "value"), Json.Field(m, "change"));
                    return;
                case "cloud.room":
                    if (rooms.TryGetValue(Int(Json.Field(m, "r")), out var room)) room.Receive(m);
                    return;
                case "cloud.status":
                    SetStatus(Json.Field(m, "status") as string);
                    return;
                case "cloud.access":
                    Me = Me.From(Json.Field(m, "me"));
                    AccessChanged?.Invoke(Me);
                    return;
                case "cloud.erased":
                    Erased?.Invoke();
                    return;
                case "cloud.error":
                    Error?.Invoke(CloudException.FromWire(Json.Field(m, "error")));
                    return;
            }
        }

    }
}
