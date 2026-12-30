using System;
using System.Collections.Generic;
using System.Linq;

using AngelSix.Mvvm;
using AngelSix.Themes.Default;

using UI_Lab.Themes;

namespace UI_Lab.ViewModels;

public record BaseCard(string Name, int DbfId, int Score);
public sealed record Anchor(string Name, int DbfId, int Score) : BaseCard(Name, DbfId, Score)
{
    public IEnumerable<Supporter>? Supporters { get; set; }
}
public sealed record Supporter(string Name, int DbfId, int Score, List<string>? Reasons = null) : BaseCard(Name, DbfId, Score);

public partial class MainViewModel(DefaultTheme genericTheme = null!) : ViewModelBase
{
    private static BaseCard DefineCard<TCard>(string name) where TCard : BaseCard
    {
        TCard? x = typeof(TCard) == typeof(Anchor)
            ? new Anchor(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17)) as TCard
            : new Supporter(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17)) as TCard;
        return x!;
    }

    [Observable]
    public partial IEnumerable<Supporter>? AllSupporters { get; set; }

    [Observable]
    public partial IEnumerable<Anchor>? AllAnchors { get; set; }

    [Observable]
    public partial Dictionary<string, List<BaseCard>> SupportersPerAnchor { get; set; } = new()
    {
        { "CardA", [DefineCard<Anchor>("CardA"), DefineCard<Supporter>("CardB"), DefineCard<Supporter>("CardC")] },
        { "CardB", [DefineCard<Anchor>("CardB"), DefineCard<Supporter>("CardD"), DefineCard<Supporter>("CardE")] },
        { "CardC", [DefineCard<Anchor>("CardC"), DefineCard<Supporter>("CardG"), DefineCard<Supporter>("CardH")] },
        { "CardD", [DefineCard<Anchor>("CardD"), DefineCard<Supporter>("CardK"), DefineCard<Supporter>("CardJ")] }
    };

    public MainViewModel() : this(BrandTheme.Current)
    {
        var anchors = new List<Anchor>();

        foreach (var cards in SupportersPerAnchor.Select(kvp => kvp.Value))
        {
            if (cards.FirstOrDefault() is not Anchor anchor)
                continue;

            anchors.Add(anchor with { Supporters = cards.Skip(1).OfType<Supporter>() });
        }

        AllAnchors = anchors;
        AllSupporters = SupportersPerAnchor.Values
            .SelectMany(x => x)
            .OfType<Supporter>();
    }
}
