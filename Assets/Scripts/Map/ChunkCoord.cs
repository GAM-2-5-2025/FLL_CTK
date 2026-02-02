using System;

public readonly struct ChunkCoord : IEquatable<ChunkCoord>
{
    public readonly int cx;
    public readonly int cy;

    public ChunkCoord(int cx, int cy)
    {
        this.cx = cx;
        this.cy = cy;
    }

    public bool Equals(ChunkCoord other) => cx == other.cx && cy == other.cy;
    public override bool Equals(object obj) => obj is ChunkCoord other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            // dobar hash za grid
            int hash = 17;
            hash = hash * 31 + cx;
            hash = hash * 31 + cy;
            return hash;
        }
    }

    public override string ToString() => $"({cx},{cy})";
}
    