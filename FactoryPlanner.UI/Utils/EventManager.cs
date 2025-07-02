using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Utils;

public class EventManager<T> {
    private readonly List<Action<T>> _subscribers = [];

    public void Add(Action<T> action) {
        _subscribers.Add(action);
    }

    public void Remove(Action<T> action) {
        _subscribers.Remove(action);
    }

    public void Fire(T args) {
        foreach (var subscriber in _subscribers) {
            try {
                subscriber(args);
            }
            catch (Exception e) {
                Console.WriteLine($"Failed to fire event: {e.Message}");
            }
        }
    }
}