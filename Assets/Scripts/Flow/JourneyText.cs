using System;
using System.Collections.Generic;
using UnityEngine;

internal static class JourneyText
{
    public static bool English=>PlayerPrefs.GetInt("diamond-language",0)==1;
    public static bool Preference(string key,int value)
    {
        bool exists=PlayerPrefs.HasKey(key);
        int old=PlayerPrefs.GetInt(key,0);
        try {PlayerPrefs.SetInt(key,value);PlayerPrefs.Save();return true;}
        catch(Exception)
        {
            if(exists)PlayerPrefs.SetInt(key,old);else PlayerPrefs.DeleteKey(key);
            JourneyEvents.SaveFailure("settings");
            return false;
        }
    }
    static readonly Dictionary<string,string> en=new Dictionary<string,string>{
        {"同色穿过","Same-color trails"},{"同步移动","Linked movement"},{"异色穿过","Crossing colors"},
        {"按住精灵，沿着头顶同款小花看路线。\n穿过同色伙伴的草地不扣步数。","Follow the matching flower.\nCrossing grass of the same color costs no moves."},
        {"字母相同的精灵是一组。\n拖动一只，同组伙伴会尝试同向移动。","Spirits with the same letter are linked.\nDrag one and the others try to move with it."},
        {"身体颜色对应目标，菱形表示可穿过的颜色。\n红色精灵穿过蓝色草地不扣步数。","Match the spirit to its flower. The diamond shows which grass it can cross for free.\nRed can cross blue grass."},
        {"请按住精灵，沿相邻格拖动。","Drag a spirit to an adjacent tile."},{"剩余","Left"},{"步","moves"},{"暂停","Paused"},{"主线","Current"},{"锁定","Locked"},
        {"按住精灵，向相邻格拖动。","Drag a spirit to an adjacent tile."},
        {"同组精灵会一起尝试向同一方向移动。","Linked spirits try to move together."},
        {"绿色精灵已用完步数，红色精灵仍可继续前进。","Green has no moves left. Red can keep moving."},
        {"红色精灵经过允许通行的蓝色路径时保留步数。","Red can cross this blue trail for free."},
        {"联动精灵","Linked spirits"},{"精灵种草","Spirit Garden"},{"按住红色精灵，向下拖动种草，直到同色目标。","Drag the red spirit down to grow grass and reach its target."},
        {"联动精灵\n拖动一只，同组精灵也会尝试向同一方向移动。","Linked spirits\nDrag one spirit to move its group."},
        {"颜色通行\n精灵可经过指定颜色的草地，不消耗步数。","Color crossing\nCross matching grass without spending a move."},
        {"开始游戏","Start game"},{"继续游戏","Continue"},{"已全部通关","All levels complete"},
        {"选择关卡","Select level"},{"设置","Settings"},{"教程","Tutorials"},{"重开","Restart"},{"撤回","Undo"},
        {"取消","Cancel"},{"确认","Confirm"},{"退出","Exit"},{"退出本关","Exit level"},{"音乐","Music"},
        {"音效","Sound effects"},{"震动","Vibration"},{"开","On"},{"关","Off"},{"分享","Share"},
        {"语言    English","Language    English"},{"语言","Language"},{"反馈","Feedback"},{"隐私政策","Privacy policy"},
        {"使用条款","Terms of use"},{"暂未开放","Not available yet"},{"设置保存失败","Could not save settings"},
        {"返回","Back"},{"返回主页","Home"},{"返回主界面","Home"},{"返回选关","Level select"},{"重试","Retry"},
        {"开始新游戏","Start a new game"},{"将覆盖当前进度、通关和引导记录。\n是否继续？","Replace your progress, completed levels and tutorials?"},
        {"本关操作不会保留。\n再次进入将从本关开头开始。","Your moves will be lost. You will start this level from the beginning."},
        {"重开将清除本关操作和撤回记录。","Restarting clears your moves and undo history."},
        {"上一步","Previous"},{"下一步","Next"},{"关卡完成","LEVEL CLEAR"},{"下一关","Next level"},{"再次游玩","Play again"},
        {"完成","Done"},{"重播","Replay"},{"跳过","Skip"},{"跳过引导","Skip tutorial"},{"知道了","Got it"},
        {"基础规则","Basic rules"},{"移动","Movement"},{"目标","Targets"},{"回退","Backtracking"},{"联动钻石","Linked gems"},
        {"颜色通行","Color crossing"},{"未解锁","Locked"},{"红","Red"},{"绿","Green"},{"蓝","Blue"},{"紫","Purple"},
        {"金","Gold"},{"橄榄","Olive"},{"青","Teal"},{"已完成","Completed"},{"✓ 已完成","✓ Done"},
        {"点击顶部已完成，查看所有颜色的进度。","Tap Completed to see progress for every color."},
        {"点选精灵，查看它的剩余步数。","Select a spirit to see its remaining moves."},
        {"左下重开本关，右下撤回整次拖动。","Restart on the left. Undo the entire drag on the right."},
        {"按住红钻，向下拖到同色目标。","Drag the red gem down to its target."},
        {"按住钻石，向相邻格拖动。","Drag the gem to an adjacent tile."},
        {"每走过一个空格，剩余步数减少一。","Each empty tile costs one move."},
        {"观察同色目标的位置。","Find a target of the same color."},
        {"用完步数，并停在同色目标上。","Use all moves and finish on a matching target."},
        {"沿走过的路径反向移动。","Move back along your trail."},
        {"反向退回起点可恢复消耗的步数。","Return to the start to restore your moves."},
        {"同组钻石会一起尝试向同一方向移动。","Linked gems try to move together."},
        {"绿钻已用完步数，红钻仍可继续前进。","Green has no moves left. Red can keep moving."},
        {"红钻经过允许通行的蓝色路径时保留步数。","Red can cross this blue trail for free."},
        {"再前进一格，消耗最后一步到达目标。","Use your last move to reach the target."},
        {"联动钻石\n拖动一颗，同组钻石也会尝试向同一方向移动。","Linked gems\nDrag a gem to move its group in the same direction."},
        {"颜色通行\n钻石可经过指定颜色的路径，不消耗步数。","Color crossing\nCross a permitted trail without spending a move."},
        {"暂无通关记录，可挑战第一关","No clears yet. Try level 1."},{"请通过主线继续挑战","Complete the current level first."},
        {"预览失败，重试","Retry preview"},{"剧情加载失败，重试","Retry story"},{"加载失败，请重试","Loading failed. Try again."},
        {"保存失败，重试","Retry save"},{"重试保存","Retry save"},{"保留本局","Stay here"},{"无法读取存档","Save file unavailable"},
        {"进度保存失败，请重试","Could not save progress. Try again."},{"进度保存失败","Could not save progress"},
        {"教程进度保存失败","Could not save tutorial progress"},{"引导进度保存失败","Could not save tutorial progress"},
        {"点击展开下一格","Tap to reveal"},{"点击继续  ·  Tap to continue","Tap to continue"},
        {"新机制","New mechanic"},{"开始引导","Show me"},{"关卡加载失败","Level unavailable"},{"提示","Notice"},
        {"退出后将从本关开头开始。","You will restart this level next time."}
    };
    public static string T(string s)
    {
        if(!English || string.IsNullOrEmpty(s))return s;
        if(en.TryGetValue(s,out var text))return text;
        if(s.StartsWith("游玩第 "))return "Play "+T(s.Substring(2));
        if(s.StartsWith("第 "))return s.Replace("第 ","Level ").Replace(" 关完成"," complete").Replace(" 关加载失败"," failed to load").Replace(" 关","");
        return s.Replace("  主线","  Current").Replace("  锁定","  Locked");
    }
}
