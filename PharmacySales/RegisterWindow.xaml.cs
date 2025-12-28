using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace PharmacySales
{
    public partial class RegisterWindow : Window
    {
        public RegisterWindow()
        {
            InitializeComponent();
        }

        private string SendTcpRequest(string message)
        {
            try
            {
                // Використовуємо класичний using, оскільки у нас .NET Framework 4.7.2
                using (TcpClient client = new TcpClient("127.0.0.1", 8888))
                {
                    using (NetworkStream stream = client.GetStream())
                    {
                        byte[] data = Encoding.UTF8.GetBytes(message);
                        stream.Write(data, 0, data.Length);

                        byte[] buffer = new byte[8192];
                        int bytesRead = stream.Read(buffer, 0, buffer.Length);
                        return Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    }
                }
            }
            catch (Exception ex)
            {
                return "ERROR|" + ex.Message;
            }
        }

        private void SubmitButton_Click(object sender, RoutedEventArgs e)
        {
            var username = UsernameBox.Text;
            var password = PasswordBox.Password;
            var confirmPassword = ConfirmPasswordBox.Password;

            // Перевірки (ті самі, що ми робили)
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Заповніть усі поля!");
                return;
            }

            if (password != confirmPassword)
            {
                MessageBox.Show("Паролі не збігаються!");
                return;
            }

            // ВІДПРАВЛЯЄМО ЗАПИТ. 
            // Зверни увагу: останній параметр "User" вписаний вручну. 
            // Користувач ніяк не зможе змінити це через інтерфейс.
            string response = SendTcpRequest($"REGISTER|{username}|{password}|User");

            if (response == "OK")
            {
                MessageBox.Show("Реєстрація успішна! Тепер ви можете увійти як звичайний користувач.");
                this.DialogResult = true;
            }
            else
            {
                MessageBox.Show("Помилка: " + response);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }
    }
}
