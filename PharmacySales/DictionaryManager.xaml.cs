using System;
using System.Linq;
using System.Windows;

namespace PharmacySales
{
    public partial class DictionaryManager : Window
    {
        private string _type; 
        private AdminWindow _admin;

       
        public event Action DataChanged;

        public DictionaryManager(string type)
        {
            InitializeComponent();
            _type = type;
            HeaderTitle.Text = type == "CATS" ? "Категорії:" : "Виробники:";
            this.Loaded += (s, e) => {
                _admin = (AdminWindow)Owner;
                LoadItems();
                NewItemBox.Focus();
            };
        }

        private void LoadItems()
        {
            try
            {
                string cmd = _type == "CATS" ? "GET_CATS" : "GET_MANS";
                string response = _admin.SendTcpRequest(cmd);

                ItemsList.ItemsSource = null;

                if (response.Contains("|"))
                {
                    var items = response.Split('|')[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    ItemsList.ItemsSource = items;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка оновлення списку: " + ex.Message);
            }
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NewItemBox.Text))
            {
                string typeName = _type == "CATS" ? "категорію" : "виробника";
                MessageBox.Show($"Будь ласка, введіть назву для нового {typeName}!", "Помилка вводу", MessageBoxButton.OK, MessageBoxImage.Warning);
                NewItemBox.Focus();
                return;
            }

            string cmd = _type == "CATS" ? "ADD_CAT" : "ADD_MAN";
            string res = _admin.SendTcpRequest($"{cmd}|{NewItemBox.Text.Trim()}");

            if (res == "OK")
            {
                NewItemBox.Clear();
                LoadItems();

               
                DataChanged?.Invoke();
            }
            else
            {
                MessageBox.Show("Сервер повернув помилку: " + res, "Помилка сервера", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (ItemsList.SelectedItem == null)
            {
                string typeName = _type == "CATS" ? "категорію" : "виробника";
                MessageBox.Show($"Виберіть {typeName} зі списку, яку потрібно видалити!", "Нічого не вибрано", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string selectedValue = ItemsList.SelectedItem.ToString();

      
            string warningMsg = $"УВАГА! Видалення '{selectedValue}' призведе до ПОВНОГО ВИДАЛЕННЯ ВСІХ ЛІКІВ, які пов'язані з цим значенням у всій мережі.\n\nВи впевнені, що хочете продовжити?";

            var confirm = MessageBox.Show(warningMsg, "ПОПЕРЕДЖЕННЯ: Каскадне видалення", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            string cmd = _type == "CATS" ? "DELETE_CAT" : "DELETE_MAN";
            string res = _admin.SendTcpRequest($"{cmd}|{selectedValue}");

            if (res == "OK")
            {
                LoadItems();

         
                DataChanged?.Invoke();

                MessageBox.Show($"Елемент '{selectedValue}' та всі пов'язані з ним товари успішно видалені з бази даних.", "Успіх", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Помилка при спробі видалення: " + res, "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e) => Close();
    }
}