using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    public enum Direction { Up, Down, Left, Right }
    public enum CarColor { Red, Blue, Green, Yellow, Purple, Orange }

    [Serializable]
    public class CarSpawnData
    {
        public int id;
        public int x;
        public int y;
        public string dir = "Up";
        public string color = "Red";
        public int length = 1;
        public bool isMystery = false;
    }

    [Serializable]
    public class ObstacleData
    {
        public int x;
        public int y;
        public string type = "wall";
    }

    [Serializable]
    public class LevelData
    {
        public int levelId = 1;
        public string title = "Level 1";
        public string hint = "";
        public int gridWidth = 5;
        public int gridHeight = 5;
        public int trayCapacity = 7;
        public List<ObstacleData> obstacles = new List<ObstacleData>();
        public List<CarSpawnData> cars = new List<CarSpawnData>();
    }
}
