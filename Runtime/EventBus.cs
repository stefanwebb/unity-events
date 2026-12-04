// Copyright (c) 2025–2026 Stefan Webb
// Licensed under the MIT License. See LICENSE.md in the package root.
//
// Global, allocation-free publish/subscribe bus. Any script raises an IEvent
// struct; every subscriber to that struct type receives it, in subscription order.
// Events raised from inside a handler are queued and delivered once the current
// event has reached all its subscribers, so delivery is always one event at a time.
// Adapted from GenericEventBus (c) 2021 Pétur Darri Pétursson, MIT License;
// see "Third-Party Notices.txt" in the package root.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StefanWebb.Events {

public interface IEvent {}

public static class EventBus
{
    /// <summary>
    /// Signature for event handlers. The event is passed by reference to avoid copying;
    /// if a handler modifies it, handlers that run after it see the change.
    /// </summary>
    public delegate void EventHandler<TEvent>(ref TEvent eventData) where TEvent : IEvent;

    // True while an event is being delivered to its subscribers.
    private static bool _dispatching;

    // Events raised while another event was being delivered, oldest first.
    private static readonly Queue<QueuedEvent> _queue = new Queue<QueuedEvent>(32);

    // Every event type the bus has seen, so Init() and debugging tools can reach them all
    // (static generic classes can't otherwise be enumerated).
    private static readonly List<ListenerList> _lists = new List<ListenerList>();

