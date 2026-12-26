using GameCore.Economy;

/// <summary>Buying, moving and selling a cooling unit, each with undo. A unit is found again by its number: the record itself may be a new one.</summary>
public abstract class CoolingCommand : ICommand
{
    public const string MoneyLine = "Cooling Units";
    protected readonly MoneyService Money;
    protected CoolingCommand(MoneyService money) { Money = money; }
    public abstract void Execute();
    public abstract void Undo();
    public virtual void Redo() => Execute();
}

public class PlaceCoolingCommand : CoolingCommand
{
    CoolingUnitRecord _unit;
    public PlaceCoolingCommand(MoneyService money, CoolingUnitRecord unit) : base(money) { _unit = unit; }

    public override void Execute()
    {
        if (CoolingService.Problem(CoolingService.Footprint(_unit)) != null) return;   // redo after the building changed
        CoolingService.Add(_unit);
        Money.Deduct(CoolingRules.Price, MoneyLine);
    }

    public override void Undo()
    {
        var u = CoolingService.Get(_unit.id);
        if (u == null) return;
        int back = CoolingRules.SellValue(u, CoolingRules.Price);   // undo is no way out of a repair bill
        _unit = new CoolingUnitRecord { id = u.id, x = u.x, y = u.y, turns = u.turns };
        CoolingService.Remove(u);
        Money.Refund(back, MoneyLine);
    }
}

public class SellCoolingCommand : CoolingCommand
{
    readonly int _id;
    CoolingUnitRecord _sold;
    int _paid;
    public SellCoolingCommand(MoneyService money, CoolingUnitRecord unit) : base(money) { _id = unit.id; }

    public override void Execute()
    {
        _sold = CoolingService.Get(_id);
        if (_sold == null) return;
        _paid = CoolingService.SellValue(_sold, Money);
        CoolingRules.Cancel(_sold);
        CoolingService.Remove(_sold);
        if (_paid > 0) Money.Refund(_paid, MoneyLine);
    }

    public override void Undo()
    {
        if (_sold == null || CoolingService.Get(_id) != null || CoolingService.Problem(CoolingService.Footprint(_sold)) != null) return;
        CoolingService.Add(_sold);
        if (_paid > 0) Money.Deduct(_paid, MoneyLine);
    }
}

public class MoveCoolingCommand : CoolingCommand
{
    readonly int _id, _x, _y, _turns;
    int _oldX, _oldY, _oldTurns;
    bool _done;
    public MoveCoolingCommand(MoneyService money, CoolingUnitRecord unit, int x, int y, int turns) : base(money) { _id = unit.id; _x = x; _y = y; _turns = turns; }

    public override void Execute()
    {
        var u = CoolingService.Get(_id);
        _done = u != null;
        if (!_done) return;
        (_oldX, _oldY, _oldTurns) = (u.x, u.y, u.turns);
        _done = Put(u, _x, _y, _turns);
    }

    public override void Undo() { if (_done && CoolingService.Get(_id) is { } u) Put(u, _oldX, _oldY, _oldTurns); }

    static bool Put(CoolingUnitRecord u, int x, int y, int turns)
    {
        if (CoolingService.Problem(CoolingService.Footprint(x, y, turns), u.id) != null) return false;
        (u.x, u.y, u.turns) = (x, y, turns & 3);
        CoolingService.Moved(u);
        return true;
    }
}
