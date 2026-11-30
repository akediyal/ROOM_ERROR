using System;

namespace RoomError.Logic
{
    /// <summary>
    /// ROOMFIT scaling: the player picks the canvas's physical width, which fixes ONE uniform metres-per-unit factor.
    /// Board geometry, furniture, colliders, tolerances and effects are all built in units and scaled by this single number.
    /// </summary>
    public readonly struct CanvasScale
    {
        public const float MinUnit = 0.025f; // 2.5 cm per cell: tabletop dollhouse
        public const float MaxUnit = 0.20f;  // 20 cm per cell: knee-high showroom
        public const float DefaultCanvasWidth = 0.6f;

        public readonly int Width, Depth;
        public readonly float MetresPerUnit;

        public CanvasScale(int width, int depth, float physicalWidthMetres)
        {
            Width = width; Depth = depth;
            MetresPerUnit = Clamp(physicalWidthMetres / Math.Max(Width, Depth), MinUnit, MaxUnit);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Physical size of the longest side, after clamping.</summary>
        public float PhysicalLongSide => MetresPerUnit * Math.Max(Width, Depth);
        public float PhysicalWidth => MetresPerUnit * Width;
        public float PhysicalDepth => MetresPerUnit * Depth;

        public static float MinLongSide(int w, int d) => MinUnit * Math.Max(w, d);
        public static float MaxLongSide(int w, int d) => MaxUnit * Math.Max(w, d);

        /// <summary>Board-local position (units, origin at board centre) of a cell's centre.</summary>
        public void CellCentre(Cell c, out float x, out float z)
        {
            x = c.X + 0.5f - Width * 0.5f;
            z = c.Y + 0.5f - Depth * 0.5f;
        }

        /// <summary>Inverse of <see cref="CellCentre"/>: the cell under a board-local point (units).</summary>
        public Cell CellAt(float x, float z) =>
            new Cell((int)Math.Floor(x + Width * 0.5f), (int)Math.Floor(z + Depth * 0.5f));

        /// <summary>"Comparable real-world size" readout, used for the showroom plaque.</summary>
        public float LifeSizeRatio => FurnitureCatalog.LifeSizeMetresPerUnit / MetresPerUnit;
    }
}
