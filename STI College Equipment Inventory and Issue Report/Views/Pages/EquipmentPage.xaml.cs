using Microsoft.Data.SqlClient;
using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using STI_College_Equipment_Inventory_and_Issue_Report.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views.Pages
{
    public partial class EquipmentPage : Page
    {
        private void EquipmentGrid_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            if (e.Handled) return;

            e.Handled = true;

            var forwarded = new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = System.Windows.UIElement.MouseWheelEvent,
                Source = sender
            };

            if (((System.Windows.FrameworkElement)sender).Parent is System.Windows.UIElement parent)
            {
                parent.RaiseEvent(forwarded);
            }
        }

        // Equipment_Service writes the MongoDB activity log itself,
        // so this page must NOT write log entries (that caused duplicates).
        private readonly Equipment_Service equipmentService = new();

        private List<Equipment> allEquipment = new();

        // null = adding a new item, not null = editing this item
        private Equipment? editing;

        // item waiting for the user to confirm deletion
        private Equipment? pendingDelete;

        // inline validation only starts showing after the first Save attempt
        private bool validationActive;

        // ---- validation rules (change these if you need different limits) ----
        private const int MinNameLength = 2;
        private const int MaxNameLength = 100;
        private const int MinBrandLength = 2;
        private const int MaxBrandLength = 50;
        private const int MinSerialLength = 3;
        private const int MaxQuantity = 100000;

        // Name / Brand: letters and spaces only (no numbers, no symbols like @)
        private static readonly Regex LettersOnlyPattern =
            new(@"^\p{L}[\p{L} ]*$", RegexOptions.Compiled);

        // Serial number: digits only, optionally separated by - _ . /  (no letters)
        private static readonly Regex SerialPattern =
            new(@"^[0-9][0-9\-_./]*$", RegexOptions.Compiled);

        private const string SerialSeparators = "-_./";

        private static readonly string[] Statuses = { "Available", "Issued", "Under Maintenance" };

        // The ONLY categories that can be chosen. Add or remove names here.
        private static readonly string[] DefaultCategories =
        {
            "Computer Equipment",
            "Computer Accessories",
            "Networking Equipment",
            "Audio-Visual Equipment",
            "Printing Equipment",
            "Office Equipment",
            "Laboratory Equipment",
            "Electrical Equipment",
            "Furniture and Fixtures",
            "Storage Devices",
            "Other"
        };

        private const string AllStatuses = "All statuses";

        public EquipmentPage()
        {
            InitializeComponent();

            CategoryBox.ItemsSource = DefaultCategories.ToList();
            StatusBox.ItemsSource = Statuses;
            StatusBox.SelectedIndex = 0;

            FilterBox.ItemsSource = new[] { AllStatuses }.Concat(Statuses).ToList();
            FilterBox.SelectedIndex = 0;

            // Quantity: digits only (typing is handled in XAML, pasting here)
            DataObject.AddPastingHandler(QuantityBox, QuantityBox_Pasting);

            // Name + Brand: letters and spaces only (typing and pasting)
            NameBox.PreviewTextInput += LettersOnly_PreviewTextInput;
            BrandBox.PreviewTextInput += LettersOnly_PreviewTextInput;
            DataObject.AddPastingHandler(NameBox, LettersOnly_Pasting);
            DataObject.AddPastingHandler(BrandBox, LettersOnly_Pasting);

            // Serial number: digits (and - _ . /) only, no letters (typing and pasting)
            SerialBox.PreviewTextInput += SerialBox_PreviewTextInput;
            DataObject.AddPastingHandler(SerialBox, SerialBox_Pasting);

            // Max lengths (also set in XAML, kept here so the code and the rules stay in sync)
            NameBox.MaxLength = MaxNameLength;
            BrandBox.MaxLength = MaxBrandLength;

            Loaded += async (_, _) => await LoadEquipmentAsync();
        }

        // ===================== READ =====================

        private async Task LoadEquipmentAsync()
        {
            try
            {
                allEquipment = await equipmentService.GetAllEquipmentAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                ShowToast(ToastKind.Error, "Could not load equipment", Shorten(ex.Message));
            }
        }

        private static bool IsStatus(Equipment e, string status) =>
            string.Equals(e.EquipmentStatus, status, StringComparison.OrdinalIgnoreCase);

        private void ApplyFilter()
        {
            string query = SearchBox.Text.Trim();
            string status = FilterBox.SelectedItem as string ?? AllStatuses;

            IEnumerable<Equipment> result = allEquipment;

            if (status != AllStatuses)
                result = result.Where(e => IsStatus(e, status));

            if (query.Length > 0)
            {
                result = result.Where(e =>
                    Matches(e.EquipmentName, query) ||
                    Matches(e.Category, query) ||
                    Matches(e.Brand, query) ||
                    Matches(e.SerialNumber, query) ||
                    Matches(e.EquipmentStatus, query));
            }

            var list = result.ToList();

            EquipmentGrid.ItemsSource = list;
            CountText.Text = list.Count == 1 ? "1 item" : $"{list.Count} items";

            if (list.Count == 0)
            {
                bool noData = allEquipment.Count == 0;
                EmptyTitle.Text = noData ? "No equipment yet" : "No matching equipment";
                EmptySub.Text = noData
                    ? "Click Add Equipment to create the first item."
                    : "Try a different search or status filter.";
                EmptyPanel.Visibility = Visibility.Visible;
            }
            else
            {
                EmptyPanel.Visibility = Visibility.Collapsed;
            }
        }

        private static bool Matches(string? value, string query) =>
            value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;

            SearchHint.Visibility = SearchBox.Text.Length == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            ApplyFilter();
        }

        private void FilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        // ===================== FORM =====================

        private void AddButton_Click(object sender, RoutedEventArgs e) => ShowForm(null);

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Equipment equipment)
                ShowForm(equipment);
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e) => HideForm();

        private void ShowForm(Equipment? equipment)
        {
            validationActive = false;
            editing = equipment;

            FormTitle.Text = equipment == null ? "Add Equipment" : "Edit Equipment";
            FormSubtitle.Text = equipment == null
                ? "Fill in the equipment details below. Fields marked * are required."
                : "Update the details below, then save your changes.";
            SaveButton.Content = equipment == null ? "Save Equipment" : "Save Changes";

            NameBox.Text = equipment?.EquipmentName ?? "";
            BrandBox.Text = equipment?.Brand ?? "";
            SerialBox.Text = equipment?.SerialNumber ?? "";
            QuantityBox.Text = (equipment?.Quantity ?? 1).ToString();

            // Category list = the fixed categories only.
            // When editing an item that still has an old category that is not in the
            // list (for example one that was typed before), that value is added for
            // this edit only, so the record still shows correctly and can be changed.
            var categories = DefaultCategories.ToList();
            string? currentCategory = equipment?.Category?.Trim();

            if (!string.IsNullOrEmpty(currentCategory) &&
                !categories.Contains(currentCategory, StringComparer.OrdinalIgnoreCase))
            {
                categories.Add(currentCategory);
            }

            CategoryBox.ItemsSource = categories;
            CategoryBox.SelectedItem = string.IsNullOrEmpty(currentCategory)
                ? null
                : categories.First(c => string.Equals(c, currentCategory, StringComparison.OrdinalIgnoreCase));

            StatusBox.SelectedItem =
                Statuses.FirstOrDefault(s => string.Equals(s, equipment?.EquipmentStatus, StringComparison.OrdinalIgnoreCase))
                ?? Statuses[0];

            ClearErrors();

            FormCard.Visibility = Visibility.Visible;
            FormCard.BringIntoView();
            NameBox.Focus();
            NameBox.SelectAll();
        }

        private void HideForm()
        {
            validationActive = false;
            editing = null;
            ClearErrors();
            FormCard.Visibility = Visibility.Collapsed;
        }

        // ===================== INPUT FILTERS =====================

        private static bool IsLetterOrSpace(char c) => char.IsLetter(c) || c == ' ';

        private static bool IsSerialChar(char c) =>
            (c >= '0' && c <= '9') || SerialSeparators.IndexOf(c) >= 0;

        // Name + Brand: block anything that is not a letter or a space
        private void LettersOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(IsLetterOrSpace);
        }

        private void LettersOnly_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            string? text = GetPastedText(e);

            if (text == null || !text.All(IsLetterOrSpace))
                e.CancelCommand();
        }

        // Serial number: block letters and anything else except digits and - _ . /
        private void SerialBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(IsSerialChar);
        }

        private void SerialBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            string? text = GetPastedText(e);

            if (text == null || !text.All(IsSerialChar))
                e.CancelCommand();
        }

        // Only digits can be typed or pasted into Quantity
        private void QuantityBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void QuantityBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            string? text = GetPastedText(e);

            if (text == null || !text.All(char.IsDigit))
                e.CancelCommand();
        }

        private static string? GetPastedText(DataObjectPastingEventArgs e) =>
            e.DataObject.GetDataPresent(DataFormats.UnicodeText)
                ? e.DataObject.GetData(DataFormats.UnicodeText) as string
                : null;

        // ===================== VALIDATION =====================

        private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (validationActive) ValidateName();
        }

        private void BrandBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (validationActive) ValidateBrand();
        }

        private void CategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (validationActive) ValidateCategory();
        }

        private void SerialBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (validationActive) ValidateSerial();
        }

        private void QuantityBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (validationActive) ValidateQuantity();
        }

        private bool ValidateForm()
        {
            validationActive = true;

            // run every check so all problems show at once
            bool nameOk = ValidateName();
            bool categoryOk = ValidateCategory();
            bool brandOk = ValidateBrand();
            bool serialOk = ValidateSerial();
            bool quantityOk = ValidateQuantity();

            if (!nameOk) NameBox.Focus();
            else if (!categoryOk) CategoryBox.Focus();
            else if (!brandOk) BrandBox.Focus();
            else if (!serialOk) SerialBox.Focus();
            else if (!quantityOk) QuantityBox.Focus();

            return nameOk && categoryOk && brandOk && serialOk && quantityOk;
        }

        private bool ValidateName() => SetError(NameBox, NameError, CheckName());
        private bool ValidateCategory() => SetError(CategoryBox, CategoryError, CheckCategory());
        private bool ValidateBrand() => SetError(BrandBox, BrandError, CheckBrand());
        private bool ValidateSerial() => SetError(SerialBox, SerialError, CheckSerial());
        private bool ValidateQuantity() => SetError(QuantityBox, QuantityError, CheckQuantity());

        // Required. Letters and spaces only.
        private string? CheckName()
        {
            string value = NameBox.Text.Trim();

            if (value.Length == 0)
                return "Equipment name is required.";
            if (value.Length < MinNameLength)
                return $"Name must be at least {MinNameLength} characters.";
            if (value.Length > MaxNameLength)
                return $"Name can't be longer than {MaxNameLength} characters.";
            if (!LettersOnlyPattern.IsMatch(value))
                return "Name can only contain letters and spaces (no numbers or special characters).";

            return null;
        }

        // Required. Must be picked from the list.
        private string? CheckCategory()
        {
            if (CategoryBox.SelectedItem is not string value || string.IsNullOrWhiteSpace(value))
                return "Please select a category.";

            return null;
        }

        // Optional field, but if filled in it must be letters and spaces only
        private string? CheckBrand()
        {
            string value = BrandBox.Text.Trim();

            if (value.Length == 0)
                return null;
            if (value.Length < MinBrandLength)
                return $"Brand must be at least {MinBrandLength} characters.";
            if (value.Length > MaxBrandLength)
                return $"Brand can't be longer than {MaxBrandLength} characters.";
            if (!LettersOnlyPattern.IsMatch(value))
                return "Brand can only contain letters and spaces (no numbers or special characters).";

            return null;
        }

        // Optional field, but if filled in it must be numbers only (no letters) and unique
        private string? CheckSerial()
        {
            string value = SerialBox.Text.Trim();

            if (value.Length == 0)
                return null;
            if (value.Any(char.IsLetter))
                return "Serial number can't contain letters. Use numbers only.";
            if (value.Length < MinSerialLength)
                return $"Serial number must be at least {MinSerialLength} characters.";
            if (!SerialPattern.IsMatch(value))
                return "Start with a number and use only numbers, dashes, dots, slashes or underscores.";

            bool duplicate = allEquipment.Any(x =>
                x.EquipmentID != editing?.EquipmentID &&
                string.Equals(x.SerialNumber?.Trim(), value, StringComparison.OrdinalIgnoreCase));

            return duplicate ? "This serial number is already used by another item." : null;
        }

        private string? CheckQuantity()
        {
            string value = QuantityBox.Text.Trim();

            if (value.Length == 0)
                return "Quantity is required.";

            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int quantity) ||
                quantity > MaxQuantity)
                return $"Enter a whole number from 0 to {MaxQuantity:N0}.";

            return null;
        }

        // Shows or clears the red border + message under a field. Returns true when valid.
        private static bool SetError(Control input, TextBlock label, string? message)
        {
            bool valid = message == null;

            input.Tag = valid ? null : "Error";
            label.Text = message ?? "";
            label.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;

            return valid;
        }

        private void ClearErrors()
        {
            SetError(NameBox, NameError, null);
            SetError(CategoryBox, CategoryError, null);
            SetError(BrandBox, BrandError, null);
            SetError(SerialBox, SerialError, null);
            SetError(QuantityBox, QuantityError, null);
        }

        // ===================== CREATE + UPDATE =====================

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateForm())
            {
                ShowToast(ToastKind.Warning, "Please check the form", "Fix the highlighted fields and try again.");
                return;
            }

            string name = NameBox.Text.Trim();
            string category = (CategoryBox.SelectedItem as string ?? "").Trim();
            string? brand = NullIfEmpty(BrandBox.Text);
            string? serial = NullIfEmpty(SerialBox.Text);
            int quantity = int.Parse(QuantityBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
            string status = StatusBox.SelectedItem as string ?? Statuses[0];

            var current = editing;
            bool isNew = current == null;

            if (current != null && !HasChanges(current, name, category, brand, serial, quantity, status))
            {
                HideForm();
                ShowToast(ToastKind.Info, "No changes", "Nothing was changed, so nothing was saved.");
                return;
            }

            SetSaving(true);

            try
            {
                bool saved;

                // The service saves to SQL Server AND writes the single MongoDB log entry.
                if (current == null)
                {
                    // CREATE
                    saved = await equipmentService.AddEquipmentAsync(new Equipment
                    {
                        EquipmentName = name,
                        Category = category,
                        Brand = brand,
                        SerialNumber = serial,
                        Quantity = quantity,
                        EquipmentStatus = status
                    });
                }
                else
                {
                    // UPDATE
                    saved = await equipmentService.UpdateEquipmentAsync(new Equipment
                    {
                        EquipmentID = current.EquipmentID,
                        EquipmentName = name,
                        Category = category,
                        Brand = brand,
                        SerialNumber = serial,
                        Quantity = quantity,
                        EquipmentStatus = status,
                        DateAdded = current.DateAdded
                    });
                }

                if (!saved)
                {
                    ShowToast(ToastKind.Warning, "Not saved", "Nothing was saved. The equipment may no longer exist.");
                    return;
                }

                HideForm();

                ShowToast(ToastKind.Success,
                          isNew ? "Equipment added" : "Equipment updated",
                          isNew
                              ? $"\"{name}\" was added to the inventory."
                              : $"\"{name}\" was updated successfully.");

                await LoadEquipmentAsync();
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // unique index on SerialNumber (if you have one) rejected the row
                validationActive = true;
                SetError(SerialBox, SerialError, "This serial number is already used by another item.");
                SerialBox.Focus();
                ShowToast(ToastKind.Error, "Duplicate serial number", "Another equipment item already uses that serial number.");
            }
            catch (SqlException ex)
            {
                ShowToast(ToastKind.Error, "Database error", Shorten(ex.Message));
            }
            catch (Exception ex)
            {
                ShowToast(ToastKind.Error, "Something went wrong", Shorten(ex.Message));
            }
            finally
            {
                SetSaving(false);
            }
        }

        private void SetSaving(bool saving)
        {
            SaveButton.IsEnabled = !saving;
            CancelButton.IsEnabled = !saving;
            SaveButton.Content = saving
                ? "Saving..."
                : (editing == null ? "Save Equipment" : "Save Changes");
        }

        private static bool HasChanges(Equipment current, string name, string category,
                                       string? brand, string? serial, int quantity, string status) =>
            current.EquipmentName != name ||
            current.Category != category ||
            (current.Brand ?? "") != (brand ?? "") ||
            (current.SerialNumber ?? "") != (serial ?? "") ||
            current.Quantity != quantity ||
            !string.Equals(current.EquipmentStatus, status, StringComparison.OrdinalIgnoreCase);

        // ===================== DELETE =====================

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not Equipment equipment)
                return;

            pendingDelete = equipment;
            ConfirmMessage.Text =
                $"Are you sure you want to delete \"{equipment.EquipmentName}\"? This action cannot be undone.";

            ConfirmOverlay.Visibility = Visibility.Visible;
            ConfirmCancelButton.Focus();
        }

        private void ConfirmCancel_Click(object sender, RoutedEventArgs e) => CloseConfirm();

        private void ConfirmOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // only when the dark background itself is clicked, not the dialog card
            if (ReferenceEquals(e.OriginalSource, ConfirmOverlay))
                CloseConfirm();
        }

        private void CloseConfirm()
        {
            pendingDelete = null;
            ConfirmOverlay.Visibility = Visibility.Collapsed;
        }

        private async void ConfirmDelete_Click(object sender, RoutedEventArgs e)
        {
            var equipment = pendingDelete;
            if (equipment == null) return;

            ConfirmDeleteButton.IsEnabled = false;
            ConfirmCancelButton.IsEnabled = false;

            try
            {
                // The service deletes from SQL Server AND writes the single MongoDB log entry.
                bool deleted = await equipmentService.DeleteEquipmentAsync(equipment.EquipmentID);
                CloseConfirm();

                if (!deleted)
                {
                    ShowToast(ToastKind.Warning, "Not deleted", "Nothing was deleted. The equipment may already be gone.");
                    await LoadEquipmentAsync();
                    return;
                }

                if (editing?.EquipmentID == equipment.EquipmentID)
                    HideForm();

                ShowToast(ToastKind.Success, "Equipment deleted", $"\"{equipment.EquipmentName}\" was removed from the inventory.");

                await LoadEquipmentAsync();
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                // foreign key: the item is referenced by issue records/requests
                CloseConfirm();
                ShowToast(ToastKind.Error, "Can't delete this equipment",
                          "It is used by issue reports or equipment requests. Remove those records first.");
            }
            catch (SqlException ex)
            {
                CloseConfirm();
                ShowToast(ToastKind.Error, "Database error", Shorten(ex.Message));
            }
            catch (Exception ex)
            {
                CloseConfirm();
                ShowToast(ToastKind.Error, "Something went wrong", Shorten(ex.Message));
            }
            finally
            {
                ConfirmDeleteButton.IsEnabled = true;
                ConfirmCancelButton.IsEnabled = true;
            }
        }

        // ===================== KEYBOARD =====================

        private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;

            if (ConfirmOverlay.Visibility == Visibility.Visible)
            {
                CloseConfirm();
                e.Handled = true;
            }
            else if (FormCard.Visibility == Visibility.Visible &&
                     !CategoryBox.IsDropDownOpen && !StatusBox.IsDropDownOpen)
            {
                HideForm();
                e.Handled = true;
            }
        }

        private static string? NullIfEmpty(string? value)
        {
            value = value?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        // ===================== TOAST NOTIFICATIONS =====================

        private enum ToastKind { Success, Error, Warning, Info }

        private static SolidColorBrush BrushFrom(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            brush.Freeze();
            return brush;
        }

        private static string Shorten(string text, int max = 140)
        {
            text = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return text.Length <= max ? text : text[..max].TrimEnd() + "...";
        }

        // Slides in at the top-right, stays a few seconds (pauses while hovered), then slides out.
        private void ShowToast(ToastKind kind, string title, string message)
        {
            var (accent, soft, glyph) = kind switch
            {
                ToastKind.Success => ("#16A34A", "#E8F7EE", "\u2713"),
                ToastKind.Error => ("#DC2626", "#FEE2E2", "\u2715"),
                ToastKind.Warning => ("#EA580C", "#FFF2E5", "!"),
                _ => ("#2563EB", "#EAF1FF", "i")
            };

            var icon = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(16),
                Background = BrushFrom(soft),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = glyph,
                    Foreground = BrushFrom(accent),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            var texts = new StackPanel { Margin = new Thickness(12, 0, 8, 0) };
            texts.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFrom("#111827")
            });
            texts.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 12.5,
                Foreground = BrushFrom("#6B7280"),
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 72,
                Margin = new Thickness(0, 3, 0, 0)
            });

            var closeButton = new Button
            {
                Content = new TextBlock { Text = "\u2715", FontSize = 11 },
                Style = (Style)Resources["IconButton"],
                Width = 26,
                Height = 26,
                VerticalAlignment = VerticalAlignment.Top,
                ToolTip = "Dismiss"
            };

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(texts, 1);
            Grid.SetColumn(closeButton, 2);
            layout.Children.Add(icon);
            layout.Children.Add(texts);
            layout.Children.Add(closeButton);

            var translate = new TranslateTransform(380, 0);

            var toast = new Border
            {
                Width = 360,
                Margin = new Thickness(0, 0, 0, 10),
                Padding = new Thickness(14),
                Background = Brushes.White,
                BorderBrush = BrushFrom("#E5E7EB"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Opacity = 0,
                RenderTransform = translate,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 24,
                    ShadowDepth = 6,
                    Direction = 270,
                    Opacity = 0.18,
                    Color = Colors.Black
                },
                Child = layout
            };

            var timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(kind == ToastKind.Error ? 6 : 4)
            };

            bool closing = false;

            void Dismiss()
            {
                if (closing) return;
                closing = true;
                timer.Stop();

                var slide = new DoubleAnimation(380, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                slide.Completed += (_, _) => ToastHost.Children.Remove(toast);

                translate.BeginAnimation(TranslateTransform.XProperty, slide);
                toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
            }

            timer.Tick += (_, _) => Dismiss();
            closeButton.Click += (_, _) => Dismiss();
            toast.MouseEnter += (_, _) => { if (!closing) timer.Stop(); };
            toast.MouseLeave += (_, _) => { if (!closing) { timer.Stop(); timer.Start(); } };

            // keep at most 4 toasts on screen
            while (ToastHost.Children.Count >= 4)
                ToastHost.Children.RemoveAt(0);

            ToastHost.Children.Add(toast);

            translate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(280))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));

            timer.Start();
        }
    }
}