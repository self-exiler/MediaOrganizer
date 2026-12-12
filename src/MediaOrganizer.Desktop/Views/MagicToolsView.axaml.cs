using Avalonia;
using Avalonia.Controls;

namespace MediaOrganizer.Desktop.Views;

public partial class MagicToolsView : UserControl
{
    
    private const double NarrowThreshold = 900;

    
    
    private bool _isNarrow;

    public MagicToolsView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isNarrow = Bounds.Width < NarrowThreshold;
        ApplyLayout(_isNarrow);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            var narrow = Bounds.Width < NarrowThreshold;
            if (narrow != _isNarrow)
            {
                _isNarrow = narrow;
                ApplyLayout(narrow);
            }
        }
    }

    private void ApplyLayout(bool narrow)
    {
        if (MainGrid is null || SamplePanel is null || ContentPanel is null || Splitter is null)
            return;

        if (narrow)
        {
            
            MainGrid.ColumnDefinitions.Clear();
            MainGrid.RowDefinitions = new RowDefinitions("Auto,*");

            Grid.SetColumn(SamplePanel, 0);
            Grid.SetRow(SamplePanel, 0);
            Grid.SetColumnSpan(SamplePanel, 1);
            Grid.SetRowSpan(SamplePanel, 1);

            Grid.SetColumn(Splitter, 0);
            Grid.SetRow(Splitter, 0);
            Splitter.IsVisible = false;

            Grid.SetColumn(ContentPanel, 0);
            Grid.SetRow(ContentPanel, 1);
            Grid.SetColumnSpan(ContentPanel, 1);
            Grid.SetRowSpan(ContentPanel, 1);
        }
        else
        {
            
            MainGrid.RowDefinitions.Clear();
            MainGrid.ColumnDefinitions = new ColumnDefinitions("260,Auto,*");

            Grid.SetColumn(SamplePanel, 0);
            Grid.SetRow(SamplePanel, 0);
            Grid.SetColumnSpan(SamplePanel, 1);
            Grid.SetRowSpan(SamplePanel, 1);

            Grid.SetColumn(Splitter, 1);
            Grid.SetRow(Splitter, 0);
            Splitter.IsVisible = true;

            Grid.SetColumn(ContentPanel, 2);
            Grid.SetRow(ContentPanel, 0);
            Grid.SetColumnSpan(ContentPanel, 1);
            Grid.SetRowSpan(ContentPanel, 1);
        }
    }
}
