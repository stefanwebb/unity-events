<img src="Documentation~/logo.svg" width="96" height="96" alt="Zero-Alloc Events logo">

# Zero-Alloc Events (`com.stefanwebb.events`)

A global, allocation-free publish/subscribe event bus for Unity.

## Usage

```csharp
using StefanWebb.Events;

public struct PlayerDied : IEvent { public int PlayerId; }

// Raise from anywhere:
EventBus.Raise(new PlayerDied { PlayerId = 1 });

// Subscribe in OnEnable, unsubscribe in OnDisable:
void OnEnable()  => EventBus.SubscribeTo<PlayerDied>(OnPlayerDied);
void OnDisable() => EventBus.UnsubscribeFrom<PlayerDied>(OnPlayerDied);
void OnPlayerDied(ref PlayerDied e) => Debug.Log($"Player {e.PlayerId} died");
```

`SubscribeTo` also returns an `IDisposable`; dispose it to remove exactly that
subscription (needed for lambdas that capture variables).

- Subscribers are called in subscription order.
- Events raised from inside a handler are queued and delivered after the current
  event has reached every subscriber.
- An exception in one handler is logged and does not stop delivery to the others.
- The bus resets when Play mode starts, so it works with domain reload disabled.

## Debugger

**Window > Analysis > Event Bus Debugger** lists every event type, its subscribers
and how many times it has been raised, and flags subscriptions whose object was
destroyed without unsubscribing.

## Samples

Import **Button Click** from the package's Samples tab in the Package Manager. It
uses uGUI, TextMesh Pro (import TMP Essential Resources when prompted) and the
Input System package.

## Installing in another project

- **Local folder:** Package Manager > + > *Install package from disk...* and pick
  this folder's `package.json`, or add
  `"com.stefanwebb.events": "file:/path/to/com.stefanwebb.events"` to
  `Packages/manifest.json`.
- **Git:** Package Manager > + > *Install package from git URL...* and enter
  `https://github.com/stefanwebb/unity-events.git`, or add
  `"com.stefanwebb.events": "https://github.com/stefanwebb/unity-events.git"` to
  `Packages/manifest.json`. Append `#v1.0.0` to pin a release.

## License

MIT; see [LICENSE.md](LICENSE.md). `EventBus.cs` is adapted from
[GenericEventBus](https://github.com/PeturDarri/GenericEventBus) by Pétur Darri
Pétursson (MIT); see [Third-Party Notices.txt](Third-Party%20Notices.txt).
