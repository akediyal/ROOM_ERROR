using System.Collections.Generic;

namespace RoomError.Logic
{
    /// <summary>
    /// The eight ROOMFIT puzzles, in logical units ('.' = floor, '#' = structural fixture; top row = far edge).
    /// Fixture layouts were found with LogicTests' generator and every puzzle is proven solvable by
    /// <see cref="Solver"/> in the test suite. Puzzles 3, 5, 6, 7 cannot be solved without transforming furniture.
    /// </summary>
    public static class Levels
    {
        static FurnitureKind[] P(params FurnitureKind[] k) => k;

        public static readonly LevelDef[] All =
        {
            new LevelDef
            {
                Id = "RF-01", Name = "ORIENTATION DAY",
                Brief = "Welcome to the system. Fit the starter set. Every cell has a purpose.",
                Map = new[] { "......", "......", "......", "......" },
                Pieces = P(FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Chair, FurnitureKind.Chair, FurnitureKind.Lamp, FurnitureKind.Plant),
            },
            new LevelDef
            {
                Id = "RF-02", Name = "RECEPTION AREA",
                Brief = "Structural columns are not negotiable. Visitors must be seated.",
                Map = new[] { "........", "........", "..#....#", "........", "...#..#." },
                Pieces = P(FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Bench, FurnitureKind.Chair, FurnitureKind.Chair,
                           FurnitureKind.Cabinet, FurnitureKind.Cabinet, FurnitureKind.Plant, FurnitureKind.Plant),
            },
            new LevelDef
            {
                Id = "RF-03", Name = "STORAGE CLOSET",
                Brief = "Three chairs will not fit. Three ladders might. Some chairs are ladders.",
                Map = new[] { "##..#..", ".#..#..", ".......", "..#....", "......." },
                Pieces = P(FurnitureKind.ChairLadder, FurnitureKind.ChairLadder, FurnitureKind.ChairLadder, FurnitureKind.Sofa,
                           FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Chair),
            },
            new LevelDef
            {
                Id = "RF-04", Name = "MURPHY'S LAW",
                Brief = "The client sleeps here. The bed must be deployed. Plan for clearance.",
                Map = new[] { "..#.#...", "........", "#.......", "........", ".#......", "........", "........", "........" },
                Pieces = P(FurnitureKind.MurphyBed, FurnitureKind.Sofa, FurnitureKind.Chair, FurnitureKind.Chair, FurnitureKind.Table,
                           FurnitureKind.Lamp, FurnitureKind.Plant, FurnitureKind.Cabinet, FurnitureKind.Cabinet),
                Required = new Dictionary<FurnitureKind, int> { { FurnitureKind.MurphyBed, 1 } },
            },
            new LevelDef
            {
                Id = "RF-05", Name = "THE LONG MEETING",
                Brief = "A sofa that extends. A chair that climbs. Neither is optional.",
                Map = new[] { "........", ".....#..", ".#......", "....#...", "#.......", "........" },
                Pieces = P(FurnitureKind.SofaCentipede, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Bench, FurnitureKind.Chair,
                           FurnitureKind.TallChair, FurnitureKind.ChairLadder, FurnitureKind.Cabinet, FurnitureKind.Cabinet,
                           FurnitureKind.Plant, FurnitureKind.Plant, FurnitureKind.Lamp),
            },
            new LevelDef
            {
                Id = "RF-06", Name = "INFINITE STORAGE",
                Brief = "The drawer must remain open. It is not finished opening. It is never finished opening.",
                Map = new[] { "........", ".......#", "........", "#..#....", "........", ".....#..", "#......#" },
                Pieces = P(FurnitureKind.InfiniteDrawer, FurnitureKind.RecursiveChair, FurnitureKind.RecursiveChair, FurnitureKind.Sofa,
                           FurnitureKind.Table, FurnitureKind.Chair, FurnitureKind.Chair, FurnitureKind.Bench,
                           FurnitureKind.Cabinet, FurnitureKind.Cabinet),
                Required = new Dictionary<FurnitureKind, int> { { FurnitureKind.InfiniteDrawer, 1 } },
            },
            new LevelDef
            {
                Id = "RF-07", Name = "CONJOINED LOUNGE",
                Brief = "Two sofas that could not be separated. Sixty-three cells. Sixty-three.",
                Map = new[] { "........", ".....#..", "........", "........", "........", "........", "........", "........" },
                Pieces = P(FurnitureKind.FusedSofa, FurnitureKind.FusedSofa, FurnitureKind.Sofa, FurnitureKind.RecursiveChair,
                           FurnitureKind.ChairLadder, FurnitureKind.ChairLadder, FurnitureKind.Bench, FurnitureKind.Table,
                           FurnitureKind.Chair, FurnitureKind.Cabinet, FurnitureKind.Cabinet, FurnitureKind.Plant, FurnitureKind.Plant),
            },
            new LevelDef
            {
                Id = "RF-08", Name = "EVERYTHING FITS SOMEWHERE",
                Brief = "Final showroom. Bed deployed. Drawer open. Plant flourishing. Everything fits somewhere.",
                Map = new[] { ".#..#.....", "..........", "..........", "..........", ".......#..", "......#...", ".......#..", "..........", ".....#...." },
                Pieces = P(FurnitureKind.MurphyBed, FurnitureKind.InfiniteDrawer, FurnitureKind.SofaCentipede, FurnitureKind.FusedSofa,
                           FurnitureKind.ChairLadder, FurnitureKind.RecursiveChair, FurnitureKind.SuspiciousPlant, FurnitureKind.Table,
                           FurnitureKind.GiantLamp, FurnitureKind.Lamp, FurnitureKind.Cabinet),
                Required = new Dictionary<FurnitureKind, int>
                {
                    { FurnitureKind.MurphyBed, 1 }, { FurnitureKind.InfiniteDrawer, 1 }, { FurnitureKind.SuspiciousPlant, 1 },
                },
            },
        };
    }
}
