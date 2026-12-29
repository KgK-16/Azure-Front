using AzureFront.Sensors;

namespace AzureFront.Combat
{
    public sealed class WeaponControlSystem
    {
        readonly IDetectableTarget[] stack;
        public readonly WeaponGroup[] Groups = { new(false), new(true) };
        public int Selected { get; private set; }
        public WeaponGroup Active => Groups[Selected];
        internal IDetectableTarget Recent(int i) => stack[Count - 1 - i];
        public int Count { get; private set; }
        public IDetectableTarget Top => Count == 0 ? null : stack[Count - 1];

        public WeaponControlSystem(int capacity) => stack = new IDetectableTarget[capacity];
        public void Select(int index) => Selected = index;
        public void Toggle() => Active.IsFiringEnabled = !Active.IsFiringEnabled;
        public void Lock(IDetectableTarget target)
        {
            if (target == null || !target.IsAlive || !target.IsDetected) return;
            for (int i = 0; i < Count; i++)
                if (stack[i] == target) { Remove(i); break; }
            if (Count == stack.Length) Remove(0);
            stack[Count++] = target;
            Active.Assign(target);
        }

        void Remove(int index)
        {
            for (int i = index + 1; i < Count; i++) stack[i - 1] = stack[i];
            stack[--Count] = null;
        }

        public void Pop()
        {
            if (Count == 0) return;
            var old = Top;
            Remove(Count - 1);
            foreach (var group in Groups)
                if (group == Active || group.Target == old) group.Assign(Top);
        }

        public void Prune()
        {
            for (int i = Count - 1; i >= 0; i--)
                if (!stack[i].IsAlive) Remove(i);
            foreach (var group in Groups)
                if (group.Target != null && !group.Target.IsAlive) group.Assign(Top);
        }
    }
}
