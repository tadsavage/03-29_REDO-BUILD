using System.Collections.Generic;
using GameCore.Build;
using GameCore.Economy;
using UnityEngine;

/// <summary>Buys deck squares for the second floor. Undo takes them back and refunds in full.</summary>
public class DeckCommand : PlacementCommandBase
{
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly List<Vector2Int> _squares;

    public int Price => _squares.Count * SecondFloorRules.DeckPrice;

    public DeckCommand(MoneyService money, ObjDataRegistry registry, List<Vector2Int> squares) : base("Build second floor")
    {
        _money = money; _registry = registry; _squares = squares;
    }

    public override void Execute()
    {
        _squares.RemoveAll(c => SecondFloor.DeckProblem(c) != null);
        if (_squares.Count == 0) return;
        _money.Deduct(Price, "Floor");
        int n = 0;
        foreach (var go in SecondFloor.Lay(_squares, _registry))
            if (n++ < 60) PlacementFx.Land(new Bounds(go.transform.position, new Vector3(1.3f, 0f, 1.3f)), DropWeight.Heavy, 0, _squares.Count);
    }

    public override void Undo()
    {
        if (_squares.Count == 0 || SecondFloor.SellProblem(_squares) != null) { _squares.Clear(); return; }
        SecondFloor.Take(_squares);
        _money.Refund(Price, "Floor");
    }

    public override void Redo() => Execute();
}

/// <summary>Sells deck squares. Undo puts them back for what they brought in.</summary>
public class SellDeckCommand : PlacementCommandBase
{
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly List<Vector2Int> _squares;
    int _refund;
    bool _done;

    public SellDeckCommand(MoneyService money, ObjDataRegistry registry, List<Vector2Int> squares) : base("Sell second floor")
    {
        _money = money; _registry = registry; _squares = squares;
    }

    public override void Execute()
    {
        _squares.RemoveAll(c => !SecondFloor.Deck.Contains(c));
        _done = _squares.Count > 0 && SecondFloor.SellProblem(_squares) == null;
        if (!_done) return;
        _refund = Mathf.RoundToInt(_squares.Count * SecondFloorRules.DeckPrice * _money.SellBackRate);
        SecondFloor.Take(_squares);
        _money.Refund(_refund, "Floor");
    }

    public override void Undo()
    {
        if (!_done) return;
        SecondFloor.Lay(_squares, _registry);
        _money.Deduct(_refund, "Floor");
    }

    public override void Redo() { if (_done) Execute(); }
}
