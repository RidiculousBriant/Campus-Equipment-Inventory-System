using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

using STI_College_Equipment_Inventory_and_Issue_Report.Services;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views
{
    public partial class ForgotPasswordWindow : Window
    {
        private readonly Admin_Service adminService =
            new Admin_Service();

        private readonly EmailService emailService =
            new EmailService();

        private string registeredEmail = string.Empty;
        private bool otpSent;

        // Prevents infinite loops while keeping PasswordBox and TextBox in sync
        private bool isSyncingPassword;

        private static readonly Brush ErrorBrush =
            (Brush)new BrushConverter().ConvertFrom("#DC2626")!;

        private static readonly Brush SuccessBrush =
            (Brush)new BrushConverter().ConvertFrom("#16A34A")!;

        public ForgotPasswordWindow()
        {
            InitializeComponent();

            UpdatePlaceholder(EmailPlaceholder, EmailTextBox.Text);
            UpdatePlaceholder(OTPPlaceholder, OTPTextBox.Text);
            UpdatePlaceholder(NewPasswordPlaceholder, NewPasswordBox.Password);
            UpdatePlaceholder(ConfirmPasswordPlaceholder, ConfirmPasswordBox.Password);
        }

        // ---------------------------------------------------------------
        // Send OTP
        // ---------------------------------------------------------------
        private async void SendOTP_Click(
            object sender,
            RoutedEventArgs e)
        {
            string email = EmailTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(email))
            {
                ShowStatus("Please enter your registered email address.");
                return;
            }

            if (!Regex.IsMatch(
                email,
                @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                ShowStatus("Please enter a valid email address.");
                return;
            }

            try
            {
                SetButtonsEnabled(false);
                ShowStatus("Sending verification code...", false);

                string? otp =
                    adminService.GeneratePasswordResetOTP(email);

                if (otp == null)
                {
                    ShowStatus(
                        "If that email is registered, a verification code will be sent."
                    );

                    return;
                }

                await emailService.SendPasswordResetOTP(email, otp);

                registeredEmail = email;
                otpSent = true;

                EmailSection.Visibility = Visibility.Collapsed;
                ResetSection.Visibility = Visibility.Visible;

                SubtitleText.Text =
                    "Enter the 6-digit code we sent, then choose a new password.";

                ShowStatus(
                    "If the email is registered, a verification code has been sent. Check your inbox.",
                    false
                );
            }
            catch (Exception ex)
            {
                ShowStatus(
                    "Unable to send the verification code. Please check your email configuration."
                );

                MessageBox.Show(
                    ex.Message,
                    "Email Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                SetButtonsEnabled(true);
            }
        }

        // ---------------------------------------------------------------
        // Reset password
        // ---------------------------------------------------------------
        private void ResetPassword_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!otpSent)
            {
                ShowStatus("Please request a verification code first.");
                return;
            }

            string otp = OTPTextBox.Text.Trim();
            string newPassword = NewPasswordBox.Password;
            string confirmPassword = ConfirmPasswordBox.Password;

            if (string.IsNullOrWhiteSpace(otp))
            {
                ShowStatus("Please enter your verification code.");
                return;
            }

            if (!Regex.IsMatch(otp, @"^\d{6}$"))
            {
                ShowStatus("The verification code must contain six digits.");
                return;
            }

            if (string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ShowStatus("Please complete both password fields.");
                return;
            }

            if (newPassword.Length < 8)
            {
                ShowStatus("Your password must contain at least 8 characters.");
                return;
            }

            if (newPassword != confirmPassword)
            {
                ShowStatus("The passwords do not match.");
                return;
            }

            try
            {
                bool success = adminService.ResetPassword(
                    registeredEmail,
                    otp,
                    newPassword
                );

                if (!success)
                {
                    ShowStatus(
                        "Invalid or expired verification code. Check your code or request a new one."
                    );

                    return;
                }

                MessageBox.Show(
                    "Your administrator password has been reset successfully.",
                    "Password Reset Successful",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to reset your password:\n\n" + ex.Message,
                    "Password Reset Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void BackToLogin_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }

        // ---------------------------------------------------------------
        // Placeholders
        // ---------------------------------------------------------------
        private void EmailTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            UpdatePlaceholder(EmailPlaceholder, EmailTextBox.Text);
        }

        private void OTPTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            UpdatePlaceholder(OTPPlaceholder, OTPTextBox.Text);
        }

        private void OTPTextBox_PreviewTextInput(
            object sender,
            TextCompositionEventArgs e)
        {
            // Only allow digits in the verification code
            e.Handled = !Regex.IsMatch(e.Text, @"^\d+$");
        }

        private static void UpdatePlaceholder(
            TextBlock placeholder,
            string value)
        {
            placeholder.Visibility =
                string.IsNullOrEmpty(value)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // ---------------------------------------------------------------
        // Show / hide password: New password
        // ---------------------------------------------------------------
        private void NewPasswordBox_PasswordChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                NewPasswordVisibleTextBox.Text = NewPasswordBox.Password;
                isSyncingPassword = false;
            }

            UpdatePlaceholder(NewPasswordPlaceholder, NewPasswordBox.Password);
        }

        private void NewPasswordVisibleTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                NewPasswordBox.Password = NewPasswordVisibleTextBox.Text;
                isSyncingPassword = false;
            }

            UpdatePlaceholder(NewPasswordPlaceholder, NewPasswordVisibleTextBox.Text);
        }

        private void NewPasswordToggle_Click(
            object sender,
            RoutedEventArgs e)
        {
            TogglePasswordVisibility(
                NewPasswordToggle,
                NewPasswordBox,
                NewPasswordVisibleTextBox);
        }

        // ---------------------------------------------------------------
        // Show / hide password: Confirm password
        // ---------------------------------------------------------------
        private void ConfirmPasswordBox_PasswordChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                ConfirmPasswordVisibleTextBox.Text = ConfirmPasswordBox.Password;
                isSyncingPassword = false;
            }

            UpdatePlaceholder(ConfirmPasswordPlaceholder, ConfirmPasswordBox.Password);
        }

        private void ConfirmPasswordVisibleTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!isSyncingPassword)
            {
                isSyncingPassword = true;
                ConfirmPasswordBox.Password = ConfirmPasswordVisibleTextBox.Text;
                isSyncingPassword = false;
            }

            UpdatePlaceholder(ConfirmPasswordPlaceholder, ConfirmPasswordVisibleTextBox.Text);
        }

        private void ConfirmPasswordToggle_Click(
            object sender,
            RoutedEventArgs e)
        {
            TogglePasswordVisibility(
                ConfirmPasswordToggle,
                ConfirmPasswordBox,
                ConfirmPasswordVisibleTextBox);
        }

        // Swaps between the PasswordBox and the plain TextBox
        private static void TogglePasswordVisibility(
            ToggleButton toggle,
            PasswordBox passwordBox,
            TextBox visibleTextBox)
        {
            if (toggle.IsChecked == true)
            {
                visibleTextBox.Text = passwordBox.Password;

                passwordBox.Visibility = Visibility.Collapsed;
                visibleTextBox.Visibility = Visibility.Visible;

                visibleTextBox.Focus();
                visibleTextBox.CaretIndex = visibleTextBox.Text.Length;
            }
            else
            {
                passwordBox.Password = visibleTextBox.Text;

                visibleTextBox.Visibility = Visibility.Collapsed;
                passwordBox.Visibility = Visibility.Visible;

                passwordBox.Focus();
            }
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------
        private void ShowStatus(
            string message,
            bool isError = true)
        {
            StatusMessage.Text = message;
            StatusMessage.Foreground = isError ? ErrorBrush : SuccessBrush;

            StatusMessage.Visibility =
                string.IsNullOrEmpty(message)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
        }

        private void SetButtonsEnabled(bool enabled)
        {
            foreach (var button in FindVisualButtons(this))
            {
                button.IsEnabled = enabled;
            }
        }

        private static IEnumerable<Button> FindVisualButtons(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);

                if (child is Button button)
                {
                    yield return button;
                }

                foreach (var nestedButton in FindVisualButtons(child))
                {
                    yield return nestedButton;
                }
            }
        }
    }
}