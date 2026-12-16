using System;
using System.Linq;
using Diamond.Gameplay;
using UnityEditor;
using UnityEngine;

public sealed partial class DiamondLevelEditorWindow
{
    private static Color DisplayColor(string html)
    {
        return ColorUtility.TryParseHtmlString(html, out Color result) ? result : Color.gray;
    }

    private void DrawBoard(bool testing)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true));
        GUILayout.Label(testing ? "试玩棋盘  ·  真实规则" : "编辑棋盘  ·  起始布局", EditorStyles.boldLabel);
        if (testing && session == null)
        {
            GUILayout.FlexibleSpace(); GUILayout.Label("等待有效布局", EditorStyles.centeredGreyMiniLabel); GUILayout.FlexibleSpace();
            EditorGUILayout.EndVertical(); return;
        }
        int rows = testing ? session.Board.rows : draft.rows;
        int cols = testing ? session.Board.cols : draft.cols;
        Vector2 scroll = testing ? testScroll : editScroll;
        Rect viewport = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        float pitch = cellSize + 3;
        Rect content = new Rect(0, 0, cols * pitch + 12, rows * pitch + 12);
        scroll = GUI.BeginScrollView(viewport, scroll, content);
        // Cull large boards while retaining their scrollable 99x99 coordinate range.
        int minRow = Mathf.Max(0, Mathf.FloorToInt(scroll.y / pitch) - 1);
        int maxRow = Mathf.Min(rows - 1, Mathf.CeilToInt((scroll.y + viewport.height) / pitch));
        int minCol = Mathf.Max(0, Mathf.FloorToInt(scroll.x / pitch) - 1);
        int maxCol = Mathf.Min(cols - 1, Mathf.CeilToInt((scroll.x + viewport.width) / pitch));
        for (int r = minRow; r <= maxRow; r++)
        for (int c = minCol; c <= maxCol; c++)
        {
            Rect rect = new Rect(6 + c * pitch, 6 + r * pitch, cellSize, cellSize);
            CellData cell = testing ? session.Board.cells[r * cols + c] : null;
            Color bg = cell == null || string.IsNullOrEmpty(cell.color) ? new Color(.27f, .30f, .30f) : Color.Lerp(DisplayColor(cell.color), Color.gray, .3f);
            EditorGUI.DrawRect(rect, bg);
            bool active = testing
                ? testSelected >= 0 && testSelected < session.Board.carpets.Count && session.Board.carpets[testSelected].row == r && session.Board.carpets[testSelected].col == c
                : selected >= 0 && selected < draft.carpets.Count && draft.carpets[selected].row == r && draft.carpets[selected].col == c;
            if (active) Outline(rect, new Color(.45f, .95f, .7f));
            string numbers = "";
            string targets = "";
            int targetIndex = 0;
            if (testing)
            {
                foreach (Carpet p in session.Board.carpets)
                {
                    if (p.row == r && p.col == c) numbers += (numbers == "" ? "" : "/") + p.id + ":" + p.length;
                    if (p.targetRow == r && p.targetCol == c) DrawTarget(rect, p.id, p.color, targetIndex++, ref targets);
                }
            }
            else foreach (CarpetSave p in draft.carpets)
            {
                if (p.row == r && p.col == c)
                {
                    Rect piece = new Rect(rect.x + 5, rect.y + 9, rect.width - 10, rect.height - 16);
                    EditorGUI.DrawRect(piece, DisplayColor(p.color));
                    numbers += (numbers == "" ? "" : "/") + p.id + ":" + p.length;
                }
                if (p.targetRow == r && p.targetCol == c) DrawTarget(rect, p.id, p.color, targetIndex++, ref targets);
            }
            GUIStyle numberStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { fontSize = cellSize < 30 ? 8 : 11 };
            numberStyle.normal.textColor = Color.white;
            if (numbers != "") GUI.Label(rect, new GUIContent(numbers, "钻石编号:剩余步数 " + numbers), numberStyle);
            GUIStyle coordStyle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 8 };
            coordStyle.normal.textColor = new Color(.8f, .85f, .85f);
            if (cellSize >= 32) GUI.Label(new Rect(rect.x + 2, rect.y, rect.width, 10), r + "," + c, coordStyle);
            if (cell != null && showDebug)
                GUI.Label(new Rect(rect.x, rect.yMax - 13, rect.width, 13), new GUIContent(cell.owner + "/" + cell.firstOwner, "owner / firstOwner"), numberStyle);
            Event e = Event.current;
            string key = (testing ? "T" : "E") + r + "," + c;
            if (rect.Contains(e.mousePosition) && e.button == 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                bool down = e.type == EventType.MouseDown;
                if (down || lastDragCell != key)
                {
                    lastDragCell = key;
                    GUI.FocusControl(null);
                    if (testing) TestCell(r, c, down); else if (down) EditCell(r, c);
                    e.Use(); Repaint();
                }
            }
        }
        GUI.EndScrollView();
        if (testing) testScroll = scroll; else editScroll = scroll;
        GUILayout.Label("左上 (0,0) · 编号:步数 · 底边色条=目标" + (testing && showDebug ? " · 归属/首归属" : ""), EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    private static void Outline(Rect rect, Color color)
    {
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2), color);
        EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2, rect.width, 2), color);
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2, rect.height), color);
        EditorGUI.DrawRect(new Rect(rect.xMax - 2, rect.y, 2, rect.height), color);
    }

    private static void DrawTarget(Rect rect, int id, string color, int index, ref string targets)
    {
        targets += " #" + id;
        EditorGUI.DrawRect(new Rect(rect.x + 2, rect.yMax - 5 - (index % 4) * 3, rect.width - 4, 3), DisplayColor(color));
        GUI.Label(new Rect(rect.xMax - 14, rect.y, 14, 14), new GUIContent("T", "目标" + targets), EditorStyles.miniLabel);
    }

    private void EditCell(int r, int c)
    {
        int[] hits = draft.carpets.Select((p, i) => new { p, i }).Where(x => x.p.row == r && x.p.col == c).Select(x => x.i).ToArray();
        if (tool == 0)
        {
            if (hits.Length > 0) selected = hits[(Array.IndexOf(hits, selected) + 1) % hits.Length];
            else { int target = draft.carpets.FindIndex(p => p.targetRow == r && p.targetCol == c); if (target >= 0) selected = target; }
        }
        else if (tool == 1)
        {
            if (draft.carpets.Count >= Math.Min(99, draft.rows * draft.cols)) { message = "已达到游戏钻石数量上限"; return; }
            Change("添加钻石", () => {
                draft.carpets.Add(new CarpetSave { id = draft.carpets.Count + 1, row = r, col = c, targetRow = r, targetCol = c,
                    color = DiamondLevelEditorSession.Palette[draft.carpets.Count % DiamondLevelEditorSession.Palette.Length] });
                selected = draft.carpets.Count - 1;
            });
            GUIUtility.ExitGUI();
        }
        else if (tool == 4 && hits.Length > 0)
        {
            int remove = hits.Contains(selected) ? selected : hits[0];
            Change("删除钻石", () => draft.carpets.RemoveAt(remove)); GUIUtility.ExitGUI();
        }
        else if ((tool == 2 || tool == 3) && draft.carpets.Count > 0)
        {
            Change("设置钻石坐标", () => {
                CarpetSave p = draft.carpets[selected];
                if (tool == 2) { p.row = r; p.col = c; } else { p.targetRow = r; p.targetCol = c; }
            });
        }
    }

    private void TestCell(int r, int c, bool down)
    {
        if (down)
        {
            int[] hits = session.Board.carpets.Select((p, i) => new { p, i }).Where(x => x.p.row == r && x.p.col == c).Select(x => x.i).ToArray();
            if (hits.Length > 0) { testSelected = hits[(Array.IndexOf(hits, testSelected) + 1) % hits.Length]; return; }
        }
        if (testSelected < 0 || testSelected >= session.Board.carpets.Count) return;
        Carpet p = session.Board.carpets[testSelected];
        session.Move(testSelected, r - p.row, c - p.col);
    }

    private void DrawInspector()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(245));
        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
        GUILayout.Label("编辑钻石属性", EditorStyles.boldLabel);
        if (draft.carpets.Count > 0)
        {
            selected = Mathf.Clamp(selected, 0, draft.carpets.Count - 1);
            CarpetSave p = draft.carpets[selected];
            GUILayout.Label("钻石 #" + (selected + 1));
            EditorGUI.BeginChangeCheck();
            int row = EditorGUILayout.DelayedIntField("起点行", p.row);
            int col = EditorGUILayout.DelayedIntField("起点列", p.col);
            int tr = EditorGUILayout.DelayedIntField("目标行", p.targetRow);
            int tc = EditorGUILayout.DelayedIntField("目标列", p.targetCol);
            int length = EditorGUILayout.DelayedIntField("步数", p.length);
            Color color = EditorGUILayout.ColorField("颜色", DisplayColor(p.color));
            string group = EditorGUILayout.DelayedTextField("同组编号", p.groupId);
            string pass = EditorGUILayout.DelayedTextField("借道颜色", p.passColor);
            if (EditorGUI.EndChangeCheck())
            {
                if (row < 0 || row >= draft.rows || col < 0 || col >= draft.cols || tr < 0 || tr >= draft.rows || tc < 0 || tc >= draft.cols)
                    message = "起点和目标必须在棋盘范围内";
                else if (!string.IsNullOrEmpty(pass) && !ColorUtility.TryParseHtmlString(pass, out _)) message = "借道颜色应为 #RRGGBB，或留空";
                else Change("修改钻石属性", () => {
                    p.row = row; p.col = col; p.targetRow = tr; p.targetCol = tc; p.length = Mathf.Clamp(length, 0, 99);
                    // Preserve exact imported color strings unless the actual color changed.
                    if (color != DisplayColor(p.color)) p.color = "#" + (color.a >= 1 ? ColorUtility.ToHtmlStringRGB(color) : ColorUtility.ToHtmlStringRGBA(color)).ToLowerInvariant();
                    p.groupId = group; p.passColor = pass;
                });
            }
            string[] colors = draft.carpets.Select(x => x.color).Concat(DiamondLevelEditorSession.Palette).Distinct().ToArray();
            string[] options = new[] { "选择已有颜色…" }.Concat(colors).ToArray();
            int colorChoice = EditorGUILayout.Popup("使用已有颜色", 0, options);
            if (colorChoice > 0) Change("选择已有颜色", () => p.color = colors[colorChoice - 1]);
            int passChoice = EditorGUILayout.Popup("选择借道颜色", 0, new[] { "选择颜色…", "无额外借道" }.Concat(colors).ToArray());
            if (passChoice > 0) Change("设置借道颜色", () => p.passColor = passChoice == 1 ? "" : colors[passChoice - 2]);
            GUILayout.Label("groupId 相同非空则联动。\npassColor 额外允许免费借道。", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("删除所选钻石")) { Change("删除钻石", () => draft.carpets.RemoveAt(selected)); GUIUtility.ExitGUI(); }
        }
        else GUILayout.Label("使用“添加钻石”点击左侧棋盘。", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space();
        GUILayout.Label("编辑钻石列表", EditorStyles.boldLabel);
        for (int i = 0; i < draft.carpets.Count; i++)
        {
            CarpetSave p = draft.carpets[i];
            GUI.backgroundColor = i == selected ? new Color(.55f, .85f, .7f) : Color.white;
            if (GUILayout.Button("#" + (i + 1) + " · " + p.length + " 步 · (" + p.row + "," + p.col + ")" + (p.groupId != "" ? " 组" + p.groupId : ""))) selected = i;
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space();
        GUILayout.Label("试玩钻石（当前状态）", EditorStyles.boldLabel);
        if (session != null)
        {
            for (int i = 0; i < session.Board.carpets.Count; i++)
            {
                Carpet p = session.Board.carpets[i];
                GUI.backgroundColor = i == testSelected ? new Color(.55f, .85f, .7f) : Color.white;
                if (GUILayout.Button("#" + p.id + " · 剩余 " + p.length + " · (" + p.row + "," + p.col + ")")) { testSelected = i; GUI.FocusControl(null); }
            }
            GUI.backgroundColor = Color.white;
            if (testSelected >= 0 && testSelected < session.Board.carpets.Count)
            {
                Carpet p = session.Board.carpets[testSelected];
                GUILayout.Label("历史 " + p.history.Count + " 步 / 已铺 " + p.steps + " 格", EditorStyles.miniLabel);
                if (p.history.Count > 0)
                {
                    MoveRecord last = p.history[p.history.Count - 1];
                    GUILayout.Label("最近一步 (" + last.fromRow + "," + last.fromCol + ") → (" + last.toRow + "," + last.toCol + ")\n消耗 " + last.cost + " / 借道归属 " + last.borrowedOwner, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }
}
