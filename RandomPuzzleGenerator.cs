using System.Collections.Generic;
using UnityEngine;

public static class GenerateAndTestLevelGenerator
{
    public struct Settings
    {
        public int width, height;
        public int interiorWallCount;
        public int attempts;

        // Currently used for difficulty measured by solver optimal moves
        public int minOptimalMoves;
        public int maxOptimalMoves;

        public int seed;
        public bool useSeed;
    }

    public static bool TryGenerate(Settings s, GridPuzzleManager solverHost, out LevelData level, out int optimalMoves, out int usedSeed)
    {
        // If a seed is provided, then use it.
        // Otherwise generate a new seed and use that for this whole puzzle generation. This seed can be requested now if the user presses T
        usedSeed = s.useSeed ? s.seed : System.Guid.NewGuid().GetHashCode();

        System.Random rng = new System.Random(usedSeed);

        for (int attempt = 0; attempt < s.attempts; attempt++)
        {
            LevelData cand = new LevelData(s.width, s.height);

            // Boundary walls, this will always be a fixed value and can be hard changed in Unity for the meantime
            for (int x = 0; x < s.width; x++)
            {
                cand.walls[x, 0] = true;
                cand.walls[x, s.height - 1] = true;
            }
            for (int y = 0; y < s.height; y++)
            {
                cand.walls[0, y] = true;
                cand.walls[s.width - 1, y] = true;
            }

            // Exit on boundary wall
            cand.exitWallCell = RandomBoundaryWallCell(rng, s.width, s.height);
            cand.walls[cand.exitWallCell.x, cand.exitWallCell.y] = true;

            // Place Random interior walls
            PlaceRandomInteriorWalls(rng, cand, s.interiorWallCount);

            // Reject generations that leave innaccessible floor cells, e.g. if they are blocked behind walls
            if (!AllFloorsConnected(cand))
                continue;

            // Place player + key on empty cells/non wall cells
            cand.playerPos = RandomEmptyCell(rng, cand);
            cand.keyPos = RandomEmptyCell(rng, cand);

            // Player is not spawned on top of the key position
            int guard = 0;
            while (cand.keyPos == cand.playerPos && guard++ < 100)
                cand.keyPos = RandomEmptyCell(rng, cand);

            // Hand candidate to GridPuzzleManager for BFS solver eval
            solverHost.LoadLevelDataForSolving(cand);

            // Solver returns the shortest amount of possible moves to complete the puzzle
            if (solverHost.TryBFS(out int moves, out GridPuzzleManager.MoveDir[] _))
            {
                if (moves >= s.minOptimalMoves && moves <= s.maxOptimalMoves)
                {
                    level = cand;
                    optimalMoves = moves;
                    return true;
                }
            }
        }

        level = null;
        optimalMoves = -1;
        usedSeed = 0;
        return false;
    }

    static Vector2Int RandomBoundaryWallCell(System.Random rng, int w, int h)
    {
        // Pick one of 4 sides avoiding corners
        int side = rng.Next(4);
        return side switch
        {
            0 => new Vector2Int(rng.Next(1, w - 1), 0),           // Top
            1 => new Vector2Int(rng.Next(1, w - 1), h - 1),       // Bottom
            2 => new Vector2Int(0, rng.Next(1, h - 1)),           // Left
            _ => new Vector2Int(w - 1, rng.Next(1, h - 1)),       // Right
        };
    }

    // Randomly places interior walls inside the puzzle grid
    static void PlaceRandomInteriorWalls(System.Random rng, LevelData level, int count)
    {
        int placed = 0;
        int guard = 0;

        // Continue to place walls until the desired amount is reached
        while (placed < count && guard++ < count * 50)
        {
            // Choose a random grid position
            int x = rng.Next(1, level.width - 1);
            int y = rng.Next(1, level.height - 1);
            var p = new Vector2Int(x, y);

            // Do not overwrite the exit cell
            if (p == level.exitWallCell) continue;
            if (level.walls[x, y]) continue;

            level.walls[x, y] = true;
            placed++;
        }
    }

    // Used for placing the player and key, returns random walkable cells
    static Vector2Int RandomEmptyCell(System.Random rng, LevelData level)
    {
        int guard = 0;
        while (guard++ < 5000)
        {
            int x = rng.Next(1, level.width - 1);
            int y = rng.Next(1, level.height - 1);
            if (!level.walls[x, y])
                return new Vector2Int(x, y);
        }

        // Fallback if no empty cell was found, but this should never trigger unless there are a copious amount of inner walls
        return new Vector2Int(1, 1);
    }

    // Makes sure that all floor tiles are reachable by the player
    static bool AllFloorsConnected(LevelData level)
    {
        if (!TryFindAnyEmpty(level, out Vector2Int start))
            return false;

        int totalEmpty = CountEmpty(level);
        int reached = FloodFillCount(level, start);

        return reached == totalEmpty;
    }

    // Finds the first empty floor cell in the grid, used for connectivity checks (above)
    static bool TryFindAnyEmpty(LevelData level, out Vector2Int cell)
    {
        for (int y = 0; y < level.height; y++)
            for (int x = 0; x < level.width; x++)
            {
                if (!level.walls[x, y])
                {
                    cell = new Vector2Int(x, y);
                    return true;
                }
            }

        cell = default;
        return false;
    }

    // Counts the number of walkable tiles, used for connectivity (above)
    static int CountEmpty(LevelData level)
    {
        int n = 0;
        for (int y = 0; y < level.height; y++)
            for (int x = 0; x < level.width; x++)
                if (!level.walls[x, y]) n++;
        return n;
    }

    // Performs a search to count how many floor tiles are reachable from the starting position
    static int FloodFillCount(LevelData level, Vector2Int start)
    {
        var q = new Queue<Vector2Int>();
        var visited = new bool[level.width, level.height];

        // Begin search
        q.Enqueue(start);
        visited[start.x, start.y] = true;

        int count = 0;
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        while (q.Count > 0)
        {
            var p = q.Dequeue();
            count++;

            foreach (var d in dirs)
            {
                var n = p + d;
                if (!level.InBounds(n)) continue; // Ignore outside grid
                if (visited[n.x, n.y]) continue; // Ignore already visited cells
                if (level.walls[n.x, n.y]) continue; // Ignore cell walls

                visited[n.x, n.y] = true;
                q.Enqueue(n);
            }
        }

        return count;
    }
}