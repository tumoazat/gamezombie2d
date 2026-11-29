using System;
using System.Collections.Generic;

namespace GameZombie.Domain.Events
{
    public interface IEventBus
    {
        void Publish<TEvent>(TEvent gameEvent);
        IDisposable Subscribe<TEvent>(Action<TEvent> handler);
    }

    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public void Publish<TEvent>(TEvent gameEvent)
        {
            Type eventType = typeof(TEvent);
            if (!_handlers.TryGetValue(eventType, out List<Delegate> handlerList) || handlerList.Count == 0)
            {
                return;
            }

            // Snapshot the handlers to allow unsubscribe during dispatch without modifying the iterating collection
            Delegate[] snapshot = handlerList.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                ((Action<TEvent>)snapshot[i]).Invoke(gameEvent);
            }
        }

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            Type eventType = typeof(TEvent);
            if (!_handlers.TryGetValue(eventType, out List<Delegate> handlerList))
            {
                handlerList = new List<Delegate>();
                _handlers.Add(eventType, handlerList);
            }

            handlerList.Add(handler);
            return new Subscription(() => Unsubscribe(eventType, handler));
        }

        private void Unsubscribe(Type eventType, Delegate handler)
        {
            if (_handlers.TryGetValue(eventType, out List<Delegate> handlerList))
            {
                handlerList.Remove(handler);
                if (handlerList.Count == 0)
                {
                    _handlers.Remove(eventType);
                }
            }
        }

        public void Clear()
        {
            _handlers.Clear();
        }

        private sealed class Subscription : IDisposable
        {
            private Action _unsubscribeAction;

            public Subscription(Action unsubscribeAction)
            {
                _unsubscribeAction = unsubscribeAction;
            }

            public void Dispose()
            {
                Action action = System.Threading.Interlocked.Exchange(ref _unsubscribeAction, null);
                action?.Invoke();
            }
        }
    }
}
