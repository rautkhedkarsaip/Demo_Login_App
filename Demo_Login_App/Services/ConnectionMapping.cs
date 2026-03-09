using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Demo_Login_App.Services
{
    // Simple mapping from a key (user id) to connection ids for SignalR notifications.
    public class ConnectionMapping<T>
    {
        private readonly ConcurrentDictionary<T, HashSet<string>> _map = new();

        public void Add(T key, string connectionId)
        {
            var set = _map.GetOrAdd(key, _ => new HashSet<string>());
            lock (set)
            {
                set.Add(connectionId);
            }
        }

        public void Remove(T key, string connectionId)
        {
            if (_map.TryGetValue(key, out var set))
            {
                lock (set)
                {
                    set.Remove(connectionId);
                    if (set.Count == 0)
                        _map.TryRemove(key, out _);
                }
            }
        }

        public IReadOnlyCollection<string> GetConnections(T key)
        {
            if (_map.TryGetValue(key, out var set))
            {
                lock (set)
                {
                    return set.ToArray();
                }
            }
            return Array.Empty<string>();
        }
    }
}
