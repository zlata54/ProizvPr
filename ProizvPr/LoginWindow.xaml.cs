using System;
using System.Linq;
using System.Windows;

namespace ProizvPr
{
    public partial class LoginWindow : Window
    {
        private readonly AppDbContext _db;

        public LoginWindow()
        {
            InitializeComponent();
            _db = new AppDbContext();
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string phone = txtPhone.Text.Trim();
            string password = txtPassword.Password;

            if (string.IsNullOrEmpty(phone) || string.IsNullOrEmpty(password))
            {
                txtError.Text = "Введите телефон и пароль!";
                return;
            }

            try
            {
                var user = _db.Users.FirstOrDefault(u => u.Phone == phone && u.Password == password);
                if (user == null)
                {
                    txtError.Text = "Неверный телефон или пароль!";
                    return;
                }

                var mainWindow = new MainWindow(user);
                mainWindow.Show();
                this.Close();
            }
            catch (Exception ex)
            {
                txtError.Text = $"Ошибка: {ex.Message}";
            }
        }
    }
}