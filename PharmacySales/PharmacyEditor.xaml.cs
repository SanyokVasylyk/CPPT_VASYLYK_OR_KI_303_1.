using System;
using System.Windows;

namespace PharmacySales
{
    public partial class PharmacyEditor : Window
    {
        public PharmacyEditor()
        {
            InitializeComponent();
            // Фокусуємося на першому полі при завантаженні вікна
            this.Loaded += (s, e) => NameBox.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            // 1. Валідація на порожні поля
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Будь ласка, введіть назву аптеки!", "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);
                NameBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(StreetBox.Text))
            {
                MessageBox.Show("Вкажіть вулицю, на якій розташована аптека!", "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);
                StreetBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(BuildingBox.Text))
            {
                MessageBox.Show("Вкажіть номер будинку!", "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);
                BuildingBox.Focus();
                return;
            }

            // 2. Отримуємо посилання на головне вікно
            var admin = this.Owner as AdminWindow;
            if (admin == null)
            {
                MessageBox.Show("Критична помилка: Головне вікно не знайдено.");
                return;
            }

            // 3. Формуємо запит (ADD_PHARMACY | Назва | Вулиця | Будинок)
            string request = $"ADD_PHARMACY|{NameBox.Text.Trim()}|{StreetBox.Text.Trim()}|{BuildingBox.Text.Trim()}";

            try
            {
                string response = admin.SendTcpRequest(request);

                if (response == "OK")
                {
                    MessageBox.Show("Аптеку успішно зареєстровано в системі!", "Успіх", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.DialogResult = true;
                }
                // ОБРОБКА ДУБЛІКАТА ТА ІНШИХ ПОМИЛОК СЕРВЕРА
                else if (response.StartsWith("ERROR|"))
                {
                    string errorMsg = response.Replace("ERROR|", "");

                    // Якщо сервер каже, що така аптека вже є
                    if (errorMsg.Contains("вже зареєстрована"))
                    {
                        MessageBox.Show(errorMsg, "Дублікат", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else
                    {
                        MessageBox.Show(errorMsg, "Помилка сервера", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                else
                {
                    MessageBox.Show("Невідома відповідь сервера: " + response, "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не вдалося зв'язатися з сервером: {ex.Message}", "Помилка мережі", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }
    }
}