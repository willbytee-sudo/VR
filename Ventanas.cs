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
[assembly: AssemblyVersion("1.6.0.0")]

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
    delegate bool WindowCallback(IntPtr h, IntPtr p);
    [DllImport(U)] static extern bool EnumWindows(WindowCallback cb, IntPtr arg);

    class Entry {
        public IntPtr H;
        public int Pid;
        public int Mode;
        public long Time;
        public bool ObservedHidden;
        public long RestoreDeadline;
        public bool Focus;
        public bool Same() {int id; return GetWindowThreadProcessId(H,out id)!=0 && id==Pid;}
    }
    static readonly Stopwatch clock=Stopwatch.StartNew();
    readonly List<Entry> hidden=new List<Entry>();
    Entry target;
    bool wasMinimized;
    readonly ToolStripMenuItem choose=new ToolStripMenuItem();
    readonly ToolStripMenuItem manual=new ToolStripMenuItem();
    readonly ToolStripMenuItem release=new ToolStripMenuItem("Volver a minimizar normalmente");
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Timer timer=new Timer();
    readonly ToolStripMenuItem count=new ToolStripMenuItem();
    readonly List<int> ids=new List<int>();
    bool stopping;
    long exitDeadline;
    Entry[] onExit;
    // Los índices se corresponden con ActionFor. Se usa Alt izquierdo y una letra.
    const string KeysList="JKY";
    const uint HotkeyModifiers=0x4001; // MOD_NOREPEAT | MOD_ALT
    readonly ToolStripMenuItem[] commands=new ToolStripMenuItem[KeysList.Length];
    static string Shortcut(int index) {return "Alt + "+KeysList[index];}
    // En los elementos con submenú, Windows Forms puede omitir la columna de atajos.
    // Cada fila lleva las teclas en el texto visible y accesible del propio menú.
    void UpdateCommandLabels(){
        string automatic="Ocultar al minimizar";
        if(target!=null)automatic+=" · "+BrowserName(target.Pid);
        string[] actions={"Ocultar ventana activa","Recuperar última ventana",automatic};
        for(int i=0;i<commands.Length;i++){
            string state=ids.Contains(i+1)?"":" (atajo no disponible)";
            commands[i].Text=Shortcut(i)+(i==0?"     ":"    ")+actions[i]+state;
        }
        choose.Checked=target!=null;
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
        // El estado de Alt + Y se muestra en el menú y en el texto del icono.
        if(TargetValid() && h==target.H){
            ReleaseTarget();
            return;
        }
        if(!IsWindowVisible(h) || !Browser(h,out pid))return;
        target=new Entry{H=h,Pid=pid};
        wasMinimized=IsIconic(h);
        Status();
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
                if(!stopping && Browser(h,out current) && current==pid)ChooseWindow(h);
            };
            choose.DropDownItems.Add(option);
            var action=new ToolStripMenuItem(description);
            action.Click+=delegate{
                int current;
                if(!stopping && Browser(h,out current) && current==pid)HideOne(h);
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
        sb.AppendLine("VR 1.6 · Windows "+Environment.OSVersion.Version);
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
        sb.Append("Si falta un atajo, usa el menú de VR. Al abrir ese menú, VR vuelve a pedir solo los atajos que faltan. Un doble clic en el icono recupera todas las ventanas.");
        return sb.ToString();
    }
    void Tell(string message){
#if TEST
        testNotices++;
        Console.WriteLine(message);
        return;
#else
        tray.ShowBalloonTip(3500,Title,message,ToolTipIcon.Info);
#endif
    }
    void Status(){
        count.Text="Ventanas ocultas ("+hidden.Count+")";
        string scope=target==null?"Minimizado normal":"Al minimizar · "+BrowserName(target.Pid);
        tray.Text="VR · "+scope+" · "+hidden.Count+" ocultas";
        release.Visible=target!=null;
        UpdateCommandLabels();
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
        if(!RequestState(item.H,item.Mode)){
            item.RestoreDeadline=0;
            Tell("Windows no pudo restaurar la ventana. "+RestoreHint());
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
                    Tell("La ventana no volvió a primer plano. Revisa la barra. "+RestoreHint());
                }
            } else if(visible && e.ObservedHidden){
                hidden.Remove(e);
            } else if(visible && now-e.Time>2000){
                // Evitar que una petición de ocultar tardía deje la ventana inaccesible.
                Tell("El navegador no confirmó la acción. VR intentará mantener visible la ventana.");
                e.Time=now;
                ShowOne(e,false);
            }
        }
        if(before!=hidden.Count) Status();
    }
    void WatchTarget(){
        if(!TargetValid())return;
        IntPtr h=target.H;
        if(!IsWindowVisible(h))return;
        bool minimized=IsIconic(h);
        if(minimized && !wasMinimized)HideOne(h);
        wasMinimized=minimized;
    }
    void ActionFor(int index){
        if(stopping)return;
        IntPtr current=GetForegroundWindow();
        if(index==2){ChooseWindow(current);return;}
        RefreshList();
        switch(index){
            case 0: HideOne(current); break;
            case 1:
                if(hidden.Count==0) Tell("No hay ventanas ocultas.");
                else ShowOne(hidden[hidden.Count-1],true);
                break;
        }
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
        if(stopping) return;
        stopping=true;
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
            Tell("Alguna ventana no responde. VR sigue abierto. Haz doble clic en el icono de VR para reintentar.");
            return;
        }
        hidden.Clear();
        timer.Stop();
        UnregisterCommands();
        tray.Visible=false;
        Application.ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            timer.Dispose();
            if(hidden.Count>0)RestoreAll();
            UnregisterCommands();
            tray.Dispose();
        }
        base.Dispose(disposing);
    }
    string RestoreHint(){
        return ids.Contains(2)?"Reintenta con Alt + K.":"Haz doble clic en el icono de VR para recuperar todo.";
    }
    bool TryRegister(int index){
        try{
#if TEST
            if(testRegistrationError==index)throw new System.ComponentModel.Win32Exception(5);
#endif
            return RegisterHotKey(Handle,index+1,HotkeyModifiers,KeysList[index]);
        }catch(ExternalException){return false;}
        catch(System.Security.SecurityException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    List<string> RegisterPending(){
        var unavailable=new List<string>();
        if(stopping)return unavailable;
        // No soltar ni registrar dos veces una combinación que ya funciona.
        for(int i=0;i<KeysList.Length;i++){
            if(ids.Contains(i+1))continue;
            if(TryRegister(i)){
                ids.Add(i+1);
            } else {
                unavailable.Add(Shortcut(i));
            }
        }
        UpdateCommandLabels();
        return unavailable;
    }
    void UnregisterCommands(){
        if(IsHandleCreated)foreach(int id in ids)UnregisterHotKey(Handle,id);
        ids.Clear();
    }
    void OpenMenu(){
        if(stopping)return;
        RegisterPending();
        PopulateChoices();
    }
    void StartTray(){
        Text=Title;
        ShowInTaskbar=false;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Icon=Icon;
        ContextMenuStrip menu=new ContextMenuStrip();
        count.Enabled=false;
        commands[0]=manual;
        commands[1]=new ToolStripMenuItem();
        commands[1].Click+=delegate{ActionFor(1);};
        commands[2]=choose;
        foreach(var command in commands){
            command.ShowShortcutKeys=false;
            menu.Items.Add(command);
        }
        menu.Items.Add(release);
        release.Click+=delegate{ReleaseTarget();};
        menu.Opening+=delegate{OpenMenu();};
        menu.Closed+=delegate{if(IsHandleCreated && !IsDisposed)BeginInvoke((MethodInvoker)delegate{if(!menu.Visible)ClearChoices();});};
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(count);
        menu.Items.Add("Comprobar compatibilidad…",null,delegate{
            MessageBox.Show(Diagnostics(),Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
        });
        menu.Items.Add("Recuperar todo y salir",null,delegate{Finish();});
        tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs ev){if(ev.Button==MouseButtons.Left && !stopping) RestoreAll();};
        Status();
#if !TEST
        tray.Visible=true;
#endif
        var unavailable=RegisterPending();
        timer.Interval=300;
        timer.Tick+=delegate{
            if(stopping){CheckExit();return;}
            if(hidden.Count>0)RefreshList();
            if(target!=null)WatchTarget();
        };
        timer.Start();
        if(unavailable.Count>0) Tell("Sin registrar · "+string.Join(", ",unavailable.ToArray())+". Clic derecho en VR para reintentar o usar el menú. Doble clic para recuperar todo.");
        else Tell("Alt + J oculta la ventana activa. Alt + K la recupera. Alt + Y activa o desactiva la ocultación al minimizar esta ventana.");
    }
    [STAThread] static void Main(){
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\VentanasRapidas_4724",out first)){
            if(!first){MessageBox.Show("Ya está en ejecución. Haz doble clic en el icono azul para recuperar todas las ventanas. Haz clic derecho en el icono azul junto al reloj para ver las opciones.",Title);return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var app=new Ventanas()){
                app.StartTray();
                Application.Run();
            }
        }
    }
}
