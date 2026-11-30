using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>The manual secure rectangles (plan K2). STUB (red commit).</summary>
    internal sealed class ManualSecureRegions
    {
        public ManualSecureRegions(INativePrivacy native)
        {
        }

        public bool Add(IBugseeSecureRect? rect) => false;

        public bool Remove(IBugseeSecureRect? rect) => false;

        public IBugseeSecureRect[] GetAll() => new IBugseeSecureRect[0];

        public void RemoveAll()
        {
        }
    }
}
