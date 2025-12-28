using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PharmacySales
{
    public class Medicine
    {
        public string Name { get; set; }
        public double Price { get; set; }
        public int Quantity { get; set; }
        public string Category { get; set; }
        public string Manufacturer { get; set; }
        public string PharmacyName { get; set; }
    }

    public class CartItem
    {
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public string PharmacyName { get; set; } // Обов'язково додайте це!
    }

    public class PharmacyFilterItem
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string Address { get; set; }
    }
}