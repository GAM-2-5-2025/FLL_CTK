using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LatLonTMPUI : MonoBehaviour
{
    [Header("UI (TMP)")]
    public TMP_InputField latInput;
    public TMP_InputField lonInput;
    public Button goButton;

    [Header("Logic")]
    public LatLonSpawner spawner;

    [Header("Defaults")]
    public bool fillFromSpawnerOnStart = true;

    private void Start()
    {
        if (goButton != null)
            goButton.onClick.AddListener(TryGo);

        // Enter/Submit without using legacy Input API (works with new Input System)
        if (latInput != null)
            latInput.onSubmit.AddListener(_ => TryGo());
        if (lonInput != null)
            lonInput.onSubmit.AddListener(_ => TryGo());

        if (fillFromSpawnerOnStart && spawner != null)
        {
            if (latInput != null) latInput.text = spawner.latitude.ToString(CultureInfo.InvariantCulture);
            if (lonInput != null) lonInput.text = spawner.longitude.ToString(CultureInfo.InvariantCulture);
        }
    }

    private void TryGo()
    {
        if (spawner == null || latInput == null || lonInput == null) return;

        if (!TryParseDouble(latInput.text, out double lat))
        {
            Debug.LogWarning("LatLonTMPUI: invalid latitude");
            return;
        }
        if (!TryParseDouble(lonInput.text, out double lon))
        {
            Debug.LogWarning("LatLonTMPUI: invalid longitude");
            return;
        }

        // Web Mercator safe range
        lat = Mathf.Clamp((float)lat, -85f, 85f);
        lon = WrapLon(lon);

        spawner.TeleportToLatLon(lat, lon);
    }

    private static bool TryParseDouble(string s, out double v)
    {
        v = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;

        s = s.Trim().Replace(',', '.'); // allow comma decimals
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    private static double WrapLon(double lon)
    {
        lon %= 360.0;
        if (lon > 180.0) lon -= 360.0;
        if (lon < -180.0) lon += 360.0;
        return lon;
    }
}
