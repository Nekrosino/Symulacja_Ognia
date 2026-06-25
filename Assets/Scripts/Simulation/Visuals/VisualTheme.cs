using UnityEngine;

namespace FireSimulation.Visuals
{
    [System.Serializable]
    public struct VisualTheme 
    {
        [Header("State Colors")]
        public Color32 UnburnedColor; // e.g., Forest Green
        public Color32 BurningColor;  // e.g., Bright Orange/Red
        public Color32 BurnedColor;   // e.g., Charcoal/Black
        
        [Header("Optional Modifiers")]
        public Color32 HighMoistureTint;  // river / wetland cells
        public Color32 CrownFireColor;    // STATE_BURNING_CROWN (bright yellow)
    }
}