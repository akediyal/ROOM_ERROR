using System;

namespace RoomError.Logic
{
    /// <summary>Integer grid coordinate. X = right, Y = forward (the side a piece of furniture faces).</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y) { X = x; Y = y; }

        public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y);
        public static Cell operator -(Cell a, Cell b) => new Cell(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(Cell a, Cell b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Cell a, Cell b) => !(a == b);

        /// <summary>Rotate counter-clockwise (seen from above) by 90 degrees, <paramref name="steps"/> times.</summary>
        public Cell Rotate(int steps)
        {
            steps = ((steps % 4) + 4) % 4;
            int x = X, y = Y;
            for (int i = 0; i < steps; i++) { int t = x; x = -y; y = t; }
            return new Cell(x, y);
        }

        public bool Equals(Cell other) => this == other;
        public override bool Equals(object obj) => obj is Cell c && c == this;
        public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663);
        public override string ToString() => $"({X},{Y})";

        public static readonly Cell[] Neighbours4 = { new Cell(1, 0), new Cell(-1, 0), new Cell(0, 1), new Cell(0, -1) };
    }
}
