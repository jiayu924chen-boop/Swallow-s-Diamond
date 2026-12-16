using System;
using System.Collections.Generic;
using System.Linq;

namespace Diamond.Gameplay
{
    // Deterministic gameplay rules. No MonoBehaviour, scene, timing, audio or rendering calls.
    internal sealed class CarpetMoveResolver
    {
        private readonly BoardState state;
        public CarpetMoveResolver(BoardState state) { this.state = state ?? throw new ArgumentNullException(nameof(state)); }

        // Paint bottom to top. The top piece is also the first one selected by input.
        internal static int CompareBottomToTop(Carpet left, Carpet right)
        {
            int priority = (left.length > 0).CompareTo(right.length > 0);
            return priority != 0 ? priority : right.id.CompareTo(left.id);
        }

        internal void PaintStarts()
        {
            List<Carpet> pieces = state.carpets.FindAll(c => c.alive);
            pieces.Sort(CompareBottomToTop);
            foreach (Carpet carpet in pieces)
            {
                CellData cell = GetCell(carpet.row, carpet.col);
                if (cell == null) continue;
                if (cell.firstOwner < 0) cell.firstOwner = carpet.id;
                cell.color = carpet.color;
                cell.owner = carpet.id;
            }
        }

        public GroupMovePlan PlanGroupMove(Carpet carpet, int deltaRow, int deltaCol)
        {
            if (Math.Abs((long)deltaRow) + Math.Abs((long)deltaCol) != 1)
                return new GroupMovePlan { message = "只能移动到上下左右相邻格。" };
            List<Carpet> members = GetMoveGroup(carpet);
            HashSet<int> movingIds = new HashSet<int>(members.Select(c => c.id));
            List<MovePlan> plans = members.Select(c => new MovePlan { carpet = c, row = c.row + deltaRow, col = c.col + deltaCol }).ToList();
            HashSet<int> blockedIds = new HashSet<int>();
            string firstMessage = "";
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (MovePlan plan in plans)
                {
                    if (blockedIds.Contains(plan.carpet.id)) continue;
                    MoveInfo info = CanMoveCarpetTo(plan.carpet, plan.row, plan.col, movingIds, blockedIds);
                    if (!info.ok)
                    {
                        blockedIds.Add(plan.carpet.id);
                        if (string.IsNullOrEmpty(firstMessage)) firstMessage = info.message;
                        changed = true;
                    }
                    else plan.moveInfo = info;
                }
            }
            return new GroupMovePlan
            {
                movable = plans.Where(p => !blockedIds.Contains(p.carpet.id) && p.moveInfo != null)
                    .OrderByDescending(p => p.carpet.row * deltaRow + p.carpet.col * deltaCol).ToList(),
                blockedCount = blockedIds.Count,
                message = firstMessage
            };
        }

        public bool IsVictory()
        {
            int count = 0;
            foreach (Carpet carpet in state.carpets)
            {
                if (!carpet.alive) continue;
                if (carpet.length > 0 || !IsAtAnySameColorTarget(carpet)) return false;
                count++;
            }
            return count > 0 && OccupiesDistinctTargetCells(state.carpets);
        }

