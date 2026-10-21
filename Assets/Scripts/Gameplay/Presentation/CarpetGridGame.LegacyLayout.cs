using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Legacy prototype authoring layout kept for compatibility. Production uses GameHud.prefab.
public sealed partial class CarpetGridGame
{
    private void BuildLevelInfoPanel(RectTransform parent)
    {
        VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        AddLabel(parent, "Level Mode", 24, FontStyle.Bold, Hex("#2b2b2b"), 32);
        AddLabel(parent, "Select a numeric JSON level from the list, then drag carpets across adjacent cells.", 14, FontStyle.Normal, Hex("#6b675f"), 48);

        RectTransform listScroll = CreateScroll(parent, "CarpetListScroll", out leftListContent);
        EnsureLayoutElement(listScroll.gameObject).flexibleHeight = 1;
    }

    private void BuildLeftPanel(RectTransform parent)
    {
        VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        AddLabel(parent, "地毯编辑", 24, FontStyle.Bold, Hex("#2b2b2b"), 32);
        AddLabel(parent, "选颜色与长度后，在棋盘点格放置。棋盘内拖动为游玩移动。", 14, FontStyle.Normal, Hex("#6b675f"), 42);

        RectTransform gridControls = AddRect("BoardControls", parent);
        GridLayoutGroup fields = gridControls.gameObject.AddComponent<GridLayoutGroup>();
        fields.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        fields.constraintCount = 2;
        fields.cellSize = new Vector2(145, 54);
        fields.spacing = new Vector2(8, 8);
        gridControls.gameObject.AddComponent<LayoutElement>().preferredHeight = 118;
        colsInput = AddLabeledInput(gridControls, "列", "8");
        rowsInput = AddLabeledInput(gridControls, "行", "8");
        carpetCountInput = AddLabeledInput(gridControls, "地毯数", "3");
        lengthInput = AddLabeledInput(gridControls, "长度", "4");

        RectTransform actionRow = AddRect("ActionRow", parent);
        HorizontalLayoutGroup actionLayout = actionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.spacing = 8;
        actionLayout.childControlWidth = true;
        actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = true;
        actionLayout.childForceExpandHeight = false;
        actionRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 38;
        AddButton(actionRow, "生成棋盘", Hex("#2a9d8f"), CreateBoard);
        AddButton(actionRow, "重置染色", Hex("#8b6f47"), () => ResetPaintToCarpetPositions("已恢复为当前地毯所在格。"));

        AddLabel(parent, "颜色", 15, FontStyle.Bold, Hex("#4e4a43"), 24);
        RectTransform paletteRow = AddRect("Palette", parent);
        GridLayoutGroup paletteLayout = paletteRow.gameObject.AddComponent<GridLayoutGroup>();
        paletteLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        paletteLayout.constraintCount = 5;
        paletteLayout.cellSize = new Vector2(54, 32);
        paletteLayout.spacing = new Vector2(8, 8);
        paletteRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 72;
        for (int i = 0; i < palette.Length; i++)
        {
            int index = i;
            Button swatch = AddIconButton(paletteRow, "", Hex(palette[i]), () =>
            {
                state.editColorIndex = index;
                Render();
            });
            Text label = AddText(swatch.transform as RectTransform, paletteNames[i], 13, FontStyle.Bold, Color.white);
            Fill(label.rectTransform, 2);
        }

        RectTransform toolRow = AddRect("ToolRow", parent);
        HorizontalLayoutGroup toolLayout = toolRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        toolLayout.spacing = 8;
        toolLayout.childControlWidth = true;
        toolLayout.childControlHeight = true;
        toolLayout.childForceExpandWidth = true;
        toolLayout.childForceExpandHeight = false;
        toolRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
        carpetToolButton = AddButton(toolRow, "放置地毯", Hex("#4f7cac"), () =>
        {
            state.editTool = EditTool.Carpet;
            RequestRender();
        });
        targetToolButton = AddButton(toolRow, "放置目标", Hex("#b56576"), () =>
        {
            state.editTool = EditTool.Target;
            Render();
        });

        RectTransform listScroll = CreateScroll(parent, "CarpetListScroll", out leftListContent);
        EnsureLayoutElement(listScroll.gameObject).flexibleHeight = 1;
    }

