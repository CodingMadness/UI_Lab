using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Avalonia.Controls;
using Avalonia.Interactivity;

using Replicant;

namespace UI_Lab.Views;

public sealed record DeckResult(string Name, string Code, int PageNr);

public sealed partial class HearthPwnDeckScrapper(int stopAtThisPageNr)
{
    private const string ApiKey = "04f56e7e8f581c6a41b305ebfd909387e50ffc0d";
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly HttpCache Cache = new(
        Path.Combine(LocalAppData, "UI_Lab", "http-cache"),
        new HttpClient { Timeout = TimeSpan.FromSeconds(240) },
        maxEntries: 500,
        maxRetries: 2,                          // 5xx / 408, not truncated bodies
        minFreshness: TimeSpan.FromHours(6),    // ZenRows sends no expiry
        cache404: false);

    // StringAsync has no per-call revalidate flag, and one directory can hold
    // only one cache. This second cache ignores minFreshness on every use.
    private static readonly HttpCache FreshCache = new(
        Path.Combine(LocalAppData, "UI_Lab", "http-cache-fresh"),
        new HttpClient { Timeout = TimeSpan.FromSeconds(240) },
        maxEntries: 100,
        maxRetries: 2,
        cache404: false);

    private static readonly string DeckStringFilePath =
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "deckcodes.txt");
    private static readonly StreamWriter Writer = new(DeckStringFilePath, true);
    private readonly HashSet<string> _seenDeckIds = new(StringComparer.Ordinal);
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
    [GeneratedRegex("<title>([^<]+)")]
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
    private static Task<string> GetHtmlFreshAsync(string url, bool premium, CancellationToken ct)
        => FreshCache.StringAsync(ZenRowsUrl(url, premium), staleIfError: true, cancel: ct);
    private static bool IsCompleteDeckPage(string html)
        => html.Length >= 10_000 && html.Contains("data-clipboard-text", StringComparison.Ordinal);
    private static async Task<string> CompletePageAsync(string url, CancellationToken ct)
    {
        var html = await GetHtmlAsync(url, premium: true, ct);
        return IsCompleteDeckPage(html) ? html : await GetHtmlFreshAsync(url, premium: true, ct);
    }

    //PUBLIC MEMBERS
    public int PageNr { get; private set; } = 10;
    public int? StopAtThisPageNr
    {
        get => field >= PageNr
                ? field
                : null;
    } = stopAtThisPageNr;

    public async IAsyncEnumerable<DeckResult> FetchPageAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        var listingUrl = $"https://www.hearthpwn.com/decks?page={PageNr}";
        var listing = await GetHtmlAsync(listingUrl, premium: true, ct);

        Console.WriteLine($"Beginning of data scrapping on url: {listingUrl} \n");

        // listing can come back head-only; the 6h cache must not answer that retry
        if (DeckMatcher.Count(listing) < 5)
        {
            Console.WriteLine($"some missing links from data scrapping on url: {listingUrl} \n");
            listing = await GetHtmlFreshAsync(listingUrl, premium: true, ct);
        }

        var paths = DeckMatcher.Matches(listing)
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Where(path => _seenDeckIds.Add(GetDeckId(path)))
            .ToList();


        DeckResult tmp = null!;
        
        loop: foreach (string path in paths)
        {
            try
            {
                var html = await CompletePageAsync($"https://www.hearthpwn.com{path}", ct);

                var code = DeckCodeMatcher.Match(html).Groups[1].Value;

                if (code.Length is 0)
                    continue;

                var title = WebUtility.HtmlDecode(TitleFinder.Match(html).Groups[1].Value);

                var name = title
                    .Replace(" - Hearthstone Decks", "", StringComparison.Ordinal)
                    .Replace(" | Hearthstone", "", StringComparison.Ordinal)
                    .Trim();

                var key = name.Length is 0 ? path : name;
                tmp = new(key, code, PageNr - 1);

            }
            catch (HttpRequestException e)
            {
                switch (e.StatusCode)
                {
                    case HttpStatusCode.FailedDependency:
                    case HttpStatusCode.NotFound:
                    case HttpStatusCode.UnprocessableEntity or HttpStatusCode.UnprocessableContent:
                    case HttpStatusCode.ServiceUnavailable:
                    case HttpStatusCode.GatewayTimeout:
                    case HttpStatusCode.InternalServerError: Console.WriteLine("yes");
                    continue loop;
                    case HttpStatusCode.BadRequest:
                    case HttpStatusCode.Unauthorized:
                    case HttpStatusCode.PaymentRequired:
                    case HttpStatusCode.Forbidden:
                    break loop;
                }
            }

            yield return tmp;
        }

        // advance only after a successful page, and only if a next page exists
        if (NextPageMatcher.IsMatch(listing))
            PageNr++;
    }
    public async IAsyncEnumerable<DeckResult> FetchMultiplePagesAsync()
    {
        // FetchPageAsync advances PageNr only when a next link exists.
        // If it did not advance, we are done.
        while (PageNr <= StopAtThisPageNr)
        {
            var fetchedPageNr = PageNr;
            DeckResult tmp=null!;

            await foreach (var result in FetchPageAsync().WithCancellation(CancellationToken.None))
            {
                (string name, string code) = (result.Name, result.Code);
                await Writer.WriteLineAsync($"{name} = {code}");
                tmp = result;
            }

            if (PageNr == fetchedPageNr)
                yield break;


            yield return tmp;

        }
    }
}

public partial class MainWindow : Window
{
    private static readonly HearthPwnDeckScrapper DeckFinder = new(13);

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            btn_1.IsEnabled = false;

            await foreach (var entry in DeckFinder.FetchMultiplePagesAsync())
            {
                btn_1.Content = $"Page {entry.PageNr}...";
                Console.WriteLine(entry);
            }

            btn_1.IsEnabled = true;
            btn_1.Content = "Done!";
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
    }
}
