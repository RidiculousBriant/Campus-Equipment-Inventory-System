using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views
{
    /// <summary>
    /// Interaction logic for LoginWindow.xaml
    /// </summary>
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = UsernameTextBox.Text.Trim();
            string password = PasswordInput.Password.Trim();

            ErrorMessage.Visibility = Visibility.Collapsed;

            if(string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ErrorMessage.Text = "Please enter both username and password.";
                ErrorMessage.Visibility = Visibility.Visible;
                return;
            }

            MessageBox.Show(
                "Login interface is working. Administrator authentication has not been connected yet.",
                "Login",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
