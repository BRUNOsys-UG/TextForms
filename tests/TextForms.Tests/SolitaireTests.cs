using RetroForms;
using Xunit;

namespace TextForms.Tests;

public sealed class SolitaireTests
{
    private static SolitaireGame EmptyGame()
    {
        var game = new SolitaireGame(new Random(42));
        game.Stock.Clear(); game.Waste.Clear();
        foreach (var pile in game.Tableau.Concat(game.Foundations)) pile.Clear();
        return game;
    }
    private static PlayingCard Card(CardSuit suit, int rank, bool faceUp = true) => new(suit, rank, faceUp);

    [Fact]
    public void DealContains52DistinctCardsAndSevenCorrectlyCoveredColumns()
    {
        var game = new SolitaireGame(new Random(42));
        var cards = game.Stock.Concat(game.Tableau.SelectMany(p => p)).ToArray();
        Assert.Equal(52, cards.Length);
        Assert.Equal(52, cards.Select(c => (c.Suit, c.Rank)).Distinct().Count());
        Assert.Equal(24, game.Stock.Count);
        for (int i = 0; i < 7; i++)
        {
            Assert.Equal(i + 1, game.Tableau[i].Count);
            Assert.True(game.Tableau[i][^1].FaceUp);
            Assert.All(game.Tableau[i].Take(i), c => Assert.False(c.FaceUp));
        }
    }

    [Fact]
    public void DrawingRecyclingAndUndoPreserveCardOrderAndOrientation()
    {
        var game = new SolitaireGame(new Random(42));
        PlayingCard first = game.Stock[^1];
        for (int i = 0; i < 24; i++) Assert.True(game.Draw());
        Assert.Empty(game.Stock);
        Assert.Equal(first with { FaceUp = true }, game.Waste[0]);
        Assert.True(game.Draw());
        Assert.Empty(game.Waste);
        Assert.Equal(first, game.Stock[^1]);
        Assert.True(game.Undo());
        Assert.Empty(game.Stock);
        Assert.Equal(24, game.Waste.Count);
        Assert.All(game.Waste, c => Assert.True(c.FaceUp));
        Assert.Equal(24, game.Moves);
    }

    [Fact]
    public void SequenceMoveRevealsCoveredCardAndUndoRestoresIt()
    {
        SolitaireGame game = EmptyGame();
        game.Tableau[0].AddRange([Card(CardSuit.Clubs, 5, false), Card(CardSuit.Hearts, 12), Card(CardSuit.Clubs, 11)]);
        game.Tableau[1].Add(Card(CardSuit.Spades, 13));
        Assert.True(game.Move(new(SolitairePile.Tableau, 0, 1), new(SolitairePile.Tableau, 1)));
        Assert.Equal(new[] { 13, 12, 11 }, game.Tableau[1].Select(c => c.Rank));
        Assert.True(Assert.Single(game.Tableau[0]).FaceUp);
        Assert.True(game.Undo());
        Assert.Equal(3, game.Tableau[0].Count);
        Assert.False(game.Tableau[0][0].FaceUp);
        Assert.Single(game.Tableau[1]);
    }

    [Fact]
    public void InvalidMovesDoNotMutateStateAndOnlyKingsFillEmptyColumns()
    {
        SolitaireGame game = EmptyGame();
        game.Tableau[0].Add(Card(CardSuit.Clubs, 12));
        game.Tableau[1].Add(Card(CardSuit.Spades, 13));
        Assert.False(game.Move(new(SolitairePile.Tableau, 0), new(SolitairePile.Tableau, 1)));
        Assert.False(game.Move(new(SolitairePile.Tableau, 0), new(SolitairePile.Tableau, 2)));
        Assert.False(game.CanUndo);
        Assert.True(game.Move(new(SolitairePile.Tableau, 1), new(SolitairePile.Tableau, 2)));
        Assert.Empty(game.Tableau[1]);
        Assert.Equal(13, Assert.Single(game.Tableau[2]).Rank);
    }

    [Fact]
    public void FoundationsRequireSuitAndAscendingRankAndAllowReturningCards()
    {
        SolitaireGame game = EmptyGame();
        game.Waste.Add(Card(CardSuit.Clubs, 2));
        Assert.False(game.MoveToFoundation(new(SolitairePile.Waste, 0)));
        game.Waste.Add(Card(CardSuit.Clubs, 1));
        Assert.False(game.Move(new(SolitairePile.Waste, 0), new(SolitairePile.Foundation, 1)));
        Assert.True(game.MoveToFoundation(new(SolitairePile.Waste, 0)));
        game.Tableau[0].Add(Card(CardSuit.Hearts, 2));
        Assert.True(game.Move(new(SolitairePile.Foundation, 0), new(SolitairePile.Tableau, 0)));
        Assert.Empty(game.Foundations[0]);
        Assert.Equal(1, game.Tableau[0][^1].Rank);
    }

    [Fact]
    public void WinRequiresAll52FoundationCards()
    {
        SolitaireGame game = EmptyGame();
        foreach (CardSuit suit in Enum.GetValues<CardSuit>())
            game.Foundations[(int)suit].AddRange(Enumerable.Range(1, 13).Select(rank => Card(suit, rank)));
        Assert.True(game.Won);
        game.NewGame(new Random(7));
        Assert.False(game.Won);
        Assert.False(game.CanUndo);
        Assert.Equal(0, game.Moves);
    }

    [Fact]
    public void StockAndUndoKeyboardCommandsWorkInTerminalWithoutNativeHandles()
    {
        using var tui = new Tui();
        using var form = new SolitaireForm();
        tui.Session.Show(form);
        Button stock = (Button)form.Controls.Find("Stock", true).Single();
        Button waste = (Button)form.Controls.Find("Waste", true).Single();
        Assert.Equal("## 24", stock.Text);
        tui.Terminal.Press(ConsoleKey.F5);
        tui.Pump();
        Assert.Equal("## 23", stock.Text);
        Assert.NotEqual("leer", waste.Text);
        tui.Terminal.Press(ConsoleKey.Z, ConsoleModifiers.Control);
        tui.Pump();
        Assert.Equal("## 24", stock.Text);
        Assert.Equal("leer", waste.Text);
        Assert.Contains("Ablage", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void KeyboardSelectsSourceAndDestinationAndUndoRestoresTheMove()
    {
        SolitaireGame game = EmptyGame();
        game.Tableau[0].Add(Card(CardSuit.Hearts, 12));
        game.Tableau[1].Add(Card(CardSuit.Clubs, 13));
        using var tui = new Tui();
        using var form = new SolitaireForm(game);
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D1).Press(ConsoleKey.Enter).Press(ConsoleKey.D2);
        tui.Pump();
        Assert.Empty(game.Tableau[0]);
        Assert.Equal(new[] { 13, 12 }, game.Tableau[1].Select(c => c.Rank));
        tui.Terminal.Press(ConsoleKey.Z, ConsoleModifiers.Control);
        tui.Pump();
        Assert.Single(game.Tableau[0]);
        Assert.Single(game.Tableau[1]);
        Tui.AssertNoHandles(form);
    }
}
