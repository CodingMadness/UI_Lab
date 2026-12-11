using System;
using System.IO;
using System.Text.RegularExpressions;

using Avalonia.Controls;
using Avalonia.Interactivity;

using DotNext.Collections.Generic;

namespace UI_Lab.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {
        const string path = @"C:\Users\maho3\Desktop";
        await using var stream = File.OpenRead($"{path}\\hearthpwn page content.html");
        var reader = new StreamReader(stream);
        string pattern = "(/decks/[0-9]+-[^\"]*)\"";
        var content = reader.ReadToEnd();
        int i = 0;
        Regex.Matches(content, pattern).ForEach(x => Console.WriteLine(i++ + ". " + x.Value));
    }
}
