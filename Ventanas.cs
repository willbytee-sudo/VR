using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("VR · Ventanas rápidas")]
[assembly: AssemblyDescription("Ocultar y recuperar ventanas de Chrome, Edge y Firefox durante esta sesión")]
[assembly: AssemblyVersion("1.1.0.0")]

partial class Ventanas : Form {
    const string Title = "VR · Ventanas rápidas";
    const string U = "user32.dll";
    [DllImport(U)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport(U)] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport(U)] static extern IntPtr GetForegroundWindow();
    [DllImport(U)] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport(U)] static extern bool ShowWindowAsync(IntPtr h, int mode);
    [DllImport(U)] static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] static extern bool IsIconic(IntPtr h);
    [DllImport(U)] static extern bool IsZoomed(IntPtr h);
    [DllImport(U)] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int cap);
    [DllImport(U)] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    delegate bool WindowCallback(IntPtr h, IntPtr p);
    [DllImport(U)] static extern bool EnumWindows(WindowCallback cb, IntPtr arg);

    class Entry {
        public IntPtr H;
        public int Pid;
        public int Mode;
        public long Time;
        public long CloseAt;
        public bool Same() {int id; return GetWindowThreadProcessId(H,out id)!=0 && id==Pid;}
    }
    static readonly Stopwatch clock=Stopwatch.StartNew();
    readonly List<Entry> hidden=new List<Entry>();
    HashSet<IntPtr> minimized=new HashSet<IntPtr>();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Timer timer=new Timer();
    readonly ToolStripMenuItem auto=new ToolStripMenuItem("Ocultar al minimizar Chrome, Edge y Firefox");
    readonly ToolStripMenuItem count=new ToolStripMenuItem();
    readonly List<int> ids=new List<int>();
    bool asking, stopping;
    long exitDeadline;
    Entry[] onExit;
    // Los índices se corresponden con ActionFor. Se usa Alt izquierdo y una letra.
    const string KeysList="JKILUO";
    const uint HotkeyModifiers=0x4001; // MOD_NOREPEAT | MOD_ALT
    readonly ToolStripMenuItem[] commands=new ToolStripMenuItem[KeysList.Length];
    static string Shortcut(int index) {return "Alt + "+KeysList[index];}
    void AddCommand(ContextMenuStrip menu,int index,string label){
        var item=new ToolStripMenuItem(label);
        commands[index]=item;
        menu.Items.Add(item);
        if(index==0) item.Enabled=false;
        else item.Click+=delegate {ActionFor(index);};
    }

    static bool Browser(IntPtr h,out int pid){
        pid=0;
        if(h==IntPtr.Zero || GetWindow(h,4)!=IntPtr.Zero) return false;
        StringBuilder name=new StringBuilder(96);
        GetClassName(h,name,name.Capacity);
        if(name.ToString()!="Chrome_WidgetWin_1" && name.ToString()!="MozillaWindowClass") return false;
        if(GetWindowThreadProcessId(h,out pid)==0) return false;
        try{
            using(Process p=Process.GetProcessById(pid)){
                string n=p.ProcessName.ToLowerInvariant();
#if TEST
                return pid==Process.GetCurrentProcess().Id;
#else
                return MatchesBrowser(n,name.ToString());
#endif
            }
        } catch {return false;}
    }
    static bool MatchesBrowser(string n,string cls){
        return (cls=="Chrome_WidgetWin_1" && (n=="chrome" || n=="msedge"))
            || (cls=="MozillaWindowClass" && n=="firefox");
    }
    void Tell(string message){
#if TEST
        Console.WriteLine(message);
        return;
#else
        tray.ShowBalloonTip(3500,Title,message,ToolTipIcon.Info);
#endif
    }
    void Status(){
        count.Text="Ventanas ocultas ("+hidden.Count+")";
        tray.Text=Title+"  ·  "+hidden.Count+" ocultas";
    }
    void HideOne(IntPtr h){
        int pid;
        if(!IsWindowVisible(h) || !Browser(h,out pid)){
            Tell("Selecciona una ventana de Chrome, Edge o Firefox y pulsa Alt + J.");
            return;
        }
        if(hidden.Exists(e=>e.H==h)) return;
        Entry item=new Entry{H=h,Pid=pid,Mode=IsIconic(h)?9:(IsZoomed(h)?3:5),Time=clock.ElapsedMilliseconds};
        if(ShowWindowAsync(h,0)){hidden.Add(item);Status();}
        else Tell("Windows no permitió ocultar esa ventana.");
    }
    void ShowOne(Entry item,bool focus){
        if(item.Same()){
            if(!ShowWindowAsync(item.H,item.Mode)){
                Tell("Windows no pudo restaurar la ventana. Reintenta con Alt + L.");
                return;
            }
            if(focus) SetForegroundWindow(item.H);
        }
        hidden.Remove(item);
        Status();
    }
    void RestoreAll(){
        foreach(Entry e in hidden.ToArray()) ShowOne(e,false);
    }
    void RefreshList(){
        int before=hidden.Count;
        long now=clock.ElapsedMilliseconds;
        foreach(Entry e in hidden.ToArray()){
            if(!e.Same() || (now-e.Time>800 && IsWindowVisible(e.H))) hidden.Remove(e);
            else if(e.CloseAt>0 && now>=e.CloseAt) ShowOne(e,true);
        }
        if(before!=hidden.Count) Status();
    }
    void Scan(bool initial){
        HashSet<IntPtr> next=new HashSet<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(IsWindowVisible(h) && IsIconic(h)){
                next.Add(h);
                int pid;
                if(!initial && !minimized.Contains(h) && Browser(h,out pid)) HideOne(h);
            }
            return true;
        },IntPtr.Zero);
        minimized=next;
    }
    void ActionFor(int index){
        if(asking || stopping) return;
        RefreshList();
        if(index==0){HideOne(GetForegroundWindow());return;}
        if(index==4){
            auto.Checked=!auto.Checked;
            Tell(auto.Checked?"Al minimizar, las ventanas de Chrome, Edge y Firefox se enviarán a la bandeja.":"Minimizado normal activado.");
            return;
        }
        if(index==5){Finish();return;}
        if(hidden.Count==0){Tell("No hay ventanas ocultas.");return;}
        Entry last=hidden[hidden.Count-1];
        if(index==1) ShowOne(last,true);
        if(index==3) RestoreAll();
        if(index!=2 || !last.Same()) return;
        asking=true;
        try{
            string app="el navegador";
            try{using(Process p=Process.GetProcessById(last.Pid)) app=p.ProcessName=="chrome"?"Chrome":(p.ProcessName=="firefox"?"Firefox":"Edge");} catch{}
            if(ConfirmClose(app) && hidden.Contains(last) && last.Same() && !IsWindowVisible(last.H)){
                if(PostMessage(last.H,0x10,IntPtr.Zero,IntPtr.Zero)) last.CloseAt=clock.ElapsedMilliseconds+1500;
                else ShowOne(last,true);
            }
        } finally{asking=false;}
    }
    bool ConfirmClose(string app){
#if TEST
        return testAnswer;
#else
        return MessageBox.Show("¿Cerrar la última ventana oculta de "+app+" con todas sus pestañas? Podrías perder cambios sin guardar.", Title, MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
#endif
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x312){
            int id=msg.WParam.ToInt32();
            if(ids.Contains(id)) ActionFor(id-1);
            return;
        }
        if(msg.Msg==0x11 || msg.Msg==0x10) RestoreAll();
        base.WndProc(ref msg);
    }
    protected override void SetVisibleCore(bool value){base.SetVisibleCore(false);}
    void Finish(){
        if(stopping || asking) return;
        stopping=true;
        auto.Checked=false;
        // ShowWindowAsync solo encola el cambio. No salir hasta que se haya aplicado.
        onExit=hidden.ToArray();
        exitDeadline=clock.ElapsedMilliseconds+2000;
        RestoreAll();
        if(onExit.Length==0) CheckExit();
        else timer.Interval=80;
    }
    void CheckExit(){
        var pending=new List<Entry>();
        foreach(Entry e in onExit)
            if(e.Same() && !IsWindowVisible(e.H)) pending.Add(e);
        if(pending.Count>0){
            if(clock.ElapsedMilliseconds<exitDeadline) return;
            stopping=false;
            timer.Interval=300;
            hidden.Clear();
            hidden.AddRange(pending);
            Status();
            Tell("Alguna ventana no responde. VR sigue abierto. Pulsa Alt + L para recuperarla.");
            return;
        }
        hidden.Clear();
        timer.Stop();
        foreach(int id in ids) UnregisterHotKey(Handle,id);
        ids.Clear();
        tray.Visible=false;
        Application.ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            timer.Dispose();
            if(hidden.Count>0)RestoreAll();
            tray.Dispose();
        }
        base.Dispose(disposing);
    }
    void StartTray(){
        Text=Title;
        ShowInTaskbar=false;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Icon=Icon;
        ContextMenuStrip menu=new ContextMenuStrip();
        count.Enabled=false;
        menu.Items.Add(count);
        menu.Items.Add(new ToolStripSeparator());
        AddCommand(menu,0,"Ocultar la ventana activa");
        AddCommand(menu,1,"Recuperar la última");
        AddCommand(menu,3,"Recuperar todas");
        menu.Items.Add(new ToolStripSeparator());
        commands[4]=auto;
        menu.Items.Add(auto);
        auto.CheckOnClick=true;
        auto.CheckedChanged+=delegate{if(auto.Checked) Scan(true);};
        AddCommand(menu,2,"Cerrar la última…");
        menu.Items.Add(new ToolStripSeparator());
        AddCommand(menu,5,"Restaurar todas y salir");
        tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs ev){if(ev.Button==MouseButtons.Left) ActionFor(3);};
        Status();
