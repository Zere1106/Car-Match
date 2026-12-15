using System.Collections.Generic;

namespace CarMatch.Core
{
    public struct SolveReport
    {
        public bool Solvable;
        public bool ValidColorCounts;
        public int TotalCars;
        public int MinMoves;
        public List<int> SolutionCarIds;
        public int StatesExplored;
        public string Message;
    }

    /// <summary>
    /// Guided DFS solver with visited-state memoization.
    /// Since every accepted move removes 1 car, any winning solution has length == TotalCars.
    /// </summary>
    public static class LevelSolver
    {
        public static SolveReport Solve(LevelData data, int maxStates = 100000)
        {
            var initial = new PuzzleState(data);
            var report = new SolveReport
            {
                TotalCars = initial.Cars.Count,
                ValidColorCounts = CheckColorMultiplesOfThree(initial.Cars),
                SolutionCarIds = new List<int>()
            };

            if (!ValidateLayout(data, initial, out string layoutErr))
            {
                report.Solvable = false;
                report.Message = layoutErr;
                return report;
            }

            if (!report.ValidColorCounts)
            {
                report.Solvable = false;
                report.Message = "Invalid color counts: each color must be a multiple of 3.";
                return report;
            }

            if (initial.Outcome == GameOutcome.Won)
            {
                report.Solvable = true;
                report.MinMoves = 0;
                report.Message = "Already solved (0 cars).";
                return report;
            }

            var visited = new HashSet<string>();
            var stack = new Stack<(PuzzleState state, List<int> path)>();

            visited.Add(initial.GetStateKey());
            stack.Push((initial, new List<int>()));

            int explored = 0;
            while (stack.Count > 0 && explored < maxStates)
            {
                var (current, path) = stack.Pop();
                explored++;

                var candidates = new List<(int score, PuzzleState next, int carId)>();
                for (int i = 0; i < current.Cars.Count; i++)
                {
                    int carId = current.Cars[i].Id;
                    if (!current.CanCarExit(carId, out _)) continue;

                    var next = current.Clone();
                    var res = next.TryPickCar(carId);
                    if (!res.Accepted) continue;

                    if (res.Outcome == GameOutcome.Won)
                    {
                        var winPath = new List<int>(path) { carId };
                        report.Solvable = true;
                        report.MinMoves = winPath.Count;
                        report.SolutionCarIds = winPath;
                        report.StatesExplored = explored;
                        report.Message = $"Solvable in {winPath.Count} moves ({explored} states explored).";
                        return report;
                    }

                    if (res.Outcome != GameOutcome.Playing) continue;

                    string key = next.GetStateKey();
                    if (!visited.Add(key)) continue;

                    int inTray = 0;
                    for (int t = 0; t < current.Tray.Count; t++)
                        if (current.Tray[t] == res.Color) inTray++;

                    int score = (res.Matched ? 100 : 0) + inTray * 20 - next.Tray.Count;
                    candidates.Add((score, next, carId));
                }

                candidates.Sort((a, b) => a.score.CompareTo(b.score));
                foreach (var cand in candidates)
                {
                    var nextPath = new List<int>(path) { cand.carId };
                    stack.Push((cand.next, nextPath));
                }
            }

            report.Solvable = false;
            report.StatesExplored = explored;
            report.Message = explored >= maxStates
                ? $"Search limit reached ({maxStates} states)."
                : $"Unsolvable! Explored {explored} states.";
            return report;
        }

        private static bool ValidateLayout(LevelData data, PuzzleState state, out string error)
        {
            if (data.gridWidth <= 0 || data.gridHeight <= 0)
            {
                error = "Invalid grid size: gridWidth and gridHeight must be > 0.";
                return false;
            }

            var occupied = new HashSet<(int, int)>();
            foreach (var wall in state.Walls)
            {
                if (wall.x < 0 || wall.x >= data.gridWidth || wall.y < 0 || wall.y >= data.gridHeight)
                {
                    error = $"Wall at ({wall.x},{wall.y}) is out of bounds ({data.gridWidth}x{data.gridHeight}).";
                    return false;
                }
                occupied.Add(wall);
            }

            var ids = new HashSet<int>();
            foreach (var car in state.Cars)
            {
                if (!ids.Add(car.Id))
                {
                    error = $"Duplicate car id: {car.Id}.";
                    return false;
                }
                foreach (var cell in PuzzleState.GetOccupiedCells(car))
                {
                    if (cell.x < 0 || cell.x >= data.gridWidth || cell.y < 0 || cell.y >= data.gridHeight)
                    {
                        error = $"Car {car.Id} at ({cell.x},{cell.y}) is out of bounds ({data.gridWidth}x{data.gridHeight}).";
                        return false;
                    }
                    if (!occupied.Add(cell))
                    {
                        error = $"Overlap detected at ({cell.x},{cell.y}) involving Car {car.Id}.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool CheckColorMultiplesOfThree(List<CarRuntime> cars)
        {
            var counts = new Dictionary<CarColor, int>();
            foreach (var c in cars)
            {
                counts.TryGetValue(c.Color, out int n);
                counts[c.Color] = n + 1;
            }
            foreach (var kv in counts)
            {
                if (kv.Value % 3 != 0) return false;
            }
            return true;
        }
    }
}
