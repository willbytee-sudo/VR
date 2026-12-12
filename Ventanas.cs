using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Reflection;
using System.Security.Principal;

[assembly: AssemblyTitle("VR · Ventanas rápidas")]
[assembly: AssemblyDescription("Ocultar y recuperar ventanas de Chrome, Edge y Firefox durante esta sesión")]
[assembly: AssemblyVersion("1.3.0.0")]

partial class Ventanas : Form {
    const string Title = "VR · Ventanas rápidas";
    const string U = "user32.dll";
    [DllImport(U)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport(U)] static extern bool UnregisterHotKey(IntPtr h, int id);
#if TEST
    static IntPtr testForeground;
    static IntPtr GetForegroundWindow(){return testForeground;}
#else
    [DllImport(U)] static extern IntPtr GetForegroundWindow();
#endif
    [DllImport(U)] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport(U)] static extern bool ShowWindowAsync(IntPtr h, int mode);
    [DllImport(U)] static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] static extern bool IsIconic(IntPtr h);
    [DllImport(U)] static extern bool IsZoomed(IntPtr h);
    [DllImport(U)] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int cap);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int cap);
    [DllImport(U)] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    delegate bool WindowCallback(IntPtr h, IntPtr p);
    [DllImport(U)] static extern bool EnumWindows(WindowCallback cb, IntPtr arg);

    class Entry {
        public IntPtr H;
        public int Pid;
        public int Mode;
        public long Time;
        public long CloseAt;
        public bool ObservedHidden;
        public long RestoreDeadline;
        public bool Focus;
        public bool Same() {int id; return GetWindowThreadProcessId(H,out id)!=0 && id==Pid;}
    }
    static readonly Stopwatch clock=Stopwatch.StartNew();
    readonly List<Entry> hidden=new List<Entry>();
    Entry target;
    bool wasMinimized;
    readonly ToolStripMenuItem choose=new ToolStripMenuItem("Elegir ventana para minimizar");
    readonly ToolStripMenuItem manual=new ToolStripMenuItem("Ocultar una ventana…");
    readonly ToolStripMenuItem release=new ToolStripMenuItem("Quitar selección y minimizar normalmente");
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Timer timer=new Timer();
    readonly ToolStripMenuItem auto=new ToolStripMenuItem("Ocultar la elegida al minimizar");
    readonly ToolStripMenuItem globalMode=new ToolStripMenuItem("Ocultar al minimizar · todos los navegadores");
    HashSet<IntPtr> alreadyMinimized=new HashSet<IntPtr>();
    readonly ToolStripMenuItem count=new ToolStripMenuItem();
    readonly List<int> ids=new List<int>();
    bool asking, stopping;
    long exitDeadline;
    Entry[] onExit;
    // Los índices se corresponden con ActionFor. Se usa Alt izquierdo y una letra.
    const string KeysList="JKILUOYG";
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
    static string BrowserName(int pid){
        try{
            using(Process p=Process.GetProcessById(pid)){
                switch(p.ProcessName.ToLowerInvariant()){
                    case "chrome":return "Chrome";
                    case "msedge":return "Edge";
                    case "firefox":return "Firefox";
                }
            }
        } catch {}
        return "Navegador";
    }
    void ReleaseTarget(){
        target=null;
        auto.Checked=false;
        wasMinimized=false;
        Status();
    }
    bool TargetValid(){
        if(target==null) return false;
        if(target.Same()) return true;
        ReleaseTarget();
        return false;
    }
    void ChooseWindow(IntPtr h){
        int pid;
        RefreshList();
        if(TargetValid() && h==target.H){
            ReleaseTarget();
            Tell("Minimizado normal para todas las ventanas.");
            return;
        }
        if(!IsWindowVisible(h) || !Browser(h,out pid)){
            Tell("Selecciona la ventana de Chrome, Edge o Firefox que quieres ocultar al minimizar y pulsa Alt + Y.");
            return;
        }
        globalMode.Checked=false;
        alreadyMinimized.Clear();
        target=new Entry{H=h,Pid=pid};
        wasMinimized=IsIconic(h);
        auto.Checked=true;
        Status();
        Tell("Solo esta ventana de "+BrowserName(pid)+" se ocultará al minimizar. Repite Alt + Y en ella para desactivarlo.");
    }
    void PopulateChoices(){
        ClearChoices();
        TargetValid();
        // Consultar títulos solo al abrir el menú local. La selección usa el identificador de ventana.
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            int pid;
            if(!IsWindowVisible(h) || !Browser(h,out pid)) return true;
            var title=new StringBuilder(128);
            GetWindowText(h,title,title.Capacity);
            string label=title.ToString().Replace("&","&&");
            if(label.Length>64)label=label.Substring(0,63)+"…";
            string description=BrowserName(pid)+"  ·  "+label;
            var option=new ToolStripMenuItem(description);
            option.Checked=target!=null && target.H==h;
            option.Click+=delegate{
                int current;
                if(Browser(h,out current) && current==pid)ChooseWindow(h);
            };
            choose.DropDownItems.Add(option);
            var action=new ToolStripMenuItem(description);
            action.Click+=delegate{
                int current;
                if(!asking && !stopping && Browser(h,out current) && current==pid)HideOne(h);
            };
            manual.DropDownItems.Add(action);
            return true;
        },IntPtr.Zero);
        if(choose.DropDownItems.Count==0) choose.DropDownItems.Add("Sin ventanas disponibles").Enabled=false;
        if(manual.DropDownItems.Count==0) manual.DropDownItems.Add("Sin ventanas disponibles").Enabled=false;
    }
    void ClearChoices(){
        foreach(var parent in new[]{choose,manual}){
            while(parent.DropDownItems.Count>0){
                var item=parent.DropDownItems[0];
                parent.DropDownItems.RemoveAt(0);
                item.Dispose();
            }
        }
    }
    string Diagnostics(){
        var sb=new StringBuilder();
        sb.AppendLine("VR 1.3 · Windows "+Environment.OSVersion.Version);
        string token="Sin determinar";
        try{
            using(var user=WindowsIdentity.GetCurrent()){
                token=new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)
                    ?"Administrador activo":"Sin elevación";
                if(user.IsGuest)token+=" · Invitado";
            }
        }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        sb.AppendLine("Sesión · "+token);
        sb.AppendLine("Atajos registrados · "+ids.Count+" de "+KeysList.Length);
        for(int i=0;i<KeysList.Length;i++)
            if(!ids.Contains(i+1))sb.AppendLine("No disponible · "+Shortcut(i));
        var names=new HashSet<string>();
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            int id;
            if(IsWindowVisible(h) && Browser(h,out id))names.Add(BrowserName(id));
            return true;
        },IntPtr.Zero);
        sb.AppendLine("Navegadores visibles reconocidos · "+(names.Count>0?string.Join(", ",names):"Ninguno"));
        sb.AppendLine();
        sb.Append("Comprueba la ventana que necesitas con Alt + J y Alt + K. Si un atajo está ocupado, usa el menú del icono azul.");
        return sb.ToString();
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
        string scope=globalMode.Checked?"Auto global":target==null || !auto.Checked?"Manual":"Auto en "+BrowserName(target.Pid);
        tray.Text=Title+"  ·  "+scope+"  ·  "+hidden.Count+" ocultas";
        release.Visible=target!=null;
        choose.Text=target==null?"Elegir ventana para minimizar":"Cambiar selección · "+BrowserName(target.Pid);
        auto.Enabled=target!=null;
    }
    void HideOne(IntPtr h){
        if(hidden.Exists(e=>e.H==h))return;
        int pid;
        if(!IsWindowVisible(h) || !Browser(h,out pid)){
            Tell("Selecciona una ventana de Chrome, Edge o Firefox y pulsa Alt + J.");
            return;
        }
        Entry item=new Entry{H=h,Pid=pid,Mode=IsIconic(h)?9:(IsZoomed(h)?3:5),Time=clock.ElapsedMilliseconds};
        if(RequestState(h,0)){hidden.Add(item);Status();}
        else Tell("Windows no permitió ocultar esa ventana.");
    }
    static bool RequestState(IntPtr h,int mode){
#if TEST
        if(testDeny)return false;
        if(testDelay)return true;
#endif
        return ShowWindowAsync(h,mode);
    }
    void ShowOne(Entry item,bool focus){
        if(!item.Same()){hidden.Remove(item);Status();return;}
        item.CloseAt=0;
        if(!RequestState(item.H,item.Mode)){
            item.RestoreDeadline=0;
            Tell("Windows no pudo restaurar la ventana. Reintenta con Alt + L.");
            return;
        }
        // La llamada solo encola una solicitud. Conservar la referencia hasta ver el resultado.
        item.RestoreDeadline=clock.ElapsedMilliseconds+2000;
        item.Focus=focus;
        if(focus)SetForegroundWindow(item.H);
    }
    void RestoreAll(){
        foreach(Entry e in hidden.ToArray()) ShowOne(e,false);
    }
    void RefreshList(){
        int before=hidden.Count;
        long now=clock.ElapsedMilliseconds;
        foreach(Entry e in hidden.ToArray()){
            if(!e.Same()){hidden.Remove(e);continue;}
            bool visible=IsWindowVisible(e.H);
            if(!visible)e.ObservedHidden=true;
            if(e.RestoreDeadline>0){
                if(visible && !IsIconic(e.H)){
                    hidden.Remove(e);
                    if(e.Focus && now<e.RestoreDeadline-1400)SetForegroundWindow(e.H);
                } else if(now>=e.RestoreDeadline){
                    e.RestoreDeadline=0;
                    if(visible)hidden.Remove(e);
                    Tell("La ventana no volvió a primer plano. Revisa la barra o pulsa Alt + L para reintentar.");
                }
            } else if(visible && e.ObservedHidden){
                hidden.Remove(e);
            } else if(visible && now-e.Time>2000){
                // Evitar que una petición de ocultar tardía deje la ventana inaccesible.
                Tell("El navegador no confirmó la acción. VR intentará mantener visible la ventana.");
                e.Time=now;
                ShowOne(e,false);
            } else if(e.CloseAt>0 && now>=e.CloseAt)ShowOne(e,true);
        }
        if(before!=hidden.Count) Status();
    }
    void WatchTarget(){
        if(!TargetValid() || !auto.Checked)return;
        IntPtr h=target.H;
        if(!IsWindowVisible(h))return;
        bool minimized=IsIconic(h);
        if(minimized && !wasMinimized)HideOne(h);
        wasMinimized=minimized;
    }
    void ToggleGlobal(){
        if(asking || stopping)return;
        bool enable=!globalMode.Checked;
        ReleaseTarget();
        globalMode.Checked=enable;
        alreadyMinimized.Clear();
        if(enable)WatchAll(true);
        Status();
        Tell(enable?"Al minimizar una ventana de Chrome, Edge o Firefox se ocultará solo esa ventana. Repite Alt + G para desactivar.":"Minimizado normal para todas las ventanas.");
    }
    void WatchAll(bool initial){
        var current=new HashSet<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(!IsWindowVisible(h) || !IsIconic(h))return true;
            current.Add(h);
            if(initial || alreadyMinimized.Contains(h))return true;
            int pid;
            if(Browser(h,out pid) && IsIconic(h))HideOne(h);
            return true;
        },IntPtr.Zero);
        alreadyMinimized=current;
    }
    void ActionFor(int index){
        if(asking || stopping) return;
        // Capturar el foco al recibir el atajo. La selección solo afecta al botón de minimizar.
        IntPtr current=GetForegroundWindow();
        RefreshList();
        if(index==7){ToggleGlobal();return;}
        if(index==6){ChooseWindow(current);return;}
        if(index==0){HideOne(current);return;}
        if(index==4){
            if(globalMode.Checked){ToggleGlobal();return;}
            if(!TargetValid()){ChooseWindow(current);return;}
            auto.Checked=!auto.Checked;
            Tell(auto.Checked?"Solo la ventana elegida se ocultará al minimizar.":"Minimizado normal. La ventana sigue fijada.");
            return;
        }
        if(index==5){Finish();return;}
        if(hidden.Count==0){Tell("No hay ventanas ocultas.");return;}
        Entry last=hidden[hidden.Count-1];
        if(index==1) ShowOne(last,true);
        if(index==3) RestoreAll();
        if(index!=2 || !last.Same() || last.RestoreDeadline>0 || last.CloseAt>0 || IsWindowVisible(last.H)) return;
        asking=true;
        try{
            string app=BrowserName(last.Pid);
            if(ConfirmClose(app) && hidden.Contains(last) && last.Same() && !IsWindowVisible(last.H)){
                if(PostMessage(last.H,0x10,IntPtr.Zero,IntPtr.Zero)) last.CloseAt=clock.ElapsedMilliseconds+1500;
                else {
                    Tell("El navegador no aceptó la solicitud de cierre. VR intentará restaurar la ventana.");
                    ShowOne(last,true);
                }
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
        globalMode.Checked=false;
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
        commands[6]=choose;
        menu.Items.Add(choose);
        menu.Items.Add(release);
        release.Click+=delegate{ReleaseTarget();};
        menu.Opening+=delegate{PopulateChoices();};
        menu.Closed+=delegate{if(IsHandleCreated && !IsDisposed)BeginInvoke((MethodInvoker)delegate{if(!menu.Visible)ClearChoices();});};
        menu.Items.Add(new ToolStripSeparator());
        AddCommand(menu,0,"Ocultar la ventana activa");
        menu.Items.Add(manual);
        AddCommand(menu,1,"Recuperar la última");
        AddCommand(menu,3,"Recuperar todas");
        menu.Items.Add(new ToolStripSeparator());
        commands[4]=auto;
        menu.Items.Add(auto);
        auto.CheckOnClick=true;
        auto.CheckedChanged+=delegate{wasMinimized=target!=null && IsIconic(target.H);Status();};
        commands[7]=globalMode;
        menu.Items.Add(globalMode);
        globalMode.Click+=delegate{ToggleGlobal();};
        AddCommand(menu,2,"Cerrar la última…");
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Comprobar compatibilidad…",null,delegate{
            MessageBox.Show(Diagnostics(),Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
        });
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
            if(globalMode.Checked)WatchAll(false);
            else if(target!=null)WatchTarget();
        };
        timer.Start();
        if(unavailable.Count>0) Tell("Atajos no disponibles en este equipo. "+string.Join(", ",unavailable.ToArray())+". Usa el menú del icono azul junto al reloj.");
        else Tell("Alt + J oculta la ventana activa. Alt + K la recupera. Alt + Y configura el botón de minimizar solo en la ventana actual.");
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
