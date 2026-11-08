using System.Collections.Concurrent;

namespace clipy.Services;

public class RoomManager : IRoomManager
{
    private readonly ConcurrentDictionary<string, RoomState> _rooms = new();
    private readonly ConcurrentDictionary<string, string> _connectionRoom = new();

    public bool Exists(string roomCode)
        => _rooms.ContainsKey(roomCode);

    public int Join(string connectionId, string roomCode)
    {
        _connectionRoom[connectionId] = roomCode;
        var room = _rooms.GetOrAdd(roomCode, _ => new RoomState());
        var count = Interlocked.Increment(ref room.ConnectionCount);
        Touch(roomCode);
        return count;
    }

    public (string? roomCode, int remainingConnections) Leave(string connectionId)
    {
        if (_connectionRoom.TryRemove(connectionId, out var roomCode))
        {
            if (_rooms.TryGetValue(roomCode, out var room))
            {
                var remaining = Interlocked.Decrement(ref room.ConnectionCount);
                if (remaining <= 0)
                {
                    _rooms.TryRemove(roomCode, out _);
                    return (roomCode, 0);
                }
                return (roomCode, remaining);
            }
            return (roomCode, 0);
        }
        return (null, 0);
    }

    public void Touch(string roomCode)
    {
        _rooms.AddOrUpdate(
            roomCode,
            _ => new RoomState(),
            (_, room) =>
            {
                room.LastActivityUtc = DateTime.UtcNow;
                return room;
            });
    }

    public bool CanSendMessage(string roomCode, TimeSpan throttle)
    {
        var now = DateTime.UtcNow;

        var room = _rooms.GetOrAdd(roomCode, _ => new RoomState());

        lock (room) // per-room lock (cheap & safe)
        {
            if (now - room.LastMessageUtc < throttle)
                return false;

            room.LastMessageUtc = now;
            room.LastActivityUtc = now;
            return true;
        }
    }

    public string GetText(string roomCode)
    {
        return _rooms.TryGetValue(roomCode, out var room) ? room.CurrentText : string.Empty;
    }

    public void SetText(string roomCode, string text)
    {
        var room = _rooms.GetOrAdd(roomCode, _ => new RoomState());
        room.CurrentText = text;
        Touch(roomCode);
    }

    public int GetConnectionCount(string roomCode)
    {
        return _rooms.TryGetValue(roomCode, out var room) ? room.ConnectionCount : 0;
    }

    public IEnumerable<string> GetExpiredRooms(TimeSpan expiry)
    {
        var cutoff = DateTime.UtcNow;
        return _rooms
            .Where(r => cutoff - r.Value.LastActivityUtc > expiry)
            .Select(r => r.Key)
            .ToList();
    }

    public void Remove(string roomCode)
    {
        _rooms.TryRemove(roomCode, out _);
    }
}
