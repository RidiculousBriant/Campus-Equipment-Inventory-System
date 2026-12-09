using System;
using System.Windows;
using System.Windows.Controls;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using STI_College_Equipment_Inventory_and_Issue_Report.Services;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views
{
    public partial class LoginWindow : Window
    {
        private readonly Admin_Service adminService =
            new Admin_Service();

        // Prevents infinite loops while keeping PasswordBox and TextBox in sync
        private bool isSyncingPassword = false;

        public LoginWindow()
        {
            InitializeComponent();

            UpdateUsernamePlaceholder();
            UpdatePasswordPlaceholder();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = UsernameTextBox.Text.Trim();
            string password = PasswordInput.Password;

            ErrorMessage.Visibility = Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(username) &&
                string.IsNullOrWhiteSpace(password))
            {
                ShowError("Please enter both username and password.");
                return;
            }

            if (string.IsNullOrWhiteSpace(username))
            {
                ShowError("Please enter a username.");
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ShowError("Please enter a password.");
                return;
            }

            try
            {
                Admin? admin = adminService.Login(username, password);

                if (admin == null)
                {
                    ShowError("Invalid username or password.");

                    PasswordInput.Clear();
                    PasswordVisibleTextBox.Clear();
                    FocusPasswordField();

                    return;
                }

                DashboardWindow dashboard =
                    new DashboardWindow(admin);

                dashboard.Show();

                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to connect to the database:\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void ShowError(string message)
        {
            ErrorMessage.Text = message;
            ErrorMessage.Visibility = Visibility.Visible;
        }

        private void ForgotPassword_Click(object sender, RoutedEventArgs e)
        {
            ForgotPasswordWindow forgotPassword = new ForgotPasswordWindow
            {
                Owner = this
            };

            forgotPassword.ShowDialog();
        }

        private void UsernameTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            UpdateUsernamePlaceholder();
        }

        private void PasswordInput_PasswordChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                PasswordVisibleTextBox.Text = PasswordInput.Password;
                isSyncingPassword = false;
            }

            UpdatePasswordPlaceholder();
        }

        private void PasswordVisibleTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                PasswordInput.Password = PasswordVisibleTextBox.Text;
                isSyncingPassword = false;
            }

            UpdatePasswordPlaceholder();
        }

        private void ShowPasswordToggle_Click(object sender, RoutedEventArgs e)
        {
            bool showPassword = ShowPasswordToggle.IsChecked == true;

            if (showPassword)
            {
                PasswordVisibleTextBox.Text = PasswordInput.Password;

                PasswordInput.Visibility = Visibility.Collapsed;
                PasswordVisibleTextBox.Visibility = Visibility.Visible;
            }
            else
            {
                PasswordInput.Password = PasswordVisibleTextBox.Text;

                PasswordVisibleTextBox.Visibility = Visibility.Collapsed;
                PasswordInput.Visibility = Visibility.Visible;
            }

            FocusPasswordField();
        }

        private void FocusPasswordField()
        {
            if (PasswordVisibleTextBox.Visibility == Visibility.Visible)
            {
                PasswordVisibleTextBox.Focus();
                PasswordVisibleTextBox.CaretIndex =
                    PasswordVisibleTextBox.Text.Length;
            }
            else
            {
                PasswordInput.Focus();
            }
        }

        private void UpdateUsernamePlaceholder()
        {
            UsernamePlaceholder.Visibility =
                string.IsNullOrEmpty(UsernameTextBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void UpdatePasswordPlaceholder()
        {
            PasswordPlaceholder.Visibility =
                string.IsNullOrEmpty(PasswordInput.Password)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }
    }
}