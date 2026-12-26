using GameCore.Economy;
using UnityEngine;

/// <summary>Buying, moving and selling a roof ladder, each with undo.</summary>
public class PlaceLadderCommand : ICommand
{
    readonly MoneyService _money; readonly RoofLadderRecord _l;
    public PlaceLadderCommand(MoneyService money, RoofLadderRecord l) { _money = money; _l = l; }
    public void Execute()
    {
        if (RoofLadders.Get(_l.id) != null || RoofLadders.Problem(new Vector2Int(_l.x, _l.y), _l.side) != null) return;   // redo after the building changed
        RoofLadders.Add(_l); _money.Deduct(CoolingRules.LadderPrice, RoofLadders.MoneyLine);
    }
    public void Undo() { if (RoofLadders.Get(_l.id) is not { } l) return; RoofLadders.Remove(l); _money.Refund(CoolingRules.LadderPrice, RoofLadders.MoneyLine); }
    public void Redo() => Execute();
}

public class SellLadderCommand : ICommand
{
    readonly MoneyService _money; readonly int _id; RoofLadderRecord _sold; int _paid;
    public SellLadderCommand(MoneyService money, RoofLadderRecord l) { _money = money; _id = l.id; }
    public void Execute()
    {
        _sold = RoofLadders.Get(_id); if (_sold == null) return;
        _paid = _money.CalculateRefund(CoolingRules.LadderPrice);
        RoofLadders.Remove(_sold); _money.Refund(_paid, RoofLadders.MoneyLine);
    }
    public void Undo()
    {
        if (_sold == null || RoofLadders.Get(_id) != null || RoofLadders.Problem(new Vector2Int(_sold.x, _sold.y), _sold.side) != null) return;
        RoofLadders.Add(_sold); _money.Deduct(_paid, RoofLadders.MoneyLine);
    }
    public void Redo() => Execute();
}

public class MoveLadderCommand : ICommand
{
    readonly int _id, _side; readonly Vector2Int _to; Vector2Int _from; int _oldSide; bool _done;
    public MoveLadderCommand(RoofLadderRecord l, Vector2Int to, int side) { _id = l.id; _to = to; _side = side; }
    public void Execute()
    {
        var l = RoofLadders.Get(_id); _done = l != null; if (!_done) return;
        _from = new Vector2Int(l.x, l.y); _oldSide = l.side; _done = Put(l, _to, _side);
    }
    public void Undo() { if (_done && RoofLadders.Get(_id) is { } l) Put(l, _from, _oldSide); }
    public void Redo() => Execute();
    static bool Put(RoofLadderRecord l, Vector2Int to, int side)
    {
        if (RoofLadders.Problem(to, side, l.id) != null) return false;
        (l.x, l.y, l.side) = (to.x, to.y, side); RoofLadders.Moved(l); return true;
    }
}
