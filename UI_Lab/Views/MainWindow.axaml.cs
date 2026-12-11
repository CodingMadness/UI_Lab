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

using Replicant;

namespace UI_Lab.Views;

public sealed record Result(string Name, string Code, int PageNr);

public sealed partial class HearthPwnDeckScrapper()
{
    private const string ApiKey = "85703ef5fec859f1d0529887e8fdab1ced52866c";
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly HttpCache Cache = new(
        Path.Combine(LocalAppData, "UI_Lab", "http-cache"),
        new HttpClient { Timeout = TimeSpan.FromSeconds(240) },
        maxEntries: 500,
        maxRetries: 2,                          // 5xx / 408, not truncated bodies
        minFreshness: TimeSpan.FromHours(6),    // ZenRows sends no expiry
        cache404: false);

    private static readonly string DeckStringFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "deckcodes.txt");
    private static readonly StreamWriter Writer = new(DeckStringFilePath, true);
    private HashSet<string> _seenDeckIds = [with(StringComparer.Ordinal)];
    private static string GetDeckId(string path)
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
    [GeneratedRegex("""<title>([^<]+)""")]
    private static partial Regex TitleFinder { get; }
    private static string ZenRowsUrl(string url, bool premium)
    {
        var qs = HttpUtility.ParseQueryString("");
        qs["apikey"] = ApiKey;
        qs["url"] = url;
        qs["js_render"] = "true";
        qs["premium_proxy"] = premium.ToString();
        return $"https://api.zenrows.com/v1/?{qs}";
    }
    private static Task<string> GetHtmlAsync(string url, bool premium, CancellationToken ct)
        => Cache.StringAsync(ZenRowsUrl(url, premium), cancel: ct);
    // only used when the first body is too short to trust
    private static Task<string> GetHtmlFreshAsync(string url, bool premium, CancellationToken ct)
        => Cache.StringAsync(ZenRowsUrl(url, premium), staleIfError: true, cancel: ct);
    // A short 200 is not a failure to Replicant, so force a second hit
    // only when the first body is incomplete. The second call revalidates.
    private static async Task<string> CompletePageAsync(string url, CancellationToken ct)
    {
        var html = await GetHtmlAsync(url, premium: true, ct);

        //try when bad condition anew!
        if (html.Length < 10_000 || !html.Contains("data-clipboard-text", StringComparison.Ordinal))
            html = await GetHtmlFreshAsync(url, premium: true, ct);

        return await Cache.StringAsync(html, staleIfError: true, cancel: ct);
    }
    public int PageNr { get; private set; } = 4;
    public async Task<IDictionary<string, string>> FetchPageAsync(CancellationToken ct = default)
    {
        var listingUrl = $"https://www.hearthpwn.com/decks?page={PageNr}";
        var listing = ZenRowsUrl(listingUrl, premium: true);

        Console.WriteLine($"Beginning of data scrapping on url: {listing} \n");

        // listing can come back head-only; retry once if almost no deck links
        if (DeckMatcher.Count(listing) < 5)
        {
            Console.WriteLine($"some missing links from data scrapping on url: {listing} \n");
            listing = ZenRowsUrl(listingUrl, premium: true);
        }

        var paths = DeckMatcher.Matches(listing)
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Where(path => _seenDeckIds.Add(GetDeckId(path)))
            .ToList();

        var decks = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (string path in paths)
        {
            var html = await CompletePageAsync(path, ct);

            var code = DeckCodeMatcher.Match(html).Groups[1].Value;

            if (code.Length is 0)
                continue;

            var title = WebUtility.HtmlDecode(TitleFinder.Match(html).Groups[1].Value);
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
    public async IAsyncEnumerable<Result> FetchMultiplePagesAsync(int stopAtPageNr)
    {
        // FetchPageAsync advances PageNr only when a next link exists.
        // If it did not advance, we are done.
        while (PageNr <= stopAtPageNr)
        {
            var decks = await FetchPageAsync();

            foreach (var (name, code) in decks)
            {
                Writer.WriteLine($"{name} = {code}");

                yield return new(name, code, PageNr - 1);
            }
        }
    }
}

public partial class MainWindow : Window
{
    private const int STOP_AT_THIS_PAGE_NR = 7;

    private static readonly HearthPwnDeckScrapper DeckFinder = new();

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {
        btn_1.IsEnabled = false;

        await foreach (var entry in DeckFinder.FetchMultiplePagesAsync(STOP_AT_THIS_PAGE_NR))
        {
            ;//have to go 1 back since he fetched the data for X but already did X + 1 for the pageNr and we get the x+1 nr!
            btn_1.Content = $"Page {entry.PageNr}...";
            Console.WriteLine(entry);
        }

        btn_1.IsEnabled = true;
        btn_1.Content = "Done!";
    }
}
