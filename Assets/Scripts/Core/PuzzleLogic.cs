using System;
using System.Collections.Generic;
using System.Text;

namespace CarMatch.Core
{
    public enum GameOutcome { Playing, Won, LostTrayFull, LostDeadlock }

    public struct CarRuntime
    {
        public int Id;
        public int X;
        public int Y;
        public Direction Dir;
        public CarColor Color;
        public int Length;
        public bool IsMystery;
        public bool IsRevealed;
    }

    public struct MoveResult
    {
        public bool Accepted;
        public int CarId;
        public CarColor Color;
        public int ExitSteps;
        public int InsertedTrayIndex;
        public bool Matched;
        public int MatchedStartIndex;
        public GameOutcome Outcome;
    }

    /// <summary>
    /// Pure C# simulation of Car Match rules: directional grid exit, 7-slot color-grouped tray,
    /// match-3 clearing, mystery car reveal, and win/loss/deadlock detection.
    /// </summary>
    public class PuzzleState
    {
        public int Width { get; }
        public int Height { get; }
        public int TrayCapacity { get; }
        public HashSet<(int x, int y)> Walls { get; } = new HashSet<(int, int)>();
        public List<CarRuntime> Cars { get; } = new List<CarRuntime>();
        public List<CarColor> Tray { get; } = new List<CarColor>();
        public GameOutcome Outcome { get; private set; } = GameOutcome.Playing;

        public PuzzleState(LevelData data)
        {
            Width = data.gridWidth;
            Height = data.gridHeight;
            TrayCapacity = data.trayCapacity > 0 ? data.trayCapacity : 7;

            if (data.obstacles != null)
            {
                foreach (var obs in data.obstacles)
                    Walls.Add((obs.x, obs.y));
            }

            if (data.cars != null)
            {
                foreach (var c in data.cars)
                {
                    Cars.Add(new CarRuntime
                    {
                        Id = c.id,
                        X = c.x,
                        Y = c.y,
                        Dir = ParseDirection(c.dir),
                        Color = ParseColor(c.color),
                        Length = c.length > 1 ? 2 : 1,
                        IsMystery = c.isMystery,
                        IsRevealed = !c.isMystery
                    });
                }
            }

            RefreshMysteryReveals();
            UpdateOutcome();
        }

        private PuzzleState(PuzzleState other)
        {
            Width = other.Width;
            Height = other.Height;
            TrayCapacity = other.TrayCapacity;
            Walls = other.Walls; // immutable after construction
            Cars = new List<CarRuntime>(other.Cars);
            Tray = new List<CarColor>(other.Tray);
            Outcome = other.Outcome;
        }

        public PuzzleState Clone() => new PuzzleState(this);

        public static Direction ParseDirection(string s)
        {
            return Enum.TryParse<Direction>(s, true, out var d) ? d : Direction.Up;
        }

        public static CarColor ParseColor(string s)
        {
            return Enum.TryParse<CarColor>(s, true, out var c) ? c : CarColor.Red;
        }

        public static (int dx, int dy) DirVector(Direction dir)
        {
            switch (dir)
            {
                case Direction.Up: return (0, 1);
                case Direction.Down: return (0, -1);
                case Direction.Left: return (-1, 0);
                case Direction.Right: return (1, 0);
                default: return (0, 1);
            }
        }

        public static IEnumerable<(int x, int y)> GetOccupiedCells(CarRuntime car)
        {
            yield return (car.X, car.Y);
            if (car.Length > 1)
            {
                if (car.Dir == Direction.Up || car.Dir == Direction.Down)
                    yield return (car.X, car.Y + 1);
                else
                    yield return (car.X + 1, car.Y);
            }
        }

        public bool CanCarExit(int carId, out int stepsToExit)
        {
            stepsToExit = 0;
            int idx = Cars.FindIndex(c => c.Id == carId);
            if (idx < 0) return false;

            var car = Cars[idx];
            var (dx, dy) = DirVector(car.Dir);

            // Build occupancy set excluding this car
            var occupied = new HashSet<(int, int)>(Walls);
            for (int i = 0; i < Cars.Count; i++)
            {
                if (i == idx) continue;
                foreach (var cell in GetOccupiedCells(Cars[i]))
                    occupied.Add(cell);
            }

            // Leading cell in movement direction
            int cx = car.X;
            int cy = car.Y;
            if (car.Length > 1)
            {
                if (car.Dir == Direction.Up) cy += 1;
                else if (car.Dir == Direction.Right) cx += 1;
            }

            while (true)
            {
                cx += dx;
                cy += dy;
                stepsToExit++;
                if (cx < 0 || cx >= Width || cy < 0 || cy >= Height)
                    return true;
                if (occupied.Contains((cx, cy)))
                    return false;
            }
        }

        public MoveResult TryPickCar(int carId)
        {
            var result = new MoveResult { Accepted = false, CarId = carId, Outcome = Outcome };
            if (Outcome != GameOutcome.Playing) return result;

            int idx = Cars.FindIndex(c => c.Id == carId);
            if (idx < 0) return result;

            if (!CanCarExit(carId, out int steps))
                return result;

            var car = Cars[idx];
            Cars.RemoveAt(idx);

            // Insert grouped by color into tray
            int insertIdx = Tray.Count;
            for (int i = Tray.Count - 1; i >= 0; i--)
            {
                if (Tray[i] == car.Color)
                {
                    insertIdx = i + 1;
                    break;
                }
            }
            Tray.Insert(insertIdx, car.Color);

            // Check match-3
            bool matched = false;
            int matchedStart = -1;
            for (int i = 0; i <= Tray.Count - 3; i++)
            {
                if (Tray[i] == Tray[i + 1] && Tray[i] == Tray[i + 2])
                {
                    matched = true;
                    matchedStart = i;
                    Tray.RemoveRange(i, 3);
                    break;
                }
            }

            RefreshMysteryReveals();
            UpdateOutcome();

            result.Accepted = true;
            result.Color = car.Color;
            result.ExitSteps = steps;
            result.InsertedTrayIndex = insertIdx;
            result.Matched = matched;
            result.MatchedStartIndex = matchedStart;
            result.Outcome = Outcome;
            return result;
        }

        private void RefreshMysteryReveals()
        {
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (c.IsMystery && !c.IsRevealed && CanCarExit(c.Id, out _))
                {
                    c.IsRevealed = true;
                    Cars[i] = c;
                }
            }
        }

        private void UpdateOutcome()
        {
            if (Cars.Count == 0 && Tray.Count == 0)
            {
                Outcome = GameOutcome.Won;
                return;
            }
            if (Tray.Count >= TrayCapacity)
            {
                Outcome = GameOutcome.LostTrayFull;
                return;
            }
            if (Cars.Count > 0)
            {
                bool anyMovable = false;
                for (int i = 0; i < Cars.Count; i++)
                {
                    if (CanCarExit(Cars[i].Id, out _))
                    {
                        anyMovable = true;
                        break;
                    }
                }
                if (!anyMovable)
                {
                    Outcome = GameOutcome.LostDeadlock;
                    return;
                }
            }
            Outcome = GameOutcome.Playing;
        }

        public string GetStateKey()
        {
            var sb = new StringBuilder(Cars.Count * 3 + Tray.Count + 2);
            for (int i = 0; i < Cars.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Cars[i].Id);
            }
            sb.Append('|');
            for (int i = 0; i < Tray.Count; i++)
                sb.Append((int)Tray[i]);
            return sb.ToString();
        }
    }
}