        public MoveExecution ApplyMove(Carpet carpet, int row, int col, MoveInfo info)
        {
            MoveExecution result = new MoveExecution { fromRow = carpet.row, fromCol = carpet.col, toRow = row, toCol = col, undo = info.undo };
            if (info.undo)
            {
                MoveRecord last = carpet.history[carpet.history.Count - 1];
                CellData current = GetCell(carpet.row, carpet.col);
                result.toRow = last.fromRow;
                result.toCol = last.fromCol;
                if (last.cost > 0 && current != null)
                {
                    result.cancelPathReveal = true;
                    if (current.owner == carpet.id)
                    {
                        current.color = last.previousColor ?? "";
                        current.owner = last.previousOwner;
                        current.firstOwner = last.previousFirstOwner;
                    }
                    else result.ownershipConflict = true;
                }
                SetDirection(carpet, last.fromRow - carpet.row, last.fromCol - carpet.col);
                carpet.row = last.fromRow;
                carpet.col = last.fromCol;
                carpet.length += info.cost;
                carpet.steps = Math.Max(0, carpet.steps - info.cost);
                carpet.history.RemoveAt(carpet.history.Count - 1);
                return result;
            }
            CellData target = GetCell(row, col);
            result.enteredEmptyCell = target != null && string.IsNullOrEmpty(target.color);
            carpet.history.Add(new MoveRecord
            {
                fromRow = carpet.row, fromCol = carpet.col, toRow = row, toCol = col,
                previousColor = target.color, previousOwner = target.owner, previousFirstOwner = target.firstOwner,
                borrowedColor = info.cost == 0 ? target.color : "",
                borrowedOwner = info.cost == 0 ? GetDependencyOwner(target) : -1,
                carpetId = carpet.id, cost = info.cost
            });
            if (info.cost > 0)
            {
                target.color = carpet.color;
                target.owner = carpet.id;
                if (target.firstOwner < 0) target.firstOwner = carpet.id;
                result.revealPath = true;
            }
            SetDirection(carpet, row - carpet.row, col - carpet.col);
            carpet.row = row;
            carpet.col = col;
            carpet.length -= info.cost;
            carpet.steps += info.cost;
            return result;
        }

        private static void SetDirection(Carpet carpet, int rowDelta, int colDelta)
        {
            if (rowDelta == 0 && colDelta == 0) return;
            carpet.hasMoveDirection = true;
            carpet.lastDirectionRow = Math.Sign(rowDelta);
            carpet.lastDirectionCol = Math.Sign(colDelta);
        }
        internal MoveInfo CanMoveCarpetTo(Carpet carpet, int row, int col, HashSet<int> movingIds, HashSet<int> blockedIds)
        {
            if (row < 0 || col < 0 || row >= state.rows || col >= state.cols)
            {
                return MoveInfo.Blocked("目标格超出棋盘。");
            }
            if (Math.Abs(row - carpet.row) + Math.Abs(col - carpet.col) != 1)
            {
                return MoveInfo.Blocked("");
            }

            bool hasPassableSameColorEnd = false;
            foreach (Carpet occupant in state.carpets)
            {
                if (!occupant.alive || occupant.id == carpet.id || occupant.row != row || occupant.col != col) continue;
                if (movingIds.Contains(occupant.id) && !blockedIds.Contains(occupant.id)) continue;
                if (!IsPassableSameColorEnd(occupant, carpet))
                    return MoveInfo.Blocked(occupant.color == carpet.color ? "同色钻石尚未走完，无法穿过。" : "目标格已有异色钻石。");
                hasPassableSameColorEnd = true;
            }

            MoveRecord lastMove = carpet.history.Count > 0 ? carpet.history[carpet.history.Count - 1] : null;
            bool isUndo = lastMove != null && lastMove.fromRow == row && lastMove.fromCol == col;
            if (isUndo)
            {
                Carpet dependency = FindBorrowDependency(carpet, carpet.row, carpet.col);
                if (dependency != null)
                {
                    return MoveInfo.Blocked("地毯 #" + dependency.id + " 正在借道该格，需先让它撤回。");
                }
                return MoveInfo.Ok(true, lastMove.cost);
            }

            CellData target = GetCell(row, col);
            if (IsDifferentColorCell(target, carpet))
            {
                return MoveInfo.Blocked("异色地块无法覆盖。");
            }
            if (target.color == carpet.color && target.owner == carpet.id && !hasPassableSameColorEnd)
            {
                return MoveInfo.Blocked("只能沿最近一步撤回。");
            }
            if (carpet.length <= 0)
            {
                return MoveInfo.Blocked("");
            }

            bool freePass = hasPassableSameColorEnd || IsPassColorCell(target, carpet) || (target.color == carpet.color && target.owner != carpet.id);
            return MoveInfo.Ok(false, freePass ? 0 : 1);
        }

