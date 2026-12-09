using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using STI_College_Equipment_Inventory_and_Issue_Report.Views.Pages;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views
{
    public partial class DashboardWindow : Window
    {
        private Button? _activeButton;

        private readonly Admin loggedInAdmin;

        public DashboardWindow(Admin admin)
        {
            InitializeComponent();

            loggedInAdmin = admin;

            MainFrame.Navigated += MainFrame_Navigated;

            NavigateToPage(DashboardButton, new DashboardPage());
        }

        // SIDEBAR NAVIGATION
        private void Navigation_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button)
                return;

            string? page = button.Tag?.ToString();

            switch (page)
            {
                case "Dashboard":
                    NavigateToPage(button, new DashboardPage());
                    break;

                case "Equipment":
                    NavigateToPage(button, new EquipmentPage());
                    break;

                case "IssueReports":
                    NavigateToPage(button, new IssueReportsPage());
                    break;
            }
        }

        // NAVIGATE TO PAGE
        private void NavigateToPage(Button button, Page page)
        {
            MainFrame.Navigate(page);

            SetActiveButton(button);
        }

        // ACTIVE SIDEBAR BUTTON
        private void SetActiveButton(Button button)
        {
            if (_activeButton != null)
            {
                _activeButton.Style =
                    (Style)FindResource("NavigationButton");
            }

            button.Style =
                (Style)FindResource("ActiveNavigationButton");

            _activeButton = button;
        }

        // FRAME NAVIGATION EVENT
        private void MainFrame_Navigated(
            object sender,
            NavigationEventArgs e)
        {
            if (e.Content is not Page)
                return;
        }

        // LOGOUT
        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            MessageBoxResult result = MessageBox.Show(
                "Are you sure you want to logout?",
                "Logout",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                LoginWindow login = new LoginWindow();

                login.Show();

                Close();
            }
        }
    }
}
