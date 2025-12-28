using System;
using System.Collections.Generic;
using System.Linq;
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
using System.Net.Sockets;

namespace PharmacySales
{
    public partial class QuantityWindow : Window
    {
        public int SelectedQuantity { get; private set; }
        public Medicine SelectedMedicineInstance { get; private set; }

        // Конструктор тепер приймає назву товару та список усіх його екземплярів у різних аптеках
        public QuantityWindow(string medicineName, List<Medicine> availability)
        {
            InitializeComponent();
            ItemNameLabel.Text = medicineName;

            PharmacyComboBox.ItemsSource = availability;
            PharmacyComboBox.SelectedIndex = 0; // Обираємо першу доступну аптеку за замовчуванням
        }

        private void BtnMinus_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(QtyTextBox.Text, out int qty) && qty > 1)
                QtyTextBox.Text = (qty - 1).ToString();
        }

        private void BtnPlus_Click(object sender, RoutedEventArgs e)
        {
            var selectedMed = PharmacyComboBox.SelectedItem as Medicine;
            if (selectedMed == null) return;

            if (int.TryParse(QtyTextBox.Text, out int qty) && qty < selectedMed.Quantity)
                QtyTextBox.Text = (qty + 1).ToString();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            var selectedMed = PharmacyComboBox.SelectedItem as Medicine;
            if (selectedMed == null) return;

            if (int.TryParse(QtyTextBox.Text, out int qty))
            {
                if (qty > 0 && qty <= selectedMed.Quantity)
                {
                    SelectedQuantity = qty;
                    SelectedMedicineInstance = selectedMed;
                    DialogResult = true;
                }
                else
                {
                    MessageBox.Show($"Некоректна кількість! Доступно в цій аптеці: {selectedMed.Quantity}");
                }
            }
        }
    }
}