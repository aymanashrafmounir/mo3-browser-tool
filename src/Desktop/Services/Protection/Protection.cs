using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Switcher
{
    public sealed class Protection
    {
        public static readonly string[] Choices={"No protection","PIN","Passkey","PIN OR Passkey","PIN AND Passkey"};
        public int Mode;
        public int Minutes=5;
        public string PinHash, RecoveryHash;
        public List<Passkey> Keys=new List<Passkey>();
        public int Failures;
        public long Retry;
        [ScriptIgnore]
        public bool HasPin { get { return Mode==1 || Mode==3 || Mode==4; } }
        [ScriptIgnore]
        public bool HasKey { get { return Mode>=2 && Mode<=4; } }

        public void Check()
        {
            if(Mode<0 || Mode>4 || Minutes<1 || Minutes>60 || Keys==null || Keys.Count>16 ||
                HasPin && String.IsNullOrWhiteSpace(PinHash) || HasKey && Keys.Count==0 ||
                Keys.Any(k=>k==null || k.Credential==null || k.PublicKey==null))
                throw new InvalidDataException("Invalid lock policy. Restore a trusted backup.");
        }
        public bool Accepts(bool pin,bool passkey)
        {
            switch(Mode)
            {
                case 0: return true;
                case 1: return pin;
                case 2: return passkey;
                case 3: return pin || passkey;
                case 4: return pin && passkey;
                default: return false;
            }
        }

        public void Failure()
        {
            Failures=Math.Min(20,Failures+1);
            Retry=DateTime.UtcNow.AddSeconds(Math.Min(900,1<<Math.Min(10,Failures-1))).Ticks;
        }
    }

    public sealed class AccessGate
    {
        internal Func<Protection,string,bool> Challenge;
        readonly Dictionary<Protection,DateTime> grants=new Dictionary<Protection,DateTime>();
        int epoch;
        public bool Granted(Protection rule)
        {
            DateTime until;
            lock(grants) return rule!=null && (rule.Mode==0 || (grants.TryGetValue(rule,out until) && until>DateTime.UtcNow));
        }
        public bool Allow(Protection rule,string purpose,bool fresh=false)
        {
            if(rule==null) return false;
            rule.Check();
            if(rule.Mode==0 || (!fresh && Granted(rule))) return true;
            int stamp;
            lock(grants) stamp=epoch;
            if(Challenge==null || !Challenge(rule,purpose)) return false;
            lock(grants)
            {
                if(stamp!=epoch) return false;
                grants[rule]=DateTime.UtcNow.AddMinutes(rule.Minutes);
                return true;
            }
        }
        public void Lock(Protection rule) { lock(grants) { epoch++; grants.Remove(rule); } }
        public void LockAll() { lock(grants) { epoch++; grants.Clear(); } }
    }
}
