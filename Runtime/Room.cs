using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Scrawlee
{
    /// <summary>
    /// People connected to the Scrawl at the same time (<see cref="Cloud.JoinRoom"/>):
    /// members, typed messages and a shared state, relayed by Scrawlee.
    /// </summary>
    public sealed class Room
    {
        public event Action<Person> MemberJoined;
        public event Action<Person> MemberLeft;
        /// <summary>A state entry changed (by anyone, you included): its name and value.</summary>
        public event Action<string, object> StateChanged;
        /// <summary>A message from another member: its type, its data (parsed JSON), who sent it.</summary>
        public event Action<string, object, Person> Message;
        /// <summary>Back after a lost connection: <see cref="Members"/> and <see cref="State"/> may have changed.</summary>
        public event Action Reset;
        /// <summary>A message of yours was refused.</summary>
        public event Action<CloudException> Error;

        public string Id { get; private set; }
        public string Kind { get; private set; }
        /// <summary>The invitation code, or <c>null</c> for a room joined without one.</summary>
        public string Code { get; private set; }
        public int MaxMembers { get; private set; }
        /// <summary>Everyone in the room, you included.</summary>
        public List<Person> Members { get; private set; } = new List<Person>();
        /// <summary>You, as the room knows you.</summary>
        public Person MeInRoom { get; private set; }
        /// <summary>The room's state as last received (write with <see cref="SetState"/>).</summary>
        public Dictionary<string, object> State { get; private set; } = new Dictionary<string, object>();

        internal int Handle { get; private set; }
        bool left;

        internal Room(Dictionary<string, object> snapshot)
        {
            Load(snapshot);
        }

        /// <summary>Sends a message to everyone else, or to one member (<paramref name="to"/>: their id). A refused one arrives on <see cref="Error"/>.</summary>
        public async void Send(string type, object data = null, string to = null)
        {
            if (left)
            {
                Error?.Invoke(new CloudException("not_found", "this room was left"));
                return;
            }
            var cmd = new Dictionary<string, object> { ["op"] = "send", ["r"] = Handle, ["type"] = type, ["data"] = data };
            if (!string.IsNullOrEmpty(to)) cmd["to"] = to;
            try
            {
                await Cloud.Call(cmd);
            }
            catch (CloudException e)
            {
                Error?.Invoke(e);
            }
        }

        public Task SetState(string name, object value) => WriteState("set", name, value);

        public async Task<double> AddState(string name, double n) => Json.As<double>(await WriteState("add", name, n));

        public Task DeleteState(string name) => WriteState("delete", name, null);

        public void Leave()
        {
            if (left) return;
            left = true;
            Cloud.Forget(this);
            Cloud.Post(new Dictionary<string, object> { ["op"] = "leave", ["r"] = Handle });
        }

        Task<object> WriteState(string op, string name, object value)
        {
            if (left) return Task.FromException<object>(new CloudException("not_found", "this room was left"));
            return Cloud.Call(new Dictionary<string, object> { ["op"] = "state", ["r"] = Handle, ["write"] = op, ["name"] = name, ["value"] = value });
        }

        void Load(Dictionary<string, object> s)
        {
            Handle = Json.As<int>(Json.Field(s, "r"));
            Id = Json.Field(s, "id") as string;
            Kind = Json.Field(s, "kind") as string;
            Code = Json.Field(s, "code") as string;
            MaxMembers = Json.As<int>(Json.Field(s, "max_members"));
            Members = Person.List(Json.Field(s, "members"));
            MeInRoom = Person.From(Json.Field(s, "me"));
            State = Json.Field(s, "state") as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        internal void Receive(Dictionary<string, object> m)
        {
            switch (Json.Field(m, "event") as string)
            {
                case "join":
                    Members = Person.List(Json.Field(m, "members"));
                    MemberJoined?.Invoke(Person.From(Json.Field(m, "member")));
                    break;
                case "leave":
                    Members = Person.List(Json.Field(m, "members"));
                    MemberLeft?.Invoke(Person.From(Json.Field(m, "member")));
                    break;
                case "state":
                {
                    var name = Json.Field(m, "name") as string ?? "";
                    var value = Json.Field(m, "value");
                    State[name] = value;
                    StateChanged?.Invoke(name, value);
                    break;
                }
                case "message":
                    Message?.Invoke(Json.Field(m, "type") as string, Json.Field(m, "data"), Person.From(Json.Field(m, "from")));
                    break;
                case "reset":
                    if (Json.Field(m, "room") is Dictionary<string, object> s) Load(s);
                    Reset?.Invoke();
                    break;
                case "error":
                    Error?.Invoke(CloudException.FromWire(Json.Field(m, "error")));
                    break;
            }
        }
    }
}
