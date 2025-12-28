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
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private string SendTcpRequest(string message)
        {
            try
            {
  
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
        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var username = UsernameBox.Text;
            var password = PasswordBox.Password;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Будь ласка, введіть логін та пароль.");
                return;
            }

           
            string response = SendTcpRequest($"LOGIN|{username}|{password}");

            if (response.StartsWith("OK"))
            {
                string role = response.Split('|')[1];

                if (role == "Admin")
                {
                    AdminWindow adminWin = new AdminWindow();
                    adminWin.Show();
                }
                else
                {
                    MainWindow mainWin = new MainWindow();
                    mainWin.Show();
                }
                this.Close(); 
            }
            else
            {
                MessageBox.Show("Невірний логін або пароль!", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RegisterButton_Click(object sender, RoutedEventArgs e)
        {
            
            RegisterWindow regWindow = new RegisterWindow();

          
            regWindow.Owner = this;

           
            regWindow.ShowDialog();
        }
    }
}
