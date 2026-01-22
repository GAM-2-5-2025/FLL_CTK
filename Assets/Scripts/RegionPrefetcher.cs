using System.Collections;
using UnityEngine;

public class RegionPrefetcher : MonoBehaviour
{
    public RegionManager regionManager;
    public LandMaskProvider landMask;
    public int zoom = 14;
    public int regionSizeSlippyTiles = 16;

    [Header("Status")]
    public bool isPrefetching;
    public int done;
    public int total;

    private void Awake()
    {
        if (regionManager == null) Debug.LogError("RegionPrefetcher: missing RegionManager");
        if (landMask == null) Debug.LogError("RegionPrefetcher: missing LandMaskProvider");
    }

    private void OnEnable()
    {
        if (regionManager != null)
            regionManager.OnRegionChanged += HandleRegionChanged;
    }

    private void OnDisable()
    {
        if (regionManager != null)
            regionManager.OnRegionChanged -= HandleRegionChanged;
    }

    private void HandleRegionChanged()
    {
        StopAllCoroutines();
        StartCoroutine(PrefetchRegion());
    }

    private IEnumerator PrefetchRegion()
    {
        isPrefetching = true;
        done = 0;
        total = regionSizeSlippyTiles * regionSizeSlippyTiles;

        int baseX = regionManager.BaseTileX;
        int baseY = regionManager.BaseTileY;

        for (int dy = 0; dy < regionSizeSlippyTiles; dy++)
        {
            for (int dx = 0; dx < regionSizeSlippyTiles; dx++)
            {
                int tx = baseX + dx;
                int ty = baseY + dy;

                bool finished = false;

                landMask.RequestMaskPixels(
                    zoom, tx, ty,
                    _ => { finished = true; },
                    err => { Debug.LogWarning(err); finished = true; }
                );

                while (!finished) yield return null;

                done++;
            }
        }

        isPrefetching = false;
    }
}
