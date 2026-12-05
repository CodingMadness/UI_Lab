using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using AngelSix.Mvvm;

namespace UI_Lab.ViewModels;

public record BaseCard(string Name, int DbfId, int Score);
public sealed record Anchor(string Name, int DbfId, int Score) : BaseCard(Name, DbfId, Score)
{
    public IEnumerable<Supporter>? Supporters { get; set; }
}
public sealed record Supporter(string Name, int DbfId, int Score, List<string>? Reasons = null) : BaseCard(Name, DbfId, Score);



public partial class MainViewModel : ViewModelBase
{
    private static BaseCard DefineCard<TCard>(string name) where TCard : BaseCard
    {
        TCard? x = typeof(TCard) == typeof(Anchor)
            ? (new Anchor(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17))) as TCard
            : (new Supporter(name, Random.Shared.Next(20000, 90000), Random.Shared.Next(1, 17))) as TCard;
        return x!;
    }

    [Observable]
    public partial IEnumerable<Supporter> AllSupporters { get; set; }

    [Observable]
    public partial IEnumerable<Anchor> AllAnchors { get; set; }

        
    public sealed record Dummy(DateTime Now, int Hour, IEnumerable<int> Values);

    [Observable]
    public partial IEnumerable<Dummy> Dummies { get; set; } =
    [
        new(DateTime.Now, 12, Enumerable.Range(35,60)),
        new(DateTime.Now - TimeSpan.FromHours(45), 11, Enumerable.Range(30, 50)),
        new(DateTime.Now - TimeSpan.FromHours(24), 10, Enumerable.Range(20, 40)),
        new(DateTime.Now - TimeSpan.FromHours(20), 9, Enumerable.Range(10, 30)),
    ];
    
    [Observable]
    public partial Anchor? SelectedAnchor { get; set; }

    private Dictionary<string, List<BaseCard>> SupportersPerAnchor { get; set; } = new()
    {
        { "CardA", [DefineCard<Anchor>("CardA"), DefineCard<Supporter>("CardB"), DefineCard<Supporter>("CardC")] },
        { "CardB", [DefineCard<Anchor>("CardB"), DefineCard<Supporter>("CardD"), DefineCard<Supporter>("CardE")] },
        { "CardC", [DefineCard<Anchor>("CardC"), DefineCard<Supporter>("CardG"), DefineCard<Supporter>("CardH")] },
        { "CardD", [DefineCard<Anchor>("CardD"), DefineCard<Supporter>("CardK"), DefineCard<Supporter>("CardJ")] }
    };

    public MainViewModel()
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
