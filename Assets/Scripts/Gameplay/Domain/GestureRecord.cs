using System.Collections.Generic;

namespace Diamond.Gameplay
{
    // Record only objects touched by a valid plan. Existing MoveRecords are append-only.
    internal sealed class GestureRecord
    {
        readonly Dictionary<CellData,(string color,int owner,int first)> paint =
            new Dictionary<CellData,(string,int,int)>();
        readonly Dictionary<Carpet,(int row,int col,int remaining,int steps,bool directed,int dr,int dc,MoveRecord[] trail)> pieces =
            new Dictionary<Carpet,(int,int,int,int,bool,int,int,MoveRecord[])>();

        public void Before(BoardState board,Carpet piece,int row,int col,MoveInfo info)
        {
            if(!pieces.ContainsKey(piece))
                pieces.Add(piece,(piece.row,piece.col,piece.length,piece.steps,piece.hasMoveDirection,
                    piece.lastDirectionRow,piece.lastDirectionCol,piece.history.ToArray()));
            var cell=board.cells[info.undo?piece.row*board.cols+piece.col:row*board.cols+col];
            if(!paint.ContainsKey(cell))paint.Add(cell,(cell.color,cell.owner,cell.firstOwner));
        }
        public bool Changed()
        {
            foreach(var kv in paint)
                if(kv.Key.color!=kv.Value.color || kv.Key.owner!=kv.Value.owner || kv.Key.firstOwner!=kv.Value.first)return true;
            foreach(var kv in pieces)
            {
                var p=kv.Key;
                var old=kv.Value;
                if(p.row!=old.row || p.col!=old.col || p.length!=old.remaining || p.steps!=old.steps || p.history.Count!=old.trail.Length)return true;
                for(int i=0;i<old.trail.Length;i++)
                {
                    var a=old.trail[i]; var b=p.history[i];
                    if(a!=b && (a.fromRow!=b.fromRow || a.fromCol!=b.fromCol || a.toRow!=b.toRow ||
                        a.toCol!=b.toCol || a.cost!=b.cost || a.previousColor!=b.previousColor ||
                        a.previousOwner!=b.previousOwner || a.previousFirstOwner!=b.previousFirstOwner ||
                        a.borrowedOwner!=b.borrowedOwner || a.borrowedColor!=b.borrowedColor))return true;
                }
            }
            return false;
        }
        public void Restore()
        {
            foreach(var kv in paint)
            {
                kv.Key.color=kv.Value.color; kv.Key.owner=kv.Value.owner; kv.Key.firstOwner=kv.Value.first;
            }
            foreach(var kv in pieces)
            {
                var p=kv.Key;
                var old=kv.Value;
                p.row=old.row; p.col=old.col; p.length=old.remaining; p.steps=old.steps;
                p.hasMoveDirection=old.directed; p.lastDirectionRow=old.dr; p.lastDirectionCol=old.dc;
                p.history.Clear();p.history.AddRange(old.trail);
            }
        }
    }
}
