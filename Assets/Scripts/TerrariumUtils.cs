using UnityEngine;

public static class TerrariumUtils
{
    // Terrarium encoding:
    // elevation(m) = (R*256 + G + B/256) - 32768
    public static float TerrariumToMeters(Color32 c)
    {
        return (c.r * 256f + c.g + c.b / 256f) - 32768f;
    }

    public static int ElevationToLevel(float meters, int stepMeters)
    {
        return Mathf.FloorToInt(meters / Mathf.Max(1, stepMeters));
    }
}
