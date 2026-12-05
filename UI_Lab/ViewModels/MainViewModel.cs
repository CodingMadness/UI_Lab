using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using AngelSix.Mvvm;


namespace UI_Lab.ViewModels;

public record BaseCard(string Name, int DbfId, int Score);
public sealed record Anchor(string Name, int DbfId, int Score) : BaseCard(Name, DbfId, Score)
{
    public IEnumerable<Supporter>? Supporters { get; init; }
}
public sealed record Supporter(string Name, int DbfId, int Score, List<string>? Reasons = null) : BaseCard(Name, DbfId, Score);


public partial class MainViewModel : ViewModelBase
{
    private static BaseCard DefineCard<TCard>(string name) where TCard : BaseCard
    {
        TCard x = typeof(TCard) == typeof(Anchor)
            ? (new Anchor(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17))) as TCard
            : (new Supporter(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17))) as TCard;
        return x;
    }

    [Observable]
    public partial IEnumerable<BaseCard> AllSupporters { get; set; }

    [Observable]
    public partial IEnumerable<BaseCard> AllAnchors { get; set; }

    [Observable]
    public partial Anchor? SelectedItem { get; set; }

    public Dictionary<string, List<BaseCard>> SupportersPerAnchor { get; set; } = new()
    {
        { "CardA",  new([DefineCard<Anchor>("CardA"), DefineCard<Supporter>("CardB"), DefineCard<Supporter>("CardC")]) },
        { "CardB",  new([DefineCard<Anchor>("CardB"), DefineCard<Supporter>("CardD"), DefineCard<Supporter>("CardE")]) },
        { "CardC",  new([DefineCard<Anchor>("CardC"), DefineCard<Supporter>("CardG"), DefineCard<Supporter>("CardH")]) },
        { "CardD",  new([DefineCard<Anchor>("CardD"), DefineCard<Supporter>("CardK"), DefineCard<Supporter>("CardJ")]) }
    };

    public MainViewModel()
    {
        var anchors = new List<Anchor>();

        foreach (var kvp in SupportersPerAnchor)
        {
            var cards = kvp.Value;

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