    private void BuildCenterPanel(RectTransform parent)
    {
        VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 10;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        RectTransform header = AddRect("Status", parent);
        HorizontalLayoutGroup headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 16;
        headerLayout.childAlignment = TextAnchor.MiddleLeft;
        headerLayout.childControlHeight = true;
        headerLayout.childForceExpandHeight = false;
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;

        RectTransform titleBox = AddRect("TitleBox", header);
        titleBox.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        VerticalLayoutGroup titleLayout = titleBox.gameObject.AddComponent<VerticalLayoutGroup>();
        titleLayout.childControlHeight = true;
        titleLayout.childForceExpandHeight = false;
        modeTitle = AddLabel(titleBox, "编辑模式", 26, FontStyle.Bold, Hex("#2b2b2b"), 32);
        activeHint = AddLabel(titleBox, "未进入关卡", 14, FontStyle.Normal, Hex("#716b62"), 24);

        RectTransform stats = AddRect("Stats", header);
        stats.gameObject.AddComponent<LayoutElement>().preferredWidth = 230;
        VerticalLayoutGroup statsLayout = stats.gameObject.AddComponent<VerticalLayoutGroup>();
        statsLayout.childControlHeight = true;
        statsLayout.childForceExpandHeight = false;
        paintedText = AddLabel(stats, "染色 0", 15, FontStyle.Bold, Hex("#4e4a43"), 24);
        carpetText = AddLabel(stats, "地毯 0", 15, FontStyle.Bold, Hex("#4e4a43"), 24);

        boardInfo = AddLabel(parent, "棋盘未载入", 15, FontStyle.Normal, Hex("#6b675f"), 28);

        RectTransform scroll = CreateBoardScroll(parent);
        EnsureLayoutElement(scroll.gameObject).flexibleHeight = 1;

        toastText = AddLabel(parent, "", 16, FontStyle.Bold, Hex("#6a4c93"), 28);
    }

    private void BuildLevelListPanel(RectTransform parent)
    {
        VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        AddLabel(parent, "Game", 22, FontStyle.Bold, Hex("#2b2b2b"), 30);
        levelInput = AddLabeledInput(parent, "Level", "1");

        RectTransform actions = AddRect("LevelActions", parent);
        HorizontalLayoutGroup actionLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.spacing = 8;
        actionLayout.childControlWidth = true;
        actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = true;
        actionLayout.childForceExpandHeight = false;
        actions.gameObject.AddComponent<LayoutElement>().preferredHeight = 38;
        AddButton(actions, "Menu", Hex("#6a994e"), ReturnToMenuFromUi);
        AddButton(actions, "Refresh", Hex("#457b9d"), RefreshJsonLevels);

        EnsureLayoutElement(AddButton(parent, "Reset Level", Hex("#8b6f47"), ResetCurrentLevel).gameObject).preferredHeight = 38;
        EnsureLayoutElement(AddButton(parent, "Restart", Hex("#b56576"), RestartCurrentLevel).gameObject).preferredHeight = 38;

        currentLevelText = AddLabel(parent, "Current: none", 15, FontStyle.Bold, Hex("#4e4a43"), 28);
        AddLabel(parent, "关卡由菜单按钮配置进入。", 14, FontStyle.Normal, Hex("#6b675f"), 48);
        levelListContent = null;
    }

    private void BuildRightPanel(RectTransform parent)
    {
        VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        AddLabel(parent, "模式与关卡", 22, FontStyle.Bold, Hex("#2b2b2b"), 30);
        RectTransform modeRow = AddRect("ModeRow", parent);
        HorizontalLayoutGroup modeLayout = modeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        modeLayout.spacing = 8;
        modeLayout.childControlWidth = true;
        modeLayout.childControlHeight = true;
        modeLayout.childForceExpandWidth = true;
        modeLayout.childForceExpandHeight = false;
        modeRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
        editModeButton = AddButton(modeRow, "编辑", Hex("#2a9d8f"), () => SetMode(GameMode.Edit));
        playModeButton = AddButton(modeRow, "游玩", Hex("#457b9d"), () => SetMode(GameMode.Play));

        levelInput = AddLabeledInput(parent, "关卡号", "1");
        RectTransform editActions = AddRect("LevelActions", parent);
        HorizontalLayoutGroup actionLayout = editActions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.spacing = 8;
        actionLayout.childControlWidth = true;
        actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = true;
        actionLayout.childForceExpandHeight = false;
        editActions.gameObject.AddComponent<LayoutElement>().preferredHeight = 38;
        AddButton(editActions, "载入", Hex("#6a994e"), () => LoadLevel(ReadInt(levelInput, 1)));
        AddButton(editActions, "保存", Hex("#2a9d8f"), SaveCurrentLevel);

        EnsureLayoutElement(AddButton(parent, "重置当前关", Hex("#8b6f47"), ResetCurrentLevel).gameObject).preferredHeight = 38;
        EnsureLayoutElement(AddButton(parent, "重开/恢复初始", Hex("#b56576"), RestartCurrentLevel).gameObject).preferredHeight = 38;

        currentLevelText = AddLabel(parent, "当前：未进入", 15, FontStyle.Bold, Hex("#4e4a43"), 28);
        AddLabel(parent, "游玩关卡", 15, FontStyle.Bold, Hex("#4e4a43"), 24);
        RectTransform levelScroll = CreateScroll(parent, "LevelListScroll", out levelListContent, false);
        EnsureLayoutElement(levelScroll.gameObject).flexibleHeight = 1;
    }

