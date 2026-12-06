using System;
using System.Collections.Generic;
using System.Text;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Models
{
    internal class Equipment
    {
        public int EquipmentID { get; set; }   
        public string EquipmentName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? SerialNumber { get; set; }
        public int Quantity { get; set; }
        public string EquipmentStatus { get; set; } = string.Empty;
        public DateTime DateAdded { get; set; }
    }
}
