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
    private int lastMoveSoundFrame = -1;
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
        SetupJourney(requestedLevel);
    }

    private void LateUpdate()
    {
        RefreshSafeArea();
        if (!renderQueued || boardContent == null)
        {
            return;
        }

        renderQueued = false;
        Render();
        if(showingGuide && !state.pointerDown && !state.victory) ShowStep();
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
        if (!savedLevels.TryGetValue(targetLevel, out LevelData data))
        {
            ClearLevelView("关卡 " + targetLevel + " 没有关卡数据。");
            return false;
        }

        state.currentLevel = targetLevel;
        ApplyLevelData(data);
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
        if (CarpetLevelFlow.IsTransitioning) return;
        AudioManager.PlaySfx(AudioSfx.UI);
        ResetCurrentLevel();
    }

    private void ReturnToMenuFromUi()
    {
        if (CarpetLevelFlow.IsTransitioning) return;
        AudioManager.PlaySfx(AudioSfx.UI);
        ResetDrag();
        CancelInvoke(nameof(ReturnToLevelMenu));
        if (state.victory) CarpetLevelFlow.CompleteActiveLevelAndReturn();
        else CarpetLevelFlow.ReturnToMenu();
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
        Rules.PaintStarts();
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

    private void ResetPaintToCarpetPositions(string message)
    {
        ResetRuntimeFlags();
        foreach (CellData cell in state.cells)
        {
            cell.color = "";
            cell.owner = -1;
            cell.firstOwner = -1;
        }
        Rules.PaintStarts();
        RefreshVictory(false);
        SetToast(message);
        Render();
    }

    private void ResetRuntimeFlags()
    {
        CancelInvoke(nameof(ReturnToLevelMenu));
        progressPanel?.Reset();
        if(journeyBoard)FitJourneyBoard();
        history.Clear(); pending=null; selected=null;
        ResetDrag();
        renderQueued = false;
        state.victory = false;
        pendingMoveDurations.Clear();
        pendingDiamondAnimations.Clear();
        pendingPathAnimations.Clear();
        foreach (Carpet carpet in state.carpets)
        {
            carpet.history.Clear();
            carpet.steps = 0;
            carpet.hasMoveDirection = false;
            carpet.lastDirectionRow = 0;
            carpet.lastDirectionCol = 0;
        }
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
        int deltaRow = row - carpet.row;
        int deltaCol = col - carpet.col;
        GroupMovePlan groupPlan = Rules.PlanGroupMove(carpet, deltaRow, deltaCol);
        List<MovePlan> movable = groupPlan.movable;

        if (gardenBoard && groupPlan.blockedCount>0)
        {
            foreach(var member in Rules.GetMoveGroup(carpet))
                if(!movable.Any(plan=>plan.carpet==member) && pieceVisuals.TryGetValue(member.id,out var blockedPiece))
                    blockedPiece.animator?.Bump();
        }
        if (movable.Count == 0)
        {
            SetToast(!string.IsNullOrEmpty(groupPlan.message) ? groupPlan.message : "同组地毯均被阻挡。");
            return;
        }

        if(pending==null) pending=new GestureRecord();
        bool hasForwardStep = false;
        bool hasUndo = false;
        foreach (MovePlan plan in movable)
        {
            ExecuteCarpetMove(plan.carpet, plan.row, plan.col, plan.moveInfo);
            hasForwardStep |= !plan.moveInfo.undo;
            hasUndo |= plan.moveInfo.undo;
        }

        if (hasForwardStep && lastMoveSoundFrame != Time.frameCount)
        {
            lastMoveSoundFrame = Time.frameCount;
            AudioManager.PlaySfx(AudioSfx.Move);
        }
        RefreshVictory(true);
        if (!state.victory && toastText != null)
            ShowMoveResult(groupPlan, carpet, hasUndo);
        RequestRender();
    }

    private void ExecuteCarpetMove(Carpet carpet, int row, int col, MoveInfo info)
    {
        pending.Before(state,carpet,row,col,info);
        MoveExecution move = Rules.ApplyMove(carpet, row, col, info);
        if (move.ownershipConflict)
            Debug.LogWarning("Skipped restoring carpet cell because ownership changed during undo: " + carpet.id);
        if (move.cancelPathReveal) pendingPathAnimations.Remove((move.fromRow, move.fromCol, carpet.id));
        if (move.revealPath) pendingPathAnimations[(row, col, carpet.id)] = Time.unscaledTime;
        pendingMoveDurations[carpet.id] = info.undo ? UndoMoveAnimationDuration : MoveAnimationDuration;
        QueueDiamondAnimation(carpet.id, move.enteredEmptyCell ? DiamondAnimationTrigger.Down : DiamondAnimationTrigger.None);
    }

    private void ShowMoveResult(GroupMovePlan group, Carpet active, bool hasUndo)
    {
        int completed = 0;
        int completedId = 0;
        bool spent = false;
        foreach (MovePlan plan in group.movable)
        {
            Carpet piece = plan.carpet;
            if (piece.length > 0) continue;
            if (Rules.IsAtAnySameColorTarget(piece))
            {
                completed++;
                completedId = piece.id;
            }
            else spent = true;
        }
        if (completed == 1) SetToast($"钻石 #{completedId} 已到达目标，可撤回。");
        else if (completed > 1) SetToast($"{completed} 颗钻石已到达目标，可撤回。");
        else if (spent) SetToast("步数已用完，可沿路径撤回。");
        else if (group.blockedCount > 0) SetToast($"组 {active.groupId} 中有 {group.blockedCount} 颗钻石被阻挡。");
        else SetToast(hasUndo ? "已撤回一步。" : "");
    }

    private void RefreshVictory(bool announce)
    {
        bool won = Rules.IsVictory();
        if (won && announce && !state.victory)
        {
            if(showingGuide)CloseModal();
            JourneyEvents.Stage("level_complete");
            if(state.currentLevel==1 && Journey.Step==3 && !Journey.Replay) JourneyEvents.EndTutorial();
            QueueVictoryDiamondAnimations(state.carpets.Where(c => c.alive));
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
        Settle();
    }

    private Carpet GetActiveCarpet()
    {
        foreach (Carpet carpet in state.carpets)
            if (carpet.id == state.activeId && carpet.alive) return carpet;
        return null;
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
