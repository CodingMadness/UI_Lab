using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;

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

    private static bool IsNone(string? value) =>
        string.Equals(value, "None", StringComparison.OrdinalIgnoreCase);

    private static bool UsesIndex(string? properties) =>
        !string.IsNullOrWhiteSpace(properties)
        && properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(name => name.Equals("Index", StringComparison.OrdinalIgnoreCase));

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

    private sealed record IndexedRow(int Index, object? Item);

    private void OnMasterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_detailHost != null)
            _detailHost.DataContext = _masterList?.SelectedItem;

        ApplyDetails(_masterList?.SelectedItem);
    }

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

        FillHeader(_details?.DisplayProperties);
        ApplyDetails(_masterList?.SelectedItem);
    }

    private void ApplyDetails(object? selected)
    {
        if (_detailList == null || string.IsNullOrWhiteSpace(_details?.Items))
            return;

        var path = ResolveDetailPath(selected, _details.Items);
        var properties = _details.DisplayProperties;

        if (UsesIndex(properties))
        {
            var rows = new List<IndexedRow>();
            if (ReadPath(selected, path) is IEnumerable source)
            {
                var index = 0;
                rows.AddRange(from object? item in source select new IndexedRow(index++, item));
            }

            _detailList.ItemTemplate = BuildIndexedTemplate(properties!);
            _detailList.ItemsSource = rows;
            return;
        }

        _detailList.ItemTemplate = IsNone(properties) || string.IsNullOrWhiteSpace(properties)
            ? BuildRawTemplate()
            : BuildMultiPropertyTemplate(properties!);
        _detailList.Bind(ItemsControl.ItemsSourceProperty, new Binding(path));
    }

    private void FillHeader(string? properties)
    {
        if (_selectedHeader == null)
            return;

        _selectedHeader.Children.Clear();

        var selected = _masterList?.SelectedItem;
        if (selected == null)
            return;

        var names = string.IsNullOrWhiteSpace(properties) || IsNone(properties)
            ? []
            : properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(name => !IsNone(name) && !name.Equals("Index", StringComparison.OrdinalIgnoreCase))
                .ToArray();

        if (names.Length == 0 && _master?.Display is { } display && !IsNone(display))
            names = [display];

        foreach (var name in names)
        {
            var block = new TextBlock();
            BindText(block, name, selected);
            if (block.Text != null || block.IsSet(TextBlock.TextProperty))
                _selectedHeader.Children.Add(block);
        }
    }

    private static void BindText(TextBlock block, string? path, object? source)
    {
        if (source == null || string.IsNullOrWhiteSpace(path) || IsNone(path))
        {
            block.Bind(TextBlock.TextProperty, new Binding { Source = source });
            return;
        }

        if (source.GetType().GetProperty(path) == null)
            return;

        block.Bind(TextBlock.TextProperty, new Binding(path) { Source = source });
    }

    private static string ResolveDetailPath(object? item, string path)
    {
        if (item == null || item.GetType().GetProperty(path) != null)
            return path;

        if (path.Equals("Values", StringComparison.OrdinalIgnoreCase) && IsDictionaryEntry(item))
            return "Value";

        return path;
    }

    private static object? ReadPath(object? item, string path) =>
        item?.GetType().GetProperty(path)?.GetValue(item);

    private static bool IsDictionaryEntry(object item)
    {
        var type = item.GetType();
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);
    }

    private static IDataTemplate BuildIndexedTemplate(string properties)
    {
        var names = properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var valueNames = names
            .Where(name => !name.Equals("Index", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return new FuncDataTemplate<object>((item, _) =>
        {
            if (item is not IndexedRow row)
                return new Panel();

            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };

            if (names.Any(name => name.Equals("Index", StringComparison.OrdinalIgnoreCase)))
                panel.Children.Add(new TextBlock { Text = row.Index.ToString() });

            if (row.Item == null)
                return panel;

            if (valueNames.Length == 0)
            {
                var value = new TextBlock();
                BindText(value, null, row.Item);
                panel.Children.Add(value);
                return panel;
            }

            foreach (var name in valueNames)
            {
                var block = new TextBlock();
                BindText(block, name, row.Item);
                panel.Children.Add(block);
            }

            return panel;
        });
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
