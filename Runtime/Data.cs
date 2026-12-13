using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Scrawlee
{
    /// <summary>
    /// A value of scrawlee.yml (<c>Cloud.Data("name")</c>). Its scope decides
    /// whose it is: <c>shared</c> (one for everyone), <c>own</c> (each person's,
    /// only them) or <c>public</c> (each person's, everyone may read it). A
    /// <c>map</c> is read and written by key.
    ///
    /// Values convert to and from numbers, <c>bool</c>, <c>string</c>,
    /// <c>Dictionary&lt;string, object&gt;</c>, <c>List&lt;object&gt;</c> and any
    /// <c>[Serializable]</c> class <c>JsonUtility</c> handles.
    /// </summary>
    public sealed class Data
    {
        public string Name { get; }

        internal Data(string name)
        {
            Name = name;
        }

        /// <summary>The value now: yours, or someone else's public value (<paramref name="user"/>: their id). A map: one entry with <paramref name="key"/>.</summary>
        public async Task<T> Get<T>(string key = null, string user = null)
        {
            var o = new Dictionary<string, object>();
            if (key != null) o["key"] = key;
            if (user != null) o["user"] = user;
            var args = new List<object>();
            if (o.Count > 0) args.Add(o);
            return Json.As<T>(await Cloud.Call(new Dictionary<string, object> { ["op"] = "get", ["name"] = Name, ["args"] = args }));
        }

        /// <summary>Sets the value; completes once Scrawlee stored it.</summary>
        public async Task<T> Set<T>(T value) => Json.As<T>(await Write("set", new object[] { value }));

        /// <summary>A map: sets one entry.</summary>
        public async Task<T> Set<T>(string key, T value) => Json.As<T>(await Write("set", new object[] { key, value }));

        /// <summary>Adds to a number (negative to take away); gives the new total.</summary>
        public async Task<double> Add(double n) => Json.As<double>(await Write("add", new object[] { n }));

        /// <summary>A map: adds to one entry's number.</summary>
        public async Task<double> Add(string key, double n) => Json.As<double>(await Write("add", new object[] { key, n }));

        /// <summary>Deletes the value, back to its default.</summary>
        public Task Delete() => Write("delete", new object[0]);

        /// <summary>A map: deletes one entry.</summary>
        public Task Delete(string key) => Write("delete", new object[] { key });

        /// <summary>A map's entries, sorted by key, 100 at most per page.</summary>
        public async Task<EntryPage> Entries(string after = null, int limit = 0, string user = null)
        {
            var o = new Dictionary<string, object>();
            if (after != null) o["after"] = after;
            if (limit > 0) o["limit"] = limit;
            if (user != null) o["user"] = user;
            var r = await Cloud.Call(new Dictionary<string, object> { ["op"] = "entries", ["name"] = Name, ["options"] = o });
            var page = new EntryPage { Next = Json.Field(r, "next") as string };
            if (Json.Field(r, "entries") is List<object> list)
                foreach (var e in list)
                    page.Entries.Add(new Entry { Key = Json.Field(e, "key") as string, Value = Json.Field(e, "value") });
            return page;
        }

        /// <summary>A ranked public number (<c>rank</c> in scrawlee.yml): the best ones, and where the person is.</summary>
        public async Task<RankingResult> Ranking(int limit = 0)
        {
            var o = new Dictionary<string, object>();
            if (limit > 0) o["limit"] = limit;
            var r = await Cloud.Call(new Dictionary<string, object> { ["op"] = "ranking", ["name"] = Name, ["options"] = o });
            var ranking = new RankingResult();
            if (Json.Field(r, "entries") is List<object> list)
                foreach (var e in list)
                    ranking.Entries.Add(new RankEntry
                    {
                        Rank = Json.As<int>(Json.Field(e, "rank")),
                        User = Person.From(Json.Field(e, "user")),
                        Value = Json.As<double>(Json.Field(e, "value")),
                    });
            var me = Json.Field(r, "me");
            if (me != null)
            {
                ranking.MyRank = Json.As<int>(Json.Field(me, "rank"));
                ranking.MyValue = Json.As<double>(Json.Field(me, "value"));
            }
            return ranking;
        }

        /// <summary>
        /// Follows the value: <paramref name="onValue"/> runs with it now, then on
        /// every change anyone makes. Dispose the result to stop.
        /// </summary>
        public IDisposable Watch<T>(Action<T> onValue, string key = null, string user = null) =>
            Cloud.Watch(Command(key, user), (value, change) => onValue(Json.As<T>(value)));

        /// <summary>
        /// Follows a whole map: <paramref name="onChange"/> runs with its entries
        /// now (the first 100), then with every entry that changes (key and value;
        /// <c>null</c> key on the first call). Dispose the result to stop.
        /// </summary>
        public IDisposable WatchMap(Action<Dictionary<string, object>, string, object> onChange, string user = null)
        {
            return Cloud.Watch(Command(null, user), (value, change) =>
                onChange(value as Dictionary<string, object> ?? new Dictionary<string, object>(), Json.Field(change, "key") as string, Json.Field(change, "value")));
        }

        Dictionary<string, object> Command(string key, string user)
        {
            var o = new Dictionary<string, object>();
            if (key != null) o["key"] = key;
            if (user != null) o["user"] = user;
            return new Dictionary<string, object> { ["name"] = Name, ["options"] = o };
        }

        Task<object> Write(string op, object[] args) =>
            Cloud.Call(new Dictionary<string, object> { ["op"] = "write", ["name"] = Name, ["write"] = op, ["args"] = new List<object>(args) });
    }
}
