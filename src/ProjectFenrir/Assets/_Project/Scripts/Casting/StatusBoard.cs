using System;
using System.Collections.Generic;

namespace Fenrir.Casting
{
    /// <summary>
    /// The lasting states on one body: stacks that build by use, run out together when left alone,
    /// and are spent by a finisher. Two states side by side do not react with each other yet; a
    /// reaction would be decided here, from the kinds present when a stack is added.
    /// </summary>
    public sealed class StatusBoard
    {
        private sealed class Entry
        {
            public StatusDefinition Definition;
            public int   Stacks;
            public float Left;       // seconds until it is gone
            public float NextTick;   // seconds until it next hurts
        }

        private readonly List<Entry> _entries = new();

        public bool Any => _entries.Count > 0;

        public int Stacks(StatusKind kind) => Find(kind)?.Stacks ?? 0;

        public float SecondsLeft(StatusKind kind) => Find(kind)?.Left ?? 0f;

        /// <summary>Adds stacks up to the state's limit and restarts its clock. Returns the stacks now held.</summary>
        public int Add(StatusDefinition definition, int stacks)
        {
            if (definition == null || stacks <= 0) return 0;
            Entry entry = Find(definition.Kind);
            if (entry == null)
            {
                entry = new Entry { Definition = definition, NextTick = definition.TickSeconds };
                _entries.Add(entry);
            }
            entry.Stacks = Math.Min(definition.MaxStacks, entry.Stacks + stacks);
            entry.Left   = definition.Seconds;
            return entry.Stacks;
        }

        /// <summary>Takes every stack of a state. Returns how many there were.</summary>
        public int Spend(StatusKind kind)
        {
            Entry entry = Find(kind);
            if (entry == null) return 0;
            _entries.Remove(entry);
            return entry.Stacks;
        }

        /// <summary>Takes up to this many stacks of a state, leaving the rest and their clock. Returns how many were taken.</summary>
        public int Take(StatusKind kind, int stacks)
        {
            Entry entry = Find(kind);
            if (entry == null || stacks <= 0) return 0;
            int taken = Math.Min(stacks, entry.Stacks);
            entry.Stacks -= taken;
            if (entry.Stacks == 0) _entries.Remove(entry);
            return taken;
        }

        public void Clear() => _entries.Clear();

        /// <summary>Seconds until a state next hurts or runs out; infinity when there is none.</summary>
        public float NextChangeIn
        {
            get
            {
                float next = float.PositiveInfinity;
                foreach (Entry entry in _entries)
                {
                    next = Math.Min(next, entry.Left);
                    if (entry.Definition.TickSeconds > 0f && entry.Definition.Damage > 0f) next = Math.Min(next, entry.NextTick);
                }
                return next;
            }
        }

        /// <summary>
        /// Moves time on. <paramref name="hurt"/> is called for each state that hurts in this step
        /// with its damage in units of the caster's base damage; <paramref name="gone"/> for each
        /// state that ran out.
        /// </summary>
        public void Tick(float dt, Action<StatusKind, float> hurt, Action<StatusKind> gone)
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                Entry entry = _entries[i];
                StatusDefinition definition = entry.Definition;
                if (definition.TickSeconds > 0f && definition.Damage > 0f)
                {
                    entry.NextTick -= dt;
                    while (entry.NextTick <= Epsilon && _entries.Contains(entry))
                    {
                        entry.NextTick += definition.TickSeconds;
                        hurt?.Invoke(definition.Kind, definition.Damage * entry.Stacks);
                    }
                }
                entry.Left -= dt;
                if (entry.Left <= Epsilon && _entries.Remove(entry)) gone?.Invoke(definition.Kind);
            }
        }

        /// <summary>The sum over every state of one of its per-stack numbers, times its stacks.</summary>
        public float Sum(Func<StatusDefinition, float> perStack)
        {
            float sum = 0f;
            foreach (Entry entry in _entries) sum += perStack(entry.Definition) * entry.Stacks;
            return sum;
        }

        /// <summary>The kinds present, for a finisher to spend.</summary>
        public void Kinds(List<StatusDefinition> into)
        {
            into.Clear();
            foreach (Entry entry in _entries) into.Add(entry.Definition);
        }

        private const float Epsilon = 1e-5f;

        private Entry Find(StatusKind kind)
        {
            foreach (Entry entry in _entries)
                if (entry.Definition.Kind == kind) return entry;
            return null;
        }
    }
}
