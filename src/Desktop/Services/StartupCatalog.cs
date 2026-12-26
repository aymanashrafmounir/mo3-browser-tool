using System;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class StartupCatalog
    {
        public readonly List<Profile> Profiles = Profile.Load();
        public readonly Organization Data = Organization.Load();
        public readonly string Feedback = "";

        public StartupCatalog()
        {
            RecycleStore.Recover(Data);
            try { BrowserChoice.Restore(); }
            catch (Exception error)
            {
                Feedback = error.Message + " Open Browser to repair or reselect.";
            }
        }
    }
}
