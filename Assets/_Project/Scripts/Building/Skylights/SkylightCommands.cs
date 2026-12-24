using GameCore.Economy;

/// <summary>Buying, moving and selling a skylight, each with undo. A skylight is found again by its number: the record itself may be a new one.</summary>
public abstract class SkylightCommand : ICommand
{
    public const string MoneyLine = "Skylights";
    protected readonly MoneyService Money;
    protected SkylightCommand(MoneyService money) { Money = money; }
    public abstract void Execute();
    public abstract void Undo();
    public virtual void Redo() => Execute();
}

public class PlaceSkylightCommand : SkylightCommand
{
    readonly SkylightRecord _unit;
    public PlaceSkylightCommand(MoneyService money, SkylightRecord unit) : base(money) { _unit = unit; }

    public override void Execute()
    {
        if (SkylightService.Problem(_unit.Footprint) != null) return;   // redo after the building changed
        SkylightService.Add(_unit);
        Money.Deduct(SkylightRules.Price(_unit.Size), MoneyLine);
    }

    public override void Undo()
    {
        if (SkylightService.Get(_unit.id) is not { } u) return;
        (_unit.x, _unit.y, _unit.turns) = (u.x, u.y, u.turns);
        SkylightService.Remove(u);
        Money.Refund(SkylightRules.Price(u.Size), MoneyLine);
    }
}

public class SellSkylightCommand : SkylightCommand
{
    readonly int _id;
    SkylightRecord _sold;
    int _paid;
    public SellSkylightCommand(MoneyService money, SkylightRecord unit) : base(money) { _id = unit.id; }

    public override void Execute()
    {
        _sold = SkylightService.Get(_id);
        if (_sold == null) return;
        _paid = Money.CalculateRefund(SkylightRules.Price(_sold.Size));
        SkylightService.Remove(_sold);
        if (_paid > 0) Money.Refund(_paid, MoneyLine);
    }

    public override void Undo()
    {
        if (_sold == null || SkylightService.Get(_id) != null || SkylightService.Problem(_sold.Footprint) != null) return;
        SkylightService.Add(_sold);
        if (_paid > 0) Money.Deduct(_paid, MoneyLine);
    }
}

public class MoveSkylightCommand : SkylightCommand
{
    readonly int _id, _x, _y, _turns;
    int _oldX, _oldY, _oldTurns;
    bool _done;
    public MoveSkylightCommand(MoneyService money, SkylightRecord unit, int x, int y, int turns) : base(money) { _id = unit.id; _x = x; _y = y; _turns = turns; }

    public override void Execute()
    {
        var u = SkylightService.Get(_id);
        _done = u != null;
        if (!_done) return;
        (_oldX, _oldY, _oldTurns) = (u.x, u.y, u.turns);
        _done = Put(u, _x, _y, _turns);
    }

    public override void Undo() { if (_done && SkylightService.Get(_id) is { } u) Put(u, _oldX, _oldY, _oldTurns); }

    static bool Put(SkylightRecord u, int x, int y, int turns)
    {
        if (SkylightService.Problem(SkylightRules.Footprint(u.Size, x, y, turns), u.id) != null) return false;
        (u.x, u.y, u.turns) = (x, y, turns & 3);
        SkylightService.Moved(u);
        return true;
    }
}
