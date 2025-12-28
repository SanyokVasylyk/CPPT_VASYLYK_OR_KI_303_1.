using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace PharmacySales
{
    public partial class AdminWindow : Window
    {
        public AdminWindow()
        {
            InitializeComponent();
            this.Loaded += (s, e) =>
            {
                LoadPharmaciesList();
                RefreshData();
            };
        }

        private void LoadPharmaciesList()
        {
            try
            {
                string response = SendTcpRequest("GET_PHARMACIES");

                if (response.StartsWith("PHARMACIES_DATA"))
                {
                    var parts = response.Split('|').Skip(1);
                    var pharmacyList = new List<PharmacyFilterItem>();

                    pharmacyList.Add(new PharmacyFilterItem { Id = "ALL", FullName = "🔍 Всі аптеки (Глобальний список)" });

                    foreach (var part in parts)
                    {
                        var data = part.Split(';');
                        if (data.Length >= 4)
                        {
                            pharmacyList.Add(new PharmacyFilterItem
                            {
                                Id = data[0],
                                FullName = $"{data[1]} (вул. {data[2]}, {data[3]})"
                            });
                        }
                    }

                    PharmacyFilterCombo.ItemsSource = pharmacyList;
                    PharmacyFilterCombo.DisplayMemberPath = "FullName";
                    PharmacyFilterCombo.SelectedValuePath = "Id";
                    PharmacyFilterCombo.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка оновлення списку аптек: " + ex.Message);
            }
        }

        public void RefreshData()
        {
            string filterId = "ALL";
            if (PharmacyFilterCombo.SelectedItem is PharmacyFilterItem selected)
            {
                filterId = selected.Id;
            }

            string response = SendTcpRequest("GET_INVENTORY|" + filterId);

            if (response.StartsWith("INVENTORY_DATA"))
            {
                var inventory = new List<Medicine>();
                string[] parts = response.Split('|');

                for (int i = 1; i < parts.Length; i++)
                {
                    string[] d = parts[i].Split(';');

                    if (d.Length >= 5)
                    {
                        inventory.Add(new Medicine
                        {
                            Name = d[0],
                            Price = double.Parse(d[1], CultureInfo.InvariantCulture),
                            Quantity = int.Parse(d[2]),
                            Category = d[3],
                            Manufacturer = d[4],
                            PharmacyName = filterId == "ALL" ? "Мережа" : ((PharmacyFilterItem)PharmacyFilterCombo.SelectedItem).FullName
                        });
                    }
                }
                AdminMedicinesGrid.ItemsSource = inventory;
            }
        }

        private void PharmacyFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshData();
        }

        private void AddMedicine_Click(object sender, RoutedEventArgs e)
        {
            MedicineEditor editor = new MedicineEditor(null);
            editor.Owner = this;

            if (editor.ShowDialog() == true)
            {
                RefreshData();
                MessageBox.Show("Товар успішно додано/оновлено", "Успіх");
            }
        }

        private void EditMedicine_Click(object sender, RoutedEventArgs e)
        {
            if (AdminMedicinesGrid.SelectedItem is Medicine selected)
            {
                MedicineEditor editor = new MedicineEditor(selected);
                editor.Owner = this;

                if (editor.ShowDialog() == true)
                {
                    RefreshData();
                }
            }
            else
            {
                MessageBox.Show("Будь ласка, виберіть товар для редагування");
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var sel = AdminMedicinesGrid.SelectedItem as Medicine;
            if (sel == null) return;

            string confirmMsg = (sel.PharmacyName == "Мережа")
                ? $"Видалити товар \"{sel.Name}\" з УСІХ аптек мережі?"
                : $"Видалити товар \"{sel.Name}\" з поточної аптеки?";

            if (MessageBox.Show(confirmMsg, "Підтвердження видалення", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                SendTcpRequest($"DELETE_MEDICINE|{sel.Name}");
                RefreshData();
            }
        }

        private void DeletePharmacy_Click(object sender, RoutedEventArgs e)
        {
            var selected = PharmacyFilterCombo.SelectedItem as PharmacyFilterItem;

            if (selected == null || selected.Id == "ALL")
            {
                MessageBox.Show("Оберіть конкретну аптеку для видалення!", "Увага", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show($"Видалити аптеку \"{selected.FullName}\" та всі її товари?",
                                         "Видалення аптеки", MessageBoxButton.YesNo, MessageBoxImage.Stop);

            if (result == MessageBoxResult.Yes)
            {
                string response = SendTcpRequest($"DELETE_PHARMACY|{selected.Id}");
                if (response.StartsWith("OK"))
                {
                    MessageBox.Show("Аптеку видалено");
                    LoadPharmaciesList();
                    RefreshData();
                }
                else
                {
                    MessageBox.Show("Помилка видалення: " + response);
                }
            }
        }

        public string SendTcpRequest(string message)
        {
            try
            {
                using TcpClient client = new TcpClient("127.0.0.1", 8888);
                using NetworkStream stream = client.GetStream();
                byte[] data = Encoding.UTF8.GetBytes(message);
                stream.Write(data, 0, data.Length);

                byte[] buffer = new byte[65536];
                int bytesRead = stream.Read(buffer, 0, buffer.Length);
                return Encoding.UTF8.GetString(buffer, 0, bytesRead);
            }
            catch (Exception ex) { return "ERROR|" + ex.Message; }
        }

        private void AddPharmacy_Click(object sender, RoutedEventArgs e)
        {
            PharmacyEditor editor = new PharmacyEditor();
            editor.Owner = this;
            if (editor.ShowDialog() == true)
            {
                LoadPharmaciesList();
                MessageBox.Show("Нову аптеку додано!");
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshData();
        private void Logout_Click(object sender, RoutedEventArgs e) { new LoginWindow().Show(); this.Close(); }

        

        private void AddCat_Click(object sender, RoutedEventArgs e)
        {
            var manager = new DictionaryManager("CATS");
            manager.Owner = this;

           
            manager.DataChanged += () => {
                RefreshData();
            };

            manager.ShowDialog();
        }

        private void AddMan_Click(object sender, RoutedEventArgs e)
        {
            var manager = new DictionaryManager("MANS");
            manager.Owner = this;

        
            manager.DataChanged += () => {
                RefreshData();
            };

            manager.ShowDialog();
        }
    }
}