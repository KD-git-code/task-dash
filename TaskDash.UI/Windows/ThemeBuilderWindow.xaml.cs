using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using TaskDash.Domain.Themes;
using TaskDash.UI.Themes;

namespace TaskDash.UI.Windows;

public partial class ThemeBuilderWindow : Window
{
    private bool _suppressEvents;
    public string? SavedThemeId { get; private set; }

    private static readonly string[] BaseQuickColors = { "#28282B", "#1E293B", "#0F172A", "#FBF9F5", "#F3F6F2", "#FFFFFF" };
    private static readonly string[] SecondaryQuickColors = { "#6366F1", "#3B6EA5", "#2F6F5E", "#8B5CF6", "#0EA5E9", "#10B981" };
    private static readonly string[] AccentQuickColors = { "#F43F5E", "#D95D39", "#C87D28", "#EC4899", "#F59E0B", "#84CC16" };

    public ThemeBuilderWindow(ThemeInfo? editTheme = null)
    {
        InitializeComponent();

        PopulatePresets();
        PopulateQuickDots(BaseDotsPanel, BaseHexBox, BaseQuickColors);
        PopulateQuickDots(SecondaryDotsPanel, SecondaryHexBox, SecondaryQuickColors);
        PopulateQuickDots(AccentDotsPanel, AccentHexBox, AccentQuickColors);

        if (editTheme != null)
        {
            _suppressEvents = true;
            NameBox.Text = editTheme.DisplayName;
            IsLightCheck.IsChecked = editTheme.IsLight;
            BaseHexBox.Text = editTheme.BaseHex;
            SecondaryHexBox.Text = editTheme.SecondaryHex;
            AccentHexBox.Text = editTheme.AccentHex;
            _suppressEvents = false;
        }
        else
        {
            _suppressEvents = true;
            NameBox.Text = "My Custom Theme";
            // Start from default theme colors
            var def = ThemeCatalog.Get(ThemeCatalog.DefaultId) ?? ThemeCatalog.BuiltIn[0];
            IsLightCheck.IsChecked = def.IsLight;
            BaseHexBox.Text = def.BaseHex;
            SecondaryHexBox.Text = def.SecondaryHex;
            AccentHexBox.Text = def.AccentHex;
            _suppressEvents = false;
        }

        UpdateLivePreview();
    }

    private void PopulatePresets()
    {
        _suppressEvents = true;
        BasePresetCombo.ItemsSource = ThemeCatalog.BuiltIn;
        BasePresetCombo.SelectedIndex = 0;
        _suppressEvents = false;
    }

    private void PopulateQuickDots(StackPanel panel, TextBox targetBox, string[] colors)
    {
        panel.Children.Clear();
        foreach (var hex in colors)
        {
            var dot = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = ParseBrush(hex),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(0.5),
                Margin = new Thickness(3, 0, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = hex
            };
            var h = hex;
            dot.MouseLeftButtonUp += (_, _) =>
            {
                targetBox.Text = h;
            };
            panel.Children.Add(dot);
        }
    }

