using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Board rendering and presentation timing; gameplay rules live in the domain service.
public sealed partial class CarpetGridGame
{
    private void QueueDiamondAnimation(int carpetId, DiamondAnimationTrigger trigger)
    {
        if (trigger == DiamondAnimationTrigger.None)
        {
            pendingDiamondAnimations.Remove(carpetId);
            return;
        }

        pendingDiamondAnimations[carpetId] = trigger;
    }

    private static Vector2 CellVisualOffset(int fromRow, int fromCol, int toRow, int toCol, float pitch)
    {
        return new Vector2((fromCol - toCol) * pitch, (toRow - fromRow) * pitch);
    }

    private sealed class CellVisual
    {
        public RectTransform rect;
        public RectTransform path;
        public RectTransform route;
        public GardenSprigs sprouts;
        public GardenNest nest;
        public bool docked;
        public int targetCount;
        public int occupants;
        public int drawn;
        public GameObject pathDiamond;
        public int owner;
        public string color;
        public Vector2Int direction;
    }

    private sealed class PieceVisual
    {
        public RectTransform rect;
        public GameObject diamond;
        public CarpetPieceMotion motion;
        public SpiritAnimator animator;
        public int row;
        public int col;
        public Vector2 position;
        public bool selected;
        public int length;
        public Vector2Int direction;
    }

    private CellVisual[] cellVisuals = Array.Empty<CellVisual>();
    private readonly Dictionary<int, PieceVisual> pieceVisuals = new Dictionary<int, PieceVisual>();
    private readonly List<Carpet> visibleCarpets = new List<Carpet>();
    private readonly Dictionary<(int, int, int), Vector2Int> pathDirections = new Dictionary<(int, int, int), Vector2Int>();
    private List<CellData> renderedCells;
    private RectTransform renderedBoard;
    private float renderedSize;

    private void RenderBoard()
    {
        float size = CellSize();
        bool garden=state.mode==GameMode.Play && FlowPanel.GardenEnabled;
        bool rebuild = garden!=gardenBoard || renderedCells != state.cells || renderedBoard != boardContent ||
            cellVisuals.Length != state.cells.Count || renderedSize != size || state.mode == GameMode.Edit;
        if (rebuild)
        {
            gardenBoard=garden;
            selectionRing=null;
            selectedTrail=null;
            ClearChildren(boardContent);
            pieceVisuals.Clear();
            renderedBoard = boardContent;
            renderedCells = state.mode == GameMode.Edit ? null : state.cells;
            renderedSize = size;
            cellVisuals = new CellVisual[state.cells.Count];
            if (state.cells.Count == 0)
            {
                pendingMoveDurations.Clear();
                pendingDiamondAnimations.Clear();
                pendingPathAnimations.Clear();
                boardContent.sizeDelta = new Vector2(300, 200);
                boardContent.anchoredPosition = Vector2.zero;
        boardContent.GetComponent<BoardViewportFit>()?.Fit();
                AddLabel(boardContent, "请选择数字 JSON 关卡", 22, FontStyle.Bold, Hex("#77716a"), 120);
                return;
            }
            BuildBoardCells(size);
        }
        if (state.cells.Count == 0) return;

        visibleCarpets.Clear();
        pathDirections.Clear();
        foreach (CellVisual cell in cellVisuals)
        {
            cell.docked=false;
            cell.occupants = 0;
            cell.drawn = 0;
        }
        foreach (Carpet carpet in state.carpets)
        {
            if (!carpet.alive) continue;
            visibleCarpets.Add(carpet);
            var tile=cellVisuals[carpet.row * state.cols + carpet.col];
            tile.occupants++;
            if(tile.nest && carpet.length<=0 && carpet.color==tile.nest.Key) tile.docked=true;
            IndexPathDirections(carpet);
        }
        for (int i = 0; i < state.cells.Count; i++)
        {
            var tile=cellVisuals[i];
            // The nest owns the final tile visually. Preserve its logical trail for undo.
            if(tile.docked) RemovePath(tile);
            else RefreshPath(tile,state.cells[i],size);
            if(tile.nest) tile.nest.Sync(tile.docked,Mathf.Max(.22f,MoveAnimationDuration));
        }

        if(gardenBoard)
        {
            RefreshRoutes(rebuild);
            if(!selectionRing)
            {
                selectionRing=FlowPanel.Icon(cellVisuals[0].rect,FlowPanel.DuskSprite("Selection"),0,0,1,1,Color.white);
                FlowPanel.DuskFace(selectionRing,"Selection",1080f);
            }
            selectionRing.enabled=selected!=null && !state.victory;
            if(selectionRing.enabled)
                selectionRing.transform.SetParent(cellVisuals[selected.row*state.cols+selected.col].rect,false);
        }
        visibleCarpets.Sort(CarpetMoveResolver.CompareBottomToTop);
        foreach (Carpet carpet in visibleCarpets)
            RefreshPiece(carpet, cellVisuals[carpet.row * state.cols + carpet.col], size);

        pendingMoveDurations.Clear();
        pendingDiamondAnimations.Clear();
        pendingPathAnimations.Clear();
    }

