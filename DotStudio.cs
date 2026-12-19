using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading.Tasks;

public class Layer { public string name {get;set;} public bool visible {get;set;} public string[] pixels {get;set;} }
public class Project { public int width {get;set;} public int height {get;set;} public string revision {get;set;} public List<string> palette {get;set;} public List<Layer> layers {get;set;} }
public class PixelView:Control {
 public Studio owner; public int zoom=16; public bool grid=true; public PixelView(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(25,29,39);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(owner==null||owner.doc==null)return;
  var p=owner.doc;int x0=Math.Max(0,e.ClipRectangle.Left/zoom),y0=Math.Max(0,e.ClipRectangle.Top/zoom);
  int x1=Math.Min(p.width,(e.ClipRectangle.Right+zoom-1)/zoom),y1=Math.Min(p.height,(e.ClipRectangle.Bottom+zoom-1)/zoom);
  var visible=p.layers.Where(l=>l.visible).Reverse().ToArray();
  var brushes=new Dictionary<string,SolidBrush>(StringComparer.OrdinalIgnoreCase);
  using(var light=new SolidBrush(Color.FromArgb(48,54,67)))using(var dark=new SolidBrush(Color.FromArgb(40,45,57))){
   try{for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
    int i=y*p.width+x;string c=null;foreach(var l in visible){c=l.pixels[i];if(c!=null)break;}
    SolidBrush b;if(c==null)b=((x+y)%2==0)?light:dark;
    else if(!brushes.TryGetValue(c,out b)){b=new SolidBrush(ColorTranslator.FromHtml(c));brushes.Add(c,b);}
    e.Graphics.FillRectangle(b,x*zoom,y*zoom,zoom,zoom);
   }}finally{foreach(var b in brushes.Values)b.Dispose();}
  }
  if(!owner.selection.IsEmpty){var r=owner.selection;using(var pen=new Pen(Color.White,2)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;e.Graphics.DrawRectangle(pen,r.X*zoom,r.Y*zoom,r.Width*zoom-1,r.Height*zoom-1);}}
  if(grid&&zoom>=8)using(var pen=new Pen(Color.FromArgb(65,14,18,26))){
   for(int x=x0;x<=x1;x++)e.Graphics.DrawLine(pen,x*zoom,y0*zoom,x*zoom,y1*zoom);
   for(int y=y0;y<=y1;y++)e.Graphics.DrawLine(pen,x0*zoom,y*zoom,x1*zoom,y*zoom);
  }
 }
}
public class Studio:Form {
 public Project doc; public Rectangle selection=Rectangle.Empty; string[] copied; int copyWidth,copyHeight; bool selecting; PixelView canvas; Panel viewport; FlowLayoutPanel palette; ListBox layers; Label status,meta; ComboBox tool,zoomBox,sizeBox; NumericUpDown widthBox,heightBox,scaleBox; TextBox prompt,model; Button generate; CheckBox visible; string selected="#6C5CE7",beforeStroke; int layerIndex=0,lastX=-1,lastY=-1,startX=-1,startY=-1; bool drawing=false,binding=false,busy=false,mirrorX=false,mirrorY=false; Stack<string> undo=new Stack<string>(),redo=new Stack<string>(); JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16000000}; System.Windows.Forms.Timer timer;
 static string home=Environment.GetEnvironmentVariable("DOTSTUDIO_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DotStudio"); static string state=Path.Combine(home,"project.json"); Color bg=Color.FromArgb(22,26,35),panelBg=Color.FromArgb(31,36,48),fg=Color.FromArgb(228,234,245);
 public Studio(){Directory.CreateDirectory(home);Text="Dot Studio — 고정 격자 픽셀 에디터";MinimumSize=new Size(1000,740);Size=new Size(1360,900);StartPosition=FormStartPosition.CenterScreen;BackColor=bg;ForeColor=fg;Font=new Font("맑은 고딕",10);KeyPreview=true;
 var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(18)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,310));root.RowStyles.Add(new RowStyle(SizeType.Absolute,94));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));Controls.Add(root);
 var header=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0)};header.RowStyles.Add(new RowStyle(SizeType.Absolute,40));header.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.Controls.Add(header,0,0);root.SetColumnSpan(header,2);
 var heading=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};heading.Controls.Add(new Label {Text="DOT STUDIO",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true});heading.Controls.Add(new Label {Text="고정 격자 · 로컬 AI · MCP",AutoSize=true,Margin=new Padding(25,17,0,0)});header.Controls.Add(heading,0,0);
 var files=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};files.Controls.Add(Btn("프로젝트 열기",LoadProject,120));files.Controls.Add(Btn("다른 이름 저장",SaveProject,130));files.Controls.Add(Btn("이미지 가져오기",ImportImage,130));files.Controls.Add(new Label {Text="PNG 배율",AutoSize=true,Margin=new Padding(18,10,5,0)});scaleBox=Num(1,32,8,60);files.Controls.Add(scaleBox);files.Controls.Add(Btn("PNG 내보내기",ExportPng,130));header.Controls.Add(files,0,1);
 var center=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0,0,18,0)};center.RowStyles.Add(new RowStyle(SizeType.Absolute,84));center.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(center,0,1);
 var bar=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true};tool=Combo(new string[]{"펜","지우개","채우기","스포이트","직선","사각형","채운 사각형","영역 선택"},105);bar.Controls.Add(tool);zoomBox=Combo(new string[]{"2×","4×","8×","12×","16×","24×","32×"},70);zoomBox.SelectedIndex=4;zoomBox.SelectedIndexChanged+=(s,e)=>ResizeCanvas();bar.Controls.Add(zoomBox);var grid=new CheckBox {Text="격자",Checked=true,AutoSize=true,Margin=new Padding(10)};grid.CheckedChanged+=(s,e)=>{canvas.grid=grid.Checked;canvas.Invalidate();};bar.Controls.Add(grid);var mx=new CheckBox {Text="좌우 대칭",AutoSize=true};mx.CheckedChanged+=(s,e)=>mirrorX=mx.Checked;bar.Controls.Add(mx);var my=new CheckBox {Text="상하 대칭",AutoSize=true};my.CheckedChanged+=(s,e)=>mirrorY=my.Checked;bar.Controls.Add(my);bar.Controls.Add(Btn("되돌리기",()=>History(false),90));bar.Controls.Add(Btn("다시 실행",()=>History(true),90));center.Controls.Add(bar,0,0);
 viewport=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.FromArgb(17,20,28),BorderStyle=BorderStyle.FixedSingle};canvas=new PixelView {owner=this,Location=new Point(20,20)};viewport.Controls.Add(canvas);center.Controls.Add(viewport,0,1);canvas.MouseDown+=Down;canvas.MouseMove+=CanvasMove;canvas.MouseUp+=(s,e)=>{if(selecting){selecting=false;canvas.Capture=false;}else FinishStroke();};canvas.MouseCaptureChanged+=(s,e)=>{if(!canvas.Capture){selecting=false;if(drawing)FinishStroke();}};
 var sidebar=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=panelBg,Margin=new Padding(0)};sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,180));sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(sidebar,1,1);
 var colors=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(10,0,0,0),Margin=new Padding(0)};
 AddLabel(colors,"도구 색상 · 제한 팔레트",true);palette=new FlowLayoutPanel {Width=262,Height=92};colors.Controls.Add(palette);colors.Controls.Add(Btn("색상 추가 / 선택",PickColor,258));
 sidebar.Controls.Add(colors,0,0);
 var tabs=new TabControl {Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Point(18,7)};sidebar.Controls.Add(tabs,0,1);
 var edit=TabPanel(tabs,"편집");var aiPanel=TabPanel(tabs,"AI");var settings=TabPanel(tabs,"설정 · MCP");
 AddLabel(edit,"레이어",true);layers=new ListBox {Width=258,Height=85,BackColor=bg,ForeColor=fg,BorderStyle=BorderStyle.FixedSingle};layers.SelectedIndexChanged+=(s,e)=>{if(!binding&&layers.SelectedIndex>=0){layerIndex=layers.SelectedIndex;binding=true;visible.Checked=doc.layers[layerIndex].visible;binding=false;}};edit.Controls.Add(layers);var lr=Row();lr.Controls.Add(Btn("+ 레이어",AddLayer,112));visible=new CheckBox {Text="표시",Checked=true,AutoSize=true,Margin=new Padding(12,9,0,0)};visible.CheckedChanged+=(s,e)=>{if(!binding)Mutate(()=>doc.layers[layerIndex].visible=visible.Checked);};lr.Controls.Add(visible);edit.Controls.Add(lr);var actions=Row();actions.Controls.Add(Btn("복제",DuplicateLayer,78));actions.Controls.Add(Btn("삭제",DeleteLayer,78));actions.Controls.Add(Btn("이름 변경",RenameLayer,90));edit.Controls.Add(actions);var order=Row();order.Controls.Add(Btn("위로",()=>MoveLayer(1),120));order.Controls.Add(Btn("아래로",()=>MoveLayer(-1),120));edit.Controls.Add(order);var sel=Row();sel.Controls.Add(Btn("복사",CopySelection,78));sel.Controls.Add(Btn("붙여넣기",PasteSelection,90));sel.Controls.Add(Btn("해제",()=>{selection=Rectangle.Empty;canvas.Invalidate();},78));edit.Controls.Add(sel);
 AddLabel(aiPanel,"로컬 이미지 생성",true);AddLabel(aiPanel,"그림 생성 → 고정 격자 변환 → 미리보기",false);
 prompt=new TextBox {Width=258,Height=84,Multiline=true,BackColor=bg,ForeColor=fg,Text="보라색 우주선, 민트색 창문, 노란색 엔진 불꽃"};aiPanel.Controls.Add(prompt);
 transparentBackground=new CheckBox {Text="단색 배경 제거 · 스프라이트",Checked=true,AutoSize=true,Margin=new Padding(2,7,0,7)};aiPanel.Controls.Add(transparentBackground);
 generate=Btn("그림 후보 2개 만들기",()=>Generate(),258);aiPanel.Controls.Add(generate);cancelGeneration=Btn("생성 취소",CancelGeneration,258);cancelGeneration.Enabled=false;aiPanel.Controls.Add(cancelGeneration);
 AddLabel(aiPanel,"결과를 확인한 후 새 레이어로 적용합니다.",false);
 AddLabel(settings,"한국어 해석 모델 · Ollama",true);model=new TextBox {Width=258,Text="qwen2.5-coder:7b",BackColor=bg,ForeColor=fg};settings.Controls.Add(model);

 AddLabel(settings,"격자 변환 · AI 생성 / 이미지 가져오기",false);samplingMode=Combo(new string[]{"영역 평균 · 일반 그림","최근접 · 기존 도트 그림"},258);settings.Controls.Add(samplingMode);
 AddLabel(settings,"AI 보정 · 최대 색상 수 (2~256)",false);colorCount=Num(2,256,24,258);settings.Controls.Add(colorCount);
 AddLabel(settings,"투명도 기준 · 높을수록 더 제거",false);alphaThreshold=Num(1,255,128,258);settings.Controls.Add(alphaThreshold);
 removeIsolated=new CheckBox {Text="AI 보정 · 고립된 1픽셀 제거",Checked=false,AutoSize=true};settings.Controls.Add(removeIsolated);
 settings.Controls.Add(Btn("MCP 연결 설정 복사",CopyMcp,258));
 AddLabel(settings,"프로젝트 규격",true);sizeBox=Combo(new string[]{"16 × 16","32 × 32","64 × 64","128 × 128","256 × 256","직접 지정"},258);sizeBox.SelectedIndex=1;settings.Controls.Add(sizeBox);var dims=Row();widthBox=Num(8,256,32,100);heightBox=Num(8,256,32,100);dims.Controls.Add(widthBox);dims.Controls.Add(new Label {Text="×",AutoSize=true,Margin=new Padding(5,7,5,0)});dims.Controls.Add(heightBox);settings.Controls.Add(dims);sizeBox.SelectedIndexChanged+=(s,e)=>{if(sizeBox.SelectedIndex<5){int n=new int[]{16,32,64,128,256}[sizeBox.SelectedIndex];widthBox.Value=n;heightBox.Value=n;}};settings.Controls.Add(Btn("선택 규격으로 새로 만들기",NewProject,258));meta=AddLabel(settings,"",false);
 status=new Label {Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};root.Controls.Add(status,0,2);root.SetColumnSpan(status,2);
 try{if(File.Exists(state))doc=Read();else{doc=Fresh(32,32);Commit(null);}}catch(Exception e){MessageBox.Show("프로젝트를 읽을 수 없습니다. 원본 파일은 보존됩니다.\n"+e.Message,"시작 오류");throw;}RefreshUI();Say("준비됨 · 모든 도트는 원본 격자의 1픽셀입니다 · 자동 저장");timer=new System.Windows.Forms.Timer {Interval=700};timer.Tick+=(s,e)=>Poll();timer.Start();KeyDown+=(s,e)=>{if(ActiveControl is TextBox)return;if(e.Control&&e.KeyCode==Keys.C){CopySelection();e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.V){try{PasteSelection();}catch(Exception err){Error(err);}e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.Z){History(false);e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.Y){History(true);e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.S){SaveProject();e.SuppressKeyPress=true;}};FormClosing+=(s,e)=>{if(busy&&MessageBox.Show("AI 생성 중입니다. 닫으면 생성은 취소됩니다. 닫을까요?","닫기",MessageBoxButtons.YesNo)!=DialogResult.Yes){e.Cancel=true;return;}if(aiProcess!=null&&!aiProcess.HasExited)aiProcess.Kill();FinishStroke();};
 }
 Button Btn(string text,Action action,int width){var b=new Button {Text=text,Width=width,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(48,55,73),ForeColor=fg,Cursor=Cursors.Hand,Margin=new Padding(2,3,2,3)};b.FlatAppearance.BorderColor=Color.FromArgb(67,75,95);b.Click+=(s,e)=>{try{action();}catch(Exception err){Error(err);}};return b;}
 FlowLayoutPanel TabPanel(TabControl tabs,string title){var page=new TabPage(title) {BackColor=panelBg,ForeColor=fg};tabs.TabPages.Add(page);var panel=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8),Margin=new Padding(0)};page.Controls.Add(panel);return panel;}
 FlowLayoutPanel Row(){return new FlowLayoutPanel {Width=266,Height=42,Margin=new Padding(0)};}
 Label AddLabel(Control parent,string text,bool bold){var l=new Label {Text=text,Width=262,AutoSize=false,Height=bold?32:36,Font=new Font("맑은 고딕",bold?10:9,bold?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,bold?9:0,0,0)};parent.Controls.Add(l);return l;}
 ComboBox Combo(string[] values,int width){var c=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=width,BackColor=panelBg,ForeColor=fg,Margin=new Padding(2,6,6,0)};c.Items.AddRange(values);c.SelectedIndex=0;return c;}
 NumericUpDown Num(int min,int max,int value,int width){return new NumericUpDown {Minimum=min,Maximum=max,Value=value,Width=width,BackColor=bg,ForeColor=fg,Margin=new Padding(2,6,2,0)};}
 Project Fresh(int w,int h){return new Project {width=w,height=h,revision=Guid.NewGuid().ToString(),palette=new List<string>{"#172238","#465775","#7889A4","#EDF2F7","#6C5CE7","#A29BFE","#00B894","#55EFC4","#FDCB6E","#E17055","#E84393","#FFFFFF"},layers=new List<Layer>{new Layer {name="레이어 1",visible=true,pixels=new string[w*h]}}};}
 string Encode(){return json.Serialize(doc);} Project Decode(string text){var p=json.Deserialize<Project>(text);if(p==null||p.width<8||p.width>256||p.height<8||p.height>256||p.palette==null||p.palette.Count<1||p.palette.Count>256||p.layers==null||p.layers.Count<1||p.layers.Count>16)throw new Exception("프로젝트 규격이 올바르지 않습니다.");foreach(string c in p.palette)if(c==null||!System.Text.RegularExpressions.Regex.IsMatch(c,"^#[0-9a-fA-F]{6}$"))throw new Exception("잘못된 팔레트");foreach(var l in p.layers)if(l.name==null||l.pixels==null||l.pixels.Length!=p.width*p.height||l.pixels.Any(c=>c!=null&&!p.palette.Any(v=>String.Equals(v,c,StringComparison.OrdinalIgnoreCase))))throw new Exception("격자 또는 팔레트를 벗어난 픽셀입니다.");return p;}
 Project Read(){return Decode(File.ReadAllText(state,Encoding.UTF8));}
 void Commit(string expected){using(var guard=new FileStream(Path.Combine(home,"project.lock"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){try{if(File.Exists(state)&&expected!=null&&Read().revision!=expected)throw new Exception("다른 AI 또는 창에서 프로젝트를 수정했습니다. 최신 상태를 불러온 후 다시 시도하세요.");doc.revision=Guid.NewGuid().ToString();string temp=state+".app.tmp";File.WriteAllText(temp,Encode(),new UTF8Encoding(false));if(File.Exists(state))File.Replace(temp,state,null);else File.Move(temp,state);}finally{guard.Close();File.Delete(Path.Combine(home,"project.lock"));}}}
 void Mutate(Action action){if(drawing)FinishStroke();Poll();string prev=Encode(),rev=doc.revision;try{action();Commit(rev);PushHistory(undo,prev);redo.Clear();RefreshUI();Say("자동 저장됨 · "+doc.width+" × "+doc.height);}catch{doc=Decode(prev);RefreshUI();throw;}}
 void Poll(){if(drawing)return;try{if(File.Exists(Path.Combine(home,"project.lock")))return;var incoming=Read();if(incoming.revision!=doc.revision){PushHistory(undo,Encode());redo.Clear();doc=incoming;RefreshUI();Say("외부 AI/MCP 변경 반영됨 · 되돌리기 가능");}}catch(Exception e){Say("동기화 대기: "+e.Message);}}
 void RefreshUI(){if(!doc.palette.Any(c=>String.Equals(c,selected,StringComparison.OrdinalIgnoreCase)))selected=doc.palette[0];binding=true;layerIndex=Math.Max(0,Math.Min(layerIndex,doc.layers.Count-1));layers.Items.Clear();for(int i=0;i<doc.layers.Count;i++)layers.Items.Add((doc.layers[i].visible?"● ":"○ ")+doc.layers[i].name);layers.SelectedIndex=layerIndex;visible.Checked=doc.layers[layerIndex].visible;palette.Controls.Clear();foreach(var c in doc.palette){string color=c;var b=new Button {Width=27,Height=27,Margin=new Padding(2),BackColor=ColorTranslator.FromHtml(c),FlatStyle=FlatStyle.Flat,Text=String.Equals(c,selected,StringComparison.OrdinalIgnoreCase)?"•":"",AccessibleName=c};b.FlatAppearance.BorderColor=Color.White;b.Click+=(s,e)=>{selected=color;RefreshUI();Say("색상 "+color);};palette.Controls.Add(b);}palette.AutoScroll=true;meta.Text=doc.width+" × "+doc.height+" px · "+doc.palette.Count+"색\n원본 도트 크기 고정 / 정수 배율";binding=false;ResizeCanvas();}
 void ResizeCanvas(){if(canvas==null||doc==null)return;canvas.zoom=new int[]{2,4,8,12,16,24,32}[zoomBox.SelectedIndex];canvas.Size=new Size(doc.width*canvas.zoom+1,doc.height*canvas.zoom+1);canvas.Invalidate();}
 void Down(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left||drawing||e.X<0||e.Y<0)return;Poll();int x=e.X/canvas.zoom,y=e.Y/canvas.zoom;if(x<0||y<0||x>=doc.width||y>=doc.height)return;if(tool.SelectedIndex==7){selecting=true;startX=x;startY=y;selection=new Rectangle(x,y,1,1);canvas.Capture=true;canvas.Invalidate();return;}if(tool.SelectedIndex==3){for(int i=doc.layers.Count-1;i>=0;i--){var c=doc.layers[i].pixels[y*doc.width+x];if(doc.layers[i].visible&&c!=null){selected=c;RefreshUI();break;}}return;}if(!doc.layers[layerIndex].visible){Say("숨겨진 레이어입니다. ‘표시’를 켠 뒤 그려주세요.");return;}beforeStroke=Encode();drawing=true;canvas.Capture=true;lastX=x;lastY=y;startX=x;startY=y;if(tool.SelectedIndex==2){Fill(x,y);FinishStroke();}else if(tool.SelectedIndex<4)PaintPixel(x,y);else PreviewShape(x,y);canvas.Invalidate();}
 void CanvasMove(object s,MouseEventArgs e){if(e.X<0||e.Y<0)return;int x=e.X/canvas.zoom,y=e.Y/canvas.zoom;if(selecting){x=Math.Max(0,Math.Min(doc.width-1,x));y=Math.Max(0,Math.Min(doc.height-1,y));selection=Rectangle.FromLTRB(Math.Min(startX,x),Math.Min(startY,y),Math.Max(startX,x)+1,Math.Max(startY,y)+1);canvas.Invalidate();return;}if(!drawing){if(x<doc.width&&y<doc.height)Say("좌표 "+x+", "+y+" · "+selected+" · 원본 1픽셀 단위");return;}if(x<0||y<0||x>=doc.width||y>=doc.height)return;if(tool.SelectedIndex>=4){PreviewShape(x,y);lastX=x;lastY=y;canvas.Invalidate();return;}int a=lastX,b=lastY,dx=Math.Abs(x-a),dy=-Math.Abs(y-b),sx=a<x?1:-1,sy=b<y?1:-1,err=dx+dy;for(;;){PaintPixel(a,b);if(a==x&&b==y)break;int z=2*err;if(z>=dy){err+=dy;a+=sx;}if(z<=dx){err+=dx;b+=sy;}}lastX=x;lastY=y;canvas.Invalidate();}
 void PreviewShape(int x,int y){doc.layers[layerIndex].pixels=(string[])Decode(beforeStroke).layers[layerIndex].pixels.Clone();if(tool.SelectedIndex==4){int a=startX,b=startY,dx=Math.Abs(x-a),dy=-Math.Abs(y-b),sx=a<x?1:-1,sy=b<y?1:-1,err=dx+dy;for(;;){PaintPixel(a,b);if(a==x&&b==y)break;int z=2*err;if(z>=dy){err+=dy;a+=sx;}if(z<=dx){err+=dx;b+=sy;}}}else{int left=Math.Min(startX,x),right=Math.Max(startX,x),top=Math.Min(startY,y),bottom=Math.Max(startY,y);for(int j=top;j<=bottom;j++)for(int i=left;i<=right;i++)if(tool.SelectedIndex==6||i==left||i==right||j==top||j==bottom)PaintPixel(i,j);}}
 void PaintPixel(int x,int y){var px=doc.layers[layerIndex].pixels;string c=tool.SelectedIndex==1?null:selected;px[y*doc.width+x]=c;if(mirrorX)px[y*doc.width+doc.width-1-x]=c;if(mirrorY)px[(doc.height-1-y)*doc.width+x]=c;if(mirrorX&&mirrorY)px[(doc.height-1-y)*doc.width+doc.width-1-x]=c;}
 void Fill(int x,int y){var px=doc.layers[layerIndex].pixels;string target=px[y*doc.width+x];if(target==selected)return;var q=new Stack<Point>();q.Push(new Point(x,y));while(q.Count>0){var p=q.Pop();if(p.X<0||p.Y<0||p.X>=doc.width||p.Y>=doc.height)continue;int i=p.Y*doc.width+p.X;if(px[i]!=target)continue;px[i]=selected;q.Push(new Point(p.X-1,p.Y));q.Push(new Point(p.X+1,p.Y));q.Push(new Point(p.X,p.Y-1));q.Push(new Point(p.X,p.Y+1));}}
 void FinishStroke(){if(!drawing)return;drawing=false;canvas.Capture=false;try{if(beforeStroke!=Encode()){Commit(Decode(beforeStroke).revision);PushHistory(undo,beforeStroke);redo.Clear();Say("자동 저장됨");}}catch(Exception e){doc=Decode(beforeStroke);Error(e);Poll();}canvas.Invalidate();}
 void PushHistory(Stack<string> stack,string value){stack.Push(value);if(stack.Count>32){var keep=stack.Take(32).Reverse().ToArray();stack.Clear();foreach(var item in keep)stack.Push(item);}}
 void History(bool forward){if(drawing)FinishStroke();Poll();var from=forward?redo:undo;var to=forward?undo:redo;if(from.Count==0)return;string current=Encode(),target=from.Peek(),rev=doc.revision;try{doc=Decode(target);Commit(rev);from.Pop();PushHistory(to,current);RefreshUI();Say(forward?"다시 실행됨":"되돌림 · 자동 저장됨");}catch{doc=Decode(current);throw;}}
 void NewProject(){if(MessageBox.Show("현재 캔버스를 새 캔버스로 바꿀까요? 필요한 작업은 ‘다른 이름 저장’으로 보관하세요. 되돌리기도 가능합니다.","새 프로젝트",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;Mutate(()=>{doc=Fresh((int)widthBox.Value,(int)heightBox.Value);layerIndex=0;});}
 void PickColor(){using(var d=new ColorDialog {Color=ColorTranslator.FromHtml(selected),FullOpen=true})if(d.ShowDialog()==DialogResult.OK){string c=ColorTranslator.ToHtml(Color.FromArgb(d.Color.R,d.Color.G,d.Color.B));c="#"+d.Color.R.ToString("X2")+d.Color.G.ToString("X2")+d.Color.B.ToString("X2");if(!doc.palette.Contains(c)){if(doc.palette.Count>=256)throw new Exception("팔레트는 최대 256색입니다.");Mutate(()=>doc.palette.Add(c));}selected=c;RefreshUI();}}
 Rectangle ValidSelection(){return Rectangle.Intersect(selection,new Rectangle(0,0,doc.width,doc.height));}
 void CopySelection(){var r=ValidSelection();if(r.IsEmpty)return;copyWidth=r.Width;copyHeight=r.Height;copied=new string[copyWidth*copyHeight];var px=doc.layers[layerIndex].pixels;for(int y=0;y<copyHeight;y++)Array.Copy(px,(r.Y+y)*doc.width+r.X,copied,y*copyWidth,copyWidth);Say("선택 영역 복사됨");}
 void PasteSelection(){if(copied==null)return;var r=ValidSelection();int ox=r.IsEmpty?0:r.X,oy=r.IsEmpty?0:r.Y;Mutate(()=>{foreach(var c in copied.Where(c=>c!=null).Distinct())if(!doc.palette.Contains(c)){if(doc.palette.Count>=256)throw new Exception("팔레트 한도");doc.palette.Add(c);}var px=doc.layers[layerIndex].pixels;for(int y=0;y<copyHeight&&oy+y<doc.height;y++)for(int x=0;x<copyWidth&&ox+x<doc.width;x++)px[(oy+y)*doc.width+ox+x]=copied[y*copyWidth+x];});}
 void DuplicateLayer(){if(doc.layers.Count>=16)throw new Exception("최대 16개 레이어입니다.");Mutate(()=>{var l=doc.layers[layerIndex];doc.layers.Insert(layerIndex+1,new Layer{name=l.name+" 복사",visible=l.visible,pixels=(string[])l.pixels.Clone()});layerIndex++;});}
 void DeleteLayer(){if(doc.layers.Count<=1)return;if(MessageBox.Show("레이어를 삭제할까요?","레이어",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Mutate(()=>{doc.layers.RemoveAt(layerIndex);layerIndex=Math.Max(0,layerIndex-1);});}
 void MoveLayer(int delta){int next=layerIndex+delta;if(next<0||next>=doc.layers.Count)return;Mutate(()=>{var l=doc.layers[layerIndex];doc.layers.RemoveAt(layerIndex);doc.layers.Insert(next,l);layerIndex=next;});}
 void RenameLayer(){using(var d=new Form{Text="레이어 이름",Width=340,Height=140,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog}){var t=new TextBox{Dock=DockStyle.Top,Text=doc.layers[layerIndex].name,MaxLength=80};var b=new Button{Text="확인",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};d.Controls.Add(t);d.Controls.Add(b);d.AcceptButton=b;if(d.ShowDialog(this)==DialogResult.OK&&!String.IsNullOrWhiteSpace(t.Text))Mutate(()=>doc.layers[layerIndex].name=t.Text.Trim());}}
 void AddLayer(){if(doc.layers.Count>=16)throw new Exception("최대 16개 레이어입니다.");Mutate(()=>{doc.layers.Add(new Layer {name="레이어 "+(doc.layers.Count+1),visible=true,pixels=new string[doc.width*doc.height]});layerIndex=doc.layers.Count-1;});}
 void SaveProject(){Poll();using(var d=new SaveFileDialog {Filter="Dot Studio 프로젝트|*.dot.json",FileName="artwork.dot.json"})if(d.ShowDialog()==DialogResult.OK){File.WriteAllText(d.FileName,Encode(),new UTF8Encoding(false));Say("프로젝트 저장: "+d.FileName);}}
 void LoadProject(){using(var d=new OpenFileDialog {Filter="Dot Studio 프로젝트|*.json"})if(d.ShowDialog()==DialogResult.OK){var p=Decode(File.ReadAllText(d.FileName,Encoding.UTF8));if(MessageBox.Show("현재 작업을 선택한 프로젝트로 바꿀까요?","프로젝트 열기",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;Mutate(()=>{doc=p;layerIndex=0;});}}
 Bitmap Render(int scale){var b=new Bitmap(doc.width*scale,doc.height*scale,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);foreach(var l in doc.layers)if(l.visible)for(int y=0;y<doc.height;y++)for(int x=0;x<doc.width;x++){string c=l.pixels[y*doc.width+x];if(c!=null)using(var brush=new SolidBrush(ColorTranslator.FromHtml(c)))g.FillRectangle(brush,x*scale,y*scale,scale,scale);}}return b;}
 void ExportPng(){Poll();using(var d=new SaveFileDialog {Filter="PNG 이미지|*.png",FileName="artwork-"+scaleBox.Value+"x.png"})if(d.ShowDialog()==DialogResult.OK){using(var b=Render((int)scaleBox.Value))b.Save(d.FileName,ImageFormat.Png);Say("PNG 저장 완료 · 정수 배율 / 투명 배경");}}
 internal static Color SampleImage(Bitmap source,int x,int y,int width,int height,bool nearest){
  double sx=(double)source.Width/width,sy=(double)source.Height/height;
  if(nearest)return source.GetPixel(Math.Min(source.Width-1,(int)((x+0.5)*sx)),Math.Min(source.Height-1,(int)((y+0.5)*sy)));
  double left=x*sx,right=(x+1)*sx,top=y*sy,bottom=(y+1)*sy,a=0,r=0,g=0,b=0,area=sx*sy;
  for(int iy=(int)top;iy<Math.Min(source.Height,(int)Math.Ceiling(bottom));iy++)for(int ix=(int)left;ix<Math.Min(source.Width,(int)Math.Ceiling(right));ix++){
   double weight=(Math.Min(right,ix+1)-Math.Max(left,ix))*(Math.Min(bottom,iy+1)-Math.Max(top,iy));var c=source.GetPixel(ix,iy);double alpha=c.A*weight;a+=alpha;r+=c.R*alpha;g+=c.G*alpha;b+=c.B*alpha;
  }
  if(a<=0)return Color.Transparent;
  return Color.FromArgb(Math.Min(255,(int)Math.Round(a/area)),Math.Min(255,(int)Math.Round(r/a)),Math.Min(255,(int)Math.Round(g/a)),Math.Min(255,(int)Math.Round(b/a)));
 }
 void ImportImage(){using(var d=new OpenFileDialog {Filter="이미지|*.png;*.jpg;*.jpeg;*.bmp;*.gif"})if(d.ShowDialog()==DialogResult.OK){if(doc.layers.Count>=16)throw new Exception("레이어 한도에 도달했습니다.");using(var source=new Bitmap(d.FileName)){Mutate(()=>{var px=new string[doc.width*doc.height];double fit=Math.Min((double)doc.width/source.Width,(double)doc.height/source.Height);int w=Math.Max(1,(int)Math.Round(source.Width*fit)),h=Math.Max(1,(int)Math.Round(source.Height*fit)),ox=(doc.width-w)/2,oy=(doc.height-h)/2;var colors=doc.palette.Select(c=>ColorTranslator.FromHtml(c)).ToArray();for(int y=0;y<h;y++)for(int x=0;x<w;x++){var c=SampleImage(source,x,y,w,h,samplingMode.SelectedIndex==1);if(c.A<(int)alphaThreshold.Value)continue;int best=0,dist=int.MaxValue;for(int i=0;i<colors.Length;i++){int r=c.R-colors[i].R,g=c.G-colors[i].G,b=c.B-colors[i].B,z=r*r+g*g+b*b;if(z<dist){best=i;dist=z;}}px[(y+oy)*doc.width+x+ox]=doc.palette[best];}doc.layers.Add(new Layer {name=Path.GetFileNameWithoutExtension(d.FileName),visible=true,pixels=px});layerIndex=doc.layers.Count-1;});}Say("이미지를 현재 격자와 팔레트로 변환했습니다. 비율 유지 / 새 레이어");}}
 CheckBox removeIsolated; ComboBox samplingMode; NumericUpDown colorCount, alphaThreshold;
 Process aiProcess; bool cancelRequested; Button cancelGeneration; CheckBox transparentBackground;
 void CancelGeneration(){cancelRequested=true;if(aiProcess!=null&&!aiProcess.HasExited)aiProcess.Kill();Say("생성을 취소했습니다. 기존 그림은 보존됩니다.");}
 async void Generate(){
  if(busy)return;Poll();if(String.IsNullOrWhiteSpace(prompt.Text))return;
  string baseDir=AppDomain.CurrentDomain.BaseDirectory;
  string python=Path.Combine(baseDir,"runtime","python","python.exe");
  if(!File.Exists(python)||!File.Exists(Path.Combine(baseDir,"runtime","image-ready.txt"))){MessageBox.Show("이미지 엔진 설치가 필요합니다. 프로그램 폴더의 setup-image-engine.ps1을 실행하세요.","이미지 엔진 준비");return;}
  if(doc.layers.Count>=16){MessageBox.Show("새 결과를 넣을 레이어 공간이 필요합니다. 최대 16개 레이어입니다.");return;}
  busy=true;cancelRequested=false;generate.Enabled=false;cancelGeneration.Enabled=true;generate.Text="그림 생성 중…";
  string request=Path.Combine(home,"request-"+Guid.NewGuid().ToString()+".json");
  try{
   File.WriteAllText(request,json.Serialize(new {model=model.Text,prompt=prompt.Text,revision=doc.revision,width=doc.width,height=doc.height,sampling=samplingMode.SelectedIndex==1?"nearest":"box",removeIsolated=removeIsolated.Checked,colors=(int)colorCount.Value,alphaThreshold=(int)alphaThreshold.Value,transparent=transparentBackground.Checked,seed=new Random().Next(1,100000000)}),new UTF8Encoding(false));
   string engine=Path.Combine(baseDir,"image-engine.py");
   var start=new ProcessStartInfo(python,"\""+engine+"\" \""+request+"\"") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   aiProcess=new Process {StartInfo=start};
   aiProcess.OutputDataReceived+=(s,e)=>{if(e.Data!=null&&!IsDisposed&&IsHandleCreated)try{BeginInvoke(new Action(()=>{if(!IsDisposed)Say(e.Data);}));}catch(InvalidOperationException){}};
   aiProcess.Start();aiProcess.BeginOutputReadLine();var stderr=aiProcess.StandardError.ReadToEndAsync();await Task.Run(()=>aiProcess.WaitForExit());string error=await stderr;
   if(cancelRequested)return;
   if(aiProcess.ExitCode!=0)throw new Exception("이미지 생성 실패: "+error);
   var result=json.Deserialize<GeneratedImages>(File.ReadAllText(request+".result.json",Encoding.UTF8));
   if(result==null||result.candidates==null||result.candidates.Count==0)throw new Exception("생성 결과가 없습니다.");
   using(var preview=new GenerationPreview(result)){
    if(preview.ShowDialog(this)!=DialogResult.OK){Say("생성 결과를 적용하지 않았습니다. 기존 그림은 보존됩니다.");return;}
    var candidate=preview.Selected;
    Mutate(()=>{
     if(doc.revision!=result.revision||doc.width!=result.width||doc.height!=result.height)throw new Exception("생성 중 프로젝트가 변경되어 결과를 적용하지 않았습니다. 현재 캔버스에서 다시 생성하세요.");
     if(doc.layers.Count>=16)throw new Exception("레이어 한도에 도달했습니다.");
     if(candidate.pixels==null||candidate.pixels.Length!=doc.width*doc.height)throw new Exception("생성된 격자가 올바르지 않습니다.");
     var merged=doc.palette.Union(candidate.palette,StringComparer.OrdinalIgnoreCase).ToList();
     if(merged.Count>256)throw new Exception("결과를 적용하면 팔레트가 256색을 초과합니다. 새 프로젝트에서 생성하세요.");
     doc.palette=merged;doc.layers.Add(new Layer {name="AI 그림 "+candidate.seed,visible=true,pixels=candidate.pixels});layerIndex=doc.layers.Count-1;
     Decode(Encode());
    });Say("이미지 생성 결과를 새 레이어에 적용했습니다 · 되돌리기 가능");
   }
  }catch(Exception e){if(!IsDisposed&&!cancelRequested)Error(e);}
  finally{if(File.Exists(request))File.Delete(request);if(File.Exists(request+".result.json"))File.Delete(request+".result.json");busy=false;if(!IsDisposed){generate.Enabled=true;generate.Text="그림 후보 2개 만들기";cancelGeneration.Enabled=false;}}
 }

 void CopyMcp(){string bridge=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bridge.mjs");var config=new Dictionary<string,object>();config["dotstudio"]=new {command="node",args=new string[]{bridge},env=new Dictionary<string,string>{{"DOTSTUDIO_HOME",home}}};Clipboard.SetText(json.Serialize(new {mcpServers=config}));Say("MCP JSON 설정을 복사했습니다 · 사용 중인 MCP 클라이언트에 추가하세요");}
 void Say(string text){status.Text=text;} void Error(Exception e){Say("오류: "+e.Message);MessageBox.Show(e.Message,"Dot Studio",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 [STAThread] public static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);try{Application.Run(new Studio());}catch(Exception e){MessageBox.Show(e.Message,"Dot Studio 시작 오류");}}
}
