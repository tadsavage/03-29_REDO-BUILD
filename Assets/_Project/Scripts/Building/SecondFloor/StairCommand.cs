using GameCore.Build;
using GameCore.Economy;
using UnityEngine;

/// <summary>Buys or sells one stair to the second floor; undo is the other way round, for the same money.</summary>
public class StairCommand : PlacementCommandBase
{
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly bool _sell;
    readonly int _id, _turns, _price;
    readonly Vector2Int _root;
    bool _done;

    public StairCommand(MoneyService money, ObjDataRegistry registry, int id, Vector2Int root, int turns, bool sell = false) : base(sell ? "Sell stair" : "Build stair")
    {
        _money = money; _registry = registry; _id = id; _root = root; _turns = turns & 3; _sell = sell;
        _price = sell ? Mathf.RoundToInt(SecondFloorRules.StairPrice(id) * money.SellBackRate) : SecondFloorRules.StairPrice(id);
    }

    public override void Execute() => _done = _sell ? Take() : Put();
    public override void Undo() { if (_done) _done = !(_sell ? Put() : Take()); }
    public override void Redo() => Execute();

    bool Put()
    {
        if (SecondFloor.StairProblem(_id, _root, _turns) != null) return false;
        SecondFloor.PutStair(_id, _root, _turns, _registry);
        _money.Deduct(_price, "Barriers");
        return true;
    }

    bool Take()
    {
        SecondFloorStair stair = null;
        foreach (var s in SecondFloorStair.All) if (s.Root == _root && s.Id == _id) stair = s;
        if (stair == null || SecondFloor.StairSellProblem(stair) != null) return false;
        SecondFloor.TakeStair(stair);
        _money.Refund(_price, "Barriers");
        return true;
    }
}
