using STI_College_Equipment_Inventory_and_Issue_Report.Models;
using STI_College_Equipment_Inventory_and_Issue_Report.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Views.Pages
{
    public partial class DashboardPage : Page
    {
        private void ActivityGrid_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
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

        private readonly Equipment_Service equipmentService = new();
        private readonly Activity_Log_Service activityLogService = new();

        // TODO: replace with the logged-in user once you have a login/session
        private const string CurrentUser = "Administrator";

        private const double ChartHeight = 150;  // must match the plot area Height in the XAML
        private const int MaxAlertsShown = 5;
        private const int TopCount = 5;

        // Activity Logs: filter / sort / paging
        private const string AllMonths = "All months";

        private List<Activity_Log> allLogs = new();
        private int currentPage = 1;
        private int pageSize = 10;

        // stops ComboBox events from firing while the page is still being built
        private bool suppressEvents = true;

        // Activity log wording -> chart series
        private static readonly HashSet<string> InActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Equipment Added", "Equipment Returned", "Maintenance Completed", "Equipment Repaired"
        };

        private static readonly HashSet<string> OutActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Equipment Issued", "Maintenance Reported", "Equipment Deleted"
        };

        private enum AlertFilter { All, Maintenance, OutOfStock }

        private sealed record CategoryStat(
            string Name, int Items, int Units, int Issued, int Maintenance, int OutOfStock);

        private List<Equipment> equipment = new();
        private bool showHeatmap = true;
        private AlertFilter alertFilter = AlertFilter.All;

        // prevents two loads from running at the same time
        private bool isLoading;

        public ObservableCollection<ActivityItem> Activities { get; set; }

        public DashboardPage()
        {
            InitializeComponent();

            Activities = new ObservableCollection<ActivityItem>();
            DataContext = this;

            ApplyViewToggle();
            ApplyAlertChips();

            // Load the data from SQL Server and MongoDB
            // every time the Dashboard page is opened.
            Loaded += DashboardPage_Loaded;

            suppressEvents = false;
        }

        private async void DashboardPage_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDashboardAsync();
        }

        // Loads SQL Server (equipment) and MongoDB (activity logs) at the same time.
        // Each loader catches its own errors, so one failing does not block the other.
        private async Task LoadDashboardAsync()
        {
            if (isLoading) return;

            try
            {
                isLoading = true;

                GreetingText.Text = $"{GetGreeting()}, {CurrentUser}";

                await Task.WhenAll(LoadEquipmentAsync(), LoadActivitiesAsync());
            }
            finally
            {
                isLoading = false;
            }
        }

        private static string GetGreeting()
        {
            int hour = DateTime.Now.Hour;
            return hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        }

        // ===================== EQUIPMENT (SQL Server) =====================

        private async Task LoadEquipmentAsync()
        {
            try
            {
                equipment = await equipmentService.GetAllEquipmentAsync();

                RenderStats();
                RenderCategories();
                RenderAlerts();
                RenderTopEquipment();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to load equipment data.\n\n{ex.Message}",
                    "Dashboard Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private static bool IsStatus(Equipment e, string status) =>
            string.Equals(e.EquipmentStatus, status, StringComparison.OrdinalIgnoreCase);

        private static string Units(int n) => n == 1 ? "1 unit" : $"{n:N0} units";

        private static string ItemsLabel(int n) => n == 1 ? "1 item" : $"{n:N0} items";

        // ---------- stats strip ----------

        private void RenderStats()
        {
            // Items = rows in the Equipment table (same number as the Equipment page).
            // Units = sum of Quantity.
            int items = equipment.Count;
            int units = equipment.Sum(e => e.Quantity);

            int availableItems = equipment.Count(e => IsStatus(e, "Available"));
            int issuedItems = equipment.Count(e => IsStatus(e, "Issued"));
            int maintenanceItems = equipment.Count(e => IsStatus(e, "Under Maintenance"));

            int availableUnits = equipment.Where(e => IsStatus(e, "Available")).Sum(e => e.Quantity);
            int issuedUnits = equipment.Where(e => IsStatus(e, "Issued")).Sum(e => e.Quantity);
            int maintenanceUnits = equipment.Where(e => IsStatus(e, "Under Maintenance")).Sum(e => e.Quantity);

            int categories = equipment
                .Select(e => (e.Category ?? "").Trim())
                .Where(c => c.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            int[] share = SharePercents(items, availableItems, issuedItems, maintenanceItems);

            TotalText.Text = items.ToString("N0");
            TotalPillText.Text = categories == 1 ? "1 category" : $"{categories} categories";

            UnitsText.Text = units.ToString("N0");
            UnitsPillText.Text = items > 0
                ? $"avg {units / (double)items:0.#} / item"
                : "avg 0 / item";

            AvailableText.Text = availableItems.ToString("N0");
            AvailablePillText.Text = $"{share[0]}%";
            AvailableSub.Text = $"Ready for use · {Units(availableUnits)}";

            IssuedText.Text = issuedItems.ToString("N0");
            IssuedPillText.Text = $"{share[1]}%";
            IssuedSub.Text = $"Currently in use · {Units(issuedUnits)}";

            MaintenanceText.Text = maintenanceItems.ToString("N0");
            MaintenancePillText.Text = $"{share[2]}%";
            MaintenanceSub.Text = $"Under repair · {Units(maintenanceUnits)}";
        }

        // Whole-number percentages of `total` that always add up to 100 (largest remainder method).
        // Returns one value per entry in `parts`.
        private static int[] SharePercents(int total, params int[] parts)
        {
            var result = new int[parts.Length];
            if (total <= 0) return result;

            // last slot catches anything that is not one of the listed statuses
            int other = Math.Max(0, total - parts.Sum());
            int[] all = parts.Append(other).ToArray();
            int sum = all.Sum();

            int[] floors = all.Select(p => p * 100 / sum).ToArray();
            int remaining = 100 - floors.Sum();

            var order = Enumerable.Range(0, all.Length)
                .OrderByDescending(i => all[i] * 100 % sum)
                .ToList();

            for (int k = 0; k < remaining; k++)
                floors[order[k]]++;

            Array.Copy(floors, result, parts.Length);
            return result;
        }

        // ---------- category heatmap / list ----------

        private void ViewToggle_Click(object sender, RoutedEventArgs e)
        {
            showHeatmap = ReferenceEquals(sender, HeatmapButton);
            ApplyViewToggle();
        }

        private void ApplyViewToggle()
        {
            TileHost.Visibility = showHeatmap ? Visibility.Visible : Visibility.Collapsed;
            CategoryListHost.Visibility = showHeatmap ? Visibility.Collapsed : Visibility.Visible;

            SetChip(HeatmapButton, showHeatmap, null);
            SetChip(ListButton, !showHeatmap, null);
        }

        private void RenderCategories()
        {
            TileHost.Children.Clear();
            CategoryListHost.Children.Clear();

            var stats = equipment
                .Where(e => !string.IsNullOrWhiteSpace(e.Category))
                .GroupBy(e => (e.Category ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new CategoryStat(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.Quantity),
                    g.Count(x => IsStatus(x, "Issued")),
                    g.Count(x => IsStatus(x, "Under Maintenance")),
                    g.Count(x => x.Quantity == 0)))
                .OrderByDescending(s => s.Units)
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool any = stats.Count > 0;
            CategoryEmptyText.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            LegendPanel.Visibility = any ? Visibility.Visible : Visibility.Collapsed;

            int maxUnits = any ? stats.Max(s => s.Units) : 0;
            int totalUnits = stats.Sum(s => s.Units);

            foreach (var s in stats)
            {
                TileHost.Children.Add(BuildTile(s, maxUnits));
                CategoryListHost.Children.Add(BuildCategoryRow(s, totalUnits));
            }
        }

        private static byte Lerp(byte a, byte b, double t) =>
            (byte)Math.Round(a + (b - a) * t);

        private static UIElement BuildTile(CategoryStat s, int maxUnits)
        {
            // log scale so one huge quantity doesn't wash out every other tile
            double t = maxUnits > 0 ? Math.Log(1 + s.Units) / Math.Log(1 + maxUnits) : 0;

            Color low = Color.FromRgb(0xDB, 0xE4, 0xFF);
            Color high = Color.FromRgb(0x1D, 0x4E, 0xD8);
            Color fill = Color.FromRgb(Lerp(low.R, high.R, t), Lerp(low.G, high.G, t), Lerp(low.B, high.B, t));

            Brush textBrush = t > 0.5 ? Brushes.White : Hex("#1E3A8A");

            var badges = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            if (s.Issued > 0) badges.Children.Add(Badge("I", "#2563EB"));
            if (s.Maintenance > 0) badges.Children.Add(Badge("M", "#EA580C"));
            if (s.OutOfStock > 0) badges.Children.Add(Badge("!", "#DC2626"));

            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            labels.Children.Add(new TextBlock
            {
                Text = s.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = textBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            labels.Children.Add(new TextBlock
            {
                Text = $"{ItemsLabel(s.Items)} · {Units(s.Units)}",
                FontSize = 11,
                Foreground = textBrush,
                Opacity = 0.85,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            });

            var content = new Grid();
            content.Children.Add(badges);
            content.Children.Add(labels);

            return new Border
            {
                Width = 140,
                Height = 88,
                Margin = new Thickness(0, 0, 10, 10),
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(fill),
                ToolTip = $"{s.Name}\n{ItemsLabel(s.Items)} · {Units(s.Units)}" +
                          (s.Issued > 0 ? $"\nIssued: {s.Issued}" : "") +
                          (s.Maintenance > 0 ? $"\nUnder maintenance: {s.Maintenance}" : "") +
                          (s.OutOfStock > 0 ? $"\nOut of stock: {s.OutOfStock}" : ""),
                Child = content
            };
        }

        private static Border Badge(string letter, string color) => new()
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = Brushes.White,
            Margin = new Thickness(4, 0, 0, 0),
            Child = new TextBlock
            {
                Text = letter,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Hex(color),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        private static UIElement BuildCategoryRow(CategoryStat s, int totalUnits)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var name = new TextBlock
            {
                Text = s.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Hex("#111827"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };

            var bar = new ProgressBar
            {
                Height = 8,
                Maximum = 100,
                Value = totalUnits > 0 ? s.Units * 100.0 / totalUnits : 0,
                Background = Hex("#E5E7EB"),
                Foreground = Hex("#123B70"),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var amount = new TextBlock
            {
                Text = $"{Units(s.Units)} · {ItemsLabel(s.Items)}",
                FontSize = 12.5,
                Foreground = Hex("#6B7280"),
                MinWidth = 140,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(bar, 1);
            Grid.SetColumn(amount, 2);
            row.Children.Add(name);
            row.Children.Add(bar);
            row.Children.Add(amount);

            return row;
        }

        // ---------- alerts ----------

        private void AlertChip_Click(object sender, RoutedEventArgs e)
        {
            alertFilter =
                ReferenceEquals(sender, MaintChip) ? AlertFilter.Maintenance :
                ReferenceEquals(sender, OutChip) ? AlertFilter.OutOfStock :
                AlertFilter.All;

            RenderAlerts();
        }

        private void ApplyAlertChips()
        {
            SetChip(AllChip, alertFilter == AlertFilter.All, "#F3F4F6");
            SetChip(MaintChip, alertFilter == AlertFilter.Maintenance, "#F3F4F6");
            SetChip(OutChip, alertFilter == AlertFilter.OutOfStock, "#F3F4F6");
        }

        private void RenderAlerts()
        {
            // Out of stock = Quantity 0.  Maintenance = status "Under Maintenance".
            var alerts = equipment
                .Where(e => e.Quantity == 0 || IsStatus(e, "Under Maintenance"))
                .OrderByDescending(e => e.Quantity == 0)
                .ThenBy(e => e.EquipmentName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int outCount = alerts.Count(e => e.Quantity == 0);
            int maintCount = alerts.Count - outCount;

            AllChip.Content = $"All · {alerts.Count}";
            MaintChip.Content = $"Maintenance · {maintCount}";
            OutChip.Content = $"Out of Stock · {outCount}";
            ApplyAlertChips();

            AlertBadgeText.Text = $"{alerts.Count} open";
            AlertBadge.Visibility = alerts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            IEnumerable<Equipment> source = alertFilter switch
            {
                AlertFilter.Maintenance => alerts.Where(e => e.Quantity != 0),
                AlertFilter.OutOfStock => alerts.Where(e => e.Quantity == 0),
                _ => alerts
            };

            var filtered = source.ToList();

            AlertHost.Children.Clear();

            if (filtered.Count == 0)
            {
                AlertHost.Children.Add(new TextBlock
                {
                    Text = "All clear. Nothing needs attention.",
                    FontSize = 12.5,
                    Foreground = Hex("#6B7280"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 24, 0, 24)
                });
                return;
            }

            foreach (var item in filtered.Take(MaxAlertsShown))
                AlertHost.Children.Add(BuildAlertRow(item));

            if (filtered.Count > MaxAlertsShown)
            {
                AlertHost.Children.Add(new TextBlock
                {
                    Text = $"+ {filtered.Count - MaxAlertsShown} more",
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Hex("#123B70"),
                    Margin = new Thickness(0, 12, 0, 0)
                });
            }
        }

        private static UIElement BuildAlertRow(Equipment item)
        {
            bool outOfStock = item.Quantity == 0;
            string accent = outOfStock ? "#DC2626" : "#EA580C";
            string soft = outOfStock ? "#FEE2E2" : "#FFF2E5";

            var icon = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(10),
                Background = Hex(soft),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "!",
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = Hex(accent),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            var texts = new StackPanel
            {
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            texts.Children.Add(new TextBlock
            {
                Text = item.EquipmentName,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Hex("#111827"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            texts.Children.Add(new TextBlock
            {
                Text = outOfStock
                    ? $"Out of stock · {item.Category}"
                    : $"Under maintenance · {Units(item.Quantity)}",
                FontSize = 12,
                Foreground = Hex("#6B7280"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(texts, 1);
            grid.Children.Add(icon);
            grid.Children.Add(texts);

            return new Border
            {
                BorderBrush = Hex("#F1F2F4"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 12, 0, 12),
                Child = grid
            };
        }

        // ---------- top equipment ----------

        private void RenderTopEquipment()
        {
            TopHost.Children.Clear();

            var top = equipment
                .OrderByDescending(e => e.Quantity)
                .ThenBy(e => e.EquipmentName, StringComparer.OrdinalIgnoreCase)
                .Take(TopCount)
                .ToList();

            TopEmptyText.Visibility = top.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var item in top)
            {
                string initial = string.IsNullOrWhiteSpace(item.EquipmentName)
                    ? "?"
                    : item.EquipmentName.Trim()[..1].ToUpperInvariant();

                var avatar = new Border
                {
                    Width = 38,
                    Height = 38,
                    CornerRadius = new CornerRadius(10),
                    Background = Hex("#EEF2FF"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = initial,
                        FontSize = 15,
                        FontWeight = FontWeights.Bold,
                        Foreground = Hex("#123B70"),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };

                var texts = new StackPanel
                {
                    Margin = new Thickness(12, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                texts.Children.Add(new TextBlock
                {
                    Text = item.EquipmentName,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Hex("#111827"),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                texts.Children.Add(new TextBlock
                {
                    Text = $"{item.Category} · {item.EquipmentStatus}",
                    FontSize = 12,
                    Foreground = Hex("#6B7280"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                });

                bool empty = item.Quantity == 0;
                var pill = new Border
                {
                    Background = Hex(empty ? "#FEE2E2" : "#E8F7EE"),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9, 3, 9, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = Units(item.Quantity),
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Hex(empty ? "#DC2626" : "#16A34A")
                    }
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(texts, 1);
                Grid.SetColumn(pill, 2);
                grid.Children.Add(avatar);
                grid.Children.Add(texts);
                grid.Children.Add(pill);

                TopHost.Children.Add(new Border
                {
                    BorderBrush = Hex("#F1F2F4"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(0, 10, 0, 10),
                    Child = grid
                });
            }
        }

        // ===================== ACTIVITY LOGS (MongoDB) =====================

        private async Task LoadActivitiesAsync()
        {
            try
            {
                allLogs = (await activityLogService.GetAllLogsAsync()).ToList();

                PopulateMonthFilter();
                currentPage = 1;
                RefreshActivities();

                RenderChart(allLogs);   // chart always uses all logs, not the filtered ones
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to load activity logs.\n\n{ex.Message}",
                    "Dashboard Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ---------- Activity Logs: month filter / sort / paging ----------

        private void PopulateMonthFilter()
        {
            string? previous = MonthFilter.SelectedItem as string;

            var months = allLogs
                .Select(l => l.DateCreated.ToLocalTime())
                .Select(d => new DateTime(d.Year, d.Month, 1))
                .Distinct()
                .OrderByDescending(d => d)
                .Select(d => d.ToString("MMMM yyyy", CultureInfo.InvariantCulture))
                .ToList();

            months.Insert(0, AllMonths);

            bool wasSuppressed = suppressEvents;
            suppressEvents = true;
            MonthFilter.ItemsSource = months;
            MonthFilter.SelectedItem = previous != null && months.Contains(previous) ? previous : AllMonths;
            suppressEvents = wasSuppressed;
        }

        private void RefreshActivities()
        {
            IEnumerable<Activity_Log> query = allLogs;

            // month filter
            if (MonthFilter.SelectedItem is string month && month != AllMonths)
            {
                var target = DateTime.ParseExact(month, "MMMM yyyy", CultureInfo.InvariantCulture);
                query = query.Where(l =>
                {
                    var d = l.DateCreated.ToLocalTime();
                    return d.Year == target.Year && d.Month == target.Month;
                });
            }

            // sort
            bool newestFirst = SortOrder.SelectedIndex != 1;
            query = newestFirst
                ? query.OrderByDescending(l => l.DateCreated)
                : query.OrderBy(l => l.DateCreated);

            var list = query.ToList();

            // paging
            int total = list.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            currentPage = Math.Clamp(currentPage, 1, totalPages);

            int skip = (currentPage - 1) * pageSize;

            Activities.Clear();
            foreach (var log in list.Skip(skip).Take(pageSize))
            {
                DateTime local = log.DateCreated.ToLocalTime();

                Activities.Add(new ActivityItem
                {
                    Equipment = log.EquipmentName,
                    Activity = log.Action,
                    PerformedBy = log.UserName,
                    Date = local.ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture),
                    Time = local.ToString("h:mm tt", CultureInfo.InvariantCulture)
                });
            }

            // footer
            int shown = Activities.Count;
            PageInfoText.Text = total == 0
                ? "Showing 0 of 0"
                : $"Showing {skip + 1}–{skip + shown} of {total:N0}";
            PageText.Text = $"Page {currentPage} of {totalPages}";
            PrevButton.IsEnabled = currentPage > 1;
            NextButton.IsEnabled = currentPage < totalPages;
            ActivityEmptyText.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MonthFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressEvents) return;
            currentPage = 1;
            RefreshActivities();
        }

        private void SortOrder_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressEvents) return;
            currentPage = 1;
            RefreshActivities();
        }

        private void PageSizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressEvents) return;

            if (PageSizeBox.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int size))
            {
                pageSize = size;
                currentPage = 1;
                RefreshActivities();
            }
        }

        private void PrevPage_Click(object sender, RoutedEventArgs e)
        {
            currentPage--;
            RefreshActivities();
        }

        private void NextPage_Click(object sender, RoutedEventArgs e)
        {
            currentPage++;
            RefreshActivities();
        }

        // 7 days of "in" (added/returned/repaired) vs "out" (issued/maintenance/deleted) activity
        private void RenderChart(List<Activity_Log> logs)
        {
            ChartBars.Children.Clear();
            ChartLabels.Children.Clear();

            var local = logs
                .Select(l => (Date: l.DateCreated.ToLocalTime().Date, Action: l.Action ?? ""))
                .ToList();

            DateTime today = DateTime.Today;

            var days = Enumerable.Range(0, 7)
                .Select(i => today.AddDays(i - 6))
                .Select(d => (
                    Day: d,
                    In: local.Count(x => x.Date == d && InActions.Contains(x.Action)),
                    Out: local.Count(x => x.Date == d && OutActions.Contains(x.Action))))
                .ToList();

            int max = days.Max(d => Math.Max(d.In, d.Out));
            ChartEmptyText.Visibility = max == 0 ? Visibility.Visible : Visibility.Collapsed;

            // axis top is always a multiple of 4 so the middle label is a whole number
            int top = max <= 4 ? 4 : (int)Math.Ceiling(max / 4.0) * 4;
            YMaxText.Text = top.ToString("N0");
            YMidText.Text = (top / 2).ToString("N0");

            foreach (var d in days)
            {
                var bars = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                bars.Children.Add(Bar(d.In, top, "#4F6EF7", new Thickness(0, 0, 4, 0)));
                bars.Children.Add(Bar(d.Out, top, "#A78BFA", new Thickness(0)));

                ChartBars.Children.Add(new Grid
                {
                    Background = Brushes.Transparent,
                    ToolTip = $"{d.Day:MMM d, yyyy}\nIn: {d.In}\nOut: {d.Out}",
                    Children = { bars }
                });

                ChartLabels.Children.Add(new TextBlock
                {
                    Text = d.Day.ToString("MMM d"),
                    FontSize = 11,
                    FontWeight = d.Day == today ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = Hex(d.Day == today ? "#111827" : "#6B7280"),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
        }

        private static Border Bar(int value, int top, string color, Thickness margin) => new()
        {
            Width = 16,
            Height = value <= 0 ? 0 : Math.Max(4, value / (double)top * ChartHeight),
            Background = Hex(color),
            CornerRadius = new CornerRadius(4, 4, 0, 0),
            Margin = margin,
            VerticalAlignment = VerticalAlignment.Bottom
        };

        // ===================== HELPERS =====================

        private static SolidColorBrush Hex(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            brush.Freeze();
            return brush;
        }

        // Dark pill when active, otherwise transparent (or the given soft background)
        private static void SetChip(Button button, bool active, string? inactiveBackground)
        {
            button.Background = active
                ? Hex("#111827")
                : inactiveBackground == null ? Brushes.Transparent : Hex(inactiveBackground);

            button.Foreground = active ? Brushes.White : Hex("#374151");
        }
    }

    public class ActivityItem
    {
        public string Equipment { get; set; } = string.Empty;

        public string Activity { get; set; } = string.Empty;

        public string PerformedBy { get; set; } = string.Empty;

        public string Date { get; set; } = string.Empty;

        public string Time { get; set; } = string.Empty;
    }
}