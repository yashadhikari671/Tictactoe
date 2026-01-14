using System.Collections.Concurrent;

namespace TicTacToe.Models
{
    public class TicTacToeRoom
    {
        public TicTacToeRoom(string roomName)
        {
            RoomName = roomName;
        }

        public string RoomName { get; }

        public string[] Board { get; } = new string[9];

        public string CurrentTurn { get; set; } = "X";

        public bool IsOver { get; set; }

        public string? Winner { get; set; }

        public ConcurrentDictionary<string, TicTacToePlayer> Players { get; } = new();

        public object SyncRoot { get; } = new();
    }
    public sealed class TicTacToePlayer
    {
        public required string ConnectionId { get; init; }

        public required string Name { get; init; }

        public required string Symbol { get; init; }
    }
}
