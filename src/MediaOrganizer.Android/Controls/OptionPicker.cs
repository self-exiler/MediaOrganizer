using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using MediaOrganizer.Android.Platforms;
using MediaOrganizer.Shared.ViewModels;


using Button = Avalonia.Controls.Button;

namespace MediaOrganizer.Android.Controls;


public class OptionPicker : Button
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<OptionPicker, string?>(nameof(Title));

    public static readonly StyledProperty<IReadOnlyList<object?>?> OptionsProperty =
        AvaloniaProperty.Register<OptionPicker, IReadOnlyList<object?>?>(nameof(Options));

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<OptionPicker, int>(nameof(SelectedIndex), -1);

    public static readonly StyledProperty<int> SelectedValueProperty =
        AvaloniaProperty.Register<OptionPicker, int>(nameof(SelectedValue));

    private readonly TextBlock? _valueText;

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public IReadOnlyList<object?>? Options
    {
        get => GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    public int SelectedIndex
    {
        get => GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public int SelectedValue
    {
        get => GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public OptionPicker()
    {
        
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _valueText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var chevron = new PathIcon
        {
            Width = 16,
            Height = 16,
            Data = AppIcons.ChevronDown,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(chevron, 1);
        panel.Children.Add(_valueText);
        panel.Children.Add(chevron);
        Content = panel;
        UpdateDisplay();
    }

    protected override void OnClick()
    {
        base.OnClick();
        _ = PickAsync();
    }

    private async Task PickAsync()
    {
        try
        {
            var options = Options;
            if (options is null || options.Count == 0) return;

            var labels = new string[options.Count];
            for (var i = 0; i < options.Count; i++)
                labels[i] = options[i]?.ToString() ?? string.Empty;

            var picked = await AndroidOptionPicker.PickAsync(Title ?? string.Empty, labels, CurrentIndex(options));
            if (picked < 0 || picked >= options.Count) return; 
            if (!ReferenceEquals(Options, options)) return; 
            if (options[picked] is SettingsViewModel.IntOption number)
                SetCurrentValue(SelectedValueProperty, number.Value);
            else
                SetCurrentValue(SelectedIndexProperty, picked);
        }
        catch
        {
            
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OptionsProperty || change.Property == SelectedValueProperty
            || change.Property == SelectedIndexProperty)
            UpdateDisplay();
    }

    private int CurrentIndex(IReadOnlyList<object?> options)
    {
        if (options.Count == 0 || options[0] is not SettingsViewModel.IntOption) return SelectedIndex;
        for (var i = 0; i < options.Count; i++)
            if (options[i] is SettingsViewModel.IntOption number && number.Value == SelectedValue) return i;
        return -1;
    }

    private void UpdateDisplay()
    {
        if (_valueText is null) return;
        var options = Options;
        var idx = options is null ? -1 : CurrentIndex(options);
        var text = options is not null && idx >= 0 && idx < options.Count ? options[idx]?.ToString() : null;
        _valueText.Text = string.IsNullOrEmpty(text) ? "点击选择" : text;
        _valueText.Opacity = string.IsNullOrEmpty(text) ? 0.6 : 1;
    }
}
