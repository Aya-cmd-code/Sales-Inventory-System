using System;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class LoginForm : Form
    {
        private bool openingLandingPage;

        public LoginForm()
        {
            InitializeComponent();

            txtPassword.UseSystemPasswordChar = true;

            btnLogin.Click -= BtnLogin_Click;
            btnLogin.Click += BtnLogin_Click;
        }

        private void BtnLogin_Click(object sender, EventArgs e)
        {
            if (openingLandingPage)
                return;

            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show(
                    "Please enter your username and password.",
                    "Missing Information",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                return;
            }

            string role = null;
            bool authenticated = false;

            try
            {
                AuthService authService = new AuthService();

                authenticated = authService.Login(username, password, out role);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to reach the database. Make sure SQL Server is running and SalesInventoryDB exists.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );

                return;
            }

            if (!authenticated)
            {
                MessageBox.Show(
                    "Invalid username or password.",
                    "Login Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );

                txtPassword.Clear();
                txtPassword.Focus();
                return;
            }

            try
            {
                openingLandingPage = true;

                LandingPage landing = new LandingPage(role);

                landing.LogoutRequested += delegate
                {
                    landing.Close();
                };

                landing.FormClosed += delegate
                {
                    txtUsername.Clear();
                    txtPassword.Clear();

                    openingLandingPage = false;

                    if (!IsDisposed)
                    {
                        Show();
                        txtUsername.Focus();
                    }
                };

                Hide();
                landing.Show();
            }
            catch (Exception ex)
            {
                openingLandingPage = false;

                MessageBox.Show(
                    "Unable to open Landing Page.\n\n" + ex.Message,
                    "Login Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );

                Show();
            }
        }

        private void LoginForm_Load(object sender, EventArgs e)
        {
        }
    }
}

