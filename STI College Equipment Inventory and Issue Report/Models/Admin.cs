namespace STI_College_Equipment_Inventory_and_Issue_Report.Models
{
    public class Admin
    {
        public int AdminID { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public bool IsActive { get; set; }
    }
}
