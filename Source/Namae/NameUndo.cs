using System.Collections.Generic;
using System.Linq;
using Verse;

namespace Namae
{
    public sealed class NameUndoEntry : IExposable
    {
        public Pawn Pawn;
        public Name Before;
        public Name After;
        public void ExposeData()
        {
            Scribe_References.Look(ref Pawn, "pawn");
            Scribe_Deep.Look(ref Before, "before");
            Scribe_Deep.Look(ref After, "after");
        }
        internal static Name Copy(Name name) => name is NameTriple t
            ? (Name)new NameTriple(t.First, t.NickSet ? t.Nick : null, t.Last)
            : new NameSingle(((NameSingle)name).Name, name.Numerical);
        internal static bool Matches(Name a, Name b)
        {
            if (a is NameTriple x && b is NameTriple y)
                return x.First == y.First && x.Last == y.Last && x.Nick == y.Nick && x.NickSet == y.NickSet;
            return a is NameSingle s && b is NameSingle t && s.Name == t.Name && s.Numerical == t.Numerical;
        }
    }

    public sealed class NameUndo : GameComponent
    {
        private List<NameUndoEntry> entries = new List<NameUndoEntry>();
        public NameUndo(Game game) { }
        internal bool Available => entries.Count > 0;
        internal void Record(List<NameUndoEntry> batch)
        {
            if (batch.Count > 0) entries = batch;
        }
        internal int Undo(out int skipped)
        {
            int restored = 0; skipped = 0;
            foreach (NameUndoEntry entry in entries)
            {
                if (entry.Pawn == null || entry.Pawn.Destroyed || entry.Before == null
                    || NameProtection.IsProtected(entry.Pawn) || !NameUndoEntry.Matches(entry.Pawn.Name, entry.After))
                {
                    skipped++;
                    continue;
                }
                entry.Pawn.Name = NameUndoEntry.Copy(entry.Before);
                restored++;
            }
            entries.Clear();
            return restored;
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref entries, "namaeLastNameChanges", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                entries = entries?.Where(e => e != null).ToList() ?? new List<NameUndoEntry>();
        }
    }
}