    private void RenderCarpetList()
    {
        ClearChildren(leftListContent);
        if (leftListContent != null)
        {
            if (state.carpets.Count == 0)
            {
                AddLabel(leftListContent, "未载入关卡。", 15, FontStyle.Normal, Hex("#77716a"), 44);
                return;
            }

            foreach (Carpet carpet in state.carpets.Where(c => c.alive).OrderBy(c => c.id))
            {
                RectTransform card = AddRect("CarpetInfo " + carpet.id, leftListContent);
                Image bg = card.gameObject.AddComponent<Image>();
                bg.color = Hex("#fffdf8");
                Outline border = card.gameObject.AddComponent<Outline>();
                border.effectColor = Hex("#ded6c9");
                border.effectDistance = new Vector2(1, -1);
                VerticalLayoutGroup layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(8, 8, 8, 8);
                layout.spacing = 4;
                layout.childControlWidth = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                card.gameObject.AddComponent<LayoutElement>().preferredHeight = 96;

                RectTransform header = AddRect("Header", card);
                HorizontalLayoutGroup headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
                headerLayout.spacing = 8;
                headerLayout.childAlignment = TextAnchor.MiddleLeft;
                headerLayout.childControlWidth = true;
                headerLayout.childControlHeight = true;
                headerLayout.childForceExpandHeight = false;
                header.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
                AddColorSquare(header, carpet.color, 24);
                Text title = AddLabel(header, "地毯 #" + carpet.id, 15, FontStyle.Bold, Hex("#3f3a34"), 28);
                EnsureLayoutElement(title.gameObject).flexibleWidth = 1;

                AddLabel(card, "剩余长度 " + carpet.length + " / 目标 (" + (carpet.targetCol + 1) + ", " + (carpet.targetRow + 1) + ")", 13, FontStyle.Normal, Hex("#5d5750"), 22);
                AddLabel(card, string.IsNullOrEmpty(carpet.groupId) ? "无联动组" : "联动组 " + carpet.groupId, 13, FontStyle.Normal, Hex("#5d5750"), 22);
            }
            return;
        }

        if (state.carpets.Count == 0)
        {
            AddLabel(leftListContent, "暂无地毯。生成棋盘或用工具放置。", 15, FontStyle.Normal, Hex("#77716a"), 44);
            return;
        }

        foreach (Carpet carpet in state.carpets.Where(c => c.alive).OrderBy(c => c.id))
        {
            RectTransform card = AddRect("CarpetCard " + carpet.id, leftListContent);
            Image bg = card.gameObject.AddComponent<Image>();
            bg.color = Hex("#fffdf8");
            Outline border = card.gameObject.AddComponent<Outline>();
            border.effectColor = Hex("#ded6c9");
            border.effectDistance = new Vector2(1, -1);
            VerticalLayoutGroup layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 260;

            RectTransform header = AddRect("Header", card);
            HorizontalLayoutGroup headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 8;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = false;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandHeight = false;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            AddColorSquare(header, carpet.color, 26);
            Text title = AddLabel(header, "地毯 #" + carpet.id + " / 目标 #" + carpet.id, 15, FontStyle.Bold, Hex("#3f3a34"), 30);
            EnsureLayoutElement(title.gameObject).flexibleWidth = 1;
            EnsureLayoutElement(AddButton(header, "删", Hex("#d9534f"), () => DeleteCarpet(carpet.id)).gameObject).preferredWidth = 48;

            RectTransform row1 = AddRect("Row1", card);
            HorizontalLayoutGroup rowLayout1 = row1.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout1.spacing = 6;
            rowLayout1.childControlWidth = true;
            rowLayout1.childControlHeight = true;
            rowLayout1.childForceExpandWidth = true;
            rowLayout1.childForceExpandHeight = false;
            row1.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
            AddCarpetInput(row1, "列", carpet.col + 1, value => ConfigureCarpet(carpet.id, "col", value));
            AddCarpetInput(row1, "行", carpet.row + 1, value => ConfigureCarpet(carpet.id, "row", value));
            AddCarpetInput(row1, "长", carpet.length, value => ConfigureCarpet(carpet.id, "length", value));

            RectTransform row2 = AddRect("Row2", card);
            HorizontalLayoutGroup rowLayout2 = row2.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout2.spacing = 6;
            rowLayout2.childControlWidth = true;
            rowLayout2.childControlHeight = true;
            rowLayout2.childForceExpandWidth = true;
            rowLayout2.childForceExpandHeight = false;
            row2.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
            AddCarpetInput(row2, "目标列", carpet.targetCol + 1, value => ConfigureCarpet(carpet.id, "targetCol", value));
            AddCarpetInput(row2, "目标行", carpet.targetRow + 1, value => ConfigureCarpet(carpet.id, "targetRow", value));
            AddCarpetInput(row2, "组", string.IsNullOrEmpty(carpet.groupId) ? 0 : int.Parse(carpet.groupId), value => ConfigureCarpet(carpet.id, "groupId", value));

            AddLabel(card, "可通过异色", 13, FontStyle.Bold, Hex("#5d5750"), 20);
            RectTransform passRow = AddRect("PassColors", card);
            GridLayoutGroup passLayout = passRow.gameObject.AddComponent<GridLayoutGroup>();
            passLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            passLayout.constraintCount = 6;
            passLayout.cellSize = new Vector2(42, 28);
            passLayout.spacing = new Vector2(6, 6);
            passRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
            AddIconButton(passRow, "无", Hex("#888888"), () => ConfigurePassColor(carpet.id, ""));
            foreach (string color in palette)
            {
                string picked = color;
                if (picked == carpet.color)
                {
                    continue;
                }
                int colorIndex = Array.IndexOf(palette, picked);
                string colorLabel = colorIndex >= 0 ? paletteNames[colorIndex] : "色";
                Button button = AddIconButton(passRow, carpet.passColor == picked ? "✓" + colorLabel : colorLabel, Hex(picked), () => ConfigurePassColor(carpet.id, picked));
                if (carpet.passColor == picked)
                {
                    Outline outline = button.gameObject.AddComponent<Outline>();
                    outline.effectColor = Hex("#111111");
                    outline.effectDistance = new Vector2(2, -2);
                }
            }
        }
    }

