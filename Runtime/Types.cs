using System;
using System.Collections.Generic;

namespace Scrawlee
{
    /// <summary>How the package connects (<see cref="Cloud.Configure"/>).</summary>
    public sealed class CloudOptions
    {
        /// <summary><c>auto</c> (default) finds where the Scrawl runs; <c>local</c> always uses the local mode.</summary>
        public string Mode;
        /// <summary>Scrawlee's address (for tests and test servers).</summary>
        public string Site;
        /// <summary>The Scrawl's id, when it cannot be read from the address.</summary>
        public string Scrawl;
        /// <summary>Local mode: the scrawlee.yml text to use instead of the one next to the page.</summary>
        public string Config;
        /// <summary>How long to wait for the Scrawlee page to answer, in milliseconds (0: the default).</summary>
        public int Timeout;
        /// <summary>Where to load the <c>scrawlee</c> package from (default: <c>{Site}/sdk/v1.js</c>).</summary>
        public string Sdk;

        internal Dictionary<string, object> ToWire()
        {
            var o = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(Mode)) o["mode"] = Mode;
            if (!string.IsNullOrEmpty(Site)) o["site"] = Site;
            if (!string.IsNullOrEmpty(Scrawl)) o["scrawl"] = Scrawl;
            if (!string.IsNullOrEmpty(Config)) o["config"] = Config;
            if (Timeout > 0) o["timeout"] = Timeout;
            if (!string.IsNullOrEmpty(Sdk)) o["sdk"] = Sdk;
            return o;
        }
    }

    /// <summary>Someone, as this Scrawl knows them: an id made for this Scrawl only, and the name they chose to show (<c>null</c>: show "Anonymous").</summary>
    public sealed class Person
    {
        public string Id;
        public string Name;

        internal static Person From(object v)
        {
            if (!(v is Dictionary<string, object>)) return null;
            return new Person { Id = Json.Field(v, "id") as string, Name = Json.Field(v, "name") as string };
        }

        internal static List<Person> List(object v)
        {
            var list = new List<Person>();
            if (v is List<object> a)
                foreach (var x in a)
                {
                    var p = From(x);
                    if (p != null) list.Add(p);
                }
            return list;
        }

        public override string ToString() => Name ?? "Anonymous";
    }

    /// <summary>Who is here and what they allowed.</summary>
    public sealed class Me
    {
        /// <summary><c>scrawlee</c> (on its Scrawlee page), <c>outside</c> (its own address, reading only), <c>local</c> (a development server), <c>unavailable</c>.</summary>
        public string Mode;
        /// <summary>Inside a Scrawlee page (or the local stand-in for one).</summary>
        public bool Inside;
        public bool SignedIn;
        /// <summary><c>null</c> until the person answered (or when they gave nothing).</summary>
        public Person User;
        /// <summary><c>write</c>, <c>read</c>, <c>none</c>, or <c>null</c> until the person answered.</summary>
        public string Access;
        /// <summary>The checked scrawlee.yml as Scrawlee sends it (parsed JSON), or <c>null</c>.</summary>
        public Dictionary<string, object> Config;

        internal static Me Unavailable() => new Me { Mode = "unavailable" };

        internal static Me From(object v)
        {
            return new Me
            {
                Mode = Json.Field(v, "mode") as string ?? "unavailable",
                Inside = Json.Field(v, "inside") is bool i && i,
                SignedIn = Json.Field(v, "signedIn") is bool s && s,
                User = Person.From(Json.Field(v, "user")),
                Access = Json.Field(v, "access") as string,
                Config = Json.Field(v, "config") as Dictionary<string, object>,
            };
        }
    }

    /// <summary>
    /// Why something was refused. <see cref="Code"/> is stable, check it rather
    /// than the message: <c>not_signed_in</c>, <c>no_access</c>, <c>read_only</c>,
    /// <c>rule</c> (<c>Details["rule"]</c> says which), <c>invalid</c>,
    /// <c>rate_limited</c> (<see cref="RetryAfter"/>), <c>quota</c>, <c>busy</c>,
    /// <c>full</c>, <c>banned</c>, <c>unknown_variable</c>, <c>unknown_room</c>,
    /// <c>unknown_message</c>, <c>room_full</c>, <c>not_found</c>, <c>offline</c>,
    /// <c>timeout</c>, <c>unavailable</c>.
    /// </summary>
    public sealed class CloudException : Exception
    {
        public string Code { get; }
        public Dictionary<string, object> Details { get; }
        /// <summary>Seconds to wait, for <c>rate_limited</c>.</summary>
        public double? RetryAfter { get; }

        public CloudException(string code, string message, Dictionary<string, object> details = null, double? retryAfter = null) : base(message)
        {
            Code = code;
            Details = details ?? new Dictionary<string, object>();
            RetryAfter = retryAfter;
        }

        internal static CloudException FromWire(object e)
        {
            var code = Json.Field(e, "code") as string ?? "unavailable";
            var message = Json.Field(e, "message") as string ?? code;
            var after = Json.Field(e, "retry_after");
            double? retry = after == null ? (double?)null : Convert.ToDouble(after);
            return new CloudException(code, message, Json.Field(e, "details") as Dictionary<string, object>, retry);
        }

        public override string ToString() => $"{Code}: {Message}";
    }

    /// <summary>An entry of a map.</summary>
    public sealed class Entry
    {
        public string Key;
        /// <summary>The value, parsed (<see cref="As{T}"/> to convert it).</summary>
        public object Value;
        public T As<T>() => Json.As<T>(Value);
    }

    /// <summary>A page of a map's entries; <see cref="Next"/> is the key to start after, or <c>null</c>.</summary>
    public sealed class EntryPage
    {
        public List<Entry> Entries = new List<Entry>();
        public string Next;
    }

    public sealed class RankEntry
    {
        public int Rank;
        public Person User;
        public double Value;
    }

    /// <summary>The best ones of a ranked public number, and where the person is (<c>MyRank</c> 0: not ranked).</summary>
    public sealed class RankingResult
    {
        public List<RankEntry> Entries = new List<RankEntry>();
        public int MyRank;
        public double MyValue;
    }
}
