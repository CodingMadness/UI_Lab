using System;
using System.Collections.Generic;
using System.IO;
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
    public int PageNr { get; private set; } = 4;
    private readonly HashSet<string> _seenDeckIds = [with(StringComparer.Ordinal)];

    private async Task<string> GetHtmlAsync(string url, bool premium, CancellationToken ct)
    {
        var qs = HttpUtility.ParseQueryString("");
        qs["apikey"] = zenrowsApiKey;
        qs["url"] = url;
        qs["js_render"] = "true";
        qs["premium_proxy"] = premium.ToString();

        using var response = await http.GetAsync(
                        $"https://api.zenrows.com/v1/?{qs}",
                        HttpCompletionOption.ResponseHeadersRead,
                        ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<Dictionary<string, string>> FetchPageAsync(CancellationToken ct = default)
    {
        var listingUrl = $"https://www.hearthpwn.com/decks?page={PageNr}";
        var listing = await GetHtmlAsync(listingUrl, premium: true, ct);

        // listing can come back head-only; retry once if almost no deck links
        if (DeckMatcher.Count(listing) < 5)
            listing = await GetHtmlAsync(listingUrl, premium: true, ct);

        var paths = DeckMatcher.Matches(listing)
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .Where(p => _seenDeckIds.Add(DeckId(p)))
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

        // advance only after a successful page, and only if a next page exists
        if (NextPageMatcher.IsMatch(listing))
            PageNr++;

        return decks;
    }

    private static string DeckId(string path)
    {
        var m = DeckIdFinder.Match(path);
        return m.Success ? m.Groups[1].Value : path;
    }

    [GeneratedRegex("""href="(/decks/\d+[^"]*)""")]
    private static partial Regex DeckMatcher { get; }

    [GeneratedRegex("""data-clipboard-text="([^"]+)""")]
    private static partial Regex DeckCodeMatcher { get; }

    [GeneratedRegex("""rel="next""")]
    private static partial Regex NextPageMatcher { get; }

    [GeneratedRegex(@"/decks/(\d+)")]
    private static partial Regex DeckIdFinder { get; }
}

public partial class MainWindow : Window
{
    private const int MAX_PAGES_WANTED = 5;

    private HearthpwnDecks? DeckFinder { get; set; }

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {
        btn_1.IsEnabled = false;
        btn_1.Content = "Am Scrapping...Can take up to 5 minutes, so be patient!";
        const string apiKey = "ce13183831474229f1c19ef9e98fb213b13e1f52";
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(240) };
        string deckStringFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "deckcodes.txt");
        // await using var deckStringFile = File.OpenWrite(deckStringFilePath);
        await using var writer = new StreamWriter(deckStringFilePath, true);
        DeckFinder ??= new HearthpwnDecks(apiKey, http);

        while (DeckFinder.PageNr <= MAX_PAGES_WANTED)
        {
            var page = DeckFinder.PageNr;
            btn_1.Content = $"Page {page}...";
            var decks = await DeckFinder.FetchPageAsync();

            foreach (var (name, code) in decks)
            {
                writer.WriteLine($"{name} = {code}");
                Console.WriteLine($"Found: {DeckFinder.PageNr}. {name}");
            }

            // FetchPageAsync advances PageNr only when a next link exists.
            // If it did not advance, we are done.
            if (DeckFinder.PageNr == page)
                break;
        }

        btn_1.IsEnabled = true;
        btn_1.Content = "Done!";
    }
}
