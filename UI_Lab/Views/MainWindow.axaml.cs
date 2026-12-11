using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace UI_Lab.Views;

public sealed partial class HearthpwnDecks(string zenrowsApiKey, HttpClient http)
{
    public int PageNr { get; private set; } = 3;

    private async Task<string> GetHtmlAsync(string url, bool premium, CancellationToken ct)
    {
        var qs = HttpUtility.ParseQueryString("");
        qs["apikey"] = zenrowsApiKey;
        qs["url"] = url;
        qs["js_render"] = "true";
        if (premium)
            qs["premium_proxy"] = "true";

        using var response = await http.GetAsync($"https://api.zenrows.com/v1/?{qs}", HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<Dictionary<string, string>> FetchAsync(CancellationToken ct = default)
    {
        var listing = await GetHtmlAsync($"https://www.hearthpwn.com/decks?page={PageNr++}", premium: false, ct);

        var paths = DeckMatcher.Matches(listing)
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToList();

        var decks = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var path in paths)
        {
            var html = await GetHtmlAsync($"https://www.hearthpwn.com{path}", premium: true, ct);
            if (html.Length < 10_000 || !html.Contains("data-clipboard-text", StringComparison.Ordinal))
                html = await GetHtmlAsync($"https://www.hearthpwn.com{path}", premium: true, ct);

            var code = DeckCodeMatcher.Match(html).Groups[1].Value;
            if (code.Length == 0)
                continue;

            var title = WebUtility.HtmlDecode(
                Regex.Match(html, """<title>([^<]+)""").Groups[1].Value);
            var name = title
                .Replace(" - Hearthstone Decks", "", StringComparison.Ordinal)
                .Replace(" | Hearthstone", "", StringComparison.Ordinal)
                .Trim();

            decks[name.Length == 0 ? path : name] = code;

        }

        return decks;
    }

    [GeneratedRegex("""href="(/decks/\d+[^"]*)""")]
    private static partial Regex DeckMatcher { get; }

    [GeneratedRegex("""data-clipboard-text="([^"]+)""")]
    private static partial Regex DeckCodeMatcher { get; }
}

public partial class MainWindow : Window
{
    private const int MAX_PAGES_WANTED = 25;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {
        btn_1.IsEnabled = false;
        btn_1.Content = "Am Scrapping...Can take up to 5 minutes, so be patient!";
        var apiKey = "ce13183831474229f1c19ef9e98fb213b13e1f52";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(240) };
        var deckFinder = new HearthpwnDecks(apiKey, http);
        var decks = await deckFinder.FetchAsync();

        foreach (var (name, code) in decks)
            Console.WriteLine($"{name} = {code}");

        btn_1.IsEnabled = true;

        if (deckFinder.PageNr < MAX_PAGES_WANTED)
        {
            btn_1.Content = $"Page: {deckFinder.PageNr} done, continuing with next page";
            OnBtnClick(sender, e);
        }
    }
}
