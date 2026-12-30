using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Interactivity;

using DotNext.Buffers;

using Microsoft.Playwright;

namespace UI_Lab.Views;

public sealed record DeckResult(string Name, string Code, int PageNr);

// dotnet add package Microsoft.Playwright
// after build, once: pwsh bin/Debug/<tfm>/playwright.ps1 install chromium
public sealed partial class HearthPwnDeckScrapper(int stopAtThisPageNr) : IAsyncDisposable
{
    private const string BaseUrl = "https://www.hearthpwn.com";
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // Persistent browser profile: cookies (incl. a passed browser check) survive between runs.
    private static readonly string ProfileDir = Path.Combine(LocalAppData, "UI_Lab", "pw-profile");

    private static readonly string DeckStringFilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "deckcodes.txt");

    private readonly HashSet<string> _seenDeckIds = new(StringComparer.Ordinal);
    private readonly Random _rnd = new();
    private IPlaywright? _playwright;
    private IBrowserContext? _context;
    private IPage? _page;
    private StreamWriter? _writer;

    [GeneratedRegex(@"^/decks/\d+")]
    private static partial Regex DeckPathMatcher { get; }

    [GeneratedRegex(@"/decks/(\d+)")]
    private static partial Regex DeckIdFinder { get; }

    private static string GetDeckId(string path)
    {
        var m = DeckIdFinder.Match(path);
        return m.Success ? m.Groups[1].Value : path;
    }

    private async Task<IPage> GetPageAsync()
    {
        if (_page is not null) return _page;
        _playwright = await Playwright.CreateAsync();
        _context = await _playwright.Chromium.LaunchPersistentContextAsync(ProfileDir, new() { Headless = false });
        _page = _context.Pages.FirstOrDefault() ?? await _context.NewPageAsync();
        return _page;
    }

    private StreamWriter Writer => _writer ??= new(DeckStringFilePath, append: true) { AutoFlush = true };

    private Task PoliteDelayAsync(CancellationToken ct) => Task.Delay(_rnd.Next(3000, 7000), ct);

    private static async Task<bool> IsChallengeAsync(IPage page)
    {
        var title = await page.TitleAsync();
        return title.Contains("Just a moment", StringComparison.OrdinalIgnoreCase)
            || title.Contains("Attention Required", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Navigates and waits for <paramref name="readySelector"/>. False = skip this URL.</summary>
    private async Task<bool> GoAsync(string url, string readySelector, CancellationToken ct)
    {
        var page = await GetPageAsync();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            IResponse? response;
            try
            {
                response = await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 60_000 });
            }
            catch (PlaywrightException e)
            {
                Console.WriteLine($"Navigation failed ({attempt}/3) {url}: {e.Message}");
                await Task.Delay(10_000, ct);
                continue;
            }

            // A browser check is solved by you in the visible window – no bypassing.
            while (await IsChallengeAsync(page))
            {
                Console.WriteLine("Browser check shown – solve it in the window, then press Enter.");
                Console.ReadLine();
            }

            switch (response?.Status)
            {
                case 404:
                    return false;
                case 429 or 503:
                    Console.WriteLine($"{response.Status} – backing off 60 s");
                    await Task.Delay(60_000, ct);
                    continue;
            }

            try
            {
                await page.WaitForSelectorAsync(readySelector, new() { Timeout = 15_000 });
                return true;
            }
            catch (PlaywrightException) // incl. Playwright's TimeoutException
            {
                Console.WriteLine($"'{readySelector}' not found ({attempt}/3) on {url}");
            }
        }
        return false;
    }

    private async Task<DeckResult?> TryReadDeckAsync(string path, CancellationToken ct)
    {
        if (!await GoAsync(BaseUrl + path, "[data-clipboard-text]", ct))
            return null;

        var page = await GetPageAsync();
        try
        {
            var values = await page.EvalOnSelectorAllAsync<string?[]>(
                "[data-clipboard-text]", "els => els.map(e => e.getAttribute('data-clipboard-text'))");

            // Deckstrings are base64 and start with "AAE"; other copy buttons are ignored.
            var code = values.FirstOrDefault(v => v?.StartsWith("AAE", StringComparison.Ordinal) == true);
            if (code is null) return null;

            var name = (await page.TitleAsync())
                .Replace(" - Hearthstone Decks", "", StringComparison.Ordinal)
                .Replace(" | Hearthstone", "", StringComparison.Ordinal)
                .Trim();

            return new(name.Length is 0 ? path : name, code, PageNr - 1);
        }
        catch (PlaywrightException e)
        {
            Console.WriteLine($"Read failed {path}: {e.Message}");
            return null;
        }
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
        var listingUrl = $"{BaseUrl}/decks?page={PageNr}";
        Console.WriteLine($"Beginning of data scrapping on url: {listingUrl} \n");

        if (!await GoAsync(listingUrl, "a[href^='/decks/']", ct))
            yield break;

        var page = await GetPageAsync();
        var hrefs = await page.EvalOnSelectorAllAsync<string?[]>(
            "a[href^='/decks/']", "els => els.map(e => e.getAttribute('href'))");

        var paths = hrefs
            .OfType<string>()
            .Where(h => DeckPathMatcher.IsMatch(h))
            .Select(h => h.Split('?', '#')[0])
            .Distinct()
            .Where(h => _seenDeckIds.Add(GetDeckId(h)))
            .ToList();

        var hasNextPage = await page.Locator("a[rel='next'], link[rel='next']").CountAsync() > 0;

        foreach (var path in paths)
        {
            await PoliteDelayAsync(ct);
            var result = await TryReadDeckAsync(path, ct);
            if (result is not null)
                yield return result;
        }

        // advance only after a processed page, and only if a next page exists
        if (hasNextPage)
            PageNr++;
    }

    public async IAsyncEnumerable<DeckResult> FetchMultiplePagesAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        // FetchPageAsync advances PageNr only when a next link exists.
        // If it did not advance, we are done.
        while (PageNr <= StopAtThisPageNr)
        {
            var fetchedPageNr = PageNr;
            DeckResult? last = null;

            await foreach (var result in FetchPageAsync(ct))
            {
                await Writer.WriteLineAsync($"{result.Name} = {result.Code}");
                last = result;
            }

            if (last is not null)
                yield return last;

            if (PageNr == fetchedPageNr)
                yield break;

            await PoliteDelayAsync(ct);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_writer is not null) await _writer.DisposeAsync();
        if (_context is not null) await _context.CloseAsync();
        _playwright?.Dispose();
    }
}

