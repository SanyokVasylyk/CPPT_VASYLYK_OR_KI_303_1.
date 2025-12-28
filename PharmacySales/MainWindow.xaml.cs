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
    public partial class MainWindow : Window
    {
        private List<CartItem> cart = new List<CartItem>();
        private List<Medicine> medicines = new List<Medicine>();

        public MainWindow()
        {
            InitializeComponent();

            this.Loaded += (s, e) => {
                LoadPharmacies();
                LoadCategories();
            };
        }

        private void LoadPharmacies()
        {
            string response = SendTcpRequest("GET_PHARMACIES");
            if (response != "ERROR" && response.StartsWith("PHARMACIES_DATA"))
            {
                var list = new List<PharmacyFilterItem>();
                list.Add(new PharmacyFilterItem { Id = "ALL", FullName = "🌐 Усі аптеки мережі" });

                string[] parts = response.Split('|');
                for (int i = 1; i < parts.Length; i++)
                {
                    string[] d = parts[i].Split(';');
                    if (d.Length >= 4)
                    {
                        list.Add(new PharmacyFilterItem
                        {
                            Id = d[0],
                            FullName = d[1],
                            Address = $"вул. {d[2]}, {d[3]}"
                        });
                    }
                }
                UserPharmacyFilter.ItemsSource = list;
                UserPharmacyFilter.DisplayMemberPath = "FullName";
                UserPharmacyFilter.SelectedValuePath = "Id";
                UserPharmacyFilter.SelectedIndex = 0;
            }
        }

        private void LoadCategories()
        {
            string response = SendTcpRequest("GET_CATS");
            if (response != "ERROR" && response.StartsWith("CATS|"))
            {
                var cats = response.Split('|')[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                cats.Insert(0, "Всі категорії");
                CategoryFilter.ItemsSource = cats;
                CategoryFilter.SelectedIndex = 0;
            }
        }

        private void LoadMedicinesFromServer()
        {
            var selectedItem = UserPharmacyFilter.SelectedItem as PharmacyFilterItem;
            string filterId = selectedItem?.Id ?? "ALL";

            string response = SendTcpRequest("GET_INVENTORY|" + filterId);
            if (response != "ERROR" && response.StartsWith("INVENTORY_DATA"))
            {
                medicines.Clear();
                string[] parts = response.Split('|');
                for (int i = 1; i < parts.Length; i++)
                {
                    string[] details = parts[i].Split(';');
                    if (details.Length >= 5)
                    {
                        medicines.Add(new Medicine
                        {
                            Name = details[0],
                            Price = double.Parse(details[1], CultureInfo.InvariantCulture),
                            Quantity = int.Parse(details[2]),
                            Category = details[3],
                            Manufacturer = details[4],
                            PharmacyName = (filterId == "ALL") ? "Мережа" : selectedItem.FullName
                        });
                    }
                }
                ApplyFilters();
            }
        }

        private void UserPharmacyFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cart.Count > 0)
            {
                var result = MessageBox.Show("Зміна аптеки очистить кошик. Продовжити?", "Увага", MessageBoxButton.YesNo);
                if (result == MessageBoxResult.Yes)
                {
                    cart.Clear();
                    RefreshAllUI();
                }
                else
                {
                    UserPharmacyFilter.SelectionChanged -= UserPharmacyFilter_SelectionChanged;
                    if (e.RemovedItems.Count > 0)
                        UserPharmacyFilter.SelectedItem = e.RemovedItems[0];
                    UserPharmacyFilter.SelectionChanged += UserPharmacyFilter_SelectionChanged;
                    return;
                }
            }
            LoadMedicinesFromServer();
        }

        private void ApplyFilters()
        {
            if (medicines == null) return;
            string searchText = SearchTextBox.Text?.ToLower().Trim() ?? "";
            string selectedCategory = CategoryFilter.SelectedItem?.ToString();

            var filtered = medicines.Where(m =>
                (string.IsNullOrEmpty(searchText) || m.Name.ToLower().Contains(searchText)) &&
                (string.IsNullOrEmpty(selectedCategory) || selectedCategory == "Всі категорії" || m.Category == selectedCategory)
            ).ToList();

            MedicinesGrid.ItemsSource = null;
            MedicinesGrid.ItemsSource = filtered;
        }

        private void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            var selectedInGrid = MedicinesGrid.SelectedItem as Medicine;
            if (selectedInGrid == null)
            {
                MessageBox.Show("Будь ласка, спочатку оберіть товар у списку.");
                return;
            }

            string response = SendTcpRequest("GET_ITEM_AVAILABILITY|" + selectedInGrid.Name);

            if (response == "ERROR" || !response.StartsWith("AVAILABILITY_DATA"))
            {
                MessageBox.Show("Помилка при отриманні даних про наявність.");
                return;
            }

            List<Medicine> allLocations = new List<Medicine>();
            string[] parts = response.Split('|');
            for (int i = 1; i < parts.Length; i++)
            {
                string[] d = parts[i].Split(';');
                if (d.Length >= 3)
                {
                    string pName = d[0];
                    int serverQty = int.Parse(d[2]);

                  
                    var inCart = cart.FirstOrDefault(c => c.Name == selectedInGrid.Name && c.PharmacyName == pName);
                    int alreadyInCart = inCart?.Quantity ?? 0;

                    int availableToSelect = serverQty - alreadyInCart;

                    if (availableToSelect > 0)
                    {
                        allLocations.Add(new Medicine
                        {
                            Name = selectedInGrid.Name,
                            PharmacyName = pName,
                            Price = double.Parse(d[1], CultureInfo.InvariantCulture),
                            Quantity = availableToSelect, 
                            Category = selectedInGrid.Category,
                            Manufacturer = selectedInGrid.Manufacturer
                        });
                    }
                }
            }

            if (allLocations.Count == 0)
            {
                MessageBox.Show("Весь доступний товар із цією назвою вже додано до кошика!");
                return;
            }

            QuantityWindow qtyWin = new QuantityWindow(selectedInGrid.Name, allLocations);
            qtyWin.Owner = this;

            if (qtyWin.ShowDialog() == true)
            {
                var chosenInstance = qtyWin.SelectedMedicineInstance;
                int count = qtyWin.SelectedQuantity;

                var existingInCart = cart.FirstOrDefault(c =>
                    c.Name == chosenInstance.Name &&
                    c.PharmacyName == chosenInstance.PharmacyName);

                if (existingInCart != null)
                    existingInCart.Quantity += count;
                else
                {
                    cart.Add(new CartItem
                    {
                        Name = chosenInstance.Name,
                        Price = (decimal)chosenInstance.Price,
                        Quantity = count,
                        PharmacyName = chosenInstance.PharmacyName
                    });
                }

                RefreshAllUI();
                LoadMedicinesFromServer(); 
            }
        }

    
        private void BtnIncreaseCart_Click(object sender, RoutedEventArgs e)
        {
            var item = (sender as Button).Tag as CartItem;
            if (item == null) return;

            // Перевіряємо актуальний залишок на сервері перед збільшенням
            string response = SendTcpRequest("GET_ITEM_AVAILABILITY|" + item.Name);
            if (response != "ERROR" && response.StartsWith("AVAILABILITY_DATA"))
            {
                string[] parts = response.Split('|');
                foreach (var p in parts.Skip(1))
                {
                    string[] d = p.Split(';');
                    if (d[0] == item.PharmacyName) // Знаходимо потрібну аптеку
                    {
                        int serverQty = int.Parse(d[2]);
                        if (item.Quantity < serverQty)
                        {
                            item.Quantity++;
                            RefreshAllUI();
                            LoadMedicinesFromServer();
                        }
                        else
                        {
                            MessageBox.Show($"Неможливо додати більше. В аптеці {item.PharmacyName} всього {serverQty} шт.");
                        }
                        break;
                    }
                }
            }
        }

        private void FinalPurchase_Click(object sender, RoutedEventArgs e)
        {
            if (cart.Count == 0) return;

            

            string itemsData = string.Join(";", cart.Select(i => $"{i.Name}:{i.Quantity}:{i.PharmacyName}"));
            string request = "PURCHASE_EXTENDED|" + itemsData;

            string response = SendTcpRequest(request);
            if (response == "OK")
            {
                MessageBox.Show("Продаж завершено успішно!");
                cart.Clear();
                RefreshAllUI();
                LoadMedicinesFromServer();
            }
            else MessageBox.Show("Помилка сервера: " + response);
        }

        private void RefreshAllUI()
        {
            MedicinesGrid.Items.Refresh();
            CartListBox.ItemsSource = null;
            CartListBox.ItemsSource = cart;
            decimal total = cart.Sum(i => i.Price * i.Quantity);
            TotalSumLabel.Text = "Разом: " + total.ToString("F2") + " грн";
        }

        private string SendTcpRequest(string message)
        {
            try
            {
                using (TcpClient client = new TcpClient("127.0.0.1", 8888))
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] data = Encoding.UTF8.GetBytes(message);
                    stream.Write(data, 0, data.Length);
                    byte[] buffer = new byte[65536];
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    return Encoding.UTF8.GetString(buffer, 0, bytesRead);
                }
            }
            catch { return "ERROR"; }
        }

        private void BtnDecreaseCart_Click(object sender, RoutedEventArgs e)
        {
            var item = (sender as Button).Tag as CartItem;
            if (item == null) return;

            if (item.Quantity > 1) item.Quantity--;
            else cart.Remove(item);

            RefreshAllUI();
            LoadMedicinesFromServer(); 
        }


        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();
        private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilters();
        private void BtnRefresh_Click(object sender, RoutedEventArgs e) { LoadMedicinesFromServer(); LoadCategories(); }
        private void Logout_Click(object sender, RoutedEventArgs e) { new LoginWindow().Show(); this.Close(); }
        private void ClearCart_Click(object sender, RoutedEventArgs e)
        {
            cart.Clear();
            RefreshAllUI();
            LoadMedicinesFromServer();
        }

        private void MedicinesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {

        }
    }
}