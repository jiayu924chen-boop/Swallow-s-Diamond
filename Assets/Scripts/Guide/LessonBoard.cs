using Diamond.Gameplay;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// An isolated sample position. It never owns or mutates a campaign board.
internal sealed class LessonBoard
{
    public readonly BoardState board=new BoardState();
    readonly CarpetMoveResolver rules;
    readonly int kind;
    public LessonBoard(int topic)
    {
        kind=topic;
        var data=new LevelData{rows=3,cols=3};
        data.carpets.Add(new CarpetSave{id=1,row=1,col=0,targetRow=1,targetCol=2,length=topic==4 || topic==5?1:2,
            color="#e15d5d",groupId=topic==3?"pair":"",passColor=topic==4?"#4b75d1":""});
        if(topic==3)data.carpets.Add(new CarpetSave{id=2,row=0,col=0,targetRow=0,targetCol=1,length=1,color="#328f83",groupId="pair"});
        if(topic==4 || topic==5)data.carpets.Add(new CarpetSave{id=2,row=0,col=1,targetRow=2,targetCol=1,length=2,color=topic==5?"#e15d5d":"#4b75d1"});
        LevelStateMapper.ApplyTo(data,board,new[]{"#e15d5d"});
        rules=new CarpetMoveResolver(board);
        rules.PaintStarts();
        if(topic==4 || topic==5){Move(1,1,0);Move(1,1,0);}
        if(topic==2){Move(0,0,1);Move(0,0,1);}
    }
    void Move(int index,int dr,int dc)
    {
        var plan=rules.PlanGroupMove(board.carpets[index],dr,dc);
        foreach(var move in plan.movable)rules.ApplyMove(move.carpet,move.row,move.col,move.moveInfo);
    }
    public void Advance()=>Move(0,0,kind==2?-1:1);
}