    private Image selectionRing;
    private SpiritTrailGraphic selectedTrail;
    private int routeVersion;
    private void RefreshRoutes(bool rebuild)
    {
        var active=state.victory ? null : GetActiveCarpet();
        int version=active?.id ?? 0;
        foreach(var p in visibleCarpets)
            version=unchecked((version*31+p.id)*31+p.history.Count);
        if(!rebuild && version==routeVersion)return;
        routeVersion=version;
        foreach(var tile in cellVisuals)
        {
            if(!tile.route)continue;
            tile.route.gameObject.SetActive(false);
        }
        FlowPanel.Trails(state,i=>{
            var cell=cellVisuals[i];
            if(!cell.path || cell.docked)return null;
            if(!cell.route)cell.route=FlowPanel.Rect(cell.path,"Routes",0,0,1,1);
            cell.route.gameObject.SetActive(true);
            return cell.route;
        },active?.id ?? 0);

        if(active==null || active.history.Count==0)
        {
            if(selectedTrail)selectedTrail.enabled=false;
            return;
        }
        if(!selectedTrail)
        {
            // Keep the grid children exclusively cells. The last cell draws above the rest.
            var last=cellVisuals[cellVisuals.Length-1].rect;
            var overlay=FlowPanel.Rect(last,"Selected spirit trail",0,0,1,1);
            overlay.offsetMin=-boardContent.sizeDelta+Vector2.one*renderedSize;
            selectedTrail=overlay.gameObject.AddComponent<SpiritTrailGraphic>();
            selectedTrail.Configure(visualConfig);
        }
        selectedTrail.enabled=true;
        selectedTrail.Begin(renderedSize);
        var first=active.history[0];
        AddPoint(first.fromRow,first.fromCol);
        // Free crossings are part of the route even when another spirit owns the tile.
        foreach(var step in active.history)AddPoint(step.toRow,step.toCol);

        void AddPoint(int row,int col)
        {
            selectedTrail.Point(cellVisuals[row*state.cols+col].rect);
        }
    }

    private void IndexPathDirections(Carpet carpet)
    {
        if (carpet.history.Count == 0) return;
        MoveRecord first = carpet.history[0];
        Vector2Int previous = new Vector2Int(first.fromRow, first.fromCol);
        foreach (MoveRecord move in carpet.history)
        {
            Vector2Int next = new Vector2Int(move.toRow, move.toCol);
            if (move.cost <= 0 || next == previous) continue;
            var key = (carpet.id, previous.x, previous.y);
            if (!pathDirections.ContainsKey(key)) pathDirections.Add(key, next - previous);
            previous = next;
        }
    }

    private void BuildBoardCells(float size)
    {
        const float cellGap = 3f;
        float pitch = size + cellGap;
        GridLayoutGroup grid = boardContent.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            grid = boardContent.gameObject.AddComponent<GridLayoutGroup>();
        }
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = state.cols;
        grid.cellSize = new Vector2(size, size);
        grid.spacing = new Vector2(cellGap, cellGap);
        grid.padding = new RectOffset(8, 8, 8, 8);
        var backing=boardContent.GetComponent<Image>();
        if(!backing) backing=boardContent.gameObject.AddComponent<Image>();
        if(gardenBoard)FlowPanel.DuskFace(backing,"Board",1080f);
        else FlowPanel.Slice(backing,OzTheme.Current.Chip,.85f);
        backing.raycastTarget=false;
        boardContent.sizeDelta = new Vector2(state.cols * pitch + 20, state.rows * pitch + 20);
        boardContent.anchoredPosition = Vector2.zero;
        boardContent.GetComponent<BoardViewportFit>()?.Fit();

