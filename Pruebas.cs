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
    [DllImport(U)] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    static bool testDelay, testDeny;
    static int testNotices;
    static int testRegistrationError=-1;
    static void CheckConflicts(IntPtr a,IntPtr b){
        // Cada bit reserva J, K o Y en una ventana distinta antes de iniciar VR.
        for(int mask=0;mask<8;mask++){
            string label="mask "+mask+" ";
            testForeground=a;
            try{
                for(int i=0;i<3;i++)if((mask & (1<<i))!=0)
                    Check(label+"reserve "+KeysList[i],RegisterHotKey(b,101+i,HotkeyModifiers,KeysList[i]));
                using(var app=new Ventanas()){
                    app.StartTray();
                    app.OpenMenu();
                    for(int i=0;i<3;i++){
                        bool free=(mask & (1<<i))==0;
                        var row=app.commands[i];
                        Check(label+"key "+KeysList[i],app.ids.Contains(i+1)==free
                            && row.Text.StartsWith(Shortcut(i)) && row.Text.Contains("atajo no disponible")==!free);
                        Check(label+"command on first level "+KeysList[i],
                            app.tray.ContextMenuStrip.Items[i]==row && row.Available && row.Enabled && !row.ShowShortcutKeys);
                    }
                    PostMessage(app.Handle,0x312,new IntPtr(3),IntPtr.Zero);Pump(70);
                    Check(label+"Y independent",(app.target!=null)==((mask & 4)==0));
                    if(app.target!=null)app.ReleaseTarget();
                    PostMessage(app.Handle,0x312,new IntPtr(1),IntPtr.Zero);Pump(120);
                    Check(label+"J independent",(!IsWindowVisible(a))==((mask & 1)==0) && IsWindowVisible(b));
                    if((mask & 1)!=0){
                        app.manual.DropDownItems[0].PerformClick();Pump(120);
                    }
                    Check(label+"one hidden",app.hidden.Count==1 && IsWindowVisible(a)!=IsWindowVisible(b));
                    PostMessage(app.Handle,0x312,new IntPtr(2),IntPtr.Zero);Pump(140);app.RefreshList();
                    Check(label+"K independent",(app.hidden.Count==0)==((mask & 2)==0));
                    if((mask & 2)!=0){
                        Check(label+"mouse hint",app.RestoreHint().Contains("doble clic"));
                        app.commands[1].PerformClick();Pump(140);app.RefreshList();
                    }
                    Check(label+"both accessible",IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==0);
                    for(int i=0;i<3;i++)if((mask & (1<<i))!=0)
                        Check(label+"release "+KeysList[i],UnregisterHotKey(b,101+i));
                    app.OpenMenu();app.OpenMenu();
                    Check(label+"recovered without duplicates",app.ids.Count==3 && app.ids.Contains(1)
                        && app.ids.Contains(2) && app.ids.Contains(3) && app.RegisterPending().Count==0);
                    Check(label+"menu updated after retry",Array.TrueForAll(app.commands,
                        row=>!row.Text.Contains("no disponible")));
                    app.ClearChoices();
                }
            }finally{
                for(int i=0;i<3;i++)if((mask & (1<<i))!=0)UnregisterHotKey(b,101+i);
            }
        }
        for(int i=0;i<3;i++){
            using(var app=new Ventanas()){
                testRegistrationError=i;
                try{app.StartTray();}finally{testRegistrationError=-1;}
                Check("isolated registration error "+KeysList[i],app.ids.Count==2 && !app.ids.Contains(i+1));
                app.OpenMenu();
                Check("retry after error "+KeysList[i],app.ids.Count==3);
                app.ClearChoices();
            }
        }
        testForeground=IntPtr.Zero;
    }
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
        CheckConflicts(a,b);
        // Reservar dos combinaciones en la propia prueba para simular conflictos.
        Check("reserve J",RegisterHotKey(a,91,HotkeyModifiers,'J'));
        Check("reserve K",RegisterHotKey(a,92,HotkeyModifiers,'K'));
        using(var limited=new Ventanas()){
            limited.StartTray();
            Check("reports busy keys",limited.ids.Count==1 && limited.Diagnostics().Contains("No disponible · Alt + J") && limited.Diagnostics().Contains("No disponible · Alt + K"));
            limited.PopulateChoices();
            Check("manual menu",limited.manual.DropDownItems.Count==2);
            limited.manual.DropDownItems[0].PerformClick();Pump(400);
            Check("manual hides exactly one",IsWindowVisible(a)!=IsWindowVisible(b));
            limited.commands[1].PerformClick();Pump(450);
            Check("manual restores without hotkey",IsWindowVisible(a)&&IsWindowVisible(b)&&limited.hidden.Count==0);
            limited.ClearChoices();
        }
        UnregisterHotKey(a,91);UnregisterHotKey(a,92);
        using(var app=new Ventanas()){
            app.StartTray();
            Pump(100);
            Check("registered", app.ids.Count==3);
            Check("Alt only, no repeat",HotkeyModifiers==0x4001);
            Check("key map",KeysList=="JKY");
            Check("no window selected on start",app.target==null);
            string[] labels={"Ocultar ventana activa","Recuperar última ventana","Ocultar al minimizar"};
            for(int i=0;i<KeysList.Length;i++)
                Check("tray "+Shortcut(i),app.commands[i].Text.StartsWith(Shortcut(i)) &&
                    app.commands[i].Text.Substring(Shortcut(i).Length).Trim()==labels[i]);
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
            testDelay=false;app.RestoreAll();Pump(450);
            Check("restore after retry",IsWindowVisible(a)&&app.hidden.Count==0);
            testDelay=true;app.HideOne(a);app.hidden[0].Time=-3000;app.RefreshList();
            testDelay=false;app.RefreshList();
            Check("no phantom on unconfirmed hide",app.hidden.Count==0&&IsWindowVisible(a));
            app.HideOne(a);app.HideOne(b);Pump(1000);
            Check("hidden",!IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==2);
            PostMessage(app.Handle,0x312,new IntPtr(2),IntPtr.Zero);Pump(250);
            Check("last",!IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==1);
            app.RestoreAll();Pump(450);
            Check("all",IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==0);
            app.PopulateChoices();
            Check("menu detects both browser windows",app.choose.DropDownItems.Count==2);
            app.ClearChoices();
            ShowWindowAsync(a,6);Pump(350);
            Check("normal minimize",IsIconic(a)&&IsWindowVisible(a));
            app.ChooseWindow(a);Pump(400);
            Check("skip already minimized",IsWindowVisible(a));
            app.ChooseWindow(a);
            Check("unpin",app.target==null);
            ShowWindowAsync(a,9);Pump(400);
            int beforeY=testNotices;
            testForeground=app.Handle;
            PostMessage(app.Handle,0x312,new IntPtr(3),IntPtr.Zero);Pump(100);
            Check("Y outside a browser is silent",app.target==null && testNotices==beforeY);
            testForeground=b;
            PostMessage(app.Handle,0x312,new IntPtr(3),IntPtr.Zero);Pump(150);
            Check("select B",app.target!=null && app.target.H==b);
            Check("Y activation is silent",testNotices==beforeY);
            Check("Y marked on menu",app.choose.Checked && app.choose.Text.StartsWith("Alt + Y")
                && app.choose.Text.Contains("Ocultar al minimizar · Navegador"));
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
            testForeground=b;
            beforeY=testNotices;
            app.ActionFor(2);
            Check("Y releases B",app.target==null);
            Check("Y deactivation is silent",testNotices==beforeY);
            Check("Y cleared on menu",!app.choose.Checked && app.choose.Text.StartsWith("Alt + Y")
                && app.choose.Text.EndsWith("Ocultar al minimizar"));
            ShowWindowAsync(b,6);Pump(600);
            Check("B stays minimized when released",IsIconic(b)&&IsWindowVisible(b));
            ShowWindowAsync(b,9);Pump(400);
            app.ActionFor(2);
            ShowWindowAsync(b,6);Pump(800);
            Check("auto",IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==1);
            Check("only selected window",app.target.H==b);
            app.ActionFor(1);Pump(600);
            Check("auto restore",IsWindowVisible(b)&&!IsIconic(b));
            testForeground=a;app.ActionFor(2);
            Check("Y transfers to A",app.target!=null && app.target.H==a);
            Check("Y minimize and transfer are silent",testNotices==beforeY);
            ShowWindowAsync(b,6);Pump(600);
            Check("B stays visible after switching",IsWindowVisible(b)&&IsIconic(b));
            ShowWindowAsync(b,9);Pump(450);
            DestroyWindow(a);Pump(550);
            Check("closing A clears the selection",app.target==null);
            ShowWindowAsync(b,6);Pump(600);
            Check("no selection affects B",IsWindowVisible(b)&&IsIconic(b));
            ShowWindowAsync(b,9);Pump(350);
            testForeground=b;app.ActionFor(0);Pump(450);
            Check("J after changing focus to B",!IsWindowVisible(b));
            app.Finish();Pump(500);
            Console.WriteLine("Exit status: visible={0}, remaining={1}, stopping={2}, valid={3}",IsWindowVisible(b),app.hidden.Count,app.stopping,GetWindowThreadProcessId(b,out pid)!=0);
            Check("exit",IsWindowVisible(b)&&app.hidden.Count==0&&app.ids.Count==0);
        }
        DestroyWindow(b);GC.KeepAlive(wc);
    }
}
class Tests{
    [STAThread]static void Main(){Ventanas.Verify();}
}
