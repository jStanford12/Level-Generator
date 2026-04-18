using System.Collections;
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class GridPuzzleManager : MonoBehaviour
{
    [Header("Prefabs")]
    // Prefabs using to build the level
    public GameObject floorPrefab;
    public GameObject wallPrefab;
    public GameObject playerPrefab;
    public GameObject keyPrefab;
    public GameObject exitPrefab;

    [Header("Parents")]
    // Keeps the grid in a hierarchy
    public Transform gridRoot;

    [Header("Tuning")]
    // Size of each grid cell/sprite, how long it should take to move 
    public float cellSize = 1f;
    public float moveSeconds = 0.12f;

    [Header("Main UI")]
    public GameObject mainMenuPanel;
    public GameObject winPanel;
    public GameObject unsolvablePanel;
    public GameObject resultsPanel;

    public TMP_Text titleText;
    public TMP_Text moveCounter;
    public TMP_Text seedText;
    public TMP_Text winDetailsText;
    public TMP_Text resultsText;
    public TMP_Text testModeText;

    public TMP_InputField seedInputField;

    private bool[,] walls; // Collision grid, true = wall
    private int width, height;

    private Vector2Int playerPos; // Current position in the grid for the player
    private GameObject playerObj;

    private Vector2Int keyPos; // Current position in the grid for the key
    private GameObject keyObj;
    private bool hasKey; // Checks whether the player has the key

    private Vector2Int exitWallCell; // Exit is shown as a different coloured wall cell
    private Vector2Int exitOutsideCell;
    private GameObject exitObj;

    private bool isMoving; // Used to prevent input when the player is moving already
    private int moveCount = 0; // Count of moves from the player

    public enum MoveDir { Up, Down, Left, Right }

    private bool puzzleUnsolvable = false; // If solver says unsolvable, show unsolvable menu
    private int optimalMoves = -1; // Shortest possible moves to victory, -1 = unsolvable
    private bool puzzleFinished = false;

    [Header("Generation (Random)")]
    public bool useGeneratedLevel = true;
    public int genWidth = 20;
    public int genHeight = 9;
    public int genInteriorWallCount = 15;
    public int genAttempts = 500;

    public int genMinOptimalMoves = 10;
    public int genMaxOptimalMoves = 40;

    public bool genUseSeed = false;
    public int genSeed = 12345;

    private LevelData currentLevel;

    private int currentSeed = 0;
    private bool showingSeed = false;

    public enum PuzzleDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    private PuzzleDifficulty selectedDifficulty = PuzzleDifficulty.Normal;

    [Header("Test Mode")]
    public bool testMode = false;

    [System.Serializable]
    public struct TestPuzzleEntry
    {
        public int seed;
        public PuzzleDifficulty difficulty;
    }

    [System.Serializable]
    public class PuzzleResult
    {
        public int puzzleNumber;
        public int seed;
        public PuzzleDifficulty difficulty;
        public int playerMoves;
        public int optimalMoves;
        public bool completed;
    }

    [Header("Predetermined Test Sequence")]
    public List<TestPuzzleEntry> testPuzzleSequence = new List<TestPuzzleEntry>();

    private List<PuzzleResult> testResults = new List<PuzzleResult>();
    private bool testSessionActive = false;
    private int currentTestIndex = -1;
    private bool currentPuzzleRecorded = false;

    void Start()
    {
        if (resultsPanel) resultsPanel.SetActive(false);
        ShowMainMenu();
    }

    void Update()
    {
        if (isMoving) return;

        // Main menu only
        if (mainMenuPanel != null && mainMenuPanel.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.T))
            {
                showingSeed = !showingSeed;
                UpdateSeedText();
            }

            // Researcher shortcut to view results from this Unity session
            if (Input.GetKeyDown(KeyCode.F9))
            {
                ShowResultsPanel();
            }

            return;
        }

        if (puzzleFinished)
        {
            // During a test session, R advances to the next test puzzle
            if (Input.GetKeyDown(KeyCode.R))
            {
                if (testSessionActive)
                    ContinueTestSession();
                else
                    ReturnToMenu();
            }
            return;
        }

        // If unsolvable, block movement
        if (puzzleUnsolvable)
        {
            if (Input.GetKeyDown(KeyCode.R))
                ReturnToMenu();
            return;
        }

        // Reads movement input
        Vector2Int dir = Vector2Int.zero;

        // Because GridToWorld flips y, we swap up/down for controls
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) dir = Vector2Int.down;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) dir = Vector2Int.up;
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) dir = Vector2Int.left;
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) dir = Vector2Int.right;

        if (dir != Vector2Int.zero) TryMove(dir);

        // Return to menu
        if (Input.GetKeyDown(KeyCode.R))
        {
            ReturnToMenu();
        }

        // Manually run the solver, also showing the solution for players who are stuck
        if (Input.GetKeyDown(KeyCode.B))
        {
            if (TryBFS(out int minMoves, out MoveDir[] sol))
            {
                Debug.Log($"SOLVABLE. Shortest moves = {minMoves}. Path = {string.Join(",", sol)}");
            }
            else
            {
                Debug.Log("UNSOLVABLE.");
                ShowUnsolvable();
            }
        }

        // Toggle seed display
        if (Input.GetKeyDown(KeyCode.T))
        {
            showingSeed = !showingSeed;
            UpdateSeedText();
        }
    }

    // -------------------------
    // MENU / GAME FLOW
    // -------------------------

    void ResetGameState()
    {
        if (winPanel) winPanel.SetActive(false);
        if (unsolvablePanel) unsolvablePanel.SetActive(false);
        if (mainMenuPanel) mainMenuPanel.SetActive(false);
        if (resultsPanel) resultsPanel.SetActive(false);

        // In test mode, hide the HUD counter from the participant
        if (moveCounter) moveCounter.gameObject.SetActive(!testMode);
        if (seedText) seedText.gameObject.SetActive(true);

        moveCount = 0;
        optimalMoves = -1;
        currentSeed = 0;
        showingSeed = false;
        currentPuzzleRecorded = false;

        hasKey = false;
        puzzleUnsolvable = false;
        puzzleFinished = false;
        isMoving = false;

        UpdateMoveCounter();
        UpdateSeedText();

        ClearSpawnedLevel();
    }

    public void ShowMainMenu()
    {
        ResetGameState();

        if (mainMenuPanel) mainMenuPanel.SetActive(true);
        if (resultsPanel) resultsPanel.SetActive(false);

        if (titleText)
            titleText.text = "Sliding Key Puzzle";

        if (seedInputField)
            seedInputField.text = "";

        UpdateTestModeText();
    }

    public void ReturnToMenu()
    {
        ShowMainMenu();
    }

    public void StartRandomPuzzle()
    {
        testSessionActive = false;
        currentTestIndex = -1;

        ResetGameState();

        var settings = new GenerateAndTestLevelGenerator.Settings
        {
            width = genWidth,
            height = genHeight,
            interiorWallCount = genInteriorWallCount,
            attempts = genAttempts,
            minOptimalMoves = genMinOptimalMoves,
            maxOptimalMoves = genMaxOptimalMoves,
            useSeed = false,
            seed = 0
        };

        ApplyDifficultyToSettings(ref settings);
        GeneratePuzzleFromSettings(settings);
    }

    public void StartSeededPuzzle()
    {
        testSessionActive = false;
        currentTestIndex = -1;

        if (seedInputField == null)
        {
            Debug.Log("Seed input field not assigned.");
            return;
        }

        if (!int.TryParse(seedInputField.text, out int parsedSeed))
        {
            Debug.Log("Invalid seed input.");
            return;
        }

        ResetGameState();

        var settings = new GenerateAndTestLevelGenerator.Settings
        {
            width = genWidth,
            height = genHeight,
            interiorWallCount = genInteriorWallCount,
            attempts = genAttempts,
            minOptimalMoves = genMinOptimalMoves,
            maxOptimalMoves = genMaxOptimalMoves,
            useSeed = true,
            seed = parsedSeed
        };

        ApplyDifficultyToSettings(ref settings);
        GeneratePuzzleFromSettings(settings);
    }

    public void StartTestSession()
    {
        if (testPuzzleSequence == null || testPuzzleSequence.Count == 0)
        {
            Debug.Log("No test puzzle sequence assigned.");
            return;
        }

        testResults.Clear();
        testSessionActive = true;
        currentTestIndex = 0;

        StartCurrentTestPuzzle();
    }

    void StartCurrentTestPuzzle()
    {
        if (!testSessionActive) return;

        if (currentTestIndex < 0 || currentTestIndex >= testPuzzleSequence.Count)
        {
            Debug.Log("Test session complete.");
            ShowMainMenu();
            return;
        }

        var entry = testPuzzleSequence[currentTestIndex];
        selectedDifficulty = entry.difficulty;

        ResetGameState();

        var settings = new GenerateAndTestLevelGenerator.Settings
        {
            width = genWidth,
            height = genHeight,
            interiorWallCount = genInteriorWallCount,
            attempts = genAttempts,
            minOptimalMoves = genMinOptimalMoves,
            maxOptimalMoves = genMaxOptimalMoves,
            useSeed = true,
            seed = entry.seed
        };

        ApplyDifficultyToSettings(ref settings);
        GeneratePuzzleFromSettings(settings);
    }

    public void ContinueTestSession()
    {
        if (!testSessionActive) return;

        currentTestIndex++;

        if (currentTestIndex >= testPuzzleSequence.Count)
        {
            Debug.Log("All test puzzles completed.");
            ShowMainMenu();
            return;
        }

        StartCurrentTestPuzzle();
    }

    void GeneratePuzzleFromSettings(GenerateAndTestLevelGenerator.Settings settings)
    {
        if (!GenerateAndTestLevelGenerator.TryGenerate(settings, this, out currentLevel, out int bestMoves, out int usedSeed))
        {
            puzzleUnsolvable = true;
            optimalMoves = -1;
            currentSeed = 0;
            UpdateMoveCounter();
            UpdateSeedText();
            ShowUnsolvable();
            return;
        }

        currentSeed = usedSeed;
        optimalMoves = bestMoves;
        currentPuzzleRecorded = false;

        UpdateMoveCounter();
        UpdateSeedText();

        BuildLevelFromData(currentLevel);
        SpawnActors();
        FrameCamera();

        if (moveCounter) moveCounter.gameObject.SetActive(!testMode);
    }

    public void SetEasyDifficulty()
    {
        selectedDifficulty = PuzzleDifficulty.Easy;
        Debug.Log("Difficulty: Easy");
    }

    public void SetNormalDifficulty()
    {
        selectedDifficulty = PuzzleDifficulty.Normal;
        Debug.Log("Difficulty: Normal");
    }

    public void SetHardDifficulty()
    {
        selectedDifficulty = PuzzleDifficulty.Hard;
        Debug.Log("Difficulty: Hard");
    }

    void ApplyDifficultyToSettings(ref GenerateAndTestLevelGenerator.Settings settings)
    {
        switch (selectedDifficulty)
        {
            case PuzzleDifficulty.Easy:
                settings.minOptimalMoves = 3;
                settings.maxOptimalMoves = 5;
                break;

            case PuzzleDifficulty.Normal:
                settings.minOptimalMoves = 6;
                settings.maxOptimalMoves = 8;
                break;

            case PuzzleDifficulty.Hard:
                settings.minOptimalMoves = 9;
                settings.maxOptimalMoves = 11;
                break;
        }
    }

    public void SetTestMode(bool enabled)
    {
        testMode = enabled;
        UpdateTestModeText();
    }

    public void ToggleTestMode()
    {
        testMode = !testMode;
        UpdateTestModeText();
    }

    void UpdateTestModeText()
    {
        if (!testModeText) return;
        testModeText.text = testMode ? "Test Mode: ON" : "Test Mode: OFF";
    }

    // -------------------------
    // LEVEL BUILDING
    // -------------------------

    void BuildLevel(string[] rows)
    {
        height = rows.Length;
        width = rows[0].Length;
        walls = new bool[width, height];

        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                char c = rows[y][x];

                // Walls, treat the exit cell as a wall also.
                if (c == '#' || c == 'E')
                {
                    walls[x, y] = true;

                    // Spawn the wall tile
                    var wallObj = Instantiate(wallPrefab, GridToWorld(x, y), Quaternion.identity, gridRoot);

                    // Store the location of the exit cell and make it a different colour
                    if (c == 'E')
                    {
                        exitWallCell = new Vector2Int(x, y);

                        var sr = wallObj.GetComponent<SpriteRenderer>();
                        if (sr) sr.color = new Color(0.75f, 0.75f, 0.75f, 1f);
                    }

                    continue;
                }

                // Floor
                Instantiate(floorPrefab, GridToWorld(x, y), Quaternion.identity, gridRoot);

                // Track the spawn points of the player and key
                if (c == 'P') playerPos = new Vector2Int(x, y);
                else if (c == 'K') keyPos = new Vector2Int(x, y);
            }

        // If E for whatever reason is not on the boundary, this falls back to the right of the exit cell
        exitOutsideCell = OutsideExitCell(exitWallCell);
    }

    void BuildLevelFromData(LevelData level)
    {
        LoadLevelDataForSolving(level); // sets width/height/walls/playerPos/keyPos/exitWallCell

        // Spawn floor + wall tiles
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var p = new Vector2Int(x, y);
                bool wall = walls[x, y];

                if (!wall)
                    Instantiate(floorPrefab, GridToWorld(x, y), Quaternion.identity, gridRoot);
                else
                {
                    var wallObj = Instantiate(wallPrefab, GridToWorld(x, y), Quaternion.identity, gridRoot);

                    if (p == exitWallCell)
                    {
                        var sr = wallObj.GetComponent<SpriteRenderer>();
                        if (sr) sr.color = new Color(0.75f, 0.75f, 0.75f, 1f);
                    }
                }
            }

        exitOutsideCell = OutsideExitCell(exitWallCell);
    }

    void SpawnActors()
    {
        // Spawn the player at the earlier recorded position
        playerObj = Instantiate(playerPrefab, GridToWorld(playerPos), Quaternion.identity);

        // Same for key
        keyObj = Instantiate(keyPrefab, GridToWorld(keyPos), Quaternion.identity);

        // Spawn exit sprite next to the exit wall tile
        exitObj = Instantiate(exitPrefab, GridToWorld(exitOutsideCell), Quaternion.identity);

        UpdateExit();
    }

    void ClearSpawnedLevel()
    {
        // Clear tiles
        if (gridRoot)
        {
            for (int i = gridRoot.childCount - 1; i >= 0; i--)
                Destroy(gridRoot.GetChild(i).gameObject);
        }

        // Clear actors
        if (playerObj) Destroy(playerObj);
        if (keyObj) Destroy(keyObj);
        if (exitObj) Destroy(exitObj);

        // Reset references
        playerObj = null;
        keyObj = null;
        exitObj = null;

        // Reset state flags for new level
        hasKey = false;
        puzzleUnsolvable = false;
        puzzleFinished = false;
        isMoving = false;
    }

    // -------------------------
    // PLAYER MOVEMENT
    // -------------------------

    void TryMove(Vector2Int dir)
    {
        var dest = SlideDestination(playerPos, dir);
        if (dest == playerPos) return; // No movement if blocked
        StartCoroutine(MoveRoutine(dest));
    }

    Vector2Int SlideDestination(Vector2Int start, Vector2Int dir)
    {
        var cur = start;
        while (true)
        {
            var next = cur + dir;
            if (IsWall(next)) break; // Stop before the wall tile
            cur = next;
        }
        return cur;
    }

    IEnumerator MoveRoutine(Vector2Int dest)
    {
        isMoving = true;

        Vector3 a = playerObj.transform.position;
        Vector3 b = GridToWorld(dest);

        // Interpolate over time to make the movement smooth
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.0001f, moveSeconds);
            playerObj.transform.position = Vector3.Lerp(a, b, t);
            yield return null;
        }

        playerPos = dest;

        moveCount++;
        UpdateMoveCounter();

        // If the player lands on a key cell, collect it
        if (!hasKey && playerPos == keyPos && keyObj != null)
        {
            hasKey = true;
            Destroy(keyObj);
            UpdateExit();
        }

        // If the player has the key and is next to the exit wall, they win
        if (hasKey && IsAtExitEntrance(playerPos))
        {
            ShowWin();
        }

        isMoving = false;
    }

    bool IsAtExitEntrance(Vector2Int p)
    {
        if (IsWall(p)) return false;

        Vector2Int[] dirs =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        foreach (var d in dirs)
        {
            if (p + d == exitWallCell)
                return true;
        }

        return false;
    }

    Vector2Int OutsideExitCell(Vector2Int wallCell)
    {
        // Decides where the exit sprite should be dependent on where it is in the outer wall
        if (wallCell.y == 0) return new Vector2Int(wallCell.x, -1);
        if (wallCell.y == height - 1) return new Vector2Int(wallCell.x, height);
        if (wallCell.x == 0) return new Vector2Int(-1, wallCell.y);
        if (wallCell.x == width - 1) return new Vector2Int(width, wallCell.y);

        return new Vector2Int(wallCell.x + 1, wallCell.y); // Fallback for non outer wall exits
    }

    bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < width && p.y < height;

    bool IsWall(Vector2Int p)
    {
        if (!InBounds(p)) return true;
        return walls[p.x, p.y];
    }

    // Converts a grid coordinate to world space
    Vector3 GridToWorld(Vector2Int p) => GridToWorld(p.x, p.y);

    Vector3 GridToWorld(int x, int y)
    {
        float wx = x * cellSize;
        float wy = (height - 1 - y) * cellSize; // Flip Y so row 0 appears at the top
        return new Vector3(wx, wy, 0f);
    }

    void UpdateExit()
    {
        var sr = exitObj ? exitObj.GetComponent<SpriteRenderer>() : null;
        if (sr) sr.color = hasKey ? Color.white : new Color(1f, 1f, 1f, 0.35f);
    }

    void FrameCamera()
    {
        var cam = Camera.main;
        if (!cam) return;

        cam.orthographic = true;

        float cx = (width - 1) * cellSize * 0.5f;
        float cy = (height - 1) * cellSize * 0.5f;
        cam.transform.position = new Vector3(cx, cy, -10f);

        float padding = 1.5f;
        float sizeY = (height * cellSize) * 0.5f + padding;
        float sizeX = (width * cellSize) * 0.5f + padding;
        cam.orthographicSize = Mathf.Max(sizeY, sizeX / cam.aspect);
    }

    // -------------------------
    // UI
    // -------------------------

    void UpdateMoveCounter()
    {
        if (!moveCounter) return;

        if (testMode)
        {
            moveCounter.text = "";
            return;
        }

        if (optimalMoves >= 0)
            moveCounter.text = $"Moves: {moveCount} | Optimal: {optimalMoves}";
        else
            moveCounter.text = $"Moves: {moveCount} | Optimal: ?";
    }

    void UpdateSeedText()
    {
        if (!seedText) return;

        if (showingSeed && currentSeed != 0)
            seedText.text = $"Seed: {currentSeed}";
        else if (showingSeed)
            seedText.text = "Seed: N/A";
        else
            seedText.text = "";
    }

    void ShowWin()
    {
        Debug.Log("WIN!");
        puzzleFinished = true;

        RecordCurrentPuzzleResult(true);
        UpdateWinDetails();

        if (winPanel) winPanel.SetActive(true);

        if (moveCounter) moveCounter.gameObject.SetActive(false);
        if (seedText) seedText.gameObject.SetActive(false);
    }

    void ShowUnsolvable()
    {
        Debug.Log("UNSOLVABLE.");
        puzzleUnsolvable = true;
        if (unsolvablePanel) unsolvablePanel.SetActive(true);
    }

    public void RestartPuzzle()
    {
        StartRandomPuzzle();
    }

    void UpdateWinDetails()
    {
        if (!winDetailsText) return;

        string seedLine = currentSeed != 0 ? $"Seed: {currentSeed}" : "Seed: N/A";

        if (testMode)
            winDetailsText.text = seedLine;
        else
            winDetailsText.text = $"Moves: {moveCount} | Optimal: {optimalMoves} | {seedLine}";
    }

    void RecordCurrentPuzzleResult(bool completed)
    {
        if (!testMode) return;
        if (!testSessionActive) return;
        if (currentPuzzleRecorded) return;

        PuzzleResult result = new PuzzleResult
        {
            puzzleNumber = currentTestIndex + 1,
            seed = currentSeed,
            difficulty = selectedDifficulty,
            playerMoves = moveCount,
            optimalMoves = optimalMoves,
            completed = completed
        };

        testResults.Add(result);
        currentPuzzleRecorded = true;
    }

    public void ShowResultsPanel()
    {
        if (!resultsPanel || !resultsText) return;

        resultsPanel.SetActive(true);

        if (testResults.Count == 0)
        {
            resultsText.text = "No test results recorded yet.";
            return;
        }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("Test Results");
        sb.AppendLine("");

        foreach (var result in testResults)
        {
            sb.AppendLine(
                $"Puzzle {result.puzzleNumber} | " +
                $"{result.difficulty} | " +
                $"Seed {result.seed} | " +
                $"Player {result.playerMoves} | " +
                $"Optimal {result.optimalMoves} | " +
                $"Completed: {result.completed}"
            );
        }

        resultsText.text = sb.ToString();
    }

    public void HideResultsPanel()
    {
        if (resultsPanel) resultsPanel.SetActive(false);
    }

    // -------------------------
    // BFS SOLVER
    // -------------------------

    private readonly struct State
    {
        public readonly Vector2Int pos;
        public readonly bool hasKey;

        public State(Vector2Int pos, bool hasKey)
        {
            this.pos = pos;
            this.hasKey = hasKey;
        }
    }

    Vector2Int DirectionToVector(MoveDir d)
    {
        return d switch
        {
            MoveDir.Up => Vector2Int.down,   // screen up
            MoveDir.Down => Vector2Int.up,   // screen down
            MoveDir.Left => Vector2Int.left,
            _ => Vector2Int.right,
        };
    }

    State MoveBFS(State s, MoveDir d)
    {
        var dest = SlideDestination(s.pos, DirectionToVector(d));

        bool newHasKey = s.hasKey || (dest == keyPos);

        return new State(dest, newHasKey);
    }

    bool IsGoal(State s)
    {
        return s.hasKey && IsAtExitEntrance(s.pos);
    }

    public bool TryBFS(out int minMoves, out MoveDir[] solution)
    {
        bool startHasKey = (playerPos == keyPos);
        var start = new State(playerPos, startHasKey);

        var q = new Queue<State>();
        var visited = new HashSet<(Vector2Int pos, bool hasKey)>();
        var parent = new Dictionary<(Vector2Int pos, bool hasKey), ((Vector2Int pos, bool hasKey) prev, MoveDir move)>();

        (Vector2Int, bool) KeyOf(State s) => (s.pos, s.hasKey);

        q.Enqueue(start);
        visited.Add(KeyOf(start));

        MoveDir[] moves = { MoveDir.Up, MoveDir.Down, MoveDir.Left, MoveDir.Right };

        while (q.Count > 0)
        {
            var cur = q.Dequeue();

            if (IsGoal(cur))
            {
                var path = new List<MoveDir>();
                var k = KeyOf(cur);
                var startKey = KeyOf(start);

                while (!k.Equals(startKey))
                {
                    var p = parent[k];
                    path.Add(p.move);
                    k = p.prev;
                }

                path.Reverse();
                solution = path.ToArray();
                minMoves = solution.Length;
                return true;
            }

            foreach (var m in moves)
            {
                var nxt = MoveBFS(cur, m);

                if (nxt.pos == cur.pos && nxt.hasKey == cur.hasKey)
                    continue;

                var nk = KeyOf(nxt);

                if (visited.Contains(nk))
                    continue;

                visited.Add(nk);
                parent[nk] = (KeyOf(cur), m);
                q.Enqueue(nxt);
            }
        }

        solution = System.Array.Empty<MoveDir>();
        minMoves = -1;
        return false;
    }

    public void LoadLevelDataForSolving(LevelData level)
    {
        width = level.width;
        height = level.height;
        walls = level.walls;

        playerPos = level.playerPos;
        keyPos = level.keyPos;
        exitWallCell = level.exitWallCell;
    }
}