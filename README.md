# Scrawlee SDK for Unity

Talk to [Scrawlee](https://www.scrawlee.com) from a Unity game published there. It is the [Scrawlee SDK](https://github.com/Scrawlee/SDK) for Unity: each part of the SDK is its own class in the `Scrawlee` namespace. Today: **cloud data** (`Cloud`), values saved and shared through Scrawlee, and rooms, people connected at the same time. More will come next to it.

It works in **WebGL builds**: the package loads the SDK's `scrawlee` package in the built page and talks to it, so everything that package documents applies (for cloud data: the same `scrawlee.yml`, rules, errors and modes).

> Preview: this first version has not been tried in every Unity version yet. Tell us what breaks in the issues.

## Install

1. Window, Package Manager, **+**, Install package from git URL: `https://github.com/Scrawlee/unity.git` (Git must be installed on your computer).
2. For cloud data: put a `scrawlee.yml` in `Assets/` (`Assets/scrawlee.yml`), declaring your data and rooms: see [the package's documentation](https://github.com/Scrawlee/SDK#declare-your-data-scrawleeyml). WebGL builds copy it next to `index.html`.

Unity 2021.3 or newer. The WebAssembly64 option of recent Unity versions is not supported yet.

## Try it

Use **Build And Run** with the WebGL platform: Unity serves the build on `localhost`, where cloud data runs in its local mode. Data stays in that browser, each tab is another person (open two to try a room), the rules of your `scrawlee.yml` apply, and a small panel stands in for Scrawlee's consent panel.

In the editor or another platform nothing connects: `Cloud.Ready()` gives the mode `unavailable` and every other call throws with the code `unavailable`.

## Cloud data

Calls return tasks and throw a `CloudException` (with a stable `Code`) when refused.

```csharp
using Scrawlee;
using UnityEngine;

public class Best : MonoBehaviour
{
    System.IDisposable watch;

    async void Start()
    {
        var me = await Cloud.Ready();   // Mode, User (Id, Name), Access, Config

        try { await Cloud.Data("best").Set(1200); }
        catch (CloudException e) when (e.Code == "rule") { Debug.Log("not a new best"); }

        watch = Cloud.Data("best").Watch<int>(v => Debug.Log($"best: {v}"));

        await Cloud.Data("visits").Add(1);
        await Cloud.Data("grid").Set("3,4", "x");
        var top = await Cloud.Data("best").Ranking(10);   // Entries (Rank, User, Value), MyRank
    }

    void OnDestroy() => watch?.Dispose();
}
```

The first write opens Scrawlee's consent panel. To open it at a moment you choose, call `await Cloud.Ask()`.

### Names

| Package (JavaScript) | Unity |
|---|---|
| `cloud.ready()`, `cloud.ask()` | `Cloud.Ready()`, `Cloud.Ask()` |
| `cloud.data(name)` | `Cloud.Data(name)` |
| `data.get()`, `data.get({key, user})` | `Get<T>()`, `Get<T>(key, user)` |
| `data.set(v)`, `data.set(key, v)` | `Set(v)`, `Set(key, v)` |
| `data.add(n)`, `data.add(key, n)` | `Add(n)`, `Add(key, n)` |
| `data.delete()`, `data.delete(key)` | `Delete()`, `Delete(key)` |
| `data.entries({after, limit, user})` | `Entries(after, limit, user)` |
| `data.ranking({limit})` | `Ranking(limit)` |
| `data.watch(cb, {key, user})` | `Watch<T>(cb, key, user)`, `WatchMap(cb, user)` (dispose to stop) |
| `cloud.on(...)` | events `Cloud.StatusChanged`, `AccessChanged`, `Erased`, `Error` |
| `cloud.resetLocalData()` | `Cloud.ResetLocalData()` |

Values are numbers, `bool`, `string`, `Dictionary<string, object>`, `List<object>`, and any `[Serializable]` class `JsonUtility` handles (`Get<Profile>()`, `Set(profile)`). `Json.As<T>(value)` converts a value you received as `object`.

### Rooms

```csharp
var room = await Cloud.JoinRoom("match");   // or JoinRoom("match", "friends-42")

room.MemberJoined += m => Debug.Log($"{m} joined");
room.Message += (type, data, from) => Debug.Log($"{type} from {from}");
room.StateChanged += (name, value) => Debug.Log($"{name} = {value}");
room.Error += e => Debug.Log(e);

room.Send("move", new Dictionary<string, object> { ["x"] = 1, ["y"] = 2 });
room.Send("move", data, to: otherMemberId);
await room.SetState("turn", 2);
room.Leave();
```

`Members`, `MeInRoom`, `State`, `Code` and `MaxMembers` stay up to date. After a lost connection the package rejoins by itself and the room raises `Reset`.

### Errors

`CloudException.Code` is one of `not_signed_in`, `no_access`, `read_only`, `rule` (`Details["rule"]` says which), `invalid`, `rate_limited` (`RetryAfter` in seconds), `quota`, `busy`, `full`, `banned`, `unknown_variable`, `unknown_room`, `unknown_message`, `room_full`, `not_found`, `offline`, `timeout`, `unavailable`.

### Options

`Cloud.Configure(new CloudOptions { ... })`, before any other call: `Mode` (`"local"` forces the local mode), `Config` (the `scrawlee.yml` text to use in that mode), `Timeout`, `Site`, `Scrawl`, `Sdk` (where to load the package from).

## Terms

Read Scrawlee's terms: a Scrawl must not let people send each other hurtful, hateful or sexual content, harassment or contact details (a free chat is the example of what is not allowed), and may require signing in only if it cannot work without it.

## Development

`Runtime/Plugins/WebGL/Scrawlee.jslib` and the `.meta` files are generated from the package's repository: change `engines/bridge.js` there, then run `npm run engines` with this repository checked out next to it.

## License

MIT
