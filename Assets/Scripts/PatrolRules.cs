using System;

namespace EcoPatrol {
    public enum Phase { Menu, Levels, Settings, Playing, Paused, Won, Lost }
    public sealed class Level {
        public readonly string Name;
        public readonly string[] Map;
        public readonly int Goal, Width, Height;
        public readonly int StartX, StartY;
        public Level(string name, params string[] map) {
            Name = name; Map = map; Height = map.Length; Width = map[0].Length;
            for (int y = 0; y < Height; y++) {
                if (map[y].Length != Width) throw new ArgumentException(name);
                for (int x = 0; x < Width; x++) {
                    if (map[y][x] == 'P') { StartX = x; StartY = y; }
                    if (map[y][x] == 'G') Goal++;
                }
            }
        }
        public char At(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height ? Map[y][x] : '#';
    }
    public interface IStorage {
        int Read(string key, int fallback);
        void Write(string key, int value);
        void Flush();
    }
    public sealed class Patrol {
        public static readonly Level[] Levels = {
            new Level("Станция сортировки",
                "#############", "#P.G......G.#", "#....#......#",
                "#.B..#...B..#", "#....#......#", "#G.........G#",
                "#.....G....E#", "#############"),
            new Level("Район контейнеров",
                "#############", "#P.G...B...G#", "#.###.###...#",
                "#G..B.....G.#", "#....#.B....#", "#.G..#....G.#",
                "#...B...G..E#", "#############"),
            new Level("Промышленный квартал",
                "#############", "#P.G.B....GG#", "#..#..#B.#..#",
                "#G.#G.#..#G.#", "#.B.....B...#", "#G.#..##..G.#",
                "#..B.G..B..E#", "#############")
        };
        public const int InitialLives = 3;
        public const double ShieldSeconds = 0.8;
        readonly IStorage storage;
        bool[,] collected = new bool[0,0];
        double shield;
        public Phase State { get; private set; } = Phase.Menu;
        public int Current { get; private set; }
        public int OpenLevel => Math.Max(0, Math.Min(Levels.Length - 1, storage.Read("open", 0)));
        public int Volume => Math.Max(0, Math.Min(100, storage.Read("volume", 65)));
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Points { get; private set; }
        public int Lives { get; private set; }
        public double Elapsed { get; private set; }
        public string Notice { get; private set; } = "";
        public Level Active => Levels[Current];

        public Patrol(IStorage persistent) { storage = persistent; }
        public int Record(int level) => storage.Read("record." + level, -1);

        public void Menu() { State = Phase.Menu; Notice = ""; }
        public void Select() { State = Phase.Levels; Notice = ""; }
        public void Settings() { State = Phase.Settings; Notice = ""; }
        public void SetVolume(int value) {
            storage.Write("volume", Math.Max(0, Math.Min(100, value)));
            storage.Flush();
        }
        public bool Start(int level) {
            if (level < 0 || level >= Levels.Length || level > OpenLevel) return false;
            Current = level;
            X = Active.StartX; Y = Active.StartY;
            Points = 0; Lives = InitialLives; Elapsed = 0; shield = 0;
            collected = new bool[Active.Width, Active.Height];
            Notice = "Соберите всю зелёную упаковку.";
            State = Phase.Playing;
            return true;
        }
        public void Restart() { Start(Current); }
        public bool Next() => State == Phase.Won && Current + 1 < Levels.Length && Start(Current + 1);
        public void Pause() { if (State == Phase.Playing) State = Phase.Paused; }
        public void Resume() { if (State == Phase.Paused) State = Phase.Playing; }
        public void Focus(bool focused) { if (!focused) Pause(); }
        public void Tick(double seconds) {
            if (State != Phase.Playing || seconds <= 0) return;
            Elapsed += seconds;
            shield = Math.Max(0, shield - seconds);
        }
        public char Tile(int x, int y) {
            char tile = Active.At(x,y);
            if (tile == 'P' || (tile == 'G' && collected[x,y])) return '.';
            return tile;
        }
        public bool Move(int dx, int dy) {
            if (State != Phase.Playing || Math.Abs(dx) + Math.Abs(dy) != 1) return false;
            int x = X + dx, y = Y + dy;
            char tile = Tile(x,y);
            if (tile == '#') return false;
            if (tile == 'E' && Points < Active.Goal) {
                Notice = "Выход закрыт. Осталось собрать: " + (Active.Goal - Points);
                return false;
            }
            X = x; Y = y;
            if (tile == 'G') {
                collected[x,y] = true;
                Points++;
                Notice = Points == Active.Goal ? "Цель выполнена. Двигайтесь к выходу." : "Зелёная упаковка принята.";
            } else if (tile == 'B' && shield <= 0) {
                Lives--;
                shield = ShieldSeconds;
                Notice = "Батарейка сняла жизнь.";
                if (Lives == 0) { State = Phase.Lost; Notice = "Жизни закончились."; }
            } else if (tile == 'E') {
                Win();
            }
            return true;
        }
        void Win() {
            if (Current + 1 < Levels.Length && Current + 1 > OpenLevel)
                storage.Write("open", Current + 1);
            // Equal results favor more remaining lives, then shorter time.
            int rank = Lives * 1000000 + Math.Max(0, 999999 - (int)Math.Min(999999, Elapsed * 100));
            if (rank > Record(Current)) storage.Write("record." + Current, rank);
            storage.Flush();
            State = Phase.Won;
            Notice = Current == Levels.Length - 1 ? "Все уровни пройдены." : "Открыт следующий уровень.";
        }
    }
}