        internal List<Carpet> GetMoveGroup(Carpet carpet)
        {
            if (string.IsNullOrEmpty(carpet.groupId))
            {
                return new List<Carpet> { carpet };
            }
            return state.carpets.Where(c => c.alive && c.groupId == carpet.groupId).ToList();
        }

        internal bool IsBorrowMoveFromOwner(MoveRecord move, int row, int col, int ownerId)
        {
            if (move == null || move.cost != 0 || move.toRow != row || move.toCol != col)
            {
                return false;
            }
            string color = string.IsNullOrEmpty(move.borrowedColor) ? move.previousColor : move.borrowedColor;
            int owner = move.borrowedOwner >= 0 ? move.borrowedOwner : move.previousOwner;
            if (string.IsNullOrEmpty(color) || owner == move.carpetId)
            {
                return false;
            }
            return ownerId < 0 || owner == ownerId;
        }

        internal Carpet FindBorrowDependency(Carpet ownerCarpet, int row, int col)
        {
            if (ownerCarpet == null)
            {
                return null;
            }
            return state.carpets.FirstOrDefault(c =>
            c.alive &&
            c.id != ownerCarpet.id &&
            c.history.Any(move => IsBorrowMoveFromOwner(move, row, col, ownerCarpet.id)));
        }

        internal static int GetDependencyOwner(CellData cell)
        {
            if (cell == null)
            {
                return -1;
            }
            return cell.firstOwner >= 0 ? cell.firstOwner : cell.owner;
        }

        internal bool IsPassableSameColorEnd(Carpet occupant, Carpet carpet)
        {
            return occupant != null && occupant.color == carpet.color && occupant.length <= 0;
        }

        internal bool IsPassColorCell(CellData cell, Carpet carpet)
        {
            return cell != null &&
            !string.IsNullOrEmpty(cell.color) &&
            !string.IsNullOrEmpty(carpet.passColor) &&
            cell.color == carpet.passColor &&
            cell.color != carpet.color;
        }

        internal bool IsDifferentColorCell(CellData cell, Carpet carpet)
        {
            return cell != null &&
            !string.IsNullOrEmpty(cell.color) &&
            cell.color != carpet.color &&
            !IsPassColorCell(cell, carpet);
        }

        internal bool IsAtAnySameColorTarget(Carpet carpet)
        {
            return carpet != null &&
            state.carpets.Any(target =>
            target.alive &&
            target.color == carpet.color &&
            carpet.row == target.targetRow &&
            carpet.col == target.targetCol);
        }

        internal static bool OccupiesDistinctTargetCells(IEnumerable<Carpet> carpets)
        {
            var occupiedTargets = new HashSet<(int row, int col)>();
            foreach (Carpet carpet in carpets)
            {
                if (!carpet.alive) continue;
                if (!occupiedTargets.Add((carpet.row, carpet.col)))
                {
                    return false;
                }
            }
            return true;
        }

        internal CellData GetCell(int row, int col)
        {
            if (row < 0 || col < 0 || row >= state.rows || col >= state.cols)
            {
                return null;
            }
            return state.cells[row * state.cols + col];
        }

        internal Carpet CarpetAt(int row, int col, int exceptId)
        {
            Carpet top = null;
            foreach (Carpet candidate in state.carpets)
            {
                if (!candidate.alive || candidate.id == exceptId || candidate.row != row || candidate.col != col) continue;
                if (top == null || CompareBottomToTop(candidate, top) > 0) top = candidate;
            }
            return top;
        }
    }

    internal sealed class GroupMovePlan
    {
        public List<MovePlan> movable = new List<MovePlan>();
        public int blockedCount;
        public string message = "";
    }

    // Presentation subscribes to these move facts; rules never request an animation or sound.
    internal sealed class MoveExecution
    {
        public int fromRow, fromCol, toRow, toCol;
        public bool undo, cancelPathReveal, ownershipConflict, enteredEmptyCell, revealPath;
    }
}