    private void BasePresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (BasePresetCombo.SelectedItem is ThemeInfo preset)
        {
            _suppressEvents = true;
            IsLightCheck.IsChecked = preset.IsLight;
            BaseHexBox.Text = preset.BaseHex;
            SecondaryHexBox.Text = preset.SecondaryHex;
            AccentHexBox.Text = preset.AccentHex;
            _suppressEvents = false;
            UpdateLivePreview();
        }
    }

    private void Field_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        UpdateLivePreview();
    }

    private void ColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents) return;
        UpdateLivePreview();
    }

    private void UpdateLivePreview()
    {
        var baseHex = BaseHexBox?.Text?.Trim() ?? "#28282B";
        var secHex = SecondaryHexBox?.Text?.Trim() ?? "#6366F1";
        var accHex = AccentHexBox?.Text?.Trim() ?? "#F43F5E";
        var isLight = IsLightCheck?.IsChecked == true;

        UpdateSwatch(BaseSwatch, baseHex);
        UpdateSwatch(SecondarySwatch, secHex);
        UpdateSwatch(AccentSwatch, accHex);

        if (PreviewCard != null)
        {
            PreviewCard.Background = ParseBrush(baseHex);
            PreviewCard.BorderBrush = ParseBrush(isLight ? "#E2E8F0" : "#3F3F46");

            var textPrimary = isLight ? "#0F172A" : "#F4F4F5";
            var textMuted = isLight ? "#64748B" : "#A1A1AA";

            if (PreviewTitle != null) PreviewTitle.Foreground = ParseBrush(textPrimary);
            if (PreviewMeta != null) PreviewMeta.Foreground = ParseBrush(textMuted);

            if (PreviewSecondaryBtn != null) PreviewSecondaryBtn.Background = ParseBrush(secHex);
            if (PreviewSecondaryText != null) PreviewSecondaryText.Foreground = Brushes.White;

            if (PreviewAccentBtn != null) PreviewAccentBtn.Background = ParseBrush(accHex);
            if (PreviewAccentText != null) PreviewAccentText.Foreground = Brushes.White;
        }
    }

    private static Brush ParseBrush(string hex)
    {
        try
        {
            if (ThemeCatalog.IsValidHex(hex))
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
        }
        catch { }
        return Brushes.Gray;
    }

    private static void UpdateSwatch(Border swatch, string hex)
    {
        if (swatch == null) return;
        swatch.Background = ParseBrush(hex);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (string.IsNullOrEmpty(name)) name = "custom-theme";
        var slug = GenerateSlug(name);

        var info = new ThemeInfo
        {
            Id = $"custom-{slug}",
            DisplayName = NameBox.Text.Trim(),
            Description = "Custom exported theme",
            BaseHex = BaseHexBox.Text.Trim(),
            SecondaryHex = SecondaryHexBox.Text.Trim(),
            AccentHex = AccentHexBox.Text.Trim(),
            IsLight = IsLightCheck.IsChecked == true,
            IsBuiltIn = false
        };

        var dlg = new SaveFileDialog
        {
            FileName = $"{slug}.tdtheme.json",
            Filter = "TaskDash Theme (*.tdtheme.json;*.json)|*.tdtheme.json;*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                var json = JsonSerializer.Serialize(info, options);
                File.WriteAllText(dlg.FileName, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to export theme: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "TaskDash Theme (*.tdtheme.json;*.json)|*.tdtheme.json;*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var json = File.ReadAllText(dlg.FileName);
                var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                var info = JsonSerializer.Deserialize<ThemeInfo>(json, options);
                if (info != null && ThemeCatalog.IsValidHex(info.BaseHex) && ThemeCatalog.IsValidHex(info.SecondaryHex) && ThemeCatalog.IsValidHex(info.AccentHex))
                {
                    _suppressEvents = true;
                    NameBox.Text = info.DisplayName;
                    IsLightCheck.IsChecked = info.IsLight;
                    BaseHexBox.Text = info.BaseHex;
                    SecondaryHexBox.Text = info.SecondaryHex;
                    AccentHexBox.Text = info.AccentHex;
                    _suppressEvents = false;
                    UpdateLivePreview();
                }
                else
                {
                    MessageBox.Show(this, "The selected file is not a valid TaskDash theme or contains invalid hex colors.", "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to import theme: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Please enter a valid theme name.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            NameBox.Focus();
            return;
        }

        var baseHex = BaseHexBox.Text?.Trim() ?? string.Empty;
        var secHex = SecondaryHexBox.Text?.Trim() ?? string.Empty;
        var accHex = AccentHexBox.Text?.Trim() ?? string.Empty;

        if (!ThemeCatalog.IsValidHex(baseHex) || !ThemeCatalog.IsValidHex(secHex) || !ThemeCatalog.IsValidHex(accHex))
        {
            MessageBox.Show(this, "All three color fields must be valid 7-character hex codes (e.g. #28282B).", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var slug = GenerateSlug(name);
        var id = $"custom-{slug}";

        var info = new ThemeInfo
        {
            Id = id,
            DisplayName = name,
            Description = "User custom theme",
            BaseHex = baseHex,
            SecondaryHex = secHex,
            AccentHex = accHex,
            IsLight = IsLightCheck.IsChecked == true,
            IsBuiltIn = false
        };

        if (ThemeRegistry.AddOrUpdateCustom(info))
        {
            ThemeManager.ReloadRegistry();
            ThemeManager.SetTheme(id);
            SavedThemeId = id;
            DialogResult = true;
            Close();
        }
        else
        {
            MessageBox.Show(this, "Failed to save custom theme. The ID might collide with a built-in theme.", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            try { DragMove(); } catch { }
    }

    private static string GenerateSlug(string name)
    {
        var chars = name.ToLowerInvariant()
            .Select(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '-')
            .ToArray();
        var slug = new string(chars);
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-');
    }
}
