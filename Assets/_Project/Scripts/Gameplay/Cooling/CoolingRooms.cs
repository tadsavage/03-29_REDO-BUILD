using System;
using System.Collections.Generic;

/// <summary>Which squares belong to one closed room, and how a room's climate survives a change of the walls. Pure, tested.</summary>
public static class CoolingRooms
{
    static readonly int[] DX = { 1, 0, -1, 0 }, DY = { 0, 1, 0, -1 };

    /// <summary>The room number of every square (-1 = not in a closed room) and the size of each room. A room is a group of joined squares that
    /// cannot reach the edge of the map without crossing a wall. Squares without a floor count as open but not as room.</summary>
    public static (int[,] map, List<int> sizes) Find(bool[,] walls, bool[,] floor)
    {
        int w = walls.GetLength(0), h = walls.GetLength(1);
        var map = new int[w, h];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) map[x, y] = -1;
        var seen = new bool[w, h];
        var sizes = new List<int>();
        var group = new List<(int x, int y)>();
        for (int sx = 0; sx < w; sx++)
            for (int sy = 0; sy < h; sy++)
            {
                if (seen[sx, sy] || walls[sx, sy]) continue;
                group.Clear(); group.Add((sx, sy)); seen[sx, sy] = true;
                bool outdoors = false; int size = 0;
                for (int i = 0; i < group.Count; i++)
                {
                    var (x, y) = group[i];
                    if (floor[x, y]) size++;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) outdoors = true;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + DX[d], ny = y + DY[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[nx, ny] || walls[nx, ny]) continue;
                        seen[nx, ny] = true; group.Add((nx, ny));
                    }
                }
                if (outdoors || size == 0) continue;
                foreach (var (x, y) in group) if (floor[x, y]) map[x, y] = sizes.Count;
                sizes.Add(size);
            }
        return (map, sizes);
    }

    /// <summary>The climate of every new room out of what its squares had before: the average temperature, and the setpoint most squares had.
    /// <paramref name="before"/> returns null for a square that had none.</summary>
    public static List<(float temp, float setpoint)> Carry(int[,] map, int rooms, Func<int, int, (float temp, float setpoint)?> before)
    {
        var sum = new float[rooms]; var known = new int[rooms];
        var votes = new Dictionary<float, int>[rooms];
        for (int x = 0; x < map.GetLength(0); x++)
            for (int y = 0; y < map.GetLength(1); y++)
            {
                int r = map[x, y];
                if (r < 0 || before(x, y) is not { } b) continue;
                sum[r] += b.temp; known[r]++;
                votes[r] ??= new Dictionary<float, int>();
                votes[r].TryGetValue(b.setpoint, out int n); votes[r][b.setpoint] = n + 1;
            }
        var result = new List<(float, float)>();
        for (int r = 0; r < rooms; r++)
        {
            float set = CoolingRules.StartSet; int most = 0;
            if (votes[r] != null) foreach (var kv in votes[r]) if (kv.Value > most) { most = kv.Value; set = kv.Key; }
            result.Add((known[r] > 0 ? sum[r] / known[r] : CoolingRules.Outside, set));
        }
        return result;
    }
}
