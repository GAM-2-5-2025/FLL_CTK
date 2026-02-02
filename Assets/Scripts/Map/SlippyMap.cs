using System;

public static class SlippyMap
{
    // Global pixel coords at zoom z (slippy):
    // px in [0, 256*2^z), py in [0, 256*2^z)
    public static void LatLonToGlobalPixel(double latDeg, double lonDeg, int z, out double px, out double py)
    {
        double latRad = latDeg * Math.PI / 180.0;
        double n = Math.Pow(2.0, z);

        // normalized [0..1)
        double x = (lonDeg + 180.0) / 360.0;
        double y = (1.0 - Asinh(Math.Tan(latRad)) / Math.PI) / 2.0;

        px = x * 256.0 * n;
        py = y * 256.0 * n;
    }

    // Inverse: global pixel -> lat/lon (Web Mercator)
    public static void GlobalPixelToLatLon(double px, double py, int z, out double latDeg, out double lonDeg)
    {
        double n = Math.Pow(2.0, z);

        double x = px / (256.0 * n); // [0..1)
        double y = py / (256.0 * n); // [0..1)

        lonDeg = x * 360.0 - 180.0;

        // lat = atan(sinh(pi*(1-2y)))
        double t = Math.PI * (1.0 - 2.0 * y);
        double latRad = Math.Atan(Math.Sinh(t));
        latDeg = latRad * 180.0 / Math.PI;
    }

    public static void LatLonToTile(double latDeg, double lonDeg, int z, out int x, out int y)
    {
        LatLonToGlobalPixel(latDeg, lonDeg, z, out double px, out double py);
        x = (int)Math.Floor(px / 256.0);
        y = (int)Math.Floor(py / 256.0);
    }

    private static double Asinh(double v) => Math.Log(v + Math.Sqrt(v * v + 1.0));
}
