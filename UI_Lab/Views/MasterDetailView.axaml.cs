using System;
using System.Collections.Generic;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;

using DotNext;

namespace UI_Lab.Views;

public partial class MasterDetailView : TemplatedControl
{
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial IEnumerable<object>? MasterItems { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial object? SelectedItem { get; set; }

    [GeneratedStyledProperty]
    public partial string? MasterDisplay { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial string? DetailItemsPath { get; set; }

    [GeneratedStyledProperty] public partial string? DetailDisplayProperties { get; set; }

    private ListBox? _masterList;
    private ListBox? _detailList;
    private StackPanel? _selectedHeader;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _masterList = e.NameScope.Find<ListBox>("PART_MasterList");
        _detailList = e.NameScope.Find<ListBox>("PART_DetailList");
        _selectedHeader = e.NameScope.Find<StackPanel>("PART_SelectedHeader");
        ApplyDynamicTemplates();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MasterDisplayProperty
            || change.Property == DetailItemsPathProperty
            || change.Property == DetailDisplayPropertiesProperty)
            ApplyDynamicTemplates();
    }

    private void ApplyDynamicTemplates()
    {
         static string[] Split(string properties) => 
             properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        
        if (_masterList != null && !string.IsNullOrWhiteSpace(MasterDisplay))
            _masterList.ItemTemplate = BuildSinglePropertyTemplate(MasterDisplay);

        if (_detailList != null && !string.IsNullOrWhiteSpace(DetailItemsPath))
        {
            _detailList.Bind(ItemsControl.ItemsSourceProperty, new Binding(DetailItemsPath));
            if (!string.IsNullOrWhiteSpace(DetailDisplayProperties))
                _detailList.ItemTemplate = BuildMultiPropertyTemplate(DetailDisplayProperties);
        }

        if (_selectedHeader != null)
        {
            _selectedHeader.Children.Clear();
            if (!string.IsNullOrWhiteSpace(DetailDisplayProperties))
            {
                foreach (var name in Split(DetailDisplayProperties))
                {
                    var tb = new TextBlock();
                    tb.Bind(TextBlock.TextProperty, new Binding(name));
                    _selectedHeader.Children.Add(tb);
                }
            }
        }
    }

    private static IDataTemplate BuildSinglePropertyTemplate(string propertyName)
    {
        return new FuncDataTemplate<object>((item, _) =>
        {
            var tb = new TextBlock();
            tb.Bind(TextBlock.TextProperty, new Binding(propertyName));
            return tb;
        });
    }

    private static IDataTemplate BuildMultiPropertyTemplate(string properties)
    {
        var names = properties.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new FuncDataTemplate<object>((item, _) =>
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            foreach (var name in names)
            {
                var tb = new TextBlock();
                tb.Bind(TextBlock.TextProperty, new Binding(name));
                panel.Children.Add(tb);
            }

            return panel;
        });
    }
}
