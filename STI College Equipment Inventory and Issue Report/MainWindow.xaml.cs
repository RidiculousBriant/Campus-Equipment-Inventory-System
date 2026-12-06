using STI_College_Equipment_Inventory_and_Issue_Report.Services;
using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using System.Windows;

namespace STI_College_Equipment_Inventory_and_Issue_Report
{
    public partial class MainWindow : Window
    {
        private readonly Activity_Log_Service activityService = new();

        public MainWindow()
        {
            InitializeComponent();
        }

        // Test SQL Server and MongoDB connections
        private async void TestConnections_Click(object sender, RoutedEventArgs e)
        {
            SqlStatus.Text = "SQL Server: Connecting...";
            MongoStatus.Text = "MongoDB: Connecting...";

            var sqlConnection = new SQL_Server_Service.SQL_Server_Service_Connection();
            bool sqlConnected = await sqlConnection.TestConnectionAsync();

            var mongoConnection = new Mongo_DB_Service_Connection();
            bool mongoConnected = await mongoConnection.TestConnectionAsync();

            SqlStatus.Text = sqlConnected
                ? "SQL Server: Connected"
                : "SQL Server: Connection Failed";

            MongoStatus.Text = mongoConnected
                ? "MongoDB: Connected"
                : "MongoDB: Connection Failed";
        }

        // Testing MongoDB Activity Log insertion
        private async void TestActivityLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await activityService.AddLogAsync(new Activity_Log
                {
                    EquipmentID = 1,
                    UserName = "Admin",
                    Action = "Test",
                    Description = "Test activity log from WPF application",
                    DateCreated = DateTime.UtcNow
                });

                ActivityStatus.Text = "Activity Log: Successfully saved to MongoDB!";

                MessageBox.Show(
                    "Activity log successfully saved to MongoDB!",
                    "Success",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                ActivityStatus.Text = "Activity Log: Failed to save to MongoDB!";

                MessageBox.Show(
                    ex.Message,
                    "Activity Log Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }
    }
}