#if !TEST
        tray.Visible=true;
#endif
        var unavailable=new List<string>();
        for(int i=0;i<KeysList.Length;i++){
            if(RegisterHotKey(Handle,i+1,HotkeyModifiers,KeysList[i])){
                ids.Add(i+1);
                commands[i].ShortcutKeyDisplayString=Shortcut(i);
            } else {
                commands[i].ShortcutKeyDisplayString=Shortcut(i)+" (en uso)";
                unavailable.Add(Shortcut(i));
            }
        }
        timer.Interval=300;
        timer.Tick+=delegate{
            if(stopping){CheckExit();return;}
            if(asking)return;
            if(hidden.Count>0)RefreshList();
            if(auto.Checked)Scan(false);
        };
        timer.Start();
        if(unavailable.Count>0) Tell("Atajos no disponibles en este equipo. "+string.Join(", ",unavailable.ToArray())+". Usa el menú del icono azul junto al reloj.");
        else Tell("Alt + J oculta la ventana activa. Alt + K la recupera. Alt + L recupera todas.");
    }
    [STAThread] static void Main(){
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\VentanasRapidas_4724",out first)){
            if(!first){MessageBox.Show("Ya está en ejecución. Pulsa Alt + L para recuperar todas las ventanas. Haz clic derecho en el icono azul junto al reloj para ver las opciones.",Title);return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var app=new Ventanas()){
                app.StartTray();
                Application.Run();
            }
        }
    }
}
