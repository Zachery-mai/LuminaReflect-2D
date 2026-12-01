// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;

namespace Lumina.GameplayLogic
{
    /// <summary>一次完整手势产生一个姿态命令，离场时移除指向该元件的记录。</summary>
    public readonly struct OpticTransformCommand
    {
        public readonly InteractableOptic Optic;
        public readonly int OpticId;
        public readonly OpticPose Before, After;
        public OpticTransformCommand(InteractableOptic optic, OpticPose before, OpticPose after)
        { Optic = optic; OpticId = optic.OpticId; Before = before; After = after; }
        internal void Undo() => Optic.Restore(Before);
        internal void Redo() => Optic.Restore(After);
    }

    /// <summary>游标之前为撤销栈，之后为重做栈；新操作截去旧分支。</summary>
    public sealed class CommandHistory
    {
        private readonly List<OpticTransformCommand> commands = new List<OpticTransformCommand>();
        public int MoveCount { get; private set; }
        public bool CanUndo => MoveCount > 0;
        public bool CanRedo => MoveCount < commands.Count;
        public event Action<int> Changed;
        public event Action<OpticTransformCommand> CommandApplied;

        public void Record(InteractableOptic optic, OpticPose before)
        {
            if (!optic || before.Near(optic.Pose)) return;
            commands.RemoveRange(MoveCount,commands.Count - MoveCount);
            var command = new OpticTransformCommand(optic,before,optic.Pose);
            commands.Add(command);
            MoveCount++;
            CommandApplied?.Invoke(command);
            Changed?.Invoke(MoveCount);
        }
        public bool Undo()
        {
            if (!CanUndo) return false;
            var command = commands[--MoveCount];
            command.Undo();
            CommandApplied?.Invoke(command);
            Changed?.Invoke(MoveCount);
            return true;
        }
        public bool Redo()
        {
            if (!CanRedo) return false;
            var command = commands[MoveCount++];
            command.Redo();
            CommandApplied?.Invoke(command);
            Changed?.Invoke(MoveCount);
            return true;
        }
        public void Clear()
        {
            bool changed = commands.Count > 0;
            commands.Clear();
            MoveCount = 0;
            if (changed) Changed?.Invoke(0);
        }
        internal void Forget(InteractableOptic optic)
        {
            int oldCount = commands.Count;
            for (int i = commands.Count - 1; i >= 0; i--)
                if (commands[i].Optic == optic)
                {
                    commands.RemoveAt(i);
                    if (i < MoveCount) MoveCount--;
                }
            if (oldCount != commands.Count) Changed?.Invoke(MoveCount);
        }
    }
}