public partial class MainWindow : Window
{
    private readonly MemoryOwner<DeckResult> buffer = new(ArrayPool<DeckResult>.Shared, 100);
    
    // private static readonly HearthPwnDeckScrapper DeckScrapper = new(13);

    public MainWindow()
    {
        InitializeComponent();
        StringBuilder x = new();
    }

    private async void OnBtnClick(object? sender, RoutedEventArgs e)
    {

        /*
            **Improvements to PoolingArrayBufferWriter<> Class:**
                - Allow setting a 'Capacity' as Count for how many objects you want (and not as is right now in Bytes)
                - Add more clear documentation for (atleast) this buffer-type in how to use it APPROPIATELY
                - Do not force the user to call "buffer.Advance(count)" himself but do it internally and thus
                  make the method private because it should not be called at all by the user himself                        
                - 
        */
        buffer.Span[0] = new("nameA", "codeA", 1);
        
        // using PoolingArrayBufferWriter<DeckResult> deckBuffer = new() { Capacity = 2048 }; //2KB => needs to be in bytes
        PoolingArrayBufferWriter<int> abc;
        // deckBuffer.Add(new("nameA", "codeA", 1));
        // deckBuffer.Add(new("nameB", "codeB", 2));
        // deckBuffer.Advance(2 * sizeof(DeckResult));

        // using PoolingBufferWriter<DeckResult> deckBuffer2 = new() { Capacity = 4096 }; //4KB => needs to be in bytes
        // deckBuffer2.Add()
    }
}


