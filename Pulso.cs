using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Net;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

class Pulso:Form {
const string pm=@"C:\Program Files\NVIDIA Corporation\FrameViewSDK\bin\PresentMon_x64.exe";
const string nv=@"C:\Windows\System32\nvml.dll";
[DllImport(nv)] static extern int nvmlInit_v2();
[DllImport(nv)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr d);
[DllImport(nv)] static extern int nvmlDeviceGetTemperature(IntPtr d,int s,out uint t);
[DllImport(nv)] static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out ulong u);
[DllImport(nv)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d,out Mem m);
struct Mem{public ulong total,free,used;}
[DllImport("kernel32")]static extern bool GlobalMemoryStatusEx([In,Out] ulong[] a);
IntPtr gpu;
string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulsoFPS");
ComboBox games=new ComboBox(),past=new ComboBox();
Button start,auto;
Label state,advice;
NotifyIcon tray=new NotifyIcon();
Process target,reader;
StreamWriter writer;
string path,session;
List<double[]> data=new List<double[]>();
Dictionary<string,List<double>> frames=new Dictionary<string,List<double>>();
object gate=new object();
int col=-1,chain=-1;
HashSet<string> watch=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
HashSet<int> skip=new HashSet<int>();
Stopwatch clock=new Stopwatch();
double cpu,last;
Color mint=Color.FromArgb(81,233,195),ink=Color.FromArgb(15,20,32),panel=Color.FromArgb(30,39,57),gray=Color.FromArgb(169,186,210);
T Add<T>(T c,int x,int y,int w,int h,string txt) where T:Control{
c.SetBounds(x,y,w,h);c.Text=txt;c.ForeColor=ForeColor;c.BackColor=panel;
Controls.Add(c);return c;}
Label L(int x,int y,int w,int h,string txt){var l=Add(new Label(),x,y,w,h,txt);l.BackColor=ink;l.ForeColor=gray;return l;}
Button B(int x,int y,int w,string txt,Action click){
var b=Add(new Button(),x,y,w,36,txt);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;b.Click+=(s,e)=>click();return b;}
void Box(ComboBox c,int x,int y,int w){Add(c,x,y,w,32,"");c.DropDownStyle=ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;c.DropDownWidth=490;}
string Game{get{return games.Text.Split('|')[0].Trim();}}
int Pid{get{return games.Text.Contains("|")?int.Parse(games.Text.Split('|')[1]):0;}}
string Dir{get{return Path.Combine(root,Game);}}
public Pulso(){
Text="Pulso   •   Benchmarks";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
BackColor=ink;ForeColor=Color.White;Font=new Font("Segoe UI",10,FontStyle.Regular,GraphicsUnit.Point);
DoubleBuffered=true;ClientSize=new Size(952,680);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
Directory.CreateDirectory(root);
if(File.Exists(root+"\\auto.txt"))watch.UnionWith(File.ReadAllLines(root+"\\auto.txt"));
L(26,15,230,43,"PULSO").Font=new Font("Segoe UI",21,FontStyle.Bold);
B(454,18,154,"Requisitos Steam",Steam);
B(618,18,144,"Abrir histórico",()=>Process.Start(Directory.Exists(Dir)?Dir:root));
B(772,18,154,"Como interpretar",Help);
Box(games,26,77,310);games.SelectedIndexChanged+=(s,e)=>{if(target==null)History();};
B(346,73,98,"Atualizar",()=>{if(target==null)RefreshGames();});
auto=B(454,73,154,"Automático",Toggle);
B(618,73,144,"Cadastrar .exe",Register);
start=B(772,73,154,"Start",()=>{if(target!=null)Stop();else Begin(Pid);});
start.BackColor=mint;start.ForeColor=ink;start.Font=new Font(Font,FontStyle.Bold);
state=L(26,123,900,28,"Selecione o processo do jogo aberto e clique em Start.");
L(26,468,138,32,"Sessões locais");
Box(past,166,465,442);past.SelectedIndexChanged+=(s,e)=>LoadPast();
B(618,462,144,"Pasta do jogo",()=>{if(Directory.Exists(Dir))Process.Start(Dir);else MessageBox.Show("Ainda sem sessões.");});
B(772,462,154,"Modo admin",Elevate);
advice=L(26,512,900,157,"");
tray.Icon=Icon;tray.Text="Pulso • clique duas vezes para abrir";tray.Visible=true;
tray.DoubleClick+=(s,e)=>Restore();
var menu=new ContextMenuStrip();menu.Items.Add("Abrir",null,(s,e)=>Restore());menu.Items.Add("Stop",null,(s,e)=>Stop());menu.Items.Add("Sair",null,(s,e)=>Close());tray.ContextMenuStrip=menu;
Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
FormClosing+=(s,e)=>{Stop();tray.Dispose();};
InitGpu();RefreshGames();
var timer=new Timer{Interval=1000};timer.Tick+=(s,e)=>Tick();timer.Start();
}
void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
void InitGpu(){try{if(nvmlInit_v2()==0)nvmlDeviceGetHandleByIndex_v2(0,out gpu);}catch{}}
void Elevate(){if(target!=null){MessageBox.Show("Clique em Stop primeiro.");return;}
try{Process.Start(new ProcessStartInfo(Application.ExecutablePath){Verb="runas",UseShellExecute=true});Close();}catch{}}
void RefreshGames(string prefer=""){
string old=games.Text;games.Items.Clear();
var list=new List<string>();
foreach(var p in Process.GetProcesses())using(p)try{if(p.MainWindowHandle!=IntPtr.Zero&&p.Id!=Process.GetCurrentProcess().Id||watch.Contains(p.ProcessName)||p.Id.ToString()==prefer)list.Add(p.ProcessName+" | "+p.Id);}catch{}
list.Sort();games.Items.AddRange(list.ToArray());
foreach(string n in Directory.GetDirectories(root).Select(Path.GetFileName).Union(watch))if(!list.Any(v=>v.StartsWith(n+" | ")))games.Items.Add(n);
int i=prefer==""?games.Items.IndexOf(old):games.Items.Cast<string>().ToList().FindIndex(v=>v.EndsWith("| "+prefer)||v==prefer);
if(games.Items.Count>0)games.SelectedIndex=Math.Max(0,i);else History();}
void Register(){if(target!=null)return;using(var f=new OpenFileDialog{Filter="Executável|*.exe"})if(f.ShowDialog()==DialogResult.OK){
string n=Path.GetFileNameWithoutExtension(f.FileName);if(n=="."||n==".."||n=="")return;watch.Add(n);SaveWatch();RefreshGames(n);state.Text="Auto ativo para "+n+". Mantenha o Pulso aberto ou minimizado.";}}
void SaveWatch(){File.WriteAllLines(root+"\\auto.txt",watch);auto.Text=watch.Contains(Game)?"Auto • ligado":"Auto • desligado";}
void Toggle(){if(Game=="")return;if(!watch.Remove(Game)){watch.Add(Game);skip.Remove(Pid);}SaveWatch();}
void History(){auto.Text=watch.Contains(Game)?"Auto • ligado":"Auto • desligado";past.Items.Clear();data.Clear();
if(Game!=""&&Directory.Exists(Dir))past.Items.AddRange(Directory.GetFiles(Dir,"*.csv").Select(Path.GetFileNameWithoutExtension).OrderByDescending(x=>x).ToArray());
if(past.Items.Count>0)past.SelectedIndex=0;Analyze();Invalidate();}
void LoadPast(){if(target!=null||past.SelectedIndex<0)return;data.Clear();
try{foreach(var line in File.ReadLines(Path.Combine(Dir,past.Text+".csv")).Skip(1)){var r=line.Split(';').Select(x=>double.Parse(x,CultureInfo.InvariantCulture)).ToArray();if(r.Length==11)data.Add(r);}}catch{state.Text="Leitura incompleta do CSV.";}Analyze();Invalidate();}
Process Run(string args,bool capture){
var p=new Process{StartInfo=new ProcessStartInfo(pm,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=capture}};
if(capture)p.OutputDataReceived+=(s,e)=>{if(e.Data!=null)Parse(p,e.Data);};
if(capture)reader=p;p.Start();if(capture)p.BeginOutputReadLine();return p;}
void Parse(Process p,string line){
var a=line.Split(',');lock(gate){if(reader!=p)return;
if(col<0){col=Array.FindIndex(a,x=>x.Trim().Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase));chain=Array.FindIndex(a,x=>x.Trim()=="SwapChainAddress");return;}
double ms;if(a.Length<=Math.Max(col,chain)||!double.TryParse(a[col],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||ms<=0)return;
string key=chain<0?"main":a[chain];if(!frames.ContainsKey(key))frames[key]=new List<double>();frames[key].Add(ms);}}
void Begin(int id){
if(id==0){state.Text="Abra o jogo, clique em Atualizar e selecione o processo com PID.";return;}
try{target=Process.GetProcessById(id);if(target.ProcessName!=Game)throw new Exception("Atualize a lista de processos.");
Directory.CreateDirectory(Dir);path=Path.Combine(Dir,DateTime.Now.ToString("yyyy-MM-dd   HH-mm-ss-fff")+".csv");
writer=new StreamWriter(path);writer.AutoFlush=true;writer.WriteLine("s;FPS;ms_medio;ms_p99;ms_max;CPU_processo_pct;RAM_processo_GiB;GPU_pct;VRAM_pct;GPU_C;RAM_sistema_pct");
}catch(Exception ex){target=null;state.Text=ex.Message;skip.Add(id);return;}
games.Enabled=past.Enabled=false;past.SelectedIndex=-1;data.Clear();start.Text="Stop";last=0;cpu=Cpu();clock.Restart();
session="Pulso"+Guid.NewGuid().ToString("N");frames.Clear();col=-1;
try{Run("--session_name "+session+" --process_id "+id+" --output_stdout --no_console_stats --v1_metrics --no_track_gpu --no_track_input --no_track_display --terminate_on_proc_exit",true);}catch{reader=null;}
state.Text="Gravando • "+Game;Analyze();Invalidate();}
double Cpu(){try{return target.TotalProcessorTime.TotalSeconds;}catch{return -1;}}
void Stop(){
if(target==null)return;skip.Add(target.Id);target.Dispose();target=null;
var p=reader;lock(gate)reader=null;
if(p!=null)try{if(!p.HasExited)Run("--session_name "+session+" --terminate_existing_session",false);p.Dispose();}catch{}
writer.Dispose();games.Enabled=past.Enabled=true;start.Text="Start";state.Text="Sessão salva • "+Game;History();}
int ticks;
void Tick(){
if(target==null){if(++ticks%3==0)foreach(var n in watch)foreach(var p in Process.GetProcessesByName(n))using(p){if(skip.Contains(p.Id))continue;RefreshGames(p.Id.ToString());if(Pid==p.Id)Begin(p.Id);return;}return;}
if(target.HasExited){Stop();return;}
var r=Enumerable.Repeat(-1d,11).ToArray();double now=r[0]=clock.Elapsed.TotalSeconds,c=Cpu();
if(cpu>=0&&c>=cpu)r[5]=100*(c-cpu)/(now-last)/Environment.ProcessorCount;cpu=c;last=now;
try{target.Refresh();r[6]=target.WorkingSet64/1073741824d;}catch{}
ulong[] ram=new ulong[8];ram[0]=64;if(GlobalMemoryStatusEx(ram)&&ram[1]>0)r[10]=100-100d*ram[2]/ram[1];
if(gpu!=IntPtr.Zero)try{uint t;ulong u;Mem m;
if(nvmlDeviceGetTemperature(gpu,0,out t)==0)r[9]=t;
if(nvmlDeviceGetUtilizationRates(gpu,out u)==0)r[7]=(uint)u;
if(nvmlDeviceGetMemoryInfo(gpu,out m)==0&&m.total>0)r[8]=100d*m.used/m.total;}catch{}
List<double> f;
lock(gate){f=frames.Values.OrderByDescending(x=>x.Count).FirstOrDefault();frames.Clear();}
if(f!=null){f.Sort();r[2]=f.Average();r[1]=1000/r[2];r[3]=f[(int)Math.Ceiling(.99*f.Count)-1];r[4]=f.Last();}
data.Add(r);
try{writer.WriteLine(string.Join(";",r.Select(x=>x.ToString("0.####",CultureInfo.InvariantCulture))));}catch{Stop();state.Text="Falha de gravação. Verifique o espaço livre.";return;}
state.Text="●   "+Game+"    "+clock.Elapsed.ToString(@"hh\:mm\:ss")+"    •    "+(reader==null||reader.HasExited?"PresentMon indisponível. Tente Modo admin. Sensores ativos.":f==null?"Sem quadros recebidos neste intervalo.":"Capturando quadros e sensores");
if(Visible){Analyze();Invalidate();}}
string V(double n){return n<0?"—":n.ToString("0.#");}
double Avg(int i){return data.Where(x=>x[i]>=0).Select(x=>x[i]).DefaultIfEmpty(-1).Average();}
void Analyze(){
var valid=data.Where(x=>x[1]>0).ToList();
string msg="MEDIÇÕES    "+data.Count+" amostras   •   "+valid.Count+" com quadros   •   FPS médio dos intervalos "+V(Avg(1))+"   •   Maior intervalo "+V(valid.Select(x=>x[4]).DefaultIfEmpty(-1).Max())+" ms";
string h=valid.Count<5?"Poucos intervalos com quadros para avaliar o desempenho.":Avg(7)>=95?"GPU muito ocupada. Reduza a resolução e compare a mesma cena.":Avg(5)>80?"CPU do jogo muito ocupada. Teste menos NPCs ou menor distância de visão.":"Sem limite claro. Verifique V-Sync, limite de FPS e carga por núcleo.";
if(Avg(8)>90)h+=" VRAM alta. Teste texturas menores.";
if(Avg(10)>90)h+=" RAM alta. Verifique paginação.";
int spikes=valid.Count(x=>x[4]>Math.Max(33,2*x[2]));
advice.Text=msg+"\n\nHIPÓTESES    "+h+"\n\n"+spikes+" intervalos com pico (> 33 ms e > 2× a média local). Repita o trajeto. Se melhorar, shaders ou cache de arquivos são possibilidades. Picos isolados não identificam a causa.";}
protected override void OnPaint(PaintEventArgs e){
base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
var row=data.LastOrDefault();int[] ids={1,2,3,5,6,7,8,9};
string[] names={"FPS","Média • ms","P99 • ms","CPU jogo %","RAM GiB","GPU %","VRAM %","GPU °C"};
using(var bg=new SolidBrush(panel))using(var b=new SolidBrush(gray))using(var hi=new SolidBrush(mint))using(var font=new Font("Segoe UI",16,FontStyle.Bold))
{
for(int i=0;i<8;i++){int x=26+i*113;g.FillRectangle(bg,x,157,107,81);g.DrawString(names[i],Font,b,x+7,166);g.DrawString(row==null?"—":V(row[ids[i]]),font,i<3?hi:Brushes.White,x+7,191);}
g.FillRectangle(bg,26,253,900,192);
g.DrawString("Frametime médio   /   últimos 120 intervalos em ms",Font,hi,42,266);g.DrawString("P99 por intervalo",Font,Brushes.Orange,760,266);
var a=data.Skip(Math.Max(0,data.Count-120)).ToArray();double top=Math.Max(20,a.Select(x=>x[3]).DefaultIfEmpty(0).Max());
for(int j=0;j<=2;j++){int y=304+j*57;g.DrawString(V(top*(2-j)/2),Font,b,39,y-10);g.DrawLine(Pens.DarkSlateGray,98,y,906,y);}
foreach(int k in new[]{3,2})using(var pen=new Pen(k==2?mint:Color.Orange,2))
for(int i=1;i<a.Length;i++)if(a[i-1][k]>=0&&a[i][k]>=0)g.DrawLine(pen,98+(i-1)*6.78f,418-(float)(114*a[i-1][k]/top),98+i*6.78f,418-(float)(114*a[i][k]/top));
if(!a.Any(x=>x[1]>0))g.DrawString("Aguardando dados de quadros",Font,b,392,338);
}}
void Help(){MessageBox.Show(@"Start mede o processo selecionado. Auto acompanha o nome do executável a cada 3 s enquanto o Pulso estiver aberto. Minimize para a bandeja. Stop ignora essa instância até reiniciar o jogo. X encerra o aplicativo.

Os cartões mostram a última amostra. O PresentMon lê eventos do Windows sem injetar código. Usamos os intervalos entre apresentações da cadeia mais ativa por lote, não o tempo até a tela. FPS = 1000 / média em ms. P99 é o percentil 99 do lote. A entrega pode vir em blocos, com atraso ou perdas. Menus, Alt+Tab e múltiplas janelas podem distorcer resultados. — ou -1 no CSV significa ausência de leitura.

CPU é a parcela do processo em todos os núcleos. Uma thread pode limitar o jogo mesmo com média baixa. RAM do jogo é o conjunto residente. GPU, VRAM e temperatura GPU são globais da primeira placa NVIDIA. Temperatura da CPU indisponível. Uso alto não prova limitação térmica ou falta de memória.

Compare sessões com a mesma cena e uma mudança por vez. Para texturas, procure queda nos picos junto com redução de VRAM. Para shaders, compare primeira passagem e repetição. Não medimos compilação, transferências ou paginação diretamente. Respeite restrições do jogo e do anti-cheat.","Guia do Pulso");}
public class Item{public string name{get;set;}public int id{get;set;}public override string ToString(){return name+"  ·  "+id;}}
public class Results{public Item[] items{get;set;}}
static async Task<string> Get(string url){using(var w=new WebClient()){w.Headers[HttpRequestHeader.UserAgent]="Pulso/1.0";w.Encoding=System.Text.Encoding.UTF8;return await Task.Run(()=>w.DownloadString(url)).ConfigureAwait(false);}}
static string Plain(object html){return html==null?"Não informado":WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html.ToString(),@"<br\s*/?>|<li[^>]*>","\r\n"),"<[^>]+>","")).Trim();}
void Steam(){
var f=new Form{Text="Steam   /   Requisitos para PC",ClientSize=new Size(690,560),StartPosition=FormStartPosition.CenterParent,Font=Font,BackColor=ink,ForeColor=ForeColor};
var q=new TextBox{Text=Game,Bounds=new Rectangle(17,18,490,30)};
var go=new Button{Text="Buscar",Bounds=new Rectangle(520,15,150,32),BackColor=panel};
var list=new ComboBox{Bounds=new Rectangle(17,61,653,30),DropDownStyle=ComboBoxStyle.DropDownList};
var result=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(17,105,653,345),Text="Digite o título comercial e clique em Buscar. Apenas o texto pesquisado e a seleção são enviados à Steam.",BackColor=panel,ForeColor=ForeColor};
var link=new Button{Bounds=new Rectangle(17,463,653,33),BackColor=panel,Enabled=false,Text="Fonte • Loja Steam"};
var note=new Label{Bounds=new Rectangle(17,505,655,53),Text="Dados da página do produto. A busca brasileira pode omitir jogos e edições. Requisitos não garantem FPS nem diagnosticam gargalos."};
f.Controls.AddRange(new Control[]{q,go,list,result,link,note});f.AcceptButton=go;
var js=new JavaScriptSerializer();string url="";
link.Click+=(s,e)=>Process.Start(url);
go.Click+=async(s,e)=>{if(q.Text.Trim()=="")return;go.Enabled=link.Enabled=false;list.Items.Clear();result.Text="Buscando…";
try{var hits=js.Deserialize<Results>(await Get("https://store.steampowered.com/api/storesearch/?l=brazilian&cc=BR&term="+Uri.EscapeDataString(q.Text.Trim()))).items;
list.Items.AddRange(hits);result.Text=hits.Length==0?"Nenhum resultado. Tente outro título.":"Selecione uma edição.";if(hits.Length>0)list.SelectedIndex=0;}
catch{result.Text="Busca indisponível. Verifique a conexão.";}finally{go.Enabled=true;}};
list.SelectedIndexChanged+=async(s,e)=>{var it=list.SelectedItem as Item;if(it==null)return;
link.Enabled=false;result.Text="Consultando…";string id=it.id.ToString();
try{dynamic obj=js.DeserializeObject(await Get("https://store.steampowered.com/api/appdetails?appids="+id+"&l=brazilian&cc=BR"));
if(list.SelectedItem!=it)return;
var req=obj[id]["data"]["pc_requirements"] as Dictionary<string,object>;
string body="";
foreach(var key in new[]{"minimum","recommended"}){object v;string t=req!=null&&req.TryGetValue(key,out v)?Plain(v):"";
body+=(key=="minimum"?"MÍNIMOS":"RECOMENDADOS")+"\r\n"+(string.IsNullOrWhiteSpace(t)?"Não informado":t)+"\r\n\r\n";}
result.Text=body;url="https://store.steampowered.com/app/"+id+"/";link.Text="Abrir fonte   •   "+url;link.Enabled=true;}
catch{if(list.SelectedItem==it)result.Text="Ficha indisponível nesta região ou formato.";}};f.ShowDialog(this);}
[STAThread]static void Main(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();Application.Run(new Pulso());}
}

