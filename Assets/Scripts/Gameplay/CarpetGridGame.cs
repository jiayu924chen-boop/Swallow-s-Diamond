using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Diamond.Gameplay;

public sealed partial class CarpetGridGame : MonoBehaviour
{
    private const int LevelCount = 99;
    private const float DragStartThresholdPixels = 10f;
    private const float DragRetryInterval = 0.08f;

    private readonly string[] palette =
    {
        "#e85d64", "#2a9d8f", "#457b9d", "#f4a261", "#8b6fd8",
        "#d66ba0", "#00a6a6", "#b56576", "#118ab2", "#6a994e"
    };

    private readonly string[] paletteNames =
    {
        "红", "绿", "蓝", "橙", "紫", "粉", "翠", "砖", "青", "橄榄"
    };

    private readonly GameState state = new GameState();
    private readonly LevelRepository levelRepository = new LevelRepository();
    private CarpetMoveResolver rules;
    private CarpetMoveResolver Rules => rules ?? (rules = new CarpetMoveResolver(state));
    private readonly Dictionary<int, LevelData> savedLevels = new Dictionary<int, LevelData>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == CarpetLevelFlow.GameSceneName)
        {
            SceneManager.SetActiveScene(scene);
            EnsureGameExists();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (SceneManager.GetActiveScene().name != CarpetLevelFlow.GameSceneName)
        {
            return;
        }
        EnsureGameExists();
    }

    private static void EnsureGameExists()
    {
        if (FindObjectOfType<CarpetGridGame>() != null)
        {
            return;
        }

        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(eventSystem);
        }

        GameObject host = new GameObject("Carpet Grid Unity Demo");
        host.AddComponent<CarpetGridGame>();
    }

    private void Awake()
    {
        CarpetBgmPlayer.EnsurePlaying();
        int requestedLevel = CarpetLevelFlow.ConsumeRequestedLevel();
        if (requestedLevel <= 0)
        {
            CarpetLevelFlow.ReturnToMenu();
            Destroy(gameObject);
            return;
        }

        uiFont = LoadUiFont();
        pixelUiFont = LoadPixelUiFont();
        state.mode = GameMode.Play;
        ApplyGameArtConfig(requestedLevel);
        LoadLevelDisplaySprites();
        LoadSavedLevels();
        BuildUi();
        if (savedLevels.ContainsKey(requestedLevel))
        {
            if (LoadLevel(requestedLevel))
            {
                TryShowGuildPopupForLevel(requestedLevel);
            }
        }
        else
        {
            ClearLevelView("Level JSON not found: " + requestedLevel);
        }
    }

    private void Update()
    {
        UpdatePathRevealTimers();

        if (state.pointerDown && !Input.GetMouseButton(0))
        {
            bool won = state.victory;
            ResetDrag();
            if (!won)
            {
                RequestRender();
            }
            return;
        }

        if (state.pointerDown && state.dragging)
        {
            TryMoveTowardHover();
        }
    }

    private void LateUpdate()
    {
        if (!renderQueued || boardContent == null)
        {
            return;
        }

        renderQueued = false;
        Render();
    }

    private void ClearLevelView(string message)
    {
        state.currentLevel = 0;
        state.cells.Clear();
        state.carpets.Clear();
        state.editLastCarpetByColor.Clear();
        ResetRuntimeFlags();
        SetToast(message);
        Render();
    }

    private bool LoadLevel(int level)
    {
        int targetLevel = Mathf.Max(1, level);
        if (levelInput != null) levelInput.text = targetLevel.ToString();
        if (!savedLevels.ContainsKey(targetLevel))
        {
            ClearLevelView("关卡 " + targetLevel + " 没有关卡数据。");
            return false;
        }

        state.currentLevel = targetLevel;
        ApplyLevelData(savedLevels[targetLevel]);
        SetToast("");
        return true;
    }

    private void ResetCurrentLevel()
    {
        int level = state.currentLevel > 0 ? state.currentLevel : Mathf.Max(1, ReadInt(levelInput, 1));
        if (LoadLevel(level))
        {
            SetToast("关卡 " + level + " 已重置。");
        }
    }

    private void RestartCurrentLevel()
    {
        AudioManager.PlaySfx(AudioSfx.UI);
        ResetCurrentLevel();
    }

    private void ReturnToMenuFromUi()
    {
        AudioManager.PlaySfx(AudioSfx.UI);
        CarpetLevelFlow.ReturnToMenu();
    }

    private void TryShowGuildPopupForLevel(int level)
    {
        int popupIndex = GuildPopupIndexForLevel(level);
        if (popupIndex <= 0)
        {
            return;
        }

        string saveKey = GuildPopup.SaveKeyForIndex(popupIndex);
        if (GuildPopup.HasConfirmed(saveKey))
        {
            return;
        }

        string prefabName = "Guild" + popupIndex.ToString("00");
        GameObject prefab = Resources.Load<GameObject>(GuildPopupResourceFolder + "/" + prefabName);
        if (prefab == null)
        {
            Debug.LogWarning("Guild popup prefab is missing: " + prefabName);
            return;
        }

        Canvas canvas = GetComponentInChildren<Canvas>(true);
        Transform parent = canvas != null ? canvas.transform : transform;
        GameObject instance = Instantiate(prefab, parent, false);
        instance.name = prefabName;
        instance.transform.SetAsLastSibling();

        RectTransform rect = instance.transform as RectTransform;
        if (rect != null)
        {
            Stretch(rect);
        }

        GuildPopup popup = instance.GetComponent<GuildPopup>();
        if (popup != null)
        {
            popup.SetSaveKey(saveKey);
        }
    }

    private static int GuildPopupIndexForLevel(int level)
    {
        if (CarpetLevelMenu.TryGetEntryChapterIndexForLevel(level, out int chapterIndex))
        {
            return chapterIndex + 1;
        }

        return 0;
    }

    private LevelData SerializeLevel()
    {
        return LevelStateMapper.Capture(state, palette);
    }

    private void ApplyLevelData(LevelData data)
    {
        LevelStateMapper.ApplyTo(data, state, palette);
        if (rowsInput != null) rowsInput.text = state.rows.ToString();
        if (colsInput != null) colsInput.text = state.cols.ToString();

        if (carpetCountInput != null) carpetCountInput.text = Mathf.Max(1, state.carpets.Count).ToString();
        if (lengthInput != null) lengthInput.text = state.carpets.Count > 0 ? state.carpets[0].length.ToString() : "1";
        RebuildEditCarpetMemory();
        ResetRuntimeFlags();
        PaintCarpetStarts();
        RefreshVictory(false);
        Render();
    }

    private void LoadSavedLevels()
    {
        levelRepository.LoadInto(savedLevels);
    }

    private void RefreshJsonLevels()
    {
        int current = state.currentLevel;
        LoadSavedLevels();
        if (current > 0 && savedLevels.ContainsKey(current))
        {
            LoadLevel(current);
            SetToast("Reloaded JSON levels.");
        }
        else
        {
            int firstLevel = savedLevels.Keys.OrderBy(level => level).FirstOrDefault();
            if (firstLevel > 0)
            {
                LoadLevel(firstLevel);
                SetToast("Reloaded JSON levels.");
            }
            else
            {
                ClearLevelView("No level JSON found in Resources/Data/Levels.");
            }
        }
    }

    private void PersistSavedLevels()
    {
        levelRepository.PersistSavedLevels(savedLevels);
    }

    private List<CellData> MakeCells(int rows, int cols)
    {
        return LevelStateMapper.MakeCells(rows, cols);
    }

    private void PaintCarpetStarts()
    {
        foreach (Carpet carpet in state.carpets.Where(c => c.alive).OrderBy(OverlapBottomToTopOrder).ThenByDescending(c => c.id))
        {
            CellData cell = GetCell(carpet.row, carpet.col);
            if (cell == null)
            {
                continue;
            }
            if (cell.firstOwner < 0)
            {
                cell.firstOwner = carpet.id;
            }
            cell.color = carpet.color;
            cell.owner = carpet.id;
        }
    }

    private void ResetPaintToCarpetPositions(string message)
    {
        pendingMotions.Clear();
        pendingDiamondAnimations.Clear();
        pendingPathReveals.Clear();
        activePathDiamondAnimations.Clear();
        foreach (CellData cell in state.cells)
        {
            cell.color = "";
            cell.owner = -1;
            cell.firstOwner = -1;
        }
        foreach (Carpet carpet in state.carpets)
        {
            carpet.history.Clear();
            carpet.steps = 0;
            carpet.hasMoveDirection = false;
            carpet.lastDirectionRow = 0;
            carpet.lastDirectionCol = 0;
        }
        PaintCarpetStarts();
        ResetDrag();
        RefreshVictory(false);
        SetToast(message);
        Render();
    }

    private void ResetRuntimeFlags()
    {
        state.activeId = 0;
        state.pointerDown = false;
        state.dragging = false;
        state.pressRow = -1;
        state.pressCol = -1;
        state.hoverRow = -1;
        state.hoverCol = -1;
        state.lastDragTarget = "";
        state.pressScreenPosition = Vector2.zero;
        state.nextDragStepTime = 0f;
        state.victory = false;
        pendingMotions.Clear();
        pendingDiamondAnimations.Clear();
        pendingPathReveals.Clear();
        activePathDiamondAnimations.Clear();
        foreach (Carpet carpet in state.carpets)
        {
            carpet.history.Clear();
            carpet.steps = 0;
            carpet.alive = true;
            carpet.hasMoveDirection = false;
            carpet.lastDirectionRow = 0;
            carpet.lastDirectionCol = 0;
        }
    }

    private void SelectCarpet(int id)
    {
        if (state.victory)
        {
            return;
        }
        Carpet carpet = state.carpets.FirstOrDefault(c => c.id == id && c.alive);
        if (carpet == null)
        {
            return;
        }
        state.activeId = id;
        state.pointerDown = true;
        state.dragging = false;
        state.pressRow = carpet.row;
        state.pressCol = carpet.col;
        state.hoverRow = carpet.row;
        state.hoverCol = carpet.col;
        state.pressScreenPosition = Input.mousePosition;
        state.nextDragStepTime = 0f;
        state.lastDragTarget = "";
        SetToast("");
        RequestRender();
    }

    private void ResetDrag()
    {
        state.activeId = 0;
        state.pointerDown = false;
        state.dragging = false;
        state.lastDragTarget = "";
        state.pressRow = -1;
        state.pressCol = -1;
        state.hoverRow = -1;
        state.hoverCol = -1;
        state.pressScreenPosition = Vector2.zero;
        state.nextDragStepTime = 0f;
    }

    public void OnCellPointerDown(int row, int col, PointerEventData eventData)
    {
        Carpet carpet = CarpetAt(row, col, 0);
        if (carpet != null)
        {
            SelectCarpet(carpet.id);
            state.pressScreenPosition = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
            return;
        }

        SetToast("Select a carpet, then drag through adjacent cells.");
    }

    public void OnCellPointerEnter(int row, int col, PointerEventData eventData)
    {
        if (!state.pointerDown || !Input.GetMouseButton(0))
        {
            return;
        }

        state.hoverRow = row;
        state.hoverCol = col;

        if (!state.dragging)
        {
            if (row == state.pressRow && col == state.pressCol)
            {
                return;
            }
            if (!HasDragStarted(eventData))
            {
                return;
            }
            state.dragging = true;
            state.nextDragStepTime = 0f;
        }

        if (state.dragging)
        {
            TryMoveTowardHover();
        }
    }

    public void OnCellPointerUp()
    {
        bool won = state.victory;
        ResetDrag();
        if (!won)
        {
            RequestRender();
        }
    }

    private bool HasDragStarted(PointerEventData eventData)
    {
        Vector2 currentPosition = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
        return Vector2.Distance(currentPosition, state.pressScreenPosition) >= DragStartThresholdPixels;
    }

    private void TryMoveTowardHover()
    {
        Carpet carpet = GetActiveCarpet();
        if (carpet == null || state.hoverRow < 0 || state.hoverCol < 0 || Time.unscaledTime < state.nextDragStepTime)
        {
            return;
        }

        int rowDelta = state.hoverRow - carpet.row;
        int colDelta = state.hoverCol - carpet.col;
        if (rowDelta == 0 && colDelta == 0)
        {
            state.lastDragTarget = "";
            return;
        }

        int nextRow = carpet.row;
        int nextCol = carpet.col;
        if (Mathf.Abs(colDelta) > Mathf.Abs(rowDelta))
        {
            nextCol += Math.Sign(colDelta);
        }
        else if (rowDelta != 0)
        {
            nextRow += Math.Sign(rowDelta);
        }
        else
        {
            nextCol += Math.Sign(colDelta);
        }

        int beforeRow = carpet.row;
        int beforeCol = carpet.col;
        MoveActiveTo(nextRow, nextCol);
        bool moved = carpet.row != beforeRow || carpet.col != beforeCol;
        state.nextDragStepTime = Time.unscaledTime + (moved ? 0f : DragRetryInterval);
    }

    private void MoveActiveTo(int row, int col)
    {
        Carpet carpet = GetActiveCarpet();
        if (carpet == null || !state.dragging || state.victory)
        {
            return;
        }
        if (row < 0 || col < 0 || row >= state.rows || col >= state.cols)
        {
            return;
        }
        if (row == carpet.row && col == carpet.col)
        {
            state.lastDragTarget = "";
            return;
        }

        string targetKey = CellKey(row, col);
        if (state.lastDragTarget == targetKey)
        {
            return;
        }

        int distance = Mathf.Abs(row - carpet.row) + Mathf.Abs(col - carpet.col);
        if (distance != 1)
        {
            state.lastDragTarget = "";
            SetToast("只能沿上下左右相邻格移动。");
            return;
        }

        state.lastDragTarget = targetKey;
        int deltaRow = row - carpet.row;
        int deltaCol = col - carpet.col;
        GroupMovePlan groupPlan = Rules.PlanGroupMove(carpet, deltaRow, deltaCol);
        List<MovePlan> movable = groupPlan.movable;

        if (movable.Count == 0)
        {
            SetToast(!string.IsNullOrEmpty(groupPlan.message) ? groupPlan.message : "同组地毯均被阻挡。");
            RequestRender();
            return;
        }

        List<Carpet> moved = new List<Carpet>();
        foreach (MovePlan plan in movable)
        {
            if (ExecuteCarpetMove(plan.carpet, plan.row, plan.col, plan.moveInfo))
            {
                moved.Add(plan.carpet);
            }
        }

        if (groupPlan.blockedCount > 0 && moved.Count > 0)
        {
            SetToast("组 " + (carpet.groupId == "" ? "-" : carpet.groupId) + " 中 " + groupPlan.blockedCount + " 块被阻挡，其余已移动。");
        }
        else
        {
            SetToast(movable.Any(p => p.moveInfo.undo) ? "已撤回一步。" : "");
        }

        ResolveMovedCarpets(moved);
        RequestRender();
    }

    private MoveInfo CanMoveCarpetTo(Carpet carpet, int row, int col, HashSet<int> movingIds, HashSet<int> blockedIds)
    {
        return Rules.CanMoveCarpetTo(carpet, row, col, movingIds, blockedIds);
    }

    private bool ExecuteCarpetMove(Carpet carpet, int row, int col, MoveInfo info)
    {
        MoveExecution move = Rules.ApplyMove(carpet, row, col, info);
        if (move.ownershipConflict)
            Debug.LogWarning("Skipped restoring carpet cell because ownership changed during undo: " + carpet.id);
        if (move.cancelPathReveal) CancelPathReveal(move.fromRow, move.fromCol, carpet.id);
        if (move.revealPath) QueuePathReveal(row, col, carpet.id);
        QueueCarpetMotion(carpet.id, move.fromRow, move.fromCol, move.toRow, move.toCol, info.undo ? UndoMoveAnimationDuration : MoveAnimationDuration);
        if (!info.undo)
        {
            AudioManager.PlaySfx(AudioSfx.Move);
            QueueDiamondAnimation(carpet.id, move.enteredEmptyCell ? DiamondAnimationTrigger.Down : DiamondAnimationTrigger.None);
        }
        return true;
    }

    private void ResolveMovedCarpets(List<Carpet> moved)
    {
        List<Carpet> unique = moved.Distinct().ToList();
        List<Carpet> completed = new List<Carpet>();
        List<Carpet> spent = new List<Carpet>();

        foreach (Carpet carpet in unique)
        {
            if (!carpet.alive || carpet.length > 0)
            {
                continue;
            }
            if (IsAtAnySameColorTarget(carpet))
            {
                completed.Add(carpet);
            }
            else
            {
                spent.Add(carpet);
            }
        }

        RefreshVictory(true);
        if (state.victory)
        {
            return;
        }
        if (completed.Count == 1)
        {
            SetToast("地毯 #" + completed[0].id + " 已铺到目标，可撤回。");
        }
        else if (completed.Count > 1)
        {
            SetToast(completed.Count + " 块地毯已铺到目标，可撤回。");
        }
        else if (spent.Count > 0)
        {
            SetToast("地毯已铺满，可沿路径撤回调整。");
        }
    }

    private void RefreshVictory(bool announce)
    {
        List<Carpet> playable = state.carpets.Where(c => c.alive).ToList();
        bool won = Rules.IsVictory();
        if (won && announce && !state.victory)
        {
            QueueVictoryDiamondAnimations(playable);
            AudioManager.PlaySfx(AudioSfx.Win);
            SetToast("胜利！所有地毯都铺到目标了。");
            if (state.mode == GameMode.Play)
            {
                Invoke(nameof(ReturnToLevelMenu), TargetAnimationDuration);
            }
        }
        state.victory = won;
    }

    private void QueueVictoryDiamondAnimations(IEnumerable<Carpet> carpets)
    {
        AudioManager.PlaySfx(AudioSfx.Target);
        foreach (Carpet carpet in carpets)
        {
            QueueDiamondAnimation(carpet.id, DiamondAnimationTrigger.Target);
        }
    }

    private void ReturnToLevelMenu()
    {
        int nextLevel;
        if (!CarpetLevelFlow.CompleteActiveLevelAndTryGetNextLevel(out nextLevel))
        {
            return;
        }

        ApplyGameArtConfig(nextLevel);
        ApplyRootBackground();
        if (LoadLevel(nextLevel))
        {
            TryShowGuildPopupForLevel(nextLevel);
            return;
        }

        CarpetLevelFlow.ReturnToMenu();
    }

    private List<Carpet> GetMoveGroup(Carpet carpet)
    {
        return Rules.GetMoveGroup(carpet);
    }

    private bool IsBorrowMoveFromOwner(MoveRecord move, int row, int col, int ownerId)
    {
        return Rules.IsBorrowMoveFromOwner(move, row, col, ownerId);
    }

    private Carpet FindBorrowDependency(Carpet ownerCarpet, int row, int col)
    {
        return Rules.FindBorrowDependency(ownerCarpet, row, col);
    }

    private static int GetDependencyOwner(CellData cell)
    {
        return CarpetMoveResolver.GetDependencyOwner(cell);
    }

    private bool IsPassableSameColorEnd(Carpet occupant, Carpet carpet)
    {
        return Rules.IsPassableSameColorEnd(occupant, carpet);
    }

    private bool IsPassColorCell(CellData cell, Carpet carpet)
    {
        return Rules.IsPassColorCell(cell, carpet);
    }

    private bool IsDifferentColorCell(CellData cell, Carpet carpet)
    {
        return Rules.IsDifferentColorCell(cell, carpet);
    }

    private bool IsAtAnySameColorTarget(Carpet carpet)
    {
        return Rules.IsAtAnySameColorTarget(carpet);
    }

    private static bool OccupiesDistinctTargetCells(IEnumerable<Carpet> carpets)
    {
        return CarpetMoveResolver.OccupiesDistinctTargetCells(carpets);
    }

    private Carpet GetActiveCarpet()
    {
        return state.carpets.FirstOrDefault(c => c.id == state.activeId && c.alive);
    }

    private CellData GetCell(int row, int col)
    {
        return Rules.GetCell(row, col);
    }

    private Carpet CarpetAt(int row, int col, int exceptId)
    {
        return Rules.CarpetAt(row, col, exceptId);
    }

    private List<Carpet> CarpetsAt(int row, int col)
    {
        return state.carpets
            .Where(c => c.alive && c.row == row && c.col == col)
            .OrderBy(OverlapBottomToTopOrder)
            .ThenByDescending(c => c.id)
            .ToList();
    }

    private static int OverlapSelectionOrder(Carpet carpet)
    {
        return CarpetMoveResolver.OverlapSelectionOrder(carpet);
    }

    private static int OverlapBottomToTopOrder(Carpet carpet)
    {
        return carpet != null && carpet.length > 0 ? 1 : 0;
    }

    private int GetNextCarpetId()
    {
        return state.carpets.Count == 0 ? 1 : state.carpets.Max(c => c.id) + 1;
    }

    private static string CellKey(int row, int col)
    {
        return row + "," + col;
    }

    private int ReadInt(InputField input, int fallback)
    {
        if (input == null)
        {
            return fallback;
        }
        int value;
        return int.TryParse(input.text, out value) ? value : fallback;
    }

    [Serializable]
    private sealed class GameState : BoardState
    {
        public GameMode mode = GameMode.Edit;
        public int currentLevel;
        public int activeId;
        public bool pointerDown;
        public bool dragging;
        public int pressRow = -1;
        public int pressCol = -1;
        public int hoverRow = -1;
        public int hoverCol = -1;
        public Vector2 pressScreenPosition;
        public float nextDragStepTime;
        public string lastDragTarget = "";
        public EditTool editTool = EditTool.Carpet;
        public int editColorIndex;
        public Dictionary<string, int> editLastCarpetByColor = new Dictionary<string, int>();
    }

    private enum GameMode
    {
        Edit,
        Play
    }

    private enum EditTool
    {
        Carpet,
        Target
    }

}
