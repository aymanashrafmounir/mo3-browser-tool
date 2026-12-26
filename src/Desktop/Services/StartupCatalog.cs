using System;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class StartupCatalog
    {
        public readonly List<Profile> Profiles;
        public readonly Organization Data;
        public readonly string Feedback = "";

        public StartupCatalog()
        {
            RestoreTransaction.Recover();
            Profiles=Profile.Load();
            Data=Organization.Load();
            RecycleStore.Recover(Data);
            try { BrowserChoice.Restore(); }
            catch (Exception error)
            {
                Feedback = error.Message + " Open Browser to repair or reselect.";
            }
        }
    }
}
