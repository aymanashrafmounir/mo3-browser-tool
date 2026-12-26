using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.IO;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow
    {
        void BindProtection()
        {
            sessions.Access.Challenge=Challenge;
            SystemEvents.SessionSwitch+=SessionChanged;
            Closed+=(s,e)=>SystemEvents.SessionSwitch-=SessionChanged;
        }
        void SessionChanged(object sender,SessionSwitchEventArgs e)
        {
            if(e.Reason==SessionSwitchReason.SessionLock)
            {
                sessions.Access.LockAll();
                Dispatcher.InvokeAsync(()=>{ HidePane(null,null); Refresh(true); });
            }
        }
        internal bool AllowEditor(Profile p) { return Allow(p); }
        bool Allow(Profile p,bool fresh=false)
        {
            return p==null || sessions.Access.Allow(Data.For(p).Guard,p.Name,fresh);
        }
        void Protect(Profile p)
        {
            if(!Allow(p,true)) return;
            var info=Data.For(p);
            var rule=info.Guard;
            var w=new ToolWindow(this,"Security · "+p.Name);
            var modes=w.Field("Unlock with",new ComboBox {ItemsSource=Protection.Choices,SelectedIndex=rule.Mode});
            w.Body.Children.Add(ToolWindow.Label("OR accepts either method. AND requires both. This controls access in Tymra only. Browser files remain accessible outside Tymra."));
            var pin=Secret(w,"New PIN · 6–64 digits, leave empty to keep");
            var confirm=Secret(w,"Confirm new PIN");
            var time=w.Input("Relock after minutes · 1–60",rule.Minutes.ToString(),2);
            var keys=rule.Keys.ToList();
            var list=w.Field("Registered passkeys",new ListBox {Height=72,ItemsSource=keys});
            var label=w.Input("Authenticator label","My device",64);
            var recovery=w.Toggle("Generate a new single-use PIN recovery code",false);
            var enroll=w.Command("Add passkey",async ()=>{
                if(keys.Count>=16 || label.Text.Trim().Length==0) { w.Status.Text="Choose a label. Limit 16 keys."; return; }
                string title=label.Text.Trim();
                var handle=new WindowInteropHelper(w).Handle;
                await w.Work(token=>{
                    var key=WindowsPasskey.Register(handle,title);
                    if(!WindowsPasskey.Verify(handle,new[]{key})) throw new IOException("Registration not verified.");
                    token.ThrowIfCancellationRequested();
                    keys.Add(key);
                    return "Passkey verified. Save to keep it.";
                },()=>list.Items.Refresh());
            });
            enroll.IsEnabled=WindowsPasskey.Available;
            if(!enroll.IsEnabled) w.Status.Text="WebAuthn is unavailable on this Windows device.";
            else w.Loaded+=async (sender,args)=>{
                try
                {
                    bool platform=await Task.Run(()=>WindowsPasskey.HasPlatformKey());
                    if(w.Status.Text.Length==0) w.Status.Text=platform?"Windows Hello is available.":"Windows Hello unavailable. A compatible security key may work.";
                }
                catch(Exception) { w.Status.Text="Could not detect Windows Hello. Check the authenticator before enrolling."; }
            };
            w.Command("Remove key",()=>{
                if(list.SelectedIndex>=0 && w.Confirm("Remove this key from Tymra?"))
                {
                    keys.RemoveAt(list.SelectedIndex);
                    list.Items.Refresh();
                }
            });
            w.Command("Save",async ()=>{
                int minutes;
                if(!int.TryParse(time.Text,out minutes) || minutes<1 || minutes>60)
                { w.Status.Text="Choose 1–60 minutes."; return; }
                var next=new Protection {Mode=modes.SelectedIndex,Minutes=minutes};
                if(next.HasKey) next.Keys=keys;
                string digits=pin();
                if(next.HasPin && (digits!="" || !rule.HasPin))
                {
                    if(!ValidPin(digits) || digits!=confirm()) { w.Status.Text="Enter matching PINs of 6–64 digits."; return; }
                }
                if(next.HasKey && keys.Count==0) { w.Status.Text="Register a passkey first."; return; }
                if((next.Mode==2 || next.Mode==4) && keys.Count==1 &&
                    !w.Confirm("Only one passkey. Losing access to it can lock you out permanently. Continue?")) return;
                var code=next.HasPin && recovery.IsChecked==true ? Convert.ToBase64String(Sodium.Random(24)) : null;
                if(next.HasPin && code==null && rule.RecoveryHash==null &&
                    !w.Confirm("No PIN recovery code. You may lose access if you forget your PIN. Continue?")) return;
                if(next.Mode==0 && rule.Mode!=0 && !w.Confirm("Remove all protection from this profile?")) return;
                bool success=false;
                await w.Work(token=>{
                    if(next.HasPin)
                    {
                        next.PinHash=digits==""?rule.PinHash:Sodium.Hash(digits);
                        next.RecoveryHash=code==null?rule.RecoveryHash:Sodium.Hash(code);
                    }
                    next.Check();
                    token.ThrowIfCancellationRequested();
                    return "Protection verified.";
                },()=>success=true);
                if(!success || !sessions.Access.Granted(rule)) {w.Status.Text="Unlock again before saving.";return;}
                try
                {
                    info.Guard=next;
                    sessions.Save();
                    sessions.Access.Lock(rule);
                    w.Finish();
                    if(code!=null)
                        Dialog("Store this PIN recovery code safely",new TextBox { Text=code,IsReadOnly=true },"OK");
                }
                catch(Exception error) {info.Guard=rule; w.Status.Text=error.Message;}
            },true);
            w.ShowDialog();
        }

        static bool ValidPin(string value)
        {
            return value.Length>=6 && value.Length<=64 && value.All(c=>c>='0' && c<='9');
        }
        internal static Func<string> Secret(ToolWindow w,string title)
        {
            var box=w.Field(title,new PasswordBox {MaxLength=256,Padding=new Thickness(8),MinHeight=32});
            box.SetResourceReference(BackgroundProperty,"Base");
            box.SetResourceReference(ForegroundProperty,"Ink");
            var plain=new TextBox {Visibility=Visibility.Collapsed,MaxLength=256};
            System.Windows.Automation.AutomationProperties.SetName(plain,title);
            w.Body.Children.Add(plain);
            var toggle=w.Toggle("Show "+title.Split('·')[0],false);
            toggle.Click+=(s,e)=>{
                bool show=toggle.IsChecked==true;
                if(show) {plain.Text=box.Password;box.Clear();}
                else {box.Password=plain.Text;plain.Clear();}
                box.Visibility=show?Visibility.Collapsed:Visibility.Visible;
                plain.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            };
            return ()=>toggle.IsChecked==true?plain.Text:box.Password;
        }
        bool Challenge(Protection rule,string purpose)
        {
            var w=new ToolWindow(this,"Unlock · "+purpose,480);
            w.Height=Math.Min(480,w.Height);
            w.Body.Children.Add(ToolWindow.Label(Protection.Choices[rule.Mode]));
            Func<string> pin=rule.HasPin?Secret(w,"Tymra PIN"):()=>"";
            bool verified=false;
            Func<bool,bool> finish=ok=>{
                if(!ok)
                {
                    rule.Failure();
                    sessions.Save();
                    w.Status.Text="Verification failed. Retry later.";
                    return false;
                }
                rule.Failures=0;
                rule.Retry=0;
                sessions.Save();
                w.Finish();
                return true;
            };
            Action<bool,bool> attempt=async (useKey,reset)=>{
                if(rule.Retry>DateTime.UtcNow.Ticks)
                { w.Status.Text="Try after "+new DateTime(rule.Retry,DateTimeKind.Utc).ToLocalTime().ToLongTimeString();return; }
                var handle=new WindowInteropHelper(w).Handle;
                string digits=pin();
                bool completed=false;
                try
                {
                    await w.Work(token=>{
                        bool correct=rule.HasPin && Sodium.Verify(reset?rule.RecoveryHash:rule.PinHash,digits);
                        bool key=useKey && WindowsPasskey.Verify(handle,rule.Keys.ToArray());
                        verified=reset?correct && (rule.Mode!=4 || key):rule.Accepts(correct,key);
                        token.ThrowIfCancellationRequested();
                        return "";
                    },()=>completed=true);
                    if(!completed) return;
                    if(reset && verified)
                    {
                        var change=new ToolWindow(w,"Recover PIN",460);
                        var first=Secret(change,"Choose PIN");
                        var second=Secret(change,"Confirm PIN");
                        change.Command("Reset PIN",()=>{
                            if(!ValidPin(first()) || first()!=second()) throw new IOException("Enter matching PINs of 6–64 digits.");
                            rule.PinHash=Sodium.Hash(first());
                            rule.RecoveryHash=null;
                            change.Finish();
                        });
                        change.ShowDialog();
                        if(!change.Accepted) return;
                    }
                    finish(verified);
                }
                catch(Exception error) {w.Status.Text=error.Message;}
            };
            if(rule.HasPin && rule.Mode!=4) w.Command("Unlock with PIN",()=>attempt(false,false),true);
            if(rule.HasKey) w.Command(rule.Mode==4?"Verify PIN and passkey":"Use passkey",()=>attempt(true,false),true);
            if(rule.HasPin && rule.RecoveryHash!=null)
            {
                w.Body.Children.Add(ToolWindow.Label("Forgot your PIN? Enter your single-use recovery code instead. AND still requires your passkey."));
                w.Command("Recover PIN",()=>attempt(rule.Mode==4,true));
            }
            w.ShowDialog();
            return w.Accepted;
        }
    }
}