    private void RenderLevelList()
    {
        if (levelListContent == null)
        {
            return;
        }
        ClearChildren(levelListContent);
        VerticalLayoutGroup vertical = levelListContent.gameObject.GetComponent<VerticalLayoutGroup>();
        if (vertical != null)
        {
            DestroyImmediate(vertical);
        }
        GridLayoutGroup grid = levelListContent.gameObject.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            grid = levelListContent.gameObject.AddComponent<GridLayoutGroup>();
        }
        if (grid == null)
        {
            SetToast("关卡列表布局创建失败，请重新进入 Play。");
            return;
        }
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.cellSize = new Vector2(38, 32);
        grid.spacing = new Vector2(6, 6);
        List<int> levels = savedLevels.Keys.OrderBy(level => level).ToList();
        if (levels.Count == 0)
        {
            levelListContent.sizeDelta = new Vector2(220, 80);
            AddLabel(levelListContent, "未找到数字 JSON", 14, FontStyle.Bold, Hex("#77716a"), 40);
            return;
        }

        levelListContent.sizeDelta = new Vector2(220, Mathf.Max(80, Mathf.Ceil(levels.Count / 5f) * 38 + 12));

        foreach (int level in levels)
        {
            int captured = level;
            Button button = AddIconButton(levelListContent, level.ToString(), Hex("#2a9d8f"), () =>
            {
                LoadLevel(captured);
            });
            if (state.currentLevel == level)
            {
                Outline outline = button.gameObject.AddComponent<Outline>();
                outline.effectColor = Hex("#111111");
                outline.effectDistance = new Vector2(2, -2);
            }
        }
    }

    private void RenderToolButtons()
    {
        Color selected = Hex("#f4a261");
        SetButtonColor(carpetToolButton, state.editTool == EditTool.Carpet ? selected : Hex("#4f7cac"));
        SetButtonColor(targetToolButton, state.editTool == EditTool.Target ? selected : Hex("#b56576"));
        SetButtonColor(editModeButton, state.mode == GameMode.Edit ? Hex("#f4a261") : Hex("#2a9d8f"));
        SetButtonColor(playModeButton, state.mode == GameMode.Play ? Hex("#f4a261") : Hex("#457b9d"));
    }
}
