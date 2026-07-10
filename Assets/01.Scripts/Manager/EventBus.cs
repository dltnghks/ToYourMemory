using System;
using System.Collections.Generic;

public static class EventBus
{
    private static readonly Dictionary<Type, Delegate> Subscribers = new Dictionary<Type, Delegate>();

    public static void Subscribe<TEvent>(Action<TEvent> handler)
    {
        if (handler == null)
        {
            return;
        }

        Type eventType = typeof(TEvent);
        if (Subscribers.TryGetValue(eventType, out Delegate existing))
        {
            Subscribers[eventType] = Delegate.Combine(existing, handler);
            return;
        }

        Subscribers.Add(eventType, handler);
    }

    public static void Unsubscribe<TEvent>(Action<TEvent> handler)
    {
        if (handler == null)
        {
            return;
        }

        Type eventType = typeof(TEvent);
        if (!Subscribers.TryGetValue(eventType, out Delegate existing))
        {
            return;
        }

        Delegate next = Delegate.Remove(existing, handler);
        if (next == null)
        {
            Subscribers.Remove(eventType);
            return;
        }

        Subscribers[eventType] = next;
    }

    public static void Publish<TEvent>(TEvent eventData)
    {
        Type eventType = typeof(TEvent);
        if (Subscribers.TryGetValue(eventType, out Delegate existing))
        {
            ((Action<TEvent>)existing)?.Invoke(eventData);
        }
    }

    public static void Clear()
    {
        Subscribers.Clear();
    }
}

