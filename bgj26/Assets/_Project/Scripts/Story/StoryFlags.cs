using System;
using System.Collections.Generic;

namespace BGJ26.Story
{
    /// <summary>
    /// Plain string flags shared across chapters. No expression language on purpose:
    /// a choice shows when every requireFlag is set and no forbidFlag is set.
    /// </summary>
    public sealed class StoryFlags
    {
        private readonly HashSet<string> _set = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> All => _set;

        public bool Has(string flag) => !string.IsNullOrEmpty(flag) && _set.Contains(flag);

        public void Set(string flag)
        {
            if (!string.IsNullOrEmpty(flag)) _set.Add(flag);
        }

        public void SetAll(string[] flags)
        {
            if (flags == null) return;
            for (int i = 0; i < flags.Length; i++) Set(flags[i]);
        }

        public bool Passes(string[] require, string[] forbid)
        {
            if (require != null)
            {
                for (int i = 0; i < require.Length; i++)
                    if (!Has(require[i])) return false;
            }

            if (forbid != null)
            {
                for (int i = 0; i < forbid.Length; i++)
                    if (Has(forbid[i])) return false;
            }

            return true;
        }

        public void Clear() => _set.Clear();
    }
}
