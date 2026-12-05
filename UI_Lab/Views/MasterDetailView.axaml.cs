using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace UI_Lab.Views;

public partial class MasterDetailView : TemplatedControl
{
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial IEnumerable<object>? MasterItems { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial object? SelectedItem { get; set; }

    [GeneratedStyledProperty(DefaultValue = "Name")]
    public partial string? MasterDisplay { get; set; }

    [GeneratedStyledProperty(DefaultValue = "Items", DefaultBindingMode = BindingMode.TwoWay)]
    public partial string? DetailItemsPath { get; set; }

    [GeneratedStyledProperty]
    public partial string? DetailDisplayProperties { get; set; }
    
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        RebuildTemplates();
    }

    private void RebuildTemplates()
    {
        if (this.GetVisualChildren().FirstOrDefault() is not Grid root) return;

        var masterList = root.Children.OfType<ListBox>().FirstOrDefault();
        var detailList = root.Children.OfType<ListBox>().Skip(1).FirstOrDefault();

        if (MasterDisplay != null)
        {
            masterList?.ItemTemplate = BuildSinglePropertyTemplate(MasterDisplay);
        }

        if (DetailDisplayProperties != null)
        {
            detailList?.ItemTemplate = BuildMultiPropertyTemplate(DetailDisplayProperties);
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
