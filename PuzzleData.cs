using UnityEngine;

public class LevelData
{
    public int width;
    public int height;

    // 2d array, true = wall false = floor
    public bool[,] walls;

    public Vector2Int playerPos;
    public Vector2Int keyPos;

    // The wall cell that the exits spawn to
    public Vector2Int exitWallCell;

    // Creates a new leevel with the given size
    public LevelData(int w, int h)
    {
        width = w;
        height = h;
        walls = new bool[w, h];
    }

    public bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < width && p.y < height;
    public bool IsWall(Vector2Int p) => !InBounds(p) || walls[p.x, p.y];
}