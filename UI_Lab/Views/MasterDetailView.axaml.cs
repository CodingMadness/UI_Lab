using System;
using System.Collections;
using System.Collections.Specialized;

using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Metadata;

namespace UI_Lab.Views;

public partial class Master : StyledElement
{
    [GeneratedStyledProperty] public partial IEnumerable? Items { get; set; }

    [GeneratedStyledProperty(DefaultValue = "Name")]
    public partial string? Display { get; set; }
}

public partial class Details : StyledElement
{
    [GeneratedStyledProperty] public partial string? Items { get; set; }

    [GeneratedStyledProperty] public partial string? DisplayProperties { get; set; }
}

public class MasterDetailView : TemplatedControl
{
    private ListBox? _masterList;
    private ListBox? _detailList;
    private StackPanel? _detailHost;
    private StackPanel? _selectedHeader;
    private Master? _master;
    private Details? _details;

    [Content] public AvaloniaList<object> Areas { get; } = [];

    public MasterDetailView()
    {
        Areas.CollectionChanged += OnAreasChanged;
    }

    private void OnAreasChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems == null)
            return;

        foreach (var item in e.NewItems)
        {
            switch (item)
            {
                case Master master:
                    Attach(_master, master);
                    _master = master;
                    break;
                case Details details:
                    Attach(_details, details);
                    _details = details;
                    break;
            }
        }

        ApplyDynamicTemplates();
    }

    private void Attach(StyledElement? previous, StyledElement next)
    {
        if (previous != null)
        {
            previous.PropertyChanged -= OnAreaPropertyChanged;
            LogicalChildren.Remove(previous);
        }

        next.Bind(DataContextProperty, new Binding(nameof(DataContext)) { Source = this });
        next.PropertyChanged += OnAreaPropertyChanged;
        LogicalChildren.Add(next);
    }

    private void OnAreaPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Master.DisplayProperty
            || e.Property == Details.ItemsProperty
            || e.Property == Details.DisplayPropertiesProperty)
            ApplyDynamicTemplates();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_masterList != null)
            _masterList.SelectionChanged -= OnMasterSelectionChanged;

        _masterList = e.NameScope.Find<ListBox>("PART_MasterList");
        _detailList = e.NameScope.Find<ListBox>("PART_DetailList");
        _detailHost = e.NameScope.Find<StackPanel>("PART_DetailHost");
        _selectedHeader = e.NameScope.Find<StackPanel>("PART_SelectedHeader");

        if (_masterList != null)
            _masterList.SelectionChanged += OnMasterSelectionChanged;

        ApplyDynamicTemplates();
    }

    private void OnMasterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_detailHost != null)
            _detailHost.DataContext = _masterList?.SelectedItem;
    }

    private static bool IsNone(string? value) =>
        string.Equals(value, "None", StringComparison.OrdinalIgnoreCase);

    private void ApplyDynamicTemplates()
    {
        if (_masterList != null && _master != null)
        {
            _masterList.Bind(
                ItemsControl.ItemsSourceProperty,
                new Binding(nameof(Master.Items)) { Source = _master });

            if (!string.IsNullOrWhiteSpace(_master.Display))
                _masterList.ItemTemplate = IsNone(_master.Display)
                    ? BuildRawTemplate()
                    : BuildSinglePropertyTemplate(_master.Display);
        }

        var path = _details?.Items;
        var properties = _details?.DisplayProperties;
        var rawDetails = IsNone(properties);

        if (_detailList != null && !string.IsNullOrWhiteSpace(path))
        {
            _detailList.Bind(ItemsControl.ItemsSourceProperty, new Binding(path));
            _detailList.ItemTemplate = rawDetails || string.IsNullOrWhiteSpace(properties)
                ? BuildRawTemplate()
                : BuildMultiPropertyTemplate(properties);
        }

        if (_selectedHeader == null)
            return;

        _selectedHeader.Children.Clear();
        if (rawDetails || string.IsNullOrWhiteSpace(properties))
            return;

        foreach (var name in properties.Split(',',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, new Binding(name));
            _selectedHeader.Children.Add(block);
        }
    }

    private static IDataTemplate BuildRawTemplate()
    {
        return new FuncDataTemplate<object>((_, _) =>
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, new Binding());
            return block;
        });
    }

    private static IDataTemplate BuildSinglePropertyTemplate(string propertyName) =>
        new FuncDataTemplate<object>((_, _) =>
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, new Binding(propertyName));
            return block;
        });

    private static IDataTemplate BuildMultiPropertyTemplate(string properties)
    {
        var names = properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new FuncDataTemplate<object>((_, _) =>
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            foreach (var name in names)
            {
                var block = new TextBlock();
                block.Bind(TextBlock.TextProperty, new Binding(name));
                panel.Children.Add(block);
            }

            return panel;
        });
    }
}
