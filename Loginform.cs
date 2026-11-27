using System;
using System.Windows.Forms;

namespace ChatClient
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string server = txtServer.Text.Trim();
            string nick = txtNick.Text.Trim();

            if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(nick))
            {
                MessageBox.Show("Заполните адрес сервера и ник.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!int.TryParse(txtPort.Text.Trim(), out int port) || port <= 0 || port > 65535)
            {
                MessageBox.Show("Введите корректный порт.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnLogin.Enabled = false;
            txtServer.Enabled = false;
            txtPort.Enabled = false;
            txtNick.Enabled = false;
            lblStatus.Text = "Подключение...";

            var client = new ChatClient();

            client.ConnectionError += (errorMsg) =>
            {
                if (this.IsDisposed) return;
                this.Invoke(new Action(() =>
                {
                    MessageBox.Show(errorMsg, "Ошибка подключения", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    lblStatus.Text = "Ожидание подключения";
                    btnLogin.Enabled = true;
                    txtServer.Enabled = true;
                    txtPort.Enabled = true;
                    txtNick.Enabled = true;
                }));
            };

            try
            {
                await client.ConnectAsync(server, port, nick);
                var chatForm = new ChatForm(client, nick, server, port);

                this.Hide();
                chatForm.ShowDialog();

                this.Show();
                lblStatus.Text = "Ожидание подключения";
                btnLogin.Enabled = true;
                txtServer.Enabled = true;
                txtPort.Enabled = true;
                txtNick.Enabled = true;
                txtNick.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                lblStatus.Text = "Ожидание подключения";
                btnLogin.Enabled = true;
                txtServer.Enabled = true;
                txtPort.Enabled = true;
                txtNick.Enabled = true;
            }
        }

        private void txtNick_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnLogin.PerformClick();
            }
        }

        private void LoginForm_Load(object sender, EventArgs e)
        {

        }
    }
}
