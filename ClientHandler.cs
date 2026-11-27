using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using ChatProtocol;

namespace ChatServer
{
    public class ClientHandler
    {
        private readonly TcpClient _tcpClient;
        private readonly ChatServer _server;
        private StreamReader _reader;
        private StreamWriter _writer;

        public string Nick { get; set; }

        public ClientHandler(TcpClient tcpClient, ChatServer server)
        {
            _tcpClient = tcpClient;
            _server = server;
        }

        public async Task StartAsync()
        {
            try
            {
                var stream = _tcpClient.GetStream();
                _reader = new StreamReader(stream, Encoding.UTF8);
                _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                while (true)
                {
                    string line = await _reader.ReadLineAsync();
                    if (line == null) break;
                    var msg = ChatMessage.FromJson(line);
                    await _server.HandleMessageAsync(msg, this);
                }
            }
            catch { }
            finally { _server.RemoveClient(this); }
        }

        public async Task SendMessageAsync(ChatMessage msg)
        {
            if (_writer != null) { try { await _writer.WriteLineAsync(msg.ToJson()); } catch { } }
        }

        public void Close() { _reader?.Close(); _writer?.Close(); _tcpClient?.Close(); }
    }
}
