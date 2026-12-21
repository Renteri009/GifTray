using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;

public class GifMenu : Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GifTray");
    static string fav=Path.Combine(root,"Favorites"), cache=Path.Combine(root,"Cache"), keyfile=Path.Combine(root,"api.dat");
    static Color surface=Color.FromArgb(42,44,57), accent=Color.FromArgb(94,78,220);
    TextBox query=new TextBox();
    Label status=new Label(), pageLabel=new Label(), provider=new Label();
    Button prev,next,online,local;
    PictureBox[] cells=new PictureBox[6];

    NotifyIcon tray=new NotifyIcon();
    List<GifItem> items=new List<GifItem>();
    IntPtr target;
    int page, generation;
    bool busy,registered,remote;
    string shortcut="Ctrl + Alt + G";
    [STAThread] static void Main(){
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"Local\\GifTray_Renteri_1",out first)){
            if(!first){MessageBox.Show("GifTray уже работает. Откройте меню через значок в трее.");return;}
            Application.EnableVisualStyles();
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit=10;
            try {using(var menu=new GifMenu()){ if(!Environment.GetCommandLineArgs().Contains("--tray")) menu.Open(false); Application.Run(); }}
            catch(Exception ex){MessageBox.Show(ex.Message,"GifTray");}
        }
    }
    T Put<T>(T c,int x,int y,int w,int h,string title) where T:Control{
        c.SetBounds(x,y,w,h); c.Text=title; Controls.Add(c);return c;
    }
    Button Btn(string text,int x,int y,int w,Action action){
        var b=Put(new Button{FlatStyle=FlatStyle.Flat,BackColor=surface,Cursor=Cursors.Hand},x,y,w,32,text);
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{if(!busy)action();};return b;
    }
    public GifMenu(){

        try{Directory.CreateDirectory(fav); Directory.CreateDirectory(cache);}
        catch(UnauthorizedAccessException){
            root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
            fav=Path.Combine(root,"Favorites");cache=Path.Combine(root,"Cache");keyfile=Path.Combine(root,"api.dat");
            Directory.CreateDirectory(fav); Directory.CreateDirectory(cache);
        }
        foreach(var f in Directory.GetFiles(cache,"*.gif"))try{if(File.GetLastWriteTime(f)<DateTime.Now.AddDays(-2)) File.Delete(f);}catch{}
        try{if(File.Exists(keyfile))Catalog.ApiKey=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(keyfile),null,DataProtectionScope.CurrentUser));}catch{}
        Text="GifTray"; AutoScaleMode=AutoScaleMode.None; Font=new Font("Segoe UI",10);
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true; KeyPreview=true;
        StartPosition=FormStartPosition.Manual; ClientSize=new Size(610,478);
        BackColor=Color.FromArgb(24,25,35);ForeColor=Color.White;
        registered=RegisterHotKey(Handle,1,0x4003,71);
        if(!registered){registered=RegisterHotKey(Handle,1,0x4006,71);shortcut=registered?"Ctrl + Shift + G":"Откройте через трей";}
        Put(new Label{Font=new Font("Segoe UI",15,FontStyle.Bold)},16,10,108,36,"GifTray");
        Put(new Label{ForeColor=Color.LightSteelBlue},132,21,190,25,shortcut);
        Btn("Ключ KLIPY",324,12,112,Settings);
        Btn("＋ Файлы",444,12,106,Import);
        Btn("×",558,12,36,Hide);
        Put(new Panel{BackColor=surface},16,56,472,36,"");
        Put(query,26,62,450,26,"");query.BringToFront();query.MaxLength=2048;query.Font=new Font("Segoe UI",12);
        query.BackColor=surface;query.ForeColor=Color.White;query.BorderStyle=BorderStyle.None;
        Btn("Найти",496,58,98,Search).BackColor=accent;
        local=Btn("Мои GIF",16,103,102,()=>{query.Clear();Local("");});
        online=Btn("В сети",126,103,92,Search);
        Btn("KLIPY ↗",226,103,96,Website);
        Put(provider,333,110,260,24,"");provider.TextAlign=ContentAlignment.TopRight;provider.ForeColor=Color.LightSteelBlue;
        for(int i=0;i<6;i++){
            int n=i;
            var p=cells[i]=Put(new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=surface,Cursor=Cursors.Hand},16+i%3*195,147+i/3*135,187,127,"");
            p.MouseClick+=(s,e)=>{if(p.Image!=null)Choose(n,e.Button==MouseButtons.Right);};
            p.MouseEnter+=(s,e)=>p.BackColor=accent;
            p.MouseLeave+=(s,e)=>p.BackColor=surface;
        }
        Put(status,16,422,428,54,"");status.ForeColor=Color.FromArgb(205,210,231);
        prev=Btn("‹",448,425,38,()=>{page--;Render();});
        Put(pageLabel,486,432,70,25,"");pageLabel.TextAlign=ContentAlignment.TopCenter;
        next=Btn("›",556,425,38,()=>{page++;Render();});
        query.TextChanged+=(s,e)=>{if(!remote && !busy && Visible && query.Text.Length<100)Local(query.Text.Trim());};
        query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(!busy)Search();}};
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Hide();}};
        FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        VisibleChanged+=(s,e)=>{if(!Visible){generation++;ClearImages();busy=false;}};
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
        tray.Text="GifTray   "+shortcut;
        tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Открыть  "+shortcut,(s,e)=>Open(false)),new MenuItem("Папка избранного",(s,e)=>Process.Start(fav)),new MenuItem("Выход",(s,e)=>Application.ExitThread())});
        tray.DoubleClick+=(s,e)=>Open(false);tray.Visible=true;
    }
    protected override void Dispose(bool disposing){
        if(disposing){if(registered && IsHandleCreated)UnregisterHotKey(Handle,1);tray.Dispose();ClearImages();}
        base.Dispose(disposing);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312 && m.WParam==(IntPtr)1){if(Visible && ContainsFocus)Hide();else Open(true);return;}base.WndProc(ref m);
    }
    void Open(bool capture){
        if(busy)return;
        target=capture?Paste.Capture():IntPtr.Zero;
        var a=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(a.Left+(a.Width-Width)/2,a.Top+(a.Height-Height)/2);
        Show();Activate();SetForegroundWindow(Handle);query.Focus();query.SelectAll();
        if(!remote || items.Count==0){query.Clear();Local("");}else Render();
        if(!registered)status.Text="Обе комбинации заняты. Используйте значок в трее.";
    }
    void Local(string term){
        var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Reactions");
        items=Directory.GetFiles(fav,"*.gif").OrderByDescending(File.GetLastWriteTimeUtc)
            .Concat(Directory.Exists(dir)?Directory.GetFiles(dir,"*.gif"):new string[0])
            .Where(f=>Path.GetFileName(f).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
            .Select(f=>new GifItem{Url=f,Preview=f,Title=Path.GetFileNameWithoutExtension(f)}).ToList();
        page=0;remote=false;Render();
    }
    static void EnsureUI(){
        if(!(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext))
            System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    async void Search(){
        EnsureUI();
        string q=query.Text.Trim();int ticket=++generation;
        ClearImages();prev.Enabled=next.Enabled=false;items.Clear();pageLabel.Text="";
        status.Text="Ищу GIF…";remote=true;
        try{
            var result=await Task.Run(()=>q.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?new List<GifItem>{Catalog.FromPage(q)}:Catalog.Search(q));
            if(ticket!=generation)return;
            items=result.Where(i=>i!=null).ToList();page=0;Render();
        }catch(Exception ex){if(ticket==generation)status.Text=(ex is IOException || ex is ArgumentException)?ex.Message:"Поиск недоступен. Проверьте сеть и ключ или откройте KLIPY ↗ и вставьте адрес GIF в поиск.";}
    }
    void ClearImages(){
        foreach(var p in cells)if(p!=null){var img=p.Image;p.Image=null;if(img!=null){var stream=img.Tag as Stream;img.Dispose();if(stream!=null)stream.Dispose();}}
    }
    void Render(){
        int ticket=++generation;ClearImages();
        provider.Text=string.IsNullOrWhiteSpace(Catalog.ApiKey)?"Поиск через Tenor":"Powered by KLIPY";
        local.BackColor=remote?surface:accent;online.BackColor=remote?accent:surface;
        prev.Enabled=page>0;next.Enabled=(page+1)*6<items.Count;
        pageLabel.Text=items.Count==0?"—":(page+1)+" / "+((items.Count+5)/6);
        status.Text=items.Count==0?(remote?"Ничего не найдено. Попробуйте другой запрос.":"В «Мои GIF» совпадений нет. Нажмите Enter для поиска в сети."):"ЛКМ — "+(target==IntPtr.Zero?"скопировать файл":"вставить файл")+"   •   ПКМ — в избранное\nВведите запрос или адрес GIF и нажмите Enter";
        for(int i=0;i<6;i++)if(page*6+i<items.Count)Preview(cells[i],items[page*6+i],ticket);
    }
    static byte[] ReadGif(string source){
        const int limit=25*1024*1024;
        byte[] data;
        if(Path.IsPathRooted(source)){
            if(new FileInfo(source).Length>limit)throw new IOException();
            data=File.ReadAllBytes(source);
        }else{
            if(!Catalog.IsMediaUrl(source))throw new IOException();
            var r=(HttpWebRequest)WebRequest.Create(source);
            r.AllowAutoRedirect=false;r.Timeout=15000;r.ReadWriteTimeout=15000;r.UserAgent="GifTray/1.0";
            using(var res=(HttpWebResponse)r.GetResponse())
            using(var input=res.GetResponseStream())
            using(var output=new MemoryStream()){
                if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>limit)throw new IOException();
                var b=new byte[32768];int n;
                while((n=input.Read(b,0,b.Length))>0){if(output.Length+n>limit)throw new IOException();output.Write(b,0,n);}
                data=output.ToArray();
            }
        }
        if(data.Length<14 || !new[]{"GIF87a","GIF89a"}.Contains(Encoding.ASCII.GetString(data,0,6)) ||
            (long)BitConverter.ToUInt16(data,6)*BitConverter.ToUInt16(data,8)>5000000)throw new InvalidDataException();
        return data;
    }
    void Preview(PictureBox p,GifItem item,int ticket){
        Task.Run(()=>{
            byte[] data=null;
            try{data=ReadGif(item.Preview);}catch{if(item.Preview!=item.Url)try{data=ReadGif(item.Url);}catch{}}
            try{BeginInvoke(new Action(()=>ShowGif(p,data,ticket)));}catch(InvalidOperationException){}
        });
    }
    void ShowGif(PictureBox p,byte[] data,int ticket){
        try{

            if(ticket!=generation || IsDisposed)return;
            var stream=new MemoryStream(data);
            var image=Image.FromStream(stream);image.Tag=stream;p.Image=image;

        }catch{if(ticket==generation && !IsDisposed)status.Text="Часть GIF не загрузилась. Проверьте сеть или выберите другую GIF.";}
    }
    static string SaveGif(string source,string folder){
        byte[] data=ReadGif(source);
        using(var stream=new MemoryStream(data))using(var img=Image.FromStream(stream,true,true)){
            if(img.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Gif.Guid)throw new InvalidDataException();
        }
        string id;using(var hash=SHA256.Create())id=BitConverter.ToString(hash.ComputeHash(data),0,8).Replace("-","");
        string name=Path.IsPathRooted(source) && folder==fav?Path.GetFileNameWithoutExtension(source):"GIF";
        if(name.Length>60)name=name.Substring(0,60);
        string path=Path.Combine(folder,name.EndsWith("-"+id)?name+".gif":name+"-"+id+".gif");
        if(!File.Exists(path))File.WriteAllBytes(path,data);
        return path;
    }
    async void Choose(int n,bool save){
        EnsureUI();
        if(busy||page*6+n>=items.Count)return;
        var item=items[page*6+n];int ticket=generation;
        busy=true;status.Text="Готовлю файл…";
        try{
            string path=await Task.Run(()=>SaveGif(item.Url,save?fav:cache));
            if(ticket!=generation||!Visible)return;
            if(save){status.Text="Сохранено в «Мои GIF».";return;}
            if(!ContainsFocus){status.Text="Файл готов. Нажмите на GIF ещё раз для вставки.";return;}
            var dest=target;Hide();
            if(!Paste.Insert(dest,path))tray.ShowBalloonTip(3000,"GifTray","Файл скопирован. Нажмите Ctrl+V в чате.",ToolTipIcon.Info);
        }catch{
            if(Visible && ticket==generation)status.Text="Не удалось открыть GIF. Проверьте формат, сеть и размер (до 25 МБ).";
            else if(!Visible && !IsDisposed && ticket==generation-1)tray.ShowBalloonTip(3000,"GifTray","Не удалось скопировать файл. Повторите выбор.",ToolTipIcon.Warning);
        }finally{if(ticket==generation)busy=false;}
    }
    void Import(){
        using(var d=new OpenFileDialog{Filter="GIF (*.gif)|*.gif",Multiselect=true}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            int failed=0;
            foreach(var f in d.FileNames)try{SaveGif(f,fav);}catch{failed++;}
            query.Clear();Local("");if(failed>0)status.Text="Пропущено файлов: "+failed+". Проверьте формат и размер.";
        }
    }
    void Website(){
        string q=query.Text.Trim();
        if(q.Contains("://")||q.Length>250)q="";
        try{Process.Start("https://klipy.com/"+(q==""?"":"explore/"+Uri.EscapeDataString(q.Replace(' ','-'))));}catch{status.Text="Откройте klipy.com в браузере.";}
    }
    void Settings(){
        using(var d=new Form{Text="Поиск KLIPY",ClientSize=new Size(435,162),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,BackColor=BackColor,ForeColor=ForeColor}){
            var note=new Label{Left=14,Top=12,Width=405,Height=48,Text="Введите ключ API KLIPY для поиска по каталогу Discord.\nОставьте поле пустым для поиска через Tenor."};
            var box=new TextBox{Left=14,Top=65,Width=405,UseSystemPasswordChar=true,Text=Catalog.ApiKey};
            var link=new Button{Left=14,Top=110,Width=158,Height=34,Text="Получить ключ ↗",BackColor=surface,FlatStyle=FlatStyle.Flat};
            link.Click+=(s,e)=>{try{Process.Start("https://klipy.com/migrate");}catch{}};
            var ok=new Button{Left=268,Top=110,Width=150,Height=34,Text="Сохранить",BackColor=accent,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
            d.Controls.AddRange(new Control[]{note,box,link,ok});d.AcceptButton=ok;
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{
                string k=box.Text.Trim();
                if(k=="")File.Delete(keyfile);else File.WriteAllBytes(keyfile,ProtectedData.Protect(Encoding.UTF8.GetBytes(k),null,DataProtectionScope.CurrentUser));
                Catalog.ApiKey=k;Local("");
            }catch{status.Text="Не удалось сохранить ключ.";}
        }
    }
}




