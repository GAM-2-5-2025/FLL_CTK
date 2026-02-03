using UnityEngine;

namespace Digging
{
    public enum ToolMode
    {
        Continuous,
        BurstOnRightClick
    }

    [CreateAssetMenu(menuName = "Excavation/Tool Data")]
    public class ToolData : ScriptableObject
    {
        public string displayName;
        public ToolMode mode;

        [Header("Type")]
        public bool isBrush = false; // <-- BITNO

        [Header("Dig visuals")]
        public float brushRadiusPx = 8f;
        public float ticksPerSecond = 25f;

        [Header("Dig gameplay")]
        public float removeHardness = 0.05f;  // float sada
        public float addDepth = 0.2f;         // float ako želiš smooth
        public bool canReveal = false;
    }
}
