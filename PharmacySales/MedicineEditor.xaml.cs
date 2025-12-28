using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Linq;

namespace PharmacySales
{
    public partial class MedicineEditor : Window
    {
        private Medicine _existingMedicine;

        public MedicineEditor(Medicine medicine)
        {
            InitializeComponent();
            _existingMedicine = medicine;

            // Валідація введення
            QtyBox.PreviewTextInput += QtyBox_PreviewTextInput;
            PriceBox.PreviewTextInput += PriceBox_PreviewTextInput;

            this.Loaded += (s, e) => {
                LoadInitialData();
                if (_existingMedicine == null) NameBox.Focus();
                else PriceBox.Focus();
            };
        }

        private void PharmacyCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (PharmacyCombo.SelectedItem == null || _existingMedicine == null) return;

            var admin = (AdminWindow)Owner;
            string selectedPhar = PharmacyCombo.SelectedItem.ToString();
            string medName = NameBox.Text.Trim();

            try
            {
                // Запитуємо у сервера дані про цей товар в конкретній аптеці
                // Ми використаємо вже існуючу команду GET_ITEM_AVAILABILITY
                string response = admin.SendTcpRequest($"GET_ITEM_AVAILABILITY|{medName}");

                if (response.StartsWith("AVAILABILITY_DATA"))
                {
                    var parts = response.Split('|').Skip(1);
                    bool found = false;

                    foreach (var part in parts)
                    {
                        var data = part.Split(';'); // Аптека;Ціна;Кількість
                        if (data[0].Trim() == selectedPhar.Trim())
                        {
                            QtyBox.Text = data[2]; // Оновлюємо кількість у полі
                            PriceBox.Text = data[1].Replace(',', '.'); // Оновлюємо ціну
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        // Якщо товару в цій аптеці немає, ставимо 0
                        QtyBox.Text = "0";
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Помилка при оновленні залишків: " + ex.Message);
            }
        }

        private void LoadInitialData()
        {
            try
            {
                var admin = (AdminWindow)Owner;
                if (admin == null) return;

                // 1. Категорії
                string resCat = admin.SendTcpRequest("GET_CATS");
                if (resCat.StartsWith("CATS|"))
                    CatCombo.ItemsSource = resCat.Split('|')[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

                // 2. Виробники
                string resMan = admin.SendTcpRequest("GET_MANS");
                if (resMan.StartsWith("MANS|"))
                    ManCombo.ItemsSource = resMan.Split('|')[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

                // 3. Аптеки
                string resPhar = admin.SendTcpRequest("GET_PHARMACIES");
                if (resPhar.StartsWith("PHARMACIES_DATA"))
                {
                    // Отримуємо лише назви аптек
                    var pharmacies = resPhar.Split('|').Skip(1)
                                         .Select(p => p.Split(';')[1]).ToList();
                    PharmacyCombo.ItemsSource = pharmacies;
                }

                // 4. ЗАПОВНЕННЯ ПРИ РЕДАГУВАННІ
                if (_existingMedicine != null)
                {
                    Title = "Редагування: " + _existingMedicine.Name;
                    NameBox.Text = _existingMedicine.Name;

                    PriceBox.Text = _existingMedicine.Price.ToString(CultureInfo.InvariantCulture);
                    QtyBox.Text = _existingMedicine.Quantity.ToString();
                    CatCombo.SelectedItem = _existingMedicine.Category;
                    ManCombo.SelectedItem = _existingMedicine.Manufacturer;

                    // ДОЗВОЛЯЄМО вибір аптеки для редагування конкретного запису
                    PharmacyCombo.IsEnabled = true;

                    if (_existingMedicine.PharmacyName != "Мережа")
                    {
                        // Очищуємо назву (якщо там є адреса в дужках)
                        string cleanName = _existingMedicine.PharmacyName.Split('(')[0].Trim();
                        PharmacyCombo.SelectedItem = cleanName;
                    }
                    else
                    {
                        Title += " [Виберіть аптеку для змін]";
                    }

                    SaveBtn.Content = "Оновити дані";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка завантаження даних: " + ex.Message);
            }
            PharmacyCombo.SelectionChanged += PharmacyCombo_SelectionChanged;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var admin = (AdminWindow)Owner;
            if (admin == null) return;

            // Валідація: Тепер аптека ОБОВ'ЯЗКОВА при збереженні/редагуванні
            if (string.IsNullOrWhiteSpace(NameBox.Text) || CatCombo.SelectedItem == null ||
                ManCombo.SelectedItem == null || PharmacyCombo.SelectedItem == null)
            {
                MessageBox.Show("Будь ласка, заповніть всі поля, включаючи Аптеку!");
                return;
            }

            // Підготовка даних
            string priceNorm = PriceBox.Text.Replace(',', '.');
            string currentName = NameBox.Text.Trim();
            string category = CatCombo.SelectedItem.ToString();
            string manufacturer = ManCombo.SelectedItem.ToString();
            string selectedPharmacy = PharmacyCombo.SelectedItem.ToString();

            try
            {
                string response;

                if (_existingMedicine == null)
                {
                    // ДОДАВАННЯ
                    string req = $"ADD_MEDICINE|{currentName}|{priceNorm}|{QtyBox.Text}|{category}|{manufacturer}|{selectedPharmacy}";
                    response = admin.SendTcpRequest(req);
                }
                else
                {
                    // РЕДАГУВАННЯ (З можливістю вибору аптеки)
                    string oldName = _existingMedicine.Name;
                    // Сервер отримає обрану в комбобоксі аптеку і оновить товар саме там
                    string req = $"EDIT_MEDICINE|{oldName}|{currentName}|{priceNorm}|{QtyBox.Text}|{category}|{manufacturer}|{selectedPharmacy}";
                    response = admin.SendTcpRequest(req);
                }

                if (response == "OK")
                {
                    DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("Сервер повернув помилку: " + response);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка зв'язку: " + ex.Message);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        private void QtyBox_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !char.IsDigit(e.Text, 0);

        private void PriceBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            bool isSeparator = e.Text == "." || e.Text == ",";
            if (isSeparator && (PriceBox.Text.Contains(".") || PriceBox.Text.Contains(","))) e.Handled = true;
            else e.Handled = !char.IsDigit(e.Text, 0) && !isSeparator;
        }
    }
}