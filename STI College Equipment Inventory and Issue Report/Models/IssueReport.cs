using System;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Models
{
    internal class IssueReport
    {
        public int IssueReportID { get; set; }

        public int EquipmentID { get; set; }

        public string EquipmentName { get; set; } = string.Empty;

        public string ReportedBy { get; set; } = string.Empty;

        public string IssueType { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Priority { get; set; } = "Medium";

        public string Status { get; set; } = "Pending";

        public DateTime DateReported { get; set; }

        public DateTime? DateResolved { get; set; }

        public string? Remarks { get; set; }
    }
}
