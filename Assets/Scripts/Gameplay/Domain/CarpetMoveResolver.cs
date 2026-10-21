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

        public GroupMovePlan PlanGroupMove(Carpet carpet, int deltaRow, int deltaCol)
        {
            List<Carpet> members = GetMoveGroup(carpet);
            HashSet<int> movingIds = new HashSet<int>(members.Select(c => c.id));
            List<MovePlan> plans = members.Select(c => new MovePlan { carpet = c, row = c.row + deltaRow, col = c.col + deltaCol }).ToList();
            HashSet<int> blockedIds = new HashSet<int>();
            List<string> messages = new List<string>();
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
                        if (!string.IsNullOrEmpty(info.message)) messages.Add(info.message);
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
                message = messages.Count > 0 ? messages[0] : ""
            };
        }

        public bool IsVictory()
        {
            List<Carpet> playable = state.carpets.Where(c => c.alive).ToList();
            return playable.Count > 0 && playable.All(c => c.length <= 0 && IsAtAnySameColorTarget(c)) && OccupiesDistinctTargetCells(playable);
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
            if (row == carpet.row && col == carpet.col)
            {
                return MoveInfo.Blocked("");
            }

            Carpet occupant = CarpetAt(row, col, carpet.id);
            bool occupantWillMove = occupant != null && movingIds.Contains(occupant.id) && !blockedIds.Contains(occupant.id);
            bool hasPassableSameColorEnd = !occupantWillMove && IsPassableSameColorEnd(occupant, carpet);
            if (occupant != null && !occupantWillMove && !hasPassableSameColorEnd)
            {
                return MoveInfo.Blocked(occupant.color == carpet.color ? "同色地毯尚未铺完，无法穿过。" : "目标格已有异色地毯。");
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
            HashSet<string> occupiedTargets = new HashSet<string>();
            foreach (Carpet carpet in carpets)
            {
                string key = carpet.color + "|" + carpet.row + "|" + carpet.col;
                if (!occupiedTargets.Add(key))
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
            return state.carpets
                .Where(c => c.alive && c.id != exceptId && c.row == row && c.col == col)
                .OrderBy(OverlapSelectionOrder)
                .ThenBy(c => c.id)
                .FirstOrDefault();
        }

        internal static int OverlapSelectionOrder(Carpet carpet)
        {
            return carpet != null && carpet.length > 0 ? 0 : 1;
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
