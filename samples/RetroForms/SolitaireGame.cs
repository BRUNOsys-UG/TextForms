namespace RetroForms;

internal enum CardSuit { Clubs, Diamonds, Hearts, Spades }
internal readonly record struct PlayingCard(CardSuit Suit, int Rank, bool FaceUp = false)
{
    internal bool Red => Suit is CardSuit.Diamonds or CardSuit.Hearts;
    internal string Caption => (Rank switch { 1 => "A", 11 => "J", 12 => "Q", 13 => "K", _ => Rank.ToString() })
        + (Suit switch { CardSuit.Clubs => "♣", CardSuit.Diamonds => "♦", CardSuit.Hearts => "♥", _ => "♠" });
}
internal enum SolitairePile { Tableau, Waste, Foundation }
internal readonly record struct CardPosition(SolitairePile Pile, int Index, int Card = -1);

/// <summary>Draw-one Klondike. Piles are ordered bottom to top; stock top is the last card.</summary>
internal sealed class SolitaireGame
{
    internal List<PlayingCard>[] Tableau { get; } = Enumerable.Range(0, 7).Select(_ => new List<PlayingCard>()).ToArray();
    internal List<PlayingCard>[] Foundations { get; } = Enumerable.Range(0, 4).Select(_ => new List<PlayingCard>()).ToArray();
    internal List<PlayingCard> Stock { get; } = [];
    internal List<PlayingCard> Waste { get; } = [];
    internal int Moves { get; private set; }
    internal bool Won => Foundations.Sum(p => p.Count) == 52;
    internal bool CanUndo => _history.Count > 0;
    private sealed record Snapshot(PlayingCard[][] Tableau, PlayingCard[][] Foundations, PlayingCard[] Stock, PlayingCard[] Waste, int Moves);
    private readonly Stack<Snapshot> _history = new();

    internal SolitaireGame(Random? random = null) => NewGame(random);
    internal void NewGame(Random? random = null)
    {
        foreach (var pile in Tableau.Concat(Foundations)) pile.Clear();
        Stock.Clear(); Waste.Clear(); _history.Clear(); Moves = 0;
        var deck = (from suit in Enum.GetValues<CardSuit>() from rank in Enumerable.Range(1, 13) select new PlayingCard(suit, rank)).ToArray();
        (random ?? Random.Shared).Shuffle(deck);
        Stock.AddRange(deck);
        for (int column = 0; column < 7; column++)
            for (int row = 0; row <= column; row++)
            {
                PlayingCard card = Stock[^1]; Stock.RemoveAt(Stock.Count - 1);
                Tableau[column].Add(card with { FaceUp = row == column });
            }
    }
    private void Save() => _history.Push(new Snapshot(Tableau.Select(p => p.ToArray()).ToArray(), Foundations.Select(p => p.ToArray()).ToArray(), Stock.ToArray(), Waste.ToArray(), Moves));
    internal bool Draw()
    {
        if (Stock.Count == 0 && Waste.Count == 0) return false;
        Save();
        if (Stock.Count > 0)
        {
            Waste.Add(Stock[^1] with { FaceUp = true });
            Stock.RemoveAt(Stock.Count - 1);
        }
        else
        {
            Stock.AddRange(Waste.AsEnumerable().Reverse().Select(c => c with { FaceUp = false }));
            Waste.Clear();
        }
        Moves++;
        return true;
    }
    internal bool Undo()
    {
        if (!_history.TryPop(out Snapshot? snapshot)) return false;
        for (int i = 0; i < 7; i++) { Tableau[i].Clear(); Tableau[i].AddRange(snapshot.Tableau[i]); }
        for (int i = 0; i < 4; i++) { Foundations[i].Clear(); Foundations[i].AddRange(snapshot.Foundations[i]); }
        Stock.Clear(); Stock.AddRange(snapshot.Stock);
        Waste.Clear(); Waste.AddRange(snapshot.Waste);
        Moves = snapshot.Moves;
        return true;
    }
    internal List<PlayingCard> Pile(CardPosition position) => position.Pile switch
    {
        SolitairePile.Waste => Waste,
        SolitairePile.Foundation when (uint)position.Index < 4 => Foundations[position.Index],
        SolitairePile.Tableau when (uint)position.Index < 7 => Tableau[position.Index],
        _ => throw new ArgumentOutOfRangeException(nameof(position)),
    };
    internal bool CanSelect(CardPosition position)
    {
        List<PlayingCard> pile = Pile(position);
        int index = position.Card < 0 ? pile.Count - 1 : position.Card;
        if (index < 0 || index >= pile.Count || !pile[index].FaceUp) return false;
        if (position.Pile != SolitairePile.Tableau) return index == pile.Count - 1;
        for (int i = index + 1; i < pile.Count; i++)
            if (!pile[i].FaceUp || pile[i - 1].Rank != pile[i].Rank + 1 || pile[i - 1].Red == pile[i].Red) return false;
        return true;
    }
    internal bool Move(CardPosition from, CardPosition to)
    {
        if (to.Pile == SolitairePile.Waste || (from.Pile == to.Pile && from.Index == to.Index) || !CanSelect(from)) return false;
        List<PlayingCard> source = Pile(from), target = Pile(to);
        int index = from.Card < 0 ? source.Count - 1 : from.Card;
        PlayingCard card = source[index];
        if (to.Pile == SolitairePile.Foundation)
        {
            if (source.Count - index != 1 || (int)card.Suit != to.Index || card.Rank != target.Count + 1) return false;
        }
        else if (target.Count == 0 ? card.Rank != 13 : !target[^1].FaceUp || target[^1].Rank != card.Rank + 1 || target[^1].Red == card.Red)
            return false;
        Save();
        target.AddRange(source.GetRange(index, source.Count - index));
        source.RemoveRange(index, source.Count - index);
        if (from.Pile == SolitairePile.Tableau && source.Count > 0) source[^1] = source[^1] with { FaceUp = true };
        Moves++;
        return true;
    }
    internal bool MoveToFoundation(CardPosition from)
    {
        if (!CanSelect(from)) return false;
        List<PlayingCard> pile = Pile(from);
        int index = from.Card < 0 ? pile.Count - 1 : from.Card;
        return Move(from, new CardPosition(SolitairePile.Foundation, (int)pile[index].Suit));
    }
}
