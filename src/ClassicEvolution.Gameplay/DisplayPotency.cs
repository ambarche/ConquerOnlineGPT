namespace ClassicEvolution.Gameplay;

/// <summary>Display metadata only. There is deliberately no implicit conversion to combat inputs.</summary>
public readonly record struct DisplayPotency
{
    public DisplayPotency(int value)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Displayed potency cannot be negative.");
        Value = value;
    }

    public int Value { get; }
}