        foreach (CellData cell in state.cells)
        {
            RectTransform cellRect = AddRect("Cell " + (cell.row + 1) + "," + (cell.col + 1), boardContent);
            Image image = cellRect.gameObject.AddComponent<Image>();
            image.color = gardenBoard ? Color.white : emptyCellColor;
            ApplySprite(image, gardenBoard ? Soil(cell.row,cell.col) : GetBoardCellSprite(cell.row, cell.col));
            CarpetGridCellView view = cellRect.gameObject.AddComponent<CarpetGridCellView>();
            view.Init(this, cell.row, cell.col);
            GardenNest nest=null;
            if(gardenBoard)
            {
                var target=state.carpets.Find(c=>c.alive && c.targetRow==cell.row && c.targetCol==cell.col);
                if(target!=null) nest=GardenNest.Create(cellRect,target.color);
            }
            else RenderTargetCornerTriangles(cellRect, cell.row, cell.col, size);
            cellVisuals[cell.row * state.cols + cell.col] = new CellVisual
            {
                rect = cellRect,
                nest = nest,
                targetCount = cellRect.childCount
            };
        }
    }

    private void RefreshPath(CellVisual view, CellData cell, float size)
    {
        if (cell.owner < 0 || string.IsNullOrEmpty(cell.color))
        {
            if (gardenBoard && view.sprouts)
            {
                if (!view.sprouts.Reversing)
                {
                    view.path.name="Receding grass";
                    UpdateDiamondDirectionDecorations(view.path,false,false,0,0);
                    view.sprouts.Reverse();
                }
            }
            else RemovePath(view);
            return;
        }
        Carpet owner = null;
        foreach (Carpet candidate in state.carpets)
            if (candidate.id == cell.owner) { owner = candidate; break; }
        if (!pathDirections.TryGetValue((cell.owner, cell.row, cell.col), out Vector2Int direction) ||
            Mathf.Abs(direction.x) + Mathf.Abs(direction.y) != 1)
            direction = GetCarpetDirection(owner);
        // Reuse the path on turns. Its Animator returns to Idle automatically.
        if (view.path != null && view.path.gameObject.activeSelf && view.owner == cell.owner && view.color == cell.color)
        {
            bool resuming=gardenBoard && view.sprouts && view.sprouts.Reversing;
            if (resuming)
            {
                view.path.name="Grass #"+cell.owner;
                view.sprouts.ResumeGrowth();
            }
            if (resuming || view.direction != direction)
            {
                UpdateDiamondDirectionDecorations(view.pathDiamond.transform, owner != null,
                    UsesSilverDirection(owner), direction.x, direction.y);
                view.direction = direction;
            }
            if (!gardenBoard) PlayActivePathDiamondAnimation(view.pathDiamond, cell);
            return;
        }
        RemovePath(view);
        view.owner = cell.owner;
        view.color = cell.color;
        view.direction = direction;
        if (gardenBoard)
        {
            Plant(view,cell,size,owner,direction);
            return;
        }
        view.path = AddRect("PathDiamond #" + cell.owner, view.rect);
        view.path.SetSiblingIndex(view.targetCount);
        Center(view.path);
        float diamondSize = size * DiamondInsetScale;
        view.path.sizeDelta = new Vector2(diamondSize, diamondSize);
        view.pathDiamond = AddDiamondPrefabVisual(view.path, cell.color, cell.color, diamondSize, "",
            owner != null, UsesSilverDirection(owner), direction.x, direction.y, false, false);
        PlayActivePathDiamondAnimation(view.pathDiamond, cell);
    }

    private static void RemovePath(CellVisual view)
    {
        if (view.path == null) return;
        GameObject path = view.path.gameObject;
        path.SetActive(false);
        path.transform.SetParent(null, false);
        if (Application.isPlaying) Destroy(path);
        else DestroyImmediate(path);
        view.sprouts = null;
        view.path = null;
        view.pathDiamond = null;
    }

    private void RefreshPiece(Carpet carpet, CellVisual cell, float size)
    {
        float pieceSize = size * DiamondInsetScale;
        bool created = !pieceVisuals.TryGetValue(carpet.id, out PieceVisual view);
        Vector2Int direction = GetCarpetDirection(carpet);
        pendingDiamondAnimations.TryGetValue(carpet.id, out DiamondAnimationTrigger trigger);
        if (created)
        {
            RectTransform piece = AddRect("Carpet #" + carpet.id, cell.rect);
            Center(piece);
            piece.sizeDelta = new Vector2(pieceSize, pieceSize);
            view = new PieceVisual
            {
                rect = piece,
                diamond = gardenBoard ? AddSpirit(piece,carpet,pieceSize,direction) : AddDiamondPrefabVisual(piece, carpet, pieceSize, false, trigger),
                motion = piece.gameObject.AddComponent<CarpetPieceMotion>()
            };
            if (gardenBoard) view.animator=view.diamond.GetComponent<SpiritAnimator>();
            pieceVisuals.Add(carpet.id, view);
            if (state.mode == GameMode.Edit)
            {
                Text id = AddText(piece, "#" + carpet.id, Mathf.Clamp((int)(size * 0.16f), 9, 12), FontStyle.Bold, Color.white);
                id.raycastTarget = false;
                id.rectTransform.anchorMin = new Vector2(0, 1);
                id.rectTransform.anchorMax = new Vector2(0, 1);
                id.rectTransform.pivot = new Vector2(0, 1);
                id.rectTransform.anchoredPosition = new Vector2(3, -2);
                id.rectTransform.sizeDelta = new Vector2(pieceSize, 14);
                id.alignment = TextAnchor.UpperLeft;
            }
        }
        else
        {
            if (view.length != carpet.length)
                UpdateDiamondText(view.diamond.transform, carpet.length > 0 ? carpet.length.ToString() : "");
            if (view.direction != direction)
                UpdateDiamondDirectionDecorations(view.diamond.transform, true, UsesSilverDirection(carpet), direction.x, direction.y);
            if (!gardenBoard) TriggerDiamondAnimation(view.diamond, trigger);
        }
        view.direction = direction;
        view.length = carpet.length;
        bool reparent = view.rect.parent != cell.rect;
        if (reparent) view.rect.SetParent(cell.rect, false);
        int sibling = cell.targetCount + (cell.path == null ? 0 : 1) + cell.drawn;
        if (view.rect.GetSiblingIndex() != sibling) view.rect.SetSiblingIndex(sibling);
        Vector2 settled = new Vector2((cell.drawn++ - (cell.occupants - 1) * 0.5f) * 7, 0);
        bool selected = !state.victory && carpet.id == state.activeId;
        bool moved = pendingMoveDurations.TryGetValue(carpet.id, out float duration);
        if (gardenBoard)
        {
            bool home=cell.docked && cell.nest.Key==carpet.color && carpet.length<=0;
            view.animator.Sync(carpet,selected,home,reparent,moved?duration:MoveAnimationDuration);
        }
        if (created || reparent || moved || view.position != settled || selected != view.selected)
        {
            Vector2 start = created ? settled : view.rect.anchoredPosition;
            if (reparent)
                start += CellVisualOffset(view.row, view.col, carpet.row, carpet.col, size + 3f);
            view.motion.Play(start, settled, moved ? duration : MoveAnimationDuration,
                selected ? ActiveCarpetScale : 1f, visualConfig != null ? visualConfig.movementEase : null);
        }
        if (gardenBoard && selected) view.motion.Follow(settled + spiritOffset);
        view.row = carpet.row;
        view.col = carpet.col;
        view.position = settled;
        view.selected = selected;
    }

    private void RenderTargetCornerTriangles(RectTransform cellRect, int row, int col, float size)
    {
        foreach (Carpet target in state.carpets.Where(c => c.alive && c.targetRow == row && c.targetCol == col).OrderBy(c => c.id))
        {
            RectTransform corners = AddRect("TargetCornerTriangles #" + target.id, cellRect);
            Center(corners);
            corners.sizeDelta = new Vector2(size, size);
            Image image = corners.gameObject.AddComponent<Image>();
            Color targetColor = Hex(target.color);
            targetColor.a = 1f;
            image.color = targetColor;
            image.sprite = GetTargetCornerTrianglesSprite();
            image.raycastTarget = false;
        }
    }

    private Sprite GetTargetCornerTrianglesSprite()
    {
        return targetCornerTrianglesSprite;
    }

    private void AddDiamondHighlight(RectTransform parent, float size)
    {
        RectTransform highlight = AddRect("DiamondHighlight", parent);
        Center(highlight);
        highlight.sizeDelta = new Vector2(size, size);
        Image image = highlight.gameObject.AddComponent<Image>();
        image.sprite = GetDiamondHighlightSprite();
        image.color = Color.white;
        image.raycastTarget = false;
    }

    private Sprite GetDiamondHighlightSprite()
    {
        return diamondHighlightSprite;
    }

    private float CellSize()
    {
        if (Application.isPlaying && playBoardFrameSize.x > 0f && playBoardFrameSize.y > 0f && state.cols > 0 && state.rows > 0)
        {
            float cellGap = 3f;
            float horizontal = (playBoardFrameSize.x - 23f - Mathf.Max(0, state.cols - 1) * cellGap) / state.cols;
            float vertical = (playBoardFrameSize.y - 23f - Mathf.Max(0, state.rows - 1) * cellGap) / state.rows;
            return Mathf.Clamp(Mathf.Floor(Mathf.Min(horizontal, vertical)), 1f, 360f);
        }

        int longest = Mathf.Max(state.cols, state.rows);
        if (longest <= 12) return 58;
        if (longest <= 24) return 42;
        if (longest <= 48) return 30;
        return 22;
    }
}
