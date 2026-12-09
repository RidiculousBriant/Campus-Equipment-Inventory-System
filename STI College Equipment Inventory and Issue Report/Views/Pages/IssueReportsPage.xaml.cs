using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using STI_College_Equipment_Inventory_and_Issue_Report.Services;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views.Pages
{
    public partial class IssueReportsPage : Page
    {
        private const string AllStatuses = "All statuses";
        private const string CurrentUser = "Administrator";

        private static readonly string[] IssueTypes =
        {
            "Damaged", "Malfunction", "Missing Parts", "Lost", "Software Issue", "Other"
        };

        private static readonly string[] Priorities =
        {
            "Low", "Medium", "High", "Critical"
        };

        private static readonly string[] Statuses =
        {
            "Pending", "In Progress", "Resolved"
        };

        private readonly IssueReport_Service issueReportService =
            new IssueReport_Service();

        private List<IssueReport> _allReports = new();
        private List<EquipmentOption> _equipment = new();

        private IssueReport? _editing;        // null = adding a new report
        private IssueReport? _pendingDelete;  // report waiting for delete confirmation

        private bool _hasLoaded = false;
        private bool _isLoading = false;
        private bool _isSaving = false;
        private bool _ready = false;

        public IssueReportsPage()
        {
            InitializeComponent();
        }

        // =====================================================
        // PAGE LOAD
        // =====================================================

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_hasLoaded)
                return;

            _hasLoaded = true;

            IssueTypeBox.ItemsSource = IssueTypes;
            PriorityBox.ItemsSource = Priorities;
            StatusBox.ItemsSource = Statuses;

            FilterBox.ItemsSource =
                new[] { AllStatuses }.Concat(Statuses).ToList();
            FilterBox.SelectedIndex = 0;

            _ready = true;

            await LoadAllAsync();
        }

        private async Task LoadAllAsync()
        {
            if (_isLoading)
                return;

            try
            {
                _isLoading = true;

                LoadingBar.Visibility = Visibility.Visible;

                object? selectedEquipment = EquipmentBox.SelectedValue;

                _equipment = await issueReportService.GetEquipmentOptionsAsync();
                EquipmentBox.ItemsSource = _equipment;

                if (selectedEquipment != null)
                    EquipmentBox.SelectedValue = selectedEquipment;

                _allReports = await issueReportService.GetAllIssueReportsAsync();

                ApplyFilter();
            }
            catch (Exception ex)
            {
                ShowToast("Failed to load issue reports.", false);

                MessageBox.Show(
                    $"Unable to retrieve issue reports.\n\n{ex.Message}",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                LoadingBar.Visibility = Visibility.Collapsed;
                _isLoading = false;
            }
        }

        // =====================================================
        // FILTER / SEARCH
        // =====================================================

        private static bool Has(string? text, string query) =>
            text != null && text.Contains(query, StringComparison.OrdinalIgnoreCase);

        private void ApplyFilter()
        {
            if (!_ready)
                return;

            string status = FilterBox.SelectedItem as string ?? AllStatuses;
            string query = SearchBox.Text.Trim();

            IEnumerable<IssueReport> items = _allReports;

            if (status != AllStatuses)
            {
                items = items.Where(r =>
                    string.Equals(r.Status, status, StringComparison.OrdinalIgnoreCase));
            }

            if (query.Length > 0)
            {
                items = items.Where(r =>
                    Has(r.EquipmentName, query) ||
                    Has(r.Title, query) ||
                    Has(r.IssueType, query) ||
                    Has(r.ReportedBy, query) ||
                    Has(r.Priority, query) ||
                    Has(r.Status, query) ||
                    r.IssueReportID.ToString().Contains(query));
            }

            var list = items.ToList();

            IssueReportsGrid.ItemsSource = list;
            CountText.Text = list.Count == 1 ? "1 report" : $"{list.Count} reports";

            bool any = list.Count > 0;
            IssueReportsGrid.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            EmptyPanel.Visibility = any ? Visibility.Collapsed : Visibility.Visible;

            if (_allReports.Count == 0)
            {
                EmptyTitle.Text = "No issue reports yet";
                EmptySub.Text = "Click Report Issue to create the first one.";
            }
            else
            {
                EmptyTitle.Text = "No matching reports";
                EmptySub.Text = "Try a different search or status filter.";
            }
        }

        private void FilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchHint.Visibility = string.IsNullOrEmpty(SearchBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;

            ApplyFilter();
        }

        // =====================================================
        // ADD / EDIT FORM
        // =====================================================

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            if (_equipment.Count == 0)
            {
                ShowToast("Add equipment first before reporting an issue.", false);
                return;
            }

            ShowForm(null);
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is IssueReport report)
                ShowForm(report);
        }

        private void ShowForm(IssueReport? report)
        {
            _editing = report;

            ClearAllErrors();

            if (report == null)
            {
                FormTitle.Text = "Report an Issue";
                FormSubtitle.Text =
                    "Choose the equipment and describe the problem. Fields marked * are required.";
                SaveButton.Content = "Save Report";

                EquipmentBox.SelectedIndex = -1;

                IssueTypeBox.ItemsSource = IssueTypes;
                IssueTypeBox.SelectedIndex = -1;

                PriorityBox.ItemsSource = Priorities;
                PriorityBox.SelectedItem = "Medium";

                StatusBox.ItemsSource = Statuses;
                StatusBox.SelectedItem = "Pending";
                StatusBox.IsEnabled = false;   // new reports always start as Pending

                ReportedByBox.Text = CurrentUser;
                TitleBox.Text = string.Empty;
                DescriptionBox.Text = string.Empty;
                RemarksBox.Text = string.Empty;
            }
            else
            {
                FormTitle.Text = $"Edit Issue Report #{report.IssueReportID}";
                FormSubtitle.Text = "Update the details below, then save your changes.";
                SaveButton.Content = "Save Changes";

                EquipmentBox.SelectedValue = report.EquipmentID;

                SelectValue(IssueTypeBox, IssueTypes, report.IssueType);
                SelectValue(PriorityBox, Priorities, report.Priority);
                SelectValue(StatusBox, Statuses, report.Status);
                StatusBox.IsEnabled = true;

                ReportedByBox.Text = report.ReportedBy;
                TitleBox.Text = report.Title;
                DescriptionBox.Text = report.Description;
                RemarksBox.Text = report.Remarks ?? string.Empty;
            }

            FormCard.Visibility = Visibility.Visible;
            FormCard.BringIntoView();
        }

        // Fills a combo with the standard options and selects the value,
        // adding it to the list if an old record uses a value that is not in it.
        private static void SelectValue(ComboBox box, string[] options, string value)
        {
            var items = options.ToList();

            if (!items.Contains(value, StringComparer.OrdinalIgnoreCase))
                items.Add(value);

            box.ItemsSource = items;
            box.SelectedItem = items.First(i =>
                string.Equals(i, value, StringComparison.OrdinalIgnoreCase));
        }

        private void HideForm()
        {
            FormCard.Visibility = Visibility.Collapsed;
            _editing = null;
            ClearAllErrors();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isSaving)
                return;

            HideForm();
        }

        // =====================================================
        // VALIDATION
        // =====================================================

        private void SetError(Control control, TextBlock errorText, string message)
        {
            control.Tag = "Error";
            errorText.Text = message;
            errorText.Visibility = Visibility.Visible;
        }

        private void ClearError(Control control, TextBlock errorText)
        {
            control.Tag = null;
            errorText.Visibility = Visibility.Collapsed;
        }

        private void ClearAllErrors()
        {
            ClearError(EquipmentBox, EquipmentError);
            ClearError(IssueTypeBox, IssueTypeError);
            ClearError(PriorityBox, PriorityError);
            ClearError(ReportedByBox, ReportedByError);
            ClearError(TitleBox, TitleError);
            ClearError(DescriptionBox, DescriptionError);
        }

        // One handler clears the red border when the user changes a field.
        private void Field_Changed(object sender, RoutedEventArgs e)
        {
            switch ((sender as FrameworkElement)?.Name)
            {
                case nameof(EquipmentBox): ClearError(EquipmentBox, EquipmentError); break;
                case nameof(IssueTypeBox): ClearError(IssueTypeBox, IssueTypeError); break;
                case nameof(PriorityBox): ClearError(PriorityBox, PriorityError); break;
                case nameof(ReportedByBox): ClearError(ReportedByBox, ReportedByError); break;
                case nameof(TitleBox): ClearError(TitleBox, TitleError); break;
                case nameof(DescriptionBox): ClearError(DescriptionBox, DescriptionError); break;
            }
        }

        private bool Validate()
        {
            bool ok = true;

            ClearAllErrors();

            if (EquipmentBox.SelectedValue is not int)
            {
                SetError(EquipmentBox, EquipmentError, "Select the equipment being reported.");
                ok = false;
            }

            if (IssueTypeBox.SelectedItem is not string)
            {
                SetError(IssueTypeBox, IssueTypeError, "Select an issue type.");
                ok = false;
            }

            if (PriorityBox.SelectedItem is not string)
            {
                SetError(PriorityBox, PriorityError, "Select a priority.");
                ok = false;
            }

            if (string.IsNullOrWhiteSpace(ReportedByBox.Text))
            {
                SetError(ReportedByBox, ReportedByError, "Reported by is required.");
                ok = false;
            }

            if (string.IsNullOrWhiteSpace(TitleBox.Text))
            {
                SetError(TitleBox, TitleError, "Issue title is required.");
                ok = false;
            }

            if (string.IsNullOrWhiteSpace(DescriptionBox.Text))
            {
                SetError(DescriptionBox, DescriptionError, "Please describe the problem.");
                ok = false;
            }

            return ok;
        }

        // =====================================================
        // SAVE (CREATE / UPDATE)
        // =====================================================

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isSaving || !Validate())
                return;

            var option = (EquipmentOption)EquipmentBox.SelectedItem;

            var report = new IssueReport
            {
                IssueReportID = _editing?.IssueReportID ?? 0,
                EquipmentID = option.EquipmentID,
                EquipmentName = option.EquipmentName,
                ReportedBy = ReportedByBox.Text.Trim(),
                IssueType = (string)IssueTypeBox.SelectedItem,
                Title = TitleBox.Text.Trim(),
                Description = DescriptionBox.Text.Trim(),
                Priority = (string)PriorityBox.SelectedItem,
                Status = _editing == null
                    ? "Pending"
                    : (string)StatusBox.SelectedItem,
                Remarks = string.IsNullOrWhiteSpace(RemarksBox.Text)
                    ? null
                    : RemarksBox.Text.Trim()
            };

            try
            {
                _isSaving = true;
                SaveButton.IsEnabled = false;
                CancelButton.IsEnabled = false;

                if (_editing == null)
                {
                    int newId = await issueReportService.AddIssueReportAsync(report);

                    ShowToast($"Issue report #{newId} saved.");
                }
                else
                {
                    bool updated = await issueReportService.UpdateIssueReportAsync(report);

                    if (!updated)
                    {
                        ShowToast("That report no longer exists.", false);
                    }
                    else
                    {
                        ShowToast($"Issue report #{report.IssueReportID} updated.");
                    }
                }

                HideForm();

                _isSaving = false;
                await LoadAllAsync();
            }
            catch (Exception ex)
            {
                ShowToast("Failed to save the issue report.", false);

                MessageBox.Show(
                    $"Unable to save the issue report.\n\n{ex.Message}",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                _isSaving = false;
                SaveButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
            }
        }

        // =====================================================
        // DELETE
        // =====================================================

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not IssueReport report)
                return;

            _pendingDelete = report;

            ConfirmMessage.Text =
                $"Issue report #{report.IssueReportID} \"{report.Title}\" will be permanently removed. This action cannot be undone.";

            ConfirmOverlay.Visibility = Visibility.Visible;
        }

        private void ConfirmCancel_Click(object sender, RoutedEventArgs e)
        {
            CloseConfirm();
        }

        private void ConfirmOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Only close when the dark background itself is clicked.
            if (ReferenceEquals(e.OriginalSource, ConfirmOverlay))
                CloseConfirm();
        }

        private void CloseConfirm()
        {
            ConfirmOverlay.Visibility = Visibility.Collapsed;
            _pendingDelete = null;
        }

        private async void ConfirmDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDelete == null)
            {
                CloseConfirm();
                return;
            }

            var report = _pendingDelete;

            try
            {
                ConfirmDeleteButton.IsEnabled = false;
                ConfirmCancelButton.IsEnabled = false;

                bool deleted = await issueReportService.DeleteIssueReportAsync(
                    report.IssueReportID,
                    CurrentUser);

                CloseConfirm();

                if (deleted)
                {
                    ShowToast($"Issue report #{report.IssueReportID} deleted.");

                    if (_editing?.IssueReportID == report.IssueReportID)
                        HideForm();
                }
                else
                {
                    ShowToast("That report no longer exists.", false);
                }

                await LoadAllAsync();
            }
            catch (Exception ex)
            {
                CloseConfirm();

                ShowToast("Failed to delete the issue report.", false);

                MessageBox.Show(
                    $"Unable to delete the issue report.\n\n{ex.Message}",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                ConfirmDeleteButton.IsEnabled = true;
                ConfirmCancelButton.IsEnabled = true;
            }
        }

        // =====================================================
        // KEYBOARD / MOUSE WHEEL / TOAST
        // =====================================================

        private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            if (ConfirmOverlay.Visibility == Visibility.Visible)
            {
                CloseConfirm();
                e.Handled = true;
            }
            else if (FormCard.Visibility == Visibility.Visible && !_isSaving)
            {
                HideForm();
                e.Handled = true;
            }
        }

        // Lets the page keep scrolling when the cursor is over the table.
        private void IssueReportsGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled)
                return;

            e.Handled = true;

            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender
            };

            if (((FrameworkElement)sender).Parent is UIElement parent)
                parent.RaiseEvent(forwarded);
        }

        private void ShowToast(string message, bool success = true)
        {
            var background = (Brush)new BrushConverter()
                .ConvertFromString(success ? "#16A34A" : "#DC2626")!;

            var toast = new Border
            {
                Background = background,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Child = new TextBlock
                {
                    Text = message,
                    Foreground = Brushes.White,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold
                }
            };

            ToastHost.Children.Add(toast);

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

            timer.Tick += (_, _) =>
            {
                timer.Stop();
                ToastHost.Children.Remove(toast);
            };

            timer.Start();
        }
    }
}