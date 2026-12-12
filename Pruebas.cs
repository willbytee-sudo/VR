using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Security.Principal;
partial class Ventanas {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct WndClass{
        public uint style;
        public WndProcDelegate callback;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance,hIcon,hCursor,hbrBackground;
        public string menu, name;
    }
    delegate IntPtr WndProcDelegate(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern ushort RegisterClass(ref WndClass c);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex,string name,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr m, IntPtr instance, IntPtr param);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport(U)] static extern bool DestroyWindow(IntPtr h);
    static void Check(string test, bool pass){
        Console.WriteLine((pass?"OK ":"FAIL ")+test);
        if(!pass)throw new Exception(test);
    }
    static void Pump(int ms){
        var s=System.Diagnostics.Stopwatch.StartNew();
        do{Application.DoEvents();System.Threading.Thread.Sleep(8);}while(s.ElapsedMilliseconds<ms);
    }
    static IntPtr NewWindow(IntPtr mod){
        return CreateWindowEx(0x08000000,"Chrome_WidgetWin_1","Prueba local",0x10CF0000,-31000,-31000,200,160,IntPtr.Zero,IntPtr.Zero,mod,IntPtr.Zero);
    }
    bool testAnswer;
    static bool testDelay, testDeny;
    internal static void Verify(){
        using(var who=WindowsIdentity.GetCurrent()){
            Console.WriteLine("Elevated={0}; Guest={1}; pointer={2} bits",
                new WindowsPrincipal(who).IsInRole(WindowsBuiltInRole.Administrator),
                who.IsGuest,IntPtr.Size*8);
        }
        Check("chrome",MatchesBrowser("chrome","Chrome_WidgetWin_1"));
        Check("edge",MatchesBrowser("msedge","Chrome_WidgetWin_1"));
        Check("firefox",MatchesBrowser("firefox","MozillaWindowClass"));
        Check("exclude",!MatchesBrowser("msedgewebview2","Chrome_WidgetWin_1") && !MatchesBrowser("unknown","MozillaWindowClass"));
        Application.EnableVisualStyles();
        WndClass wc=new WndClass{name="Chrome_WidgetWin_1",callback=DefWindowProc,hInstance=Marshal.GetHINSTANCE(typeof(Ventanas).Module)};
        Check("class", RegisterClass(ref wc)!=0);
        IntPtr a=NewWindow(wc.hInstance),b=NewWindow(wc.hInstance);
        // Evitar heredar el estado de visibilidad del lanzador en la primera ventana de prueba.
        ShowWindowAsync(a,4);ShowWindowAsync(b,4);Pump(120);
        Check("created",IsWindowVisible(a)&&IsWindowVisible(b));
        // Reservar dos combinaciones en la propia prueba para simular conflictos.
        Check("reserve J",RegisterHotKey(a,91,HotkeyModifiers,'J'));
        Check("reserve K",RegisterHotKey(a,92,HotkeyModifiers,'K'));
        using(var limited=new Ventanas()){
            limited.StartTray();
            Check("reports busy keys",limited.ids.Count==6 && limited.Diagnostics().Contains("Alt + J") && limited.Diagnostics().Contains("Alt + K"));
            limited.PopulateChoices();
            Check("manual menu",limited.manual.DropDownItems.Count==2);
            limited.manual.DropDownItems[0].PerformClick();Pump(400);
            Check("manual hides exactly one",IsWindowVisible(a)!=IsWindowVisible(b));
            limited.commands[1].PerformClick();Pump(450);
            Check("manual restores without hotkey",IsWindowVisible(a)&&IsWindowVisible(b)&&limited.hidden.Count==0);
            limited.ClearChoices();
            foreach(int id in limited.ids)UnregisterHotKey(limited.Handle,id);
        }
        UnregisterHotKey(a,91);UnregisterHotKey(a,92);
        using(var app=new Ventanas()){
            app.StartTray();
            Pump(100);
            Check("registered", app.ids.Count==8);
            Check("Alt only, no repeat",HotkeyModifiers==0x4001);
            Check("key map",KeysList=="JKILUOYG");
            Check("global off at start",!app.globalMode.Checked);
            for(int i=0;i<KeysList.Length;i++)
                Check("tray "+Shortcut(i),app.commands[i].ShortcutKeyDisplayString==Shortcut(i));
            int pid;
            Check("filter",Browser(a,out pid) && !Browser(app.Handle,out pid));
            testDeny=true;app.HideOne(a);
            Check("denied hide keeps visible",app.hidden.Count==0 && IsWindowVisible(a));
            testDeny=false;app.HideOne(a);Pump(400);
            testDeny=true;app.ActionFor(1);Pump(100);
            Check("denied restore retains window",app.hidden.Count==1 && !IsWindowVisible(a));
            testDeny=false;testDelay=true;app.ActionFor(1);Pump(200);
            Check("delayed restore retained",app.hidden.Count==1 && !IsWindowVisible(a));
            app.hidden[0].RestoreDeadline=1;app.RefreshList();
            Check("restore timeout can retry",app.hidden.Count==1 && app.hidden[0].RestoreDeadline==0);
            testDelay=false;app.ActionFor(3);Pump(450);
            Check("restore after retry",IsWindowVisible(a)&&app.hidden.Count==0);
            testDelay=true;app.HideOne(a);app.hidden[0].Time=-3000;app.RefreshList();
            testDelay=false;app.RefreshList();
            Check("no phantom on unconfirmed hide",app.hidden.Count==0&&IsWindowVisible(a));
            app.HideOne(a);app.HideOne(b);Pump(1000);
            Check("hidden",!IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==2);
            PostMessage(app.Handle,0x312,new IntPtr(2),IntPtr.Zero);Pump(250);
            Check("last",!IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==1);
            PostMessage(app.Handle,0x312,new IntPtr(4),IntPtr.Zero);Pump(250);
            Check("all",IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==0);
            app.PopulateChoices();
            Check("menu detects both browser windows",app.choose.DropDownItems.Count==2);
            app.ClearChoices();
            ShowWindowAsync(a,6);Pump(350);
            Check("normal minimize",IsIconic(a)&&IsWindowVisible(a));
            app.ChooseWindow(a);Pump(400);
            Check("skip already minimized",IsWindowVisible(a));
            app.ChooseWindow(a);
            Check("unpin",app.target==null&&!app.auto.Checked);
            PostMessage(app.Handle,0x312,new IntPtr(8),IntPtr.Zero);Pump(500);
            Check("global skips old minimized",app.globalMode.Checked && IsWindowVisible(a));
            ShowWindowAsync(b,6);Pump(700);
            Check("global affects just newly minimized B",IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==1);
            app.ActionFor(1);Pump(700);
            Check("global restore B",IsWindowVisible(b)&&!IsIconic(b)&&app.hidden.Count==0);
            ShowWindowAsync(a,9);Pump(650);
            ShowWindowAsync(a,6);Pump(700);
            Check("global newly minimized A",!IsWindowVisible(a)&&IsWindowVisible(b));
            ShowWindowAsync(b,6);Pump(700);
            Check("global both separately",app.hidden.Count==2 && !IsWindowVisible(a) && !IsWindowVisible(b));
            app.ActionFor(3);Pump(800);
            Check("global restore all",app.hidden.Count==0&&IsWindowVisible(a)&&IsWindowVisible(b));
            app.globalMode.PerformClick();
            Check("global off by menu",!app.globalMode.Checked && app.target==null);
            app.globalMode.PerformClick();
            ShowWindowAsync(a,9);Pump(300);
            testForeground=b;
            PostMessage(app.Handle,0x312,new IntPtr(7),IntPtr.Zero);Pump(150);
            Check("select B",app.target.H==b && app.auto.Checked);
            Check("Y replaces global",!app.globalMode.Checked);
            testForeground=a;
            PostMessage(app.Handle,0x312,new IntPtr(1),IntPtr.Zero);Pump(350);
            Check("J hides focused A, not selected B",!IsWindowVisible(a) && IsWindowVisible(b) && app.hidden.Count==1);
            app.ActionFor(1);Pump(450);
            Check("K restores A",IsWindowVisible(a) && IsWindowVisible(b));
            testForeground=app.Handle;
            app.ActionFor(0);Pump(150);
            Check("unrelated foreground cannot hide browsers",IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==0);
            ShowWindowAsync(a,6);Pump(550);
            Check("minimize other",IsWindowVisible(a)&&IsIconic(a)&&app.hidden.Count==0);
            PostMessage(app.Handle,0x312,new IntPtr(5),IntPtr.Zero);Pump(500);
            Check("auto off",!app.auto.Checked && app.target.H==b);
            app.ActionFor(4);
            ShowWindowAsync(b,6);Pump(800);
            Check("auto",IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==1);
            Check("only selected window",app.target.H==b);
            app.ActionFor(1);Pump(600);
            Check("auto restore",IsWindowVisible(b)&&!IsIconic(b));
            app.ActionFor(4);
            testForeground=b;
            app.ActionFor(0);Pump(250);
            Check("J after changing focus to B",!IsWindowVisible(b)&&IsWindowVisible(a));
            app.testAnswer=false;app.ActionFor(2);Pump(100);
            Check("cancel",app.hidden.Count==1 && !IsWindowVisible(b));
            app.testAnswer=true;app.ActionFor(2);Pump(700);
            Check("close",app.hidden.Count==0&&!IsWindowVisible(b)&&app.target==null&&!app.auto.Checked);
            app.HideOne(a);Pump(120);
            PostMessage(app.Handle,0x312,new IntPtr(6),IntPtr.Zero);Pump(450);
            Console.WriteLine("Exit status: visible={0}, remaining={1}, stopping={2}, valid={3}",IsWindowVisible(a),app.hidden.Count,app.stopping,GetWindowThreadProcessId(a,out pid)!=0);
            Check("exit",IsWindowVisible(a)&&app.hidden.Count==0&&app.ids.Count==0);
        }
        DestroyWindow(a);DestroyWindow(b);GC.KeepAlive(wc);
    }
}
class Tests{
    [STAThread]static void Main(){Ventanas.Verify();}
}
