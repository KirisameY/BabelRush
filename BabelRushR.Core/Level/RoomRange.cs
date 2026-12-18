namespace BabelRushR.Core.Level;

public readonly record struct RoomRange(double Start, double End)
{
    public double Length => End - Start;

    public bool Contains(double position) => position >= Start && position < End;
}
