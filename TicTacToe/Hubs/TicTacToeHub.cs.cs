using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using TicTacToe.Models;

namespace TicTacToe.Hubs
{
        public sealed class TicTacToeHub : Hub
        {
            private static readonly ConcurrentDictionary<string, TicTacToeRoom> Rooms = new(StringComparer.OrdinalIgnoreCase);
            private static readonly ConcurrentDictionary<string, string> ConnectionRooms = new();

            public async Task JoinRoom(string roomName, string playerName)
            {
                if (string.IsNullOrWhiteSpace(roomName) || string.IsNullOrWhiteSpace(playerName))
                {
                    await Clients.Caller.SendAsync("RoomError", "Room name and player name are required.");
                    return;
                }

                var room = Rooms.GetOrAdd(roomName.Trim(), key => new TicTacToeRoom(key));

                var isFull = false;
                string? assignedSymbol = null;
                lock (room.SyncRoot)
                {
                    if (!room.Players.ContainsKey(Context.ConnectionId) && room.Players.Count >= 2)
                    {
                        isFull = true;
                    }
                    else if (!room.Players.ContainsKey(Context.ConnectionId))
                    {
                        var symbol = room.Players.Values.All(player => player.Symbol != "X") ? "X" : "O";
                        assignedSymbol = symbol;
                        room.Players[Context.ConnectionId] = new TicTacToePlayer
                        {
                            ConnectionId = Context.ConnectionId,
                            Name = playerName.Trim(),
                            Symbol = symbol
                        };
                    }
                    else
                    {
                        assignedSymbol = room.Players[Context.ConnectionId].Symbol;
                    }
                }

                if (isFull)
                {
                    await Clients.Caller.SendAsync("RoomError", "That room is already full.");
                    return;
                }

                ConnectionRooms[Context.ConnectionId] = room.RoomName;
                await Groups.AddToGroupAsync(Context.ConnectionId, room.RoomName);
                await Clients.Caller.SendAsync("JoinedRoom", new { room = room.RoomName, symbol = assignedSymbol });
                await BroadcastRoomState(room);
            }

            public async Task MakeMove(string roomName, int index)
            {
                if (!Rooms.TryGetValue(roomName, out var room))
                {
                    return;
                }

                if (index is < 0 or > 8)
                {
                    return;
                }

                lock (room.SyncRoot)
                {
                    if (room.IsOver)
                    {
                        return;
                    }

                    if (!room.Players.TryGetValue(Context.ConnectionId, out var player))
                    {
                        return;
                    }

                    if (!string.Equals(player.Symbol, room.CurrentTurn, StringComparison.Ordinal))
                    {
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(room.Board[index]))
                    {
                        return;
                    }

                    room.Board[index] = player.Symbol;
                    var winner = GetWinner(room.Board);
                    if (winner != null)
                    {
                        room.IsOver = true;
                        room.Winner = winner == "Draw" ? "Draw" : winner;
                    }
                    else
                    {
                        room.CurrentTurn = room.CurrentTurn == "X" ? "O" : "X";
                    }
                }

                await BroadcastRoomState(room);
            }

            public async Task PlayAgain(string roomName)
            {
                if (!Rooms.TryGetValue(roomName, out var room))
                {
                    return;
                }

                lock (room.SyncRoot)
                {
                    Array.Fill(room.Board, string.Empty);
                    room.CurrentTurn = "X";
                    room.IsOver = false;
                    room.Winner = null;
                }

                await BroadcastRoomState(room);
            }

            public async Task LeaveRoom(string roomName)
            {
                await RemoveFromRoom(roomName, Context.ConnectionId);
            }

            public override async Task OnDisconnectedAsync(Exception? exception)
            {
                if (ConnectionRooms.TryRemove(Context.ConnectionId, out var roomName))
                {
                    await RemoveFromRoom(roomName, Context.ConnectionId);
                }

                await base.OnDisconnectedAsync(exception);
            }

            private async Task RemoveFromRoom(string roomName, string connectionId)
            {
                if (!Rooms.TryGetValue(roomName, out var room))
                {
                    return;
                }

                lock (room.SyncRoot)
                {
                    room.Players.TryRemove(connectionId, out _);
                    if (room.Players.IsEmpty)
                    {
                        Rooms.TryRemove(roomName, out _);
                    }
                }

                await Groups.RemoveFromGroupAsync(connectionId, roomName);

                if (Rooms.TryGetValue(roomName, out var updatedRoom))
                {
                    await BroadcastRoomState(updatedRoom);
                }
            }

            private Task BroadcastRoomState(TicTacToeRoom room)
            {
                var state = new
                {
                    room = room.RoomName,
                    board = room.Board,
                    currentTurn = room.CurrentTurn,
                    isOver = room.IsOver,
                    winner = room.Winner,
                    players = room.Players.Values
                        .Select(player => new { player.Name, player.Symbol })
                        .OrderBy(player => player.Symbol)
                        .ToList()
                };

                return Clients.Group(room.RoomName).SendAsync("RoomState", state);
            }

            private static string? GetWinner(string[] board)
            {
                int[][] lines =
                {
            new[] { 0, 1, 2 },
            new[] { 3, 4, 5 },
            new[] { 6, 7, 8 },
            new[] { 0, 3, 6 },
            new[] { 1, 4, 7 },
            new[] { 2, 5, 8 },
            new[] { 0, 4, 8 },
            new[] { 2, 4, 6 }
        };

                foreach (var line in lines)
                {
                    var a = board[line[0]];
                    var b = board[line[1]];
                    var c = board[line[2]];

                    if (!string.IsNullOrWhiteSpace(a) && a == b && b == c)
                    {
                        return a;
                    }
                }

                return board.All(cell => !string.IsNullOrWhiteSpace(cell)) ? "Draw" : null;
            }
        }
    }

