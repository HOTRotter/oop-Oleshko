using ChatProtocol;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ChatClient
{
    public partial class ChatForm : Form
    {
        private ChatClient _client;
        private string _myNick;
        private string _selectedTarget = null;

        public ChatForm(ChatClient client, string nick, string server, int port)
        {
            InitializeComponent();
            _client = client;
            _myNick = nick;
            lblStatus.Text = $"Подключено к {server}:{port}";

            _client.MessageReceived += OnMessage;
            _client.ConnectionError += OnError;
            this.FormClosing += ChatForm_FormClosing;
        }

        private void OnMessage(ChatMessage msg)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => Handle(msg))); } catch { }
        }

        private void OnError(string error)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    lblStatus.Text = "Отключено";
                    MessageBox.Show($"Ошибка: {error}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }));
            }
            catch { }
        }

        private void Handle(ChatMessage msg)
        {
            switch (msg.Type)
            {
                // НОВЫЙ БЛОК: Прием стартового пакета (история + онлайн)
                case "init_data":
                    lstOnline.Items.Clear();
                    if (msg.History != null)
                    {
                        foreach (var histMsg in msg.History)
                        {
                            // Отрисовываем историю серым цветом, чтобы отличать
                            Append(histMsg.Time, histMsg.Nick, histMsg.Text, false, Color.DimGray);
                        }
                    }

                    if (!string.IsNullOrEmpty(msg.Text))
                    {
                        foreach (var nick in msg.Text.Split(','))
                            if (!string.IsNullOrWhiteSpace(nick)) lstOnline.Items.Add(nick);
                    }
                    lblOnline.Text = $"Онлайн ({lstOnline.Items.Count})";
                    break;

                case "text":
                    Append(msg.Time, msg.Nick, msg.Text, false, Color.Black);
                    break;

                case "private":
                    if (msg.Nick == _myNick)
                        Append(msg.Time, $"вы → {msg.TargetNick}", msg.Text, true, Color.DarkRed);
                    else if (msg.TargetNick == _myNick)
                        Append(msg.Time, $"{msg.Nick} → вам", msg.Text, true, Color.DarkRed);
                    break;

                case "join":
                case "leave":
                    Append(msg.Time, "", msg.Text, false, Color.Gray);
                    break;

                case "online_list":
                    lstOnline.Items.Clear();
                    if (!string.IsNullOrEmpty(msg.Text))
                    {
                        foreach (var nick in msg.Text.Split(','))
                            if (!string.IsNullOrWhiteSpace(nick)) lstOnline.Items.Add(nick);
                    }
                    lblOnline.Text = $"Онлайн ({lstOnline.Items.Count})";
                    break;

                case "nick_taken":
                    MessageBox.Show(msg.Text, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.Close();
                    break;
            }
        }

        private void Append(string time, string nick, string text, bool isPrivate, Color color)
        {
            if (txtChat.IsDisposed) return;

            txtChat.SelectionStart = txtChat.TextLength;
            txtChat.SelectionLength = 0;
            txtChat.SelectionBackColor = isPrivate ? Color.LightYellow : Color.White;
            txtChat.SelectionColor = Color.Gray;
            txtChat.AppendText($"{time} ");

            if (!string.IsNullOrEmpty(nick))
            {
                txtChat.SelectionColor = Color.Blue;
                txtChat.AppendText(nick + ": ");
                txtChat.SelectionColor = color;
                txtChat.AppendText(text);
            }
            else
            {
                txtChat.SelectionColor = Color.Gray;
                txtChat.AppendText(text);
            }

            txtChat.SelectionBackColor = Color.White;
            txtChat.AppendText(Environment.NewLine);
            txtChat.ScrollToCaret();
        }

        private void btnSend_Click(object sender, EventArgs e) => Send();

        private void txtMessage_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Send(); }
        }

        private void lstOnline_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            string target = lstOnline.SelectedItem as string;
            if (target != null && target != _myNick)
            {
                _selectedTarget = target;
                txtMessage.Text = $"@{target} ";
                txtMessage.Focus();
                txtMessage.SelectionStart = txtMessage.Text.Length;
            }
        }

        private async void Send()
        {
            string text = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(text)) return;

            string target = _selectedTarget;

            // Если отправитель стер @ник, сбрасываем приватность
            if (target != null && !text.StartsWith($"@{target} "))
            {
                target = null;
                _selectedTarget = null;
            }

            var msg = new ChatMessage
            {
                Type = (target != null && target != _myNick) ? "private" : "text",
                Nick = _myNick,
                Text = text,
                Time = DateTime.Now.ToString("HH:mm"),
                TargetNick = target
            };

            await _client.SendMessageAsync(msg);
            txtMessage.Clear();
            _selectedTarget = null; // Сброс после отправки
        }

        private void ChatForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            var leaveMsg = new ChatMessage { Type = "leave", Nick = _myNick };
            _ = _client.SendMessageAsync(leaveMsg).ContinueWith(_ => _client.Disconnect());
        }
    }
}
