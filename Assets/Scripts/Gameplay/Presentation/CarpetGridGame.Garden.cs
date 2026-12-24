using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.UI;

// Presentation only. Cell ownership is authoritative, including free crossings and undo.
public sealed partial class CarpetGridGame
{
    private bool gardenBoard;
    private Sprite soilA, soilB, grass, sprig, spirit, gardenGold, gardenSilver;

    private Sprite Soil(int row,int col)
    {
        if (!soilA)
        {
            const string folder="Art/Sprites/Gameplay/";
            soilA=Resources.Load<Sprite>(folder+"SoilA");
            soilB=Resources.Load<Sprite>(folder+"SoilB");
            sprig=Resources.Load<Sprite>(folder+"Sprig");
            grass=Resources.Load<Sprite>(folder+"Grass");
            spirit=Resources.Load<Sprite>(folder+"Spirit");
            gardenGold=Resources.Load<Sprite>(folder+"Diamond/gold_direction_");
            gardenSilver=Resources.Load<Sprite>(folder+"Diamond/silver_direction");
        }
        return ((row*7+col*3+row*col)%5)<2 ? soilB : soilA;
    }

    private void GardenDirection(RectTransform parent,Carpet owner,Vector2Int direction)
    {
        if (owner==null) return;
        bool silver=UsesSilverDirection(owner);
        var arrow=FlowPanel.Icon(parent,silver?gardenSilver:gardenGold,
            0,0,1,1,Color.white);
        arrow.name=silver?"31_DirectionSilver":"30_DirectionGold";
        arrow.transform.localRotation=Quaternion.Euler(0,0,DirectionAngle(direction.x,direction.y));
    }

    private void Plant(CellVisual view,CellData cell,float size,Carpet owner,Vector2Int direction)
    {
        view.path=AddRect("Grass #"+cell.owner,view.rect);
        view.path.SetAsFirstSibling(); // Keep target corners visible above the blades.
        Center(view.path);
        view.path.sizeDelta=Vector2.one*size;
        view.pathDiamond=view.path.gameObject;
        Color tint=FlowPanel.GardenTint(cell.color);
        var turf=FlowPanel.Icon(view.path,grass,.01f,.005f,.98f,.98f,tint);
        var blades=FlowPanel.Rect(view.path,"Sprouts",0,0,1,1).gameObject.AddComponent<GardenSprigs>();
        view.sprouts=blades;
        blades.sprite=sprig;
        blades.color=tint;
        blades.raycastTarget=false;
        GardenDirection(view.path,owner,direction);
        int seed=cell.row*13+cell.col*5;
        if (owner!=null)
        {
            // The arrow points out of a turn. Growth must follow the incoming step instead.
            for(int i=owner.history.Count-1;i>=0;i--)
            {
                var step=owner.history[i];
                if(step.cost<=0 || step.toRow!=cell.row || step.toCol!=cell.col) continue;
                var delta=new Vector2Int(cell.row-step.fromRow,cell.col-step.fromCol);
                int ahead=owner.history.Count-1-i;
                bool fresh=pendingPathAnimations.ContainsKey((cell.row,cell.col,cell.owner));
                blades.Bind(turf,delta,seed,fresh,Mathf.Min(4,ahead)*.045f);
                return;
            }
        }
        blades.Bind(turf,Vector2Int.zero,seed,false,0);
    }

    private GameObject AddSpirit(RectTransform piece,Carpet carpet,float size,Vector2Int direction)
    {
        var root=FlowPanel.Rect(piece,"Spirit",0,0,1,1);
        var body=FlowPanel.Icon(root,spirit,.045f,-.055f,.91f,.91f,FlowPanel.GardenTint(carpet.color,true));
        var rim=body.gameObject.AddComponent<Outline>();
        rim.effectColor=string.IsNullOrEmpty(carpet.groupId) ?
            new Color32(255,255,229,245) : new Color32(255,196,44,255);
        float stroke=Mathf.Clamp(size*.024f,1,3);
        rim.effectDistance=new Vector2(stroke,stroke);
        if (!string.IsNullOrEmpty(carpet.passColor))
            FlowPanel.GardenWings(body.rectTransform,spirit,FlowPanel.GardenTint(carpet.passColor));
        GardenDirection(root,carpet,direction);
        var steps=AddText(root,"",Mathf.Max(10,Mathf.RoundToInt(size*.41f)),FontStyle.Normal,Color.white);
        FlowPanel.Badges(root,state,carpet,steps.font);
        steps.raycastTarget=false;
        steps.alignByGeometry=true;
        steps.horizontalOverflow=HorizontalWrapMode.Overflow;
        steps.verticalOverflow=VerticalWrapMode.Overflow;
        steps.rectTransform.anchorMin=new Vector2(.22f,-.12f);
        steps.rectTransform.anchorMax=new Vector2(.78f,.29f);
        var border=steps.gameObject.AddComponent<Outline>();
        border.effectColor=JourneyLettering.TargetInk(FlowPanel.GardenTint(carpet.color));
        border.effectDistance=new Vector2(stroke,stroke);
        UpdateDiamondText(root,carpet.length>0?carpet.length.ToString():"");
        root.gameObject.AddComponent<SpiritAnimator>().Bind(body,carpet.id);
        return root.gameObject;
    }
}
