using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ChatProtocol;

namespace ChatClient
{
    public class ChatClient
    {
        private TcpClient _tcpClient;
        private StreamReader _reader;
        private StreamWriter _writer;
        private CancellationTokenSource _cts;

        public event Action<ChatMessage> MessageReceived;
        public event Action<string> ConnectionError;

        public async Task ConnectAsync(string server, int port, string nick)
        {
            try
            {
                _tcpClient = new TcpClient();
                await _tcpClient.ConnectAsync(server, port);
                var stream = _tcpClient.GetStream();
                _reader = new StreamReader(stream, Encoding.UTF8);
                _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                _cts = new CancellationTokenSource();
                _ = Task.Run(() => ReadLoopAsync(_cts.Token));

                await SendMessageAsync(new ChatMessage { Type = "join", Nick = nick });
            }
            catch (Exception ex) { ConnectionError?.Invoke($"Ошибка: {ex.Message}"); }
        }

        private async Task ReadLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    string line = await _reader.ReadLineAsync();
                    if (line == null) break;
                    MessageReceived?.Invoke(ChatMessage.FromJson(line));
                }
            }
            catch { if (!token.IsCancellationRequested) ConnectionError?.Invoke("Соединение потеряно."); }
        }

        public async Task SendMessageAsync(ChatMessage msg)
        {
            if (_writer != null) { try { await _writer.WriteLineAsync(msg.ToJson()); } catch { } }
        }

        public void Disconnect() { _cts?.Cancel(); _writer?.Close(); _reader?.Close(); _tcpClient?.Close(); }
    }
}