    // Static state starts out valid, so the bus works in Edit mode and Play mode without
    // any setup. With domain reload disabled ("Enter Play Mode Options"), statics survive
    // between play sessions, so wipe them when Play mode starts. SubsystemRegistration
    // runs before any scene loads, i.e. before any Awake/OnEnable subscribes.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        foreach (var list in _lists) list.Clear();
        _queue.Clear();
        _dispatching = false;
    }

    // ---- Public API ----------------------------------------------------------------------

    /// <summary>Is an event currently being delivered to its subscribers?</summary>
    public static bool IsEventBeingRaised => _dispatching;

    /// <summary>
    /// Delivers the event to every subscriber of <typeparamref name="TEvent"/>, in the order
    /// they subscribed. If called from inside a handler, the event is queued and delivered
    /// after the current event (and anything queued before it) has been delivered.
    /// The caller's copy of the event is never modified.
    /// </summary>
    public static void Raise<TEvent>(in TEvent @event) where TEvent : IEvent
    {
        if (_dispatching)
        {
            QueuedEvent<TEvent>.Enqueue(in @event);
            return;
        }

        var copy = @event;
        Dispatch(ref copy);

        // Loop rather than recurse, so a long queue can't overflow the stack.
        while (_queue.Count > 0) _queue.Dequeue().Dispatch();
    }

    /// <summary>
    /// Subscribes a handler to an event type. Unsubscribe in OnDisable/OnDestroy, either by
    /// disposing the returned subscription or by calling <see cref="UnsubscribeFrom{TEvent}"/>.
    /// </summary>
    /// <returns>A subscription; disposing it removes exactly this subscription.</returns>
    public static IDisposable SubscribeTo<TEvent>(EventHandler<TEvent> handler) where TEvent : IEvent
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));

        var subscription = new Subscription<TEvent>(handler);
        ListenerList<TEvent>.Instance.Entries.Add(subscription);
        return subscription;
    }

    /// <summary>Removes every subscription of this handler to <typeparamref name="TEvent"/>.</summary>
    public static void UnsubscribeFrom<TEvent>(EventHandler<TEvent> handler) where TEvent : IEvent
    {
        if (handler == null) return;

        var list = ListenerList<TEvent>.Instance;
        for (var i = list.Entries.Count - 1; i >= 0; i--)
        {
            if (list.Entries[i].Handler.Equals(handler)) list.RemoveAt(i);
        }
    }

    /// <summary>Removes every subscriber of the given event type.</summary>
    /// <exception cref="InvalidOperationException">Thrown if an event is currently being raised.</exception>
    public static void ClearListeners<TEvent>() where TEvent : IEvent
    {
        if (_dispatching)
            throw new InvalidOperationException("Not allowed to clear listeners while an event is being raised.");

        ListenerList<TEvent>.Instance.Clear();
    }

    // ---- Debugging ------------------------------------------------------------------------

    /// <summary>A snapshot of one event type's subscribers, for debugging tools.</summary>
    public readonly struct EventTypeInfo
    {
        public readonly Type EventType;

        /// <summary>Times this event type has been delivered since the bus was last reset.</summary>
        public readonly int RaiseCount;

        /// <summary>Subscribed handlers, in delivery order.</summary>
        public readonly Delegate[] Handlers;

        public EventTypeInfo(Type eventType, int raiseCount, Delegate[] handlers)
        {
            EventType = eventType;
            RaiseCount = raiseCount;
            Handlers = handlers;
        }
    }

    /// <summary>
    /// Fills <paramref name="results"/> with every event type the bus has seen and its
    /// current subscribers. Allocates; intended for debugging tools, not per-frame use.
    /// </summary>
    public static void GetDebugInfo(List<EventTypeInfo> results)
    {
        if (results == null) throw new ArgumentNullException(nameof(results));

        results.Clear();
        foreach (var list in _lists) results.Add(list.Snapshot());
    }

    // ---- Internals -----------------------------------------------------------------------

    private static void Dispatch<TEvent>(ref TEvent @event) where TEvent : IEvent
    {
        var list = ListenerList<TEvent>.Instance;
        var entries = list.Entries;

        list.RaiseCount++;
        _dispatching = true;

        // list.Cursor is the index of the next subscriber to call. Removing a subscriber
        // during delivery shifts it, so nobody is skipped or called twice. Subscribers
        // added during delivery go on the end and receive this event too.
        list.Cursor = 0;
        try
        {
            int index;
            while ((index = list.Cursor) < entries.Count)
            {
                list.Cursor = index + 1;

                try
                {
                    entries[index].Handler(ref @event);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
        finally
        {
            list.Cursor = -1;
            _dispatching = false;
        }
    }

    private abstract class ListenerList
    {
        public int RaiseCount;
        public abstract void Clear();
        public abstract EventTypeInfo Snapshot();
    }

    // One instance per event type. C# creates a separate static Instance for every TEvent,
    // so finding the subscribers for an event type is a static field access: no
    // Dictionary<Type, ...>, casts or boxing.
    private sealed class ListenerList<TEvent> : ListenerList where TEvent : IEvent
    {
        public static readonly ListenerList<TEvent> Instance = new ListenerList<TEvent>();

        public readonly List<Subscription<TEvent>> Entries = new List<Subscription<TEvent>>();
        public int Cursor = -1;

        private ListenerList()
        {
            _lists.Add(this);
        }

        public void RemoveAt(int i)
        {
            Entries[i].Active = false;
            Entries.RemoveAt(i);

            // Only a cursor past the removed entry moves back. A cursor sitting exactly at i
            // already points at the entry that slid into slot i, the correct next subscriber.
            if (Cursor > i) Cursor--;
        }

        public override void Clear()
        {
            foreach (var entry in Entries) entry.Active = false;
            Entries.Clear();
            Cursor = -1;
            RaiseCount = 0;
            QueuedEvent<TEvent>.ClearPool();
        }

        public override EventTypeInfo Snapshot()
        {
            var handlers = new Delegate[Entries.Count];
            for (var i = 0; i < handlers.Length; i++) handlers[i] = Entries[i].Handler;
            return new EventTypeInfo(typeof(TEvent), RaiseCount, handlers);
        }
    }

    // One subscription. Returned from SubscribeTo so the caller can dispose it.
    private sealed class Subscription<TEvent> : IDisposable where TEvent : IEvent
    {
        public readonly EventHandler<TEvent> Handler;
        public bool Active = true;

        public Subscription(EventHandler<TEvent> handler)
        {
            Handler = handler;
        }

        public void Dispose()
        {
            if (!Active) return;

            var list = ListenerList<TEvent>.Instance;
            var i = list.Entries.IndexOf(this);
            if (i >= 0) list.RemoveAt(i);
        }
    }

    private abstract class QueuedEvent
    {
        public abstract void Dispatch();
    }

    // Holds a copy of a queued event. Instances are pooled so queuing doesn't allocate.
    private sealed class QueuedEvent<TEvent> : QueuedEvent where TEvent : IEvent
    {
        private static readonly Stack<QueuedEvent<TEvent>> Pool = new Stack<QueuedEvent<TEvent>>();

        private TEvent _data;

        public static void Enqueue(in TEvent @event)
        {
            var queued = Pool.Count > 0 ? Pool.Pop() : new QueuedEvent<TEvent>();
            queued._data = @event;
            _queue.Enqueue(queued);
        }

        public static void ClearPool() => Pool.Clear();

        public override void Dispatch()
        {
            var data = _data;
            _data = default;
            Pool.Push(this);
            EventBus.Dispatch(ref data);
        }
    }
}

}
