using System;

[Serializable]
public struct ChunkCoord : IEquatable<ChunkCoord>
{
    public int cx;
    public int cy;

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
            int h = cx;
            h = (h * 397) ^ cy;
            return h;
        }
    }

    public override string ToString() => $"({cx},{cy})";
}
