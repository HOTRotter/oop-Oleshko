using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;
using ChatProtocol;

namespace ChatServer
{
    public class ChatServer
    {
        private TcpListener _listener;
        private readonly ConcurrentDictionary<string, ClientHandler> _clients = new();

        private readonly string _historyFilePath = "history.json";
        private readonly List<ChatMessage> _history = new();
        private const int _maxHistoryCount = 20;

        public async Task StartAsync(int port)
        {
            LoadHistory();
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            Console.WriteLine($"Сервер запущен на порту {port}...");

            try
            {
                while (true)
                {
                    var tcpClient = await _listener.AcceptTcpClientAsync();
                    var handler = new ClientHandler(tcpClient, this);
                    _ = Task.Run(() => handler.StartAsync());
                }
            }
            catch (Exception ex) { Console.WriteLine($"Ошибка сервера: {ex.Message}"); }
        }

        public async Task HandleMessageAsync(ChatMessage msg, ClientHandler sender)
        {
            if (msg.Type == "join")
            {
                if (_clients.ContainsKey(msg.Nick))
                {
                    await sender.SendMessageAsync(new ChatMessage { Type = "nick_taken", Text = "Этот ник уже занят" });
                    sender.Close();
                    return;
                }

                sender.Nick = msg.Nick;
                _clients.TryAdd(sender.Nick, sender);

                // 1. Формируем ОДИН пакет для нового клиента: история + текущий онлайн
                var initMsg = new ChatMessage
                {
                    Type = "init_data",
                    History = new List<ChatMessage>(_history),
                    Text = string.Join(",", _clients.Keys) // Список онлайна в тексте
                };
                await sender.SendMessageAsync(initMsg);

                // 2. Рассылаем всем (включая нового) уведомление о входе
                var joinMsg = new ChatMessage
                {
                    Type = "join",
                    Nick = sender.Nick,
                    Text = $"{sender.Nick} вошёл в чат",
                    Time = DateTime.Now.ToString("HH:mm")
                };
                await BroadcastAsync(joinMsg);

                // 3. Рассылаем всем актуальный список онлайна
                await BroadcastOnlineListAsync();
            }
            else if (msg.Type == "text" || msg.Type == "private")
            {
                if (string.IsNullOrEmpty(sender.Nick)) return;
                msg.Time = DateTime.Now.ToString("HH:mm");

                if (msg.Type == "text")
                {
                    await BroadcastAsync(msg);
                }
                else
                {
                    if (_clients.TryGetValue(msg.TargetNick, out var target))
                        await target.SendMessageAsync(msg);
                    await sender.SendMessageAsync(msg); // Копия отправителю
                }
            }
        }

        public void RemoveClient(ClientHandler client)
        {
            if (!string.IsNullOrEmpty(client.Nick) && _clients.TryRemove(client.Nick, out _))
            {
                var leaveMsg = new ChatMessage
                {
                    Type = "leave",
                    Nick = client.Nick,
                    Text = $"{client.Nick} покинул чат",
                    Time = DateTime.Now.ToString("HH:mm")
                };

                _ = Task.Run(async () =>
                {
                    await BroadcastAsync(leaveMsg);
                    await BroadcastOnlineListAsync();
                });
            }
            client.Close();
        }

        private async Task BroadcastAsync(ChatMessage msg)
        {
            if (msg.Type == "text") SaveToHistory(msg);

            foreach (var client in _clients.Values)
            {
                await client.SendMessageAsync(msg);
            }
        }

        private async Task BroadcastOnlineListAsync()
        {
            var listMsg = new ChatMessage
            {
                Type = "online_list",
                Text = string.Join(",", _clients.Keys)
            };

            foreach (var client in _clients.Values)
            {
                await client.SendMessageAsync(listMsg);
            }
        }

        private void LoadHistory()
        {
            if (!File.Exists(_historyFilePath)) return;
            try
            {
                var json = File.ReadAllText(_historyFilePath);
                var loaded = JsonSerializer.Deserialize<List<ChatMessage>>(json);
                if (loaded != null) _history.AddRange(loaded);
            }
            catch { _history.Clear(); }
        }

        private void SaveToHistory(ChatMessage msg)
        {
            _history.Add(msg);
            if (_history.Count > _maxHistoryCount) _history.RemoveAt(0);

            try
            {
                File.WriteAllText(_historyFilePath, JsonSerializer.Serialize(_history, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
