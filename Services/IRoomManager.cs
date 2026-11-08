namespace clipy.Services;

public interface IRoomManager
{
    bool Exists(string roomCode);
    void Touch(string roomCode);
    bool CanSendMessage(string roomCode, TimeSpan throttle);
    IEnumerable<string> GetExpiredRooms(TimeSpan expiry);
    void Remove(string roomCode);
    int Join(string connectionId, string roomCode);
    (string? roomCode, int remainingConnections) Leave(string connectionId);
    string GetText(string roomCode);
    void SetText(string roomCode, string text);
    int GetConnectionCount(string roomCode);
}
