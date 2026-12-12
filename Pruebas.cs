using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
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
    internal static void Verify(){
        Check("chrome",MatchesBrowser("chrome","Chrome_WidgetWin_1"));
        Check("edge",MatchesBrowser("msedge","Chrome_WidgetWin_1"));
        Check("firefox",MatchesBrowser("firefox","MozillaWindowClass"));
        Check("exclude",!MatchesBrowser("msedgewebview2","Chrome_WidgetWin_1") && !MatchesBrowser("unknown","MozillaWindowClass"));
        Application.EnableVisualStyles();
        WndClass wc=new WndClass{name="Chrome_WidgetWin_1",callback=DefWindowProc,hInstance=Marshal.GetHINSTANCE(typeof(Ventanas).Module)};
        Check("class", RegisterClass(ref wc)!=0);
        IntPtr a=NewWindow(wc.hInstance),b=NewWindow(wc.hInstance);
        Check("created",IsWindowVisible(a)&&IsWindowVisible(b));
        using(var app=new Ventanas()){
            app.StartTray();
            Pump(100);
            Check("registered", app.ids.Count==6);
            Check("Alt only, no repeat",HotkeyModifiers==0x4001);
            Check("key map",KeysList=="JKILUO");
            for(int i=0;i<KeysList.Length;i++)
                Check("tray "+Shortcut(i),app.commands[i].ShortcutKeyDisplayString==Shortcut(i));
            int pid;
            Check("filter",Browser(a,out pid) && !Browser(app.Handle,out pid));
            app.HideOne(a);app.HideOne(b);Pump(1000);
            Check("hidden",!IsWindowVisible(a)&&!IsWindowVisible(b)&&app.hidden.Count==2);
            PostMessage(app.Handle,0x312,new IntPtr(2),IntPtr.Zero);Pump(250);
            Check("last",!IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==1);
            PostMessage(app.Handle,0x312,new IntPtr(4),IntPtr.Zero);Pump(250);
            Check("all",IsWindowVisible(a)&&IsWindowVisible(b)&&app.hidden.Count==0);
            ShowWindowAsync(a,6);Pump(350);
            Check("normal minimize",IsIconic(a)&&IsWindowVisible(a));
            PostMessage(app.Handle,0x312,new IntPtr(5),IntPtr.Zero);Pump(500);
            Check("skip already minimized",IsWindowVisible(a));
            ShowWindowAsync(b,6);Pump(800);
            Check("auto",IsWindowVisible(a)&&!IsWindowVisible(b));
            app.ActionFor(1);Pump(600);
            Check("auto restore",IsWindowVisible(b)&&!IsIconic(b));
            app.ActionFor(4);
            app.HideOne(b);Pump(120);
            app.testAnswer=false;app.ActionFor(2);Pump(100);
            Check("cancel",app.hidden.Count==1 && !IsWindowVisible(b));
            app.testAnswer=true;app.ActionFor(2);Pump(400);
            Check("close",app.hidden.Count==0&&!IsWindowVisible(b));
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
