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
public class DarkMenuColors:ProfessionalColorTable {
 public override Color MenuStripGradientBegin {get{return Color.FromArgb(24,25,29);}}
 public override Color MenuStripGradientEnd {get{return MenuStripGradientBegin;}}
 public override Color ToolStripDropDownBackground {get{return Color.FromArgb(33,35,40);}}
 public override Color ImageMarginGradientBegin {get{return ToolStripDropDownBackground;}}
 public override Color ImageMarginGradientMiddle {get{return ToolStripDropDownBackground;}}
 public override Color ImageMarginGradientEnd {get{return ToolStripDropDownBackground;}}
 public override Color MenuItemSelected {get{return Color.FromArgb(65,58,100);}}
 public override Color MenuItemSelectedGradientBegin {get{return MenuItemSelected;}}
 public override Color MenuItemSelectedGradientEnd {get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientBegin {get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientMiddle {get{return MenuItemSelected;}}
 public override Color MenuItemPressedGradientEnd {get{return MenuItemSelected;}}
 public override Color MenuBorder {get{return Color.FromArgb(65,68,76);}}
 public override Color MenuItemBorder {get{return MenuBorder;}}
}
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
  var ghost=owner.OnionFrame;if(ghost!=null&&ghost.Width==p.width&&ghost.Height==p.height){using(var attrs=new ImageAttributes()){var matrix=new ColorMatrix();matrix.Matrix33=owner.OnionOpacity;attrs.SetColorMatrix(matrix);e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;e.Graphics.DrawImage(ghost,new Rectangle(0,0,p.width*zoom,p.height*zoom),0,0,p.width,p.height,GraphicsUnit.Pixel,attrs);}}
  if(!owner.selection.IsEmpty){var r=owner.selection;using(var pen=new Pen(Color.White,2)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;e.Graphics.DrawRectangle(pen,r.X*zoom,r.Y*zoom,r.Width*zoom-1,r.Height*zoom-1);}}
  if(grid&&zoom>=8)using(var pen=new Pen(Color.FromArgb(65,14,18,26))){
   for(int x=x0;x<=x1;x++)e.Graphics.DrawLine(pen,x*zoom,y0*zoom,x*zoom,y1*zoom);
   for(int y=y0;y<=y1;y++)e.Graphics.DrawLine(pen,x0*zoom,y*zoom,x1*zoom,y*zoom);
  }
 }
}
public class Studio:Form {
 public Project doc; public Rectangle selection{get;set;} string[] copied; List<Bitmap> frames=new List<Bitmap>(); public Bitmap OnionFrame {get{if(!onionEnabled||onionIndex<0||onionIndex>=frames.Count)return null;return frames[onionIndex];}} bool onionEnabled; int onionIndex=-1; public float OnionOpacity=0.25f; int copyWidth,copyHeight; bool selecting; int brushSize=1; PixelView canvas; Panel viewport; FlowLayoutPanel palette; ListBox layers; Label status,meta,selectedColorLabel,canvasInfo,cursorInfo; Panel selectedColorSwatch; ComboBox tool,zoomBox,sizeBox; NumericUpDown widthBox,heightBox,scaleBox; TextBox prompt,model; Button generate; CheckBox visible; string selected="#6C5CE7",beforeStroke; int layerIndex=0,lastX=-1,lastY=-1,startX=-1,startY=-1; bool drawing=false,binding=false,busy=false,mirrorX=false,mirrorY=false; Stack<string> undo=new Stack<string>(),redo=new Stack<string>(); JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16000000}; System.Windows.Forms.Timer timer;
 static string home=Environment.GetEnvironmentVariable("DOTSTUDIO_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DotStudio"); static string state=Path.Combine(home,"project.json"); Color bg=Color.FromArgb(24,25,29),panelBg=Color.FromArgb(33,35,40),fg=Color.FromArgb(228,234,245);
 public Studio(){Directory.CreateDirectory(home);Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="Dot Studio — 고정 격자 픽셀 에디터";MinimumSize=new Size(1000,740);Size=new Size(1360,900);StartPosition=FormStartPosition.CenterScreen;BackColor=bg;ForeColor=fg;Font=new Font("맑은 고딕",10);AutoScaleMode=AutoScaleMode.Dpi;KeyPreview=true;
 var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(10)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,310));root.RowStyles.Add(new RowStyle(SizeType.Absolute,88));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));Controls.Add(root);
 var header=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0)};header.RowStyles.Add(new RowStyle(SizeType.Absolute,40));header.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.Controls.Add(header,0,0);root.SetColumnSpan(header,2);
 var heading=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};heading.Controls.Add(new Label {Text="DOT STUDIO",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true});heading.Controls.Add(new Label {Text="Pixel Art Editor",AutoSize=true,Margin=new Padding(12,10,0,0)});var menu=new MenuStrip{Dock=DockStyle.None,BackColor=bg,ForeColor=fg,Margin=new Padding(16,4,0,0),Renderer=new ToolStripProfessionalRenderer(new DarkMenuColors())};var fileMenu=new ToolStripMenuItem("파일"){ForeColor=fg};var editMenu=new ToolStripMenuItem("편집"){ForeColor=fg};var viewMenu=new ToolStripMenuItem("보기"){ForeColor=fg};Action<ToolStripMenuItem,string,Action> addMenu=(parent,label,action)=>{var item=new ToolStripMenuItem(label){BackColor=panelBg,ForeColor=fg};item.Click+=(sender,args)=>{try{action();}catch(Exception err){Error(err);}};parent.DropDownItems.Add(item);};addMenu(fileMenu,"새 프로젝트",NewProject);addMenu(fileMenu,"열기",LoadProject);addMenu(fileMenu,"다른 이름 저장",SaveProject);addMenu(fileMenu,"이미지 가져오기",ImportImage);addMenu(fileMenu,"PNG 내보내기",ExportPng);addMenu(editMenu,"되돌리기",()=>History(false));addMenu(editMenu,"다시 실행",()=>History(true));addMenu(editMenu,"복사",CopySelection);addMenu(editMenu,"붙여넣기",PasteSelection);addMenu(viewMenu,"화면 맞춤",FitCanvas);menu.Items.AddRange(new ToolStripItem[]{fileMenu,editMenu,viewMenu});heading.Controls.Add(menu);header.Controls.Add(heading,0,0);
 var files=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};files.Controls.Add(Btn("새 프로젝트",()=>NewProject(),100));files.Controls.Add(Btn("프로젝트 열기",LoadProject,120));files.Controls.Add(Btn("다른 이름 저장",SaveProject,130));files.Controls.Add(Btn("이미지 가져오기",ImportImage,130));files.Controls.Add(new Label {Text="PNG 배율",AutoSize=true,Margin=new Padding(18,10,5,0)});scaleBox=Num(1,32,8,60);files.Controls.Add(scaleBox);files.Controls.Add(Btn("PNG 내보내기",ExportPng,130));header.Controls.Add(files,0,1);
 var center=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0,0,8,0)};center.RowStyles.Add(new RowStyle(SizeType.Absolute,76));center.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(center,0,1);
 var bar=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true};tool=Combo(new string[]{"펜","지우개","채우기","스포이트","직선","사각형","채운 사각형","영역 선택","타원","채운 타원"},105);tool.Visible=false;var brush=Num(1,16,1,48);brush.AccessibleName="브러시 크기";bar.Controls.Add(new Label{Text="브러시",AutoSize=true,Margin=new Padding(4,10,0,0)});brush.ValueChanged+=(s,e)=>brushSize=(int)brush.Value;bar.Controls.Add(brush);zoomBox=Combo(new string[]{"1×","2×","4×","8×","12×","16×","24×","32×"},70);zoomBox.SelectedIndex=5;zoomBox.SelectedIndexChanged+=(s,e)=>ResizeCanvas();var zoomLabel=new Label{Text="16×",Width=40,TextAlign=ContentAlignment.MiddleCenter,Height=34,Margin=new Padding(0,3,0,3)};zoomBox.SelectedIndexChanged+=(s,e)=>zoomLabel.Text=zoomBox.SelectedItem.ToString();bar.Controls.Add(Btn("−",()=>{if(!drawing&&!selecting&&zoomBox.SelectedIndex>0)zoomBox.SelectedIndex--;},30));bar.Controls.Add(zoomLabel);bar.Controls.Add(Btn("+",()=>{if(!drawing&&!selecting&&zoomBox.SelectedIndex<zoomBox.Items.Count-1)zoomBox.SelectedIndex++;},30));bar.Controls.Add(Btn("화면 맞춤",FitCanvas,90));var grid=new CheckBox {Text="격자",Checked=true,AutoSize=true,Margin=new Padding(10)};grid.CheckedChanged+=(s,e)=>{canvas.grid=grid.Checked;canvas.Invalidate();};bar.Controls.Add(grid);var mx=new CheckBox {Text="좌우 대칭",AutoSize=true};mx.CheckedChanged+=(s,e)=>mirrorX=mx.Checked;bar.Controls.Add(mx);var my=new CheckBox {Text="상하 대칭",AutoSize=true};my.CheckedChanged+=(s,e)=>mirrorY=my.Checked;bar.Controls.Add(my);bar.Controls.Add(Btn("되돌리기",()=>History(false),90));bar.Controls.Add(Btn("다시 실행",()=>History(true),90));center.Controls.Add(bar,0,0);Action resizeToolbar=()=>{int available=Math.Max(1,center.ClientSize.Width-8);int rows=1,used=0,rowHeight=0,total=0;foreach(Control item in bar.Controls){if(!item.Visible)continue;int w=item.Width+item.Margin.Horizontal,h=item.Height+item.Margin.Vertical;if(used>0&&used+w>available){total+=rowHeight;rows++;used=0;rowHeight=0;}used+=w;rowHeight=Math.Max(rowHeight,h);}total+=rowHeight;float height=Math.Max(44,total+8);if(Math.Abs(center.RowStyles[0].Height-height)>1)center.RowStyles[0].Height=height;};center.Resize+=(s,e)=>resizeToolbar();Shown+=(s,e)=>{resizeToolbar();FitCanvas();};
 viewport=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.FromArgb(17,20,28),BorderStyle=BorderStyle.FixedSingle};canvas=new PixelView {owner=this,Location=new Point(20,20)};viewport.Controls.Add(canvas);viewport.Resize+=(s,e)=>CenterCanvas();var workspace=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,54));workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));var rail=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=panelBg,Padding=new Padding(3)};var tips=new ToolTip();Disposed+=(sender,args)=>tips.Dispose();var glyphs=new string[]{"✎","▱","▨","⌖","╱","□","■","▧","○","●"};var names=new string[]{"펜 (B)","지우개 (E)","채우기 (G)","스포이트 (I)","직선 (L)","사각형 (R)","채운 사각형 (F)","영역 선택 (M)","타원 (O)","채운 타원"};var toolButtons=new List<Button>();for(int i=0;i<glyphs.Length;i++){int index=i;var button=Btn(glyphs[i],()=>{if(!drawing&&!selecting){tool.SelectedIndex=index;canvas.Focus();}},40);button.Height=36;button.FlatAppearance.BorderSize=0;button.FlatAppearance.MouseOverBackColor=Color.FromArgb(65,58,100);button.Text="";button.Paint+=(sender,args)=>{var g=args.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;var graphicsState=g.Save();float iconScale=Math.Min(button.ClientSize.Width,button.ClientSize.Height)/36f;g.TranslateTransform((button.ClientSize.Width-24*iconScale)/2f,(button.ClientSize.Height-24*iconScale)/2f);g.ScaleTransform(iconScale,iconScale);using(var pen=new Pen(fg,1.8f))using(var fill=new SolidBrush(fg)){switch(index){case 0:g.DrawPolygon(pen,new Point[]{new Point(4,19),new Point(6,13),new Point(16,3),new Point(21,8),new Point(11,18)});g.DrawLine(pen,6,13,11,18);break;case 1:g.DrawPolygon(pen,new Point[]{new Point(3,15),new Point(13,4),new Point(21,11),new Point(12,21),new Point(8,21)});g.DrawLine(pen,8,10,16,17);break;case 2:g.DrawPolygon(pen,new Point[]{new Point(3,10),new Point(10,3),new Point(19,12),new Point(12,19)});g.DrawLine(pen,3,10,19,12);g.FillEllipse(fill,18,17,4,5);break;case 3:g.DrawLine(pen,5,19,17,7);g.DrawEllipse(pen,14,2,7,7);g.DrawLine(pen,3,21,7,20);break;case 4:g.DrawLine(pen,4,20,20,4);break;case 5:g.DrawRectangle(pen,4,5,16,14);break;case 6:g.FillRectangle(fill,4,5,16,14);break;case 7:pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;g.DrawRectangle(pen,4,4,16,16);break;case 8:g.DrawEllipse(pen,4,5,16,14);break;case 9:g.FillEllipse(fill,4,5,16,14);break;}}g.Restore(graphicsState);};button.AccessibleName=names[i];tips.SetToolTip(button,names[i]);toolButtons.Add(button);rail.Controls.Add(button);}Action updateTools=()=>{for(int i=0;i<toolButtons.Count;i++){toolButtons[i].BackColor=i==tool.SelectedIndex?Color.FromArgb(92,78,175):Color.FromArgb(46,49,56);toolButtons[i].FlatAppearance.BorderColor=i==tool.SelectedIndex?Color.FromArgb(170,155,255):Color.FromArgb(65,68,76);}};tool.SelectedIndexChanged+=(s,e)=>updateTools();updateTools();workspace.Controls.Add(rail,0,0);workspace.Controls.Add(viewport,1,0);center.Controls.Add(workspace,0,1);canvas.MouseWheel+=(s,e)=>{if((ModifierKeys&Keys.Control)==Keys.Control){if(drawing||selecting||e.Delta==0)return;int next=Math.Max(0,Math.Min(zoomBox.Items.Count-1,zoomBox.SelectedIndex+(e.Delta>0?1:-1)));if(next==zoomBox.SelectedIndex)return;Point anchor=viewport.PointToClient(canvas.PointToScreen(e.Location));double px=(double)e.X/canvas.zoom,py=(double)e.Y/canvas.zoom;zoomBox.SelectedIndex=next;Point origin=canvas.Location;Point scroll=viewport.AutoScrollPosition;viewport.AutoScrollPosition=new Point(Math.Max(0,(int)Math.Round(origin.X-scroll.X+px*canvas.zoom-anchor.X)),Math.Max(0,(int)Math.Round(origin.Y-scroll.Y+py*canvas.zoom-anchor.Y)));if(e is HandledMouseEventArgs)((HandledMouseEventArgs)e).Handled=true;}};bool panning=false;Point panStart=Point.Empty,scrollStart=Point.Empty;canvas.MouseDown+=(s,e)=>{canvas.Focus();if(e.Button==MouseButtons.Middle&&!drawing&&!selecting){panning=true;panStart=Cursor.Position;scrollStart=new Point(-viewport.AutoScrollPosition.X,-viewport.AutoScrollPosition.Y);canvas.Cursor=Cursors.Hand;canvas.Capture=true;return;}if(!panning)Down(s,e);};canvas.MouseMove+=(s,e)=>{if(panning){Point now=Cursor.Position;viewport.AutoScrollPosition=new Point(Math.Max(0,scrollStart.X+panStart.X-now.X),Math.Max(0,scrollStart.Y+panStart.Y-now.Y));return;}CanvasMove(s,e);};canvas.MouseUp+=(s,e)=>{if(panning){if(e.Button==MouseButtons.Middle){panning=false;canvas.Cursor=Cursors.Default;canvas.Capture=false;}return;}if(selecting){selecting=false;canvas.Capture=false;}else FinishStroke();};canvas.MouseCaptureChanged+=(s,e)=>{if(!canvas.Capture){panning=false;canvas.Cursor=Cursors.Default;selecting=false;if(drawing)FinishStroke();}};
 var sidebar=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=panelBg,Margin=new Padding(0)};sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,258));sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.Controls.Add(sidebar,1,1);
 var colors=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(10,0,0,0),Margin=new Padding(0)};
 var colorHeader=Row();colorHeader.Height=32;selectedColorSwatch=new Panel{Width=25,Height=25,Margin=new Padding(2,3,6,0),BorderStyle=BorderStyle.FixedSingle};selectedColorLabel=new Label{AutoSize=true,Margin=new Padding(0,6,0,0),ForeColor=fg};colorHeader.Controls.Add(selectedColorSwatch);colorHeader.Controls.Add(selectedColorLabel);colors.Controls.Add(colorHeader);palette=new FlowLayoutPanel {Width=262,Height=68,AutoScroll=true};colors.Controls.Add(palette);colors.Controls.Add(Btn("색상 추가 / 선택",PickColor,258));var paletteFiles=Row();paletteFiles.Controls.Add(Btn("팔레트 저장",ExportPalette,125));paletteFiles.Controls.Add(Btn("팔레트 열기",ImportPalette,125));colors.Controls.Add(paletteFiles);colors.Controls.Add(Btn("미사용 색상 정리",CleanPalette,258));
 sidebar.Controls.Add(colors,0,0);
 var tabs=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0),BackColor=panelBg};tabs.RowStyles.Add(new RowStyle(SizeType.Absolute,36));tabs.RowStyles.Add(new RowStyle(SizeType.Percent,100));tabs.Controls.Add(new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0),BackColor=bg},0,0);tabs.Controls.Add(new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=panelBg},0,1);sidebar.Controls.Add(tabs,0,1);var tabNav=(FlowLayoutPanel)tabs.GetControlFromPosition(0,0);bool arrangingTabs=false;Action layoutTabs=()=>{if(arrangingTabs)return;arrangingTabs=true;try{int available=tabNav.ClientSize.Width;if(available<=0||tabNav.Controls.Count==0)return;int total=0;foreach(Control item in tabNav.Controls){int desired=Math.Min(available,TextRenderer.MeasureText(item.Text,item.Font).Width+10);if(item.Width!=desired)item.Width=desired;total+=desired+item.Margin.Horizontal;}tabNav.WrapContents=total>available;int used=0,height=0,rowHeight=0;foreach(Control item in tabNav.Controls){int w=item.Width+item.Margin.Horizontal,h=item.Height+item.Margin.Vertical;if(used>0&&used+w>available){height+=rowHeight;used=0;rowHeight=0;}used+=w;rowHeight=Math.Max(rowHeight,h);}height+=rowHeight;if(Math.Abs(tabs.RowStyles[0].Height-height)>1)tabs.RowStyles[0].Height=height;}finally{arrangingTabs=false;}};tabNav.Resize+=(sender,args)=>layoutTabs();Shown+=(sender,args)=>layoutTabs();
 var edit=TabPanel(tabs,"레이어");var selectionPanel=TabPanel(tabs,"선택");var aiPanel=TabPanel(tabs,"AI");var settings=TabPanel(tabs,"설정 · MCP");var animation=TabPanel(tabs,"애니메이션");AddLabel(animation,"프레임 · 현재 캔버스 캡처",true);var frameList=new ListBox{Width=258,Height=120,BackColor=bg,ForeColor=fg};animation.Controls.Add(frameList);var onion=new CheckBox{Text="Onion Skin · 선택 프레임",AutoSize=true};animation.Controls.Add(onion);AddLabel(animation,"Onion Skin 불투명도 (%)",false);var opacity=Num(5,80,25,100);opacity.ValueChanged+=(s,e)=>{OnionOpacity=(float)opacity.Value/100f;canvas.Invalidate();};animation.Controls.Add(opacity);onion.CheckedChanged+=(s,e)=>{onionEnabled=onion.Checked;canvas.Invalidate();};frameList.SelectedIndexChanged+=(s,e)=>{onionIndex=frameList.SelectedIndex;canvas.Invalidate();};animation.Controls.Add(Btn("현재 그림을 프레임으로 추가",()=>{if(frames.Count>=120)throw new Exception("최대 120 프레임");if(frames.Count>0&&(frames[0].Width!=doc.width||frames[0].Height!=doc.height))throw new Exception("프레임 크기가 다릅니다.");frames.Add(Render(1));RefreshFrames(frameList,frames.Count-1);},258));animation.Controls.Add(Btn("선택 프레임 삭제",()=>{int i=frameList.SelectedIndex;if(i<0)return;frames[i].Dispose();frames.RemoveAt(i);RefreshFrames(frameList,i);},258));var frameOrder=Row();frameOrder.Controls.Add(Btn("앞으로",()=>ReorderFrame(frameList,-1),120));frameOrder.Controls.Add(Btn("뒤로",()=>ReorderFrame(frameList,1),120));animation.Controls.Add(frameOrder);var fps=Num(1,60,12,100);animationFps=fps;AddLabel(animation,"미리보기 FPS",false);animation.Controls.Add(fps);animation.Controls.Add(Btn("재생",()=>PreviewAnimation((int)fps.Value),258));animation.Controls.Add(Btn("Sprite Sheet 내보내기",ExportSheet,258));animation.Controls.Add(Btn("애니메이션 저장",SaveAnimation,258));animation.Controls.Add(Btn("애니메이션 열기",()=>LoadAnimation(frameList),258));
 AddLabel(edit,"레이어",true);layers=new ListBox {Width=258,Height=100,BackColor=bg,ForeColor=fg,BorderStyle=BorderStyle.FixedSingle};layers.DrawMode=DrawMode.OwnerDrawFixed;layers.ItemHeight=24;layers.DrawItem+=(sender,args)=>{if(args.Index<0)return;bool active=(args.State&DrawItemState.Selected)!=0;using(var brushColor=new SolidBrush(active?Color.FromArgb(75,65,125):bg))args.Graphics.FillRectangle(brushColor,args.Bounds);TextRenderer.DrawText(args.Graphics,layers.Items[args.Index].ToString(),layers.Font,new Rectangle(args.Bounds.X+6,args.Bounds.Y,args.Bounds.Width-6,args.Bounds.Height),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);};layers.SelectedIndexChanged+=(s,e)=>{if(!binding&&layers.SelectedIndex>=0){layerIndex=layers.SelectedIndex;binding=true;visible.Checked=doc.layers[layerIndex].visible;binding=false;}};edit.Controls.Add(layers);var lr=Row();lr.Controls.Add(Btn("+ 레이어",AddLayer,112));visible=new CheckBox {Text="표시",Checked=true,AutoSize=true,Margin=new Padding(12,9,0,0)};visible.CheckedChanged+=(s,e)=>{if(!binding)Mutate(()=>doc.layers[layerIndex].visible=visible.Checked);};lr.Controls.Add(visible);edit.Controls.Add(lr);var actions=Row();actions.Controls.Add(Btn("복제",DuplicateLayer,78));actions.Controls.Add(Btn("삭제",DeleteLayer,78));actions.Controls.Add(Btn("이름 변경",RenameLayer,90));edit.Controls.Add(actions);var order=Row();order.Controls.Add(Btn("위로",()=>MoveLayer(1),120));order.Controls.Add(Btn("아래로",()=>MoveLayer(-1),120));edit.Controls.Add(order);edit.Controls.Add(Btn("아래 레이어와 병합",MergeLayerDown,258));AddLabel(selectionPanel,"선택 영역 편집",true);var sel=Row();sel.Controls.Add(Btn("복사",CopySelection,78));sel.Controls.Add(Btn("붙여넣기",PasteSelection,90));sel.Controls.Add(Btn("해제",()=>{selection=Rectangle.Empty;canvas.Invalidate();},78));selectionPanel.Controls.Add(sel);var transform=Row();transform.Controls.Add(Btn("좌우 반전",()=>FlipSelection(true),120));transform.Controls.Add(Btn("상하 반전",()=>FlipSelection(false),120));selectionPanel.Controls.Add(transform);selectionPanel.Controls.Add(Btn("선택 영역 90° 회전",RotateSelection,258));var move=Row();move.Controls.Add(Btn("←",()=>MoveSelection(-1,0),58));move.Controls.Add(Btn("↑",()=>MoveSelection(0,-1),58));move.Controls.Add(Btn("↓",()=>MoveSelection(0,1),58));move.Controls.Add(Btn("→",()=>MoveSelection(1,0),58));selectionPanel.Controls.Add(move);selectionPanel.Controls.Add(Btn("선택 영역 지우기",ClearSelection,258));
 AddLabel(aiPanel,"로컬 이미지 생성",true);AddLabel(aiPanel,"그림 생성 → 고정 격자 변환 → 미리보기",false);
 prompt=new TextBox {Width=258,Height=84,Multiline=true,BorderStyle=BorderStyle.FixedSingle,BackColor=bg,ForeColor=fg,Text="보라색 우주선, 민트색 창문, 노란색 엔진 불꽃"};aiPanel.Controls.Add(prompt);
 transparentBackground=new CheckBox {Text="단색 배경 제거 · 스프라이트",Checked=true,AutoSize=true,Margin=new Padding(2,7,0,7)};aiPanel.Controls.Add(transparentBackground);
 generate=Btn("그림 후보 2개 만들기",()=>Generate(),258);aiPanel.Controls.Add(generate);cancelGeneration=Btn("생성 취소",CancelGeneration,258);cancelGeneration.Enabled=false;aiPanel.Controls.Add(cancelGeneration);
 AddLabel(aiPanel,"결과를 확인한 후 새 레이어로 적용합니다.",false);
 AddLabel(settings,"한국어 해석 모델 · Ollama",true);model=new TextBox {Width=258,Text="qwen2.5-coder:7b",BorderStyle=BorderStyle.FixedSingle,BackColor=bg,ForeColor=fg};settings.Controls.Add(model);

 AddLabel(settings,"격자 변환 · AI 생성 / 이미지 가져오기",false);samplingMode=Combo(new string[]{"영역 평균 · 일반 그림","최근접 · 기존 도트 그림","자동 격자 감지"},258);settings.Controls.Add(samplingMode);
 AddLabel(settings,"AI 보정 · 최대 색상 수 (2~256)",false);colorCount=Num(2,256,24,258);settings.Controls.Add(colorCount);
 AddLabel(settings,"투명도 기준 · 높을수록 더 제거",false);alphaThreshold=Num(1,255,128,258);settings.Controls.Add(alphaThreshold);
 removeIsolated=new CheckBox {Text="AI 보정 · 고립된 1픽셀 제거",Checked=false,AutoSize=true};settings.Controls.Add(removeIsolated);cleanSpeckles=new CheckBox{Text="AI 보정 · 색상 잡티 제거",AutoSize=true,Checked=false};settings.Controls.Add(cleanSpeckles);
 settings.Controls.Add(Btn("MCP 연결 설정 복사",CopyMcp,258));settings.Controls.Add(Btn("이전 자동 저장 복구",RestoreBackup,258));
 AddLabel(settings,"프로젝트 규격",true);sizeBox=Combo(new string[]{"16 × 16","32 × 32","64 × 64","128 × 128","256 × 256","직접 지정"},258);sizeBox.SelectedIndex=1;settings.Controls.Add(sizeBox);var dims=Row();widthBox=Num(8,256,32,100);heightBox=Num(8,256,32,100);dims.Controls.Add(widthBox);dims.Controls.Add(new Label {Text="×",AutoSize=true,Margin=new Padding(5,7,5,0)});dims.Controls.Add(heightBox);settings.Controls.Add(dims);sizeBox.SelectedIndexChanged+=(s,e)=>{if(sizeBox.SelectedIndex<5){int n=new int[]{16,32,64,128,256}[sizeBox.SelectedIndex];widthBox.Value=n;heightBox.Value=n;}};settings.Controls.Add(Btn("선택 규격으로 새로 만들기",NewProject,258));meta=AddLabel(settings,"",false);
 var statusBar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,BackColor=panelBg,Margin=new Padding(0,3,0,0)};statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));status=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Padding=new Padding(6,0,0,0)};cursorInfo=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Text="X: —  Y: —"};canvasInfo=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,Padding=new Padding(0,0,6,0)};statusBar.Controls.Add(status,0,0);statusBar.Controls.Add(cursorInfo,1,0);statusBar.Controls.Add(canvasInfo,2,0);root.Controls.Add(statusBar,0,2);root.SetColumnSpan(statusBar,2);canvas.MouseLeave+=(s,e)=>cursorInfo.Text="X: —  Y: —";
 try{doc=OpenStartupProject(state,()=>MessageBox.Show("현재 자동 저장을 읽을 수 없습니다. 이전 백업으로 복구할까요? 원본은 별도로 보존됩니다.","시작 복구",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes);}catch(Exception e){MessageBox.Show("프로젝트를 읽을 수 없습니다. 원본 파일은 보존됩니다.\n"+e.Message,"시작 오류");throw;}RefreshUI();Say("준비됨 · 모든 도트는 원본 격자의 1픽셀입니다 · 자동 저장");timer=new System.Windows.Forms.Timer {Interval=700};timer.Tick+=(s,e)=>Poll();timer.Start();KeyDown+=(s,e)=>{if(prompt.ContainsFocus||model.ContainsFocus||widthBox.ContainsFocus||heightBox.ContainsFocus||scaleBox.ContainsFocus||animationFps.ContainsFocus||alphaThreshold.ContainsFocus||colorCount.ContainsFocus||opacity.ContainsFocus||brush.ContainsFocus)return;try{if(!e.Control&&!e.Alt&&!drawing&&!selecting){int index=Array.IndexOf(new Keys[]{Keys.B,Keys.E,Keys.G,Keys.I,Keys.L,Keys.R,Keys.F,Keys.M,Keys.O},e.KeyCode);if(index>=0){tool.SelectedIndex=index;e.SuppressKeyPress=true;}}if(!selection.IsEmpty&&!e.Control&&!e.Alt){if(e.KeyCode==Keys.Delete){ClearSelection();e.SuppressKeyPress=true;}if(e.KeyCode==Keys.Escape){selection=Rectangle.Empty;canvas.Invalidate();e.SuppressKeyPress=true;}if(canvas.Focused){if(e.KeyCode==Keys.Left)MoveSelection(-1,0);else if(e.KeyCode==Keys.Right)MoveSelection(1,0);else if(e.KeyCode==Keys.Up)MoveSelection(0,-1);else if(e.KeyCode==Keys.Down)MoveSelection(0,1);if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right||e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)e.SuppressKeyPress=true;}}if(e.Control&&e.KeyCode==Keys.C){CopySelection();e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.V){try{PasteSelection();}catch(Exception err){Error(err);}e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.Z){History(false);e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.Y){History(true);e.SuppressKeyPress=true;}if(e.Control&&e.KeyCode==Keys.S){SaveProject();e.SuppressKeyPress=true;}}catch(Exception err){Error(err);}};FormClosing+=(s,e)=>{if(busy&&MessageBox.Show("AI 생성 중입니다. 닫으면 생성은 취소됩니다. 닫을까요?","닫기",MessageBoxButtons.YesNo)!=DialogResult.Yes){e.Cancel=true;return;}if(aiProcess!=null&&!aiProcess.HasExited)aiProcess.Kill();FinishStroke();timer.Stop();timer.Dispose();foreach(var frame in frames)frame.Dispose();};
 }
 Button Btn(string text,Action action,int width){var b=new Button {Text=text,Width=width,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(46,49,56),ForeColor=fg,Cursor=Cursors.Hand,Margin=new Padding(2,3,2,3)};b.FlatAppearance.BorderColor=Color.FromArgb(65,68,76);b.FlatAppearance.MouseOverBackColor=Color.FromArgb(65,58,100);b.FlatAppearance.MouseDownBackColor=Color.FromArgb(75,65,125);b.Click+=(s,e)=>{try{action();}catch(Exception err){Error(err);}};return b;}
 FlowLayoutPanel TabPanel(TableLayoutPanel tabs,string title){var nav=(FlowLayoutPanel)tabs.GetControlFromPosition(0,0);var host=(Panel)tabs.GetControlFromPosition(0,1);var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8),Margin=new Padding(0),BackColor=panelBg,ForeColor=fg};bool first=host.Controls.Count==0;host.Controls.Add(panel);panel.Visible=first;var button=Btn(title,()=>{foreach(Control p in host.Controls)p.Visible=false;panel.Visible=true;panel.BringToFront();foreach(Control b in nav.Controls)b.BackColor=Color.FromArgb(46,49,56);foreach(Control b in nav.Controls)if(Object.ReferenceEquals(b.Tag,panel))b.BackColor=Color.FromArgb(75,65,125);},title=="애니메이션"?78:title=="설정 · MCP"?78:title=="AI"?32:48);button.Tag=panel;button.Height=30;button.Margin=new Padding(1,2,1,2);button.Font=new Font("맑은 고딕",9);button.FlatAppearance.BorderSize=0;if(first)button.BackColor=Color.FromArgb(75,65,125);nav.Controls.Add(button);return panel;}
 FlowLayoutPanel Row(){return new FlowLayoutPanel {Width=266,Height=42,Margin=new Padding(0)};}
 Label AddLabel(Control parent,string text,bool bold){var l=new Label {Text=text,Width=262,AutoSize=false,Height=bold?32:36,Font=new Font("맑은 고딕",bold?10:9,bold?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,bold?9:0,0,0)};parent.Controls.Add(l);return l;}
 ComboBox Combo(string[] values,int width){var c=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Width=width,BackColor=panelBg,ForeColor=fg,Margin=new Padding(2,6,6,0)};c.DrawMode=DrawMode.OwnerDrawFixed;c.DrawItem+=(sender,args)=>{if(args.Index<0)return;bool active=(args.State&DrawItemState.Selected)!=0;using(var b=new SolidBrush(active?Color.FromArgb(75,65,125):panelBg))args.Graphics.FillRectangle(b,args.Bounds);TextRenderer.DrawText(args.Graphics,c.Items[args.Index].ToString(),c.Font,args.Bounds,fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);};c.Items.AddRange(values);c.SelectedIndex=0;return c;}
 NumericUpDown Num(int min,int max,int value,int width){return new NumericUpDown {Minimum=min,Maximum=max,Value=value,Width=width,BackColor=bg,ForeColor=fg,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(2,6,2,0)};}
 Project Fresh(int w,int h){return new Project {width=w,height=h,revision=Guid.NewGuid().ToString(),palette=new List<string>{"#172238","#465775","#7889A4","#EDF2F7","#6C5CE7","#A29BFE","#00B894","#55EFC4","#FDCB6E","#E17055","#E84393","#FFFFFF"},layers=new List<Layer>{new Layer {name="레이어 1",visible=true,pixels=new string[w*h]}}};}
 string Encode(){return json.Serialize(doc);} Project Decode(string text){var p=json.Deserialize<Project>(text);if(p==null||p.width<8||p.width>256||p.height<8||p.height>256||p.palette==null||p.palette.Count<1||p.palette.Count>256||p.layers==null||p.layers.Count<1||p.layers.Count>16)throw new Exception("프로젝트 규격이 올바르지 않습니다.");foreach(string c in p.palette)if(c==null||!System.Text.RegularExpressions.Regex.IsMatch(c,"^#[0-9a-fA-F]{6}$"))throw new Exception("잘못된 팔레트");var allowed=new HashSet<string>(p.palette,StringComparer.OrdinalIgnoreCase);foreach(var l in p.layers)if(l==null||l.name==null||l.pixels==null||l.pixels.Length!=p.width*p.height||l.pixels.Any(c=>c!=null&&!allowed.Contains(c)))throw new Exception("격자 또는 팔레트를 벗어난 픽셀입니다.");return p;}
 Project OpenStartupProject(string path,Func<bool> confirm){
  // Readers can open a valid snapshot without competing with another writer.
  if(File.Exists(path)){
   try{return ReadProjectFile(path);}
   catch(Exception){ /* Recheck under the shared editor/MCP lock. */ }
  }
  return InitializeOrRecover(path,confirm);
 }
 Project InitializeOrRecover(string path,Func<bool> confirm){
  string backup=path+".bak";
  string lockPath=Path.Combine(Path.GetDirectoryName(path),"project.lock");
  using(var guard=new FileStream(lockPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   try{
    bool exists=File.Exists(path);
    if(exists){
     // A writer may have repaired or created the project since our first read.
     string text=File.ReadAllText(path,Encoding.UTF8);
     try{return Decode(text);}
     catch(Exception){if(!File.Exists(backup))throw;}
    }
    Project next;
    if(File.Exists(backup)){
     next=ReadProjectFile(backup);
     if(!confirm())throw new OperationCanceledException("복구가 취소되었습니다.");
     if(exists)File.Copy(path,path+".corrupt-"+Guid.NewGuid().ToString("N"));
     next.revision=Guid.NewGuid().ToString();
    }else{
     if(exists)throw new IOException("자동 저장 백업을 찾을 수 없습니다.");
     next=Fresh(32,32);
    }
    WriteProjectAtomic(path,json.Serialize(next));
    return next;
   }finally{guard.Close();File.Delete(lockPath);}
  }
 }
 Project ReadProjectFile(string path){return Decode(File.ReadAllText(path,Encoding.UTF8));}
 Project Read(){return ReadProjectFile(state);}
 void Commit(string expected){using(var guard=new FileStream(Path.Combine(home,"project.lock"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){try{if(File.Exists(state)&&expected!=null&&Read().revision!=expected)throw new Exception("다른 AI 또는 창에서 프로젝트를 수정했습니다. 최신 상태를 불러온 후 다시 시도하세요.");doc.revision=Guid.NewGuid().ToString();WriteProjectAtomic(state,Encode(),true);}finally{guard.Close();File.Delete(Path.Combine(home,"project.lock"));}}}
 void Mutate(Action action){if(drawing)FinishStroke();Poll();string prev=Encode(),rev=doc.revision;try{action();Commit(rev);PushHistory(undo,prev);redo.Clear();RefreshUI();Say("자동 저장됨 · "+doc.width+" × "+doc.height);}catch{doc=Decode(prev);RefreshUI();throw;}}
 long observedWriteTicks=-1,observedLength=-1; DateTime lastFullSync=DateTime.MinValue;
 void Poll(){if(drawing||selecting)return;try{if(File.Exists(Path.Combine(home,"project.lock")))return;var info=new FileInfo(state);if(!info.Exists)return;long ticks=info.LastWriteTimeUtc.Ticks,length=info.Length;if(ticks==observedWriteTicks&&length==observedLength&&(DateTime.UtcNow-lastFullSync).TotalSeconds<10)return;var incoming=Read();observedWriteTicks=ticks;observedLength=length;lastFullSync=DateTime.UtcNow;if(incoming.revision!=doc.revision){PushHistory(undo,Encode());redo.Clear();doc=incoming;selection=Rectangle.Empty;RefreshUI();Say("외부 AI/MCP 변경 반영됨 · 되돌리기 가능");}}catch(Exception e){Say("동기화 대기: "+e.Message);}}
 void UpdatePaletteSelection(){if(selectedColorLabel!=null){selectedColorLabel.Text="색상 · "+selected;selectedColorSwatch.BackColor=ColorTranslator.FromHtml(selected);}foreach(Control item in palette.Controls){var b=item as Button;if(b==null)continue;bool active=String.Equals(b.AccessibleName,selected,StringComparison.OrdinalIgnoreCase);b.Text=active?"•":"";b.FlatAppearance.BorderColor=active?Color.White:Color.FromArgb(65,65,65);b.FlatAppearance.BorderSize=active?2:1;}}
 void RefreshPalette(){
  // Undo and redo can swap the project object without changing any swatches.
  if(palette.Controls.Count==doc.palette.Count){
   bool same=true;
   for(int i=0;i<doc.palette.Count;i++){
    if(palette.Controls[i].AccessibleName!=doc.palette[i]){same=false;break;}
   }
   if(same){UpdatePaletteSelection();return;}
  }
  palette.SuspendLayout();
  try{
   while(palette.Controls.Count>0){
    var old=palette.Controls[0];
    palette.Controls.RemoveAt(0);
    old.Dispose();
   }
   foreach(var c in doc.palette){
    string color=c;
    var background=ColorTranslator.FromHtml(color);
    var button=new Button {
     Width=27,Height=27,Margin=new Padding(2),BackColor=background,
     FlatStyle=FlatStyle.Flat,AccessibleName=color,
     ForeColor=background.GetBrightness()>0.55f?Color.Black:Color.White
    };
    button.Click+=(sender,args)=>{selected=color;UpdatePaletteSelection();Say("색상 "+color);};
    palette.Controls.Add(button);
   }
   UpdatePaletteSelection();
  }finally{palette.ResumeLayout(true);}
 }
 void RefreshUI(){if(!doc.palette.Any(c=>String.Equals(c,selected,StringComparison.OrdinalIgnoreCase)))selected=doc.palette[0];binding=true;layerIndex=Math.Max(0,Math.Min(layerIndex,doc.layers.Count-1));layers.BeginUpdate();try{layers.Items.Clear();for(int i=0;i<doc.layers.Count;i++)layers.Items.Add((doc.layers[i].visible?"● ":"○ ")+doc.layers[i].name);layers.SelectedIndex=layerIndex;}finally{layers.EndUpdate();}visible.Checked=doc.layers[layerIndex].visible;RefreshPalette();palette.AutoScroll=true;meta.Text=doc.width+" × "+doc.height+" px · "+doc.palette.Count+"색\n원본 도트 크기 고정 / 정수 배율";binding=false;ResizeCanvas();}
 void FitCanvas(){if(doc==null||viewport==null)return;int[] levels={1,2,4,8,12,16,24,32};int fit=Math.Min(Math.Max(1,viewport.ClientSize.Width-42)/doc.width,Math.Max(1,viewport.ClientSize.Height-42)/doc.height);int index=0;for(int i=0;i<levels.Length;i++)if(levels[i]<=fit)index=i;zoomBox.SelectedIndex=index;viewport.AutoScrollPosition=new Point(0,0);CenterCanvas();Say("화면 맞춤 · "+levels[index]+"×");}
 void CenterCanvas(){if(viewport==null||canvas==null)return;viewport.AutoScrollMinSize=new Size(canvas.Width+40,canvas.Height+40);int x=Math.Max(20,(viewport.ClientSize.Width-canvas.Width)/2),y=Math.Max(20,(viewport.ClientSize.Height-canvas.Height)/2);Point scroll=viewport.AutoScrollPosition;canvas.Location=new Point(x+scroll.X,y+scroll.Y);}
 void ResizeCanvas(){if(canvas==null||doc==null)return;canvas.zoom=new int[]{1,2,4,8,12,16,24,32}[zoomBox.SelectedIndex];canvas.Size=new Size(doc.width*canvas.zoom+1,doc.height*canvas.zoom+1);CenterCanvas();if(canvasInfo!=null)canvasInfo.Text=doc.width+" × "+doc.height+" px  ·  "+canvas.zoom+"×";canvas.Invalidate();}
 void Down(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left||drawing||e.X<0||e.Y<0)return;Poll();int x=e.X/canvas.zoom,y=e.Y/canvas.zoom;if(x<0||y<0||x>=doc.width||y>=doc.height)return;if(tool.SelectedIndex==7){selecting=true;startX=x;startY=y;selection=new Rectangle(x,y,1,1);canvas.Capture=true;canvas.Invalidate();return;}if(tool.SelectedIndex==3){for(int i=doc.layers.Count-1;i>=0;i--){var c=doc.layers[i].pixels[y*doc.width+x];if(doc.layers[i].visible&&c!=null){selected=c;UpdatePaletteSelection();Say("색상 "+c);break;}}return;}if(!doc.layers[layerIndex].visible){Say("숨겨진 레이어입니다. ‘표시’를 켠 뒤 그려주세요.");return;}beforeStroke=Encode();drawing=true;canvas.Capture=true;lastX=x;lastY=y;startX=x;startY=y;if(tool.SelectedIndex==2){Fill(x,y);FinishStroke();}else if(tool.SelectedIndex<4)PaintPixel(x,y);else PreviewShape(x,y);canvas.Invalidate();}
 void CanvasMove(object s,MouseEventArgs e){if(!selecting&&(e.X<0||e.Y<0))return;int x=Math.Max(0,e.X)/canvas.zoom,y=Math.Max(0,e.Y)/canvas.zoom;if(selecting){x=Math.Max(0,Math.Min(doc.width-1,x));y=Math.Max(0,Math.Min(doc.height-1,y));selection=Rectangle.FromLTRB(Math.Min(startX,x),Math.Min(startY,y),Math.Max(startX,x)+1,Math.Max(startY,y)+1);canvas.Invalidate();return;}if(!drawing){if(cursorInfo!=null)cursorInfo.Text=x<doc.width&&y<doc.height?"X: "+x+"  Y: "+y:"X: —  Y: —";return;}if(x<0||y<0||x>=doc.width||y>=doc.height)return;if(tool.SelectedIndex>=4){PreviewShape(x,y);lastX=x;lastY=y;canvas.Invalidate();return;}int dirtyLeft=Math.Max(0,Math.Min(lastX,x)-brushSize),dirtyTop=Math.Max(0,Math.Min(lastY,y)-brushSize),dirtyRight=Math.Min(doc.width,Math.Max(lastX,x)+brushSize+1),dirtyBottom=Math.Min(doc.height,Math.Max(lastY,y)+brushSize+1);int a=lastX,b=lastY,dx=Math.Abs(x-a),dy=-Math.Abs(y-b),sx=a<x?1:-1,sy=b<y?1:-1,err=dx+dy;for(;;){PaintPixel(a,b);if(a==x&&b==y)break;int z=2*err;if(z>=dy){err+=dy;a+=sx;}if(z<=dx){err+=dx;b+=sy;}}lastX=x;lastY=y;if(mirrorX||mirrorY)canvas.Invalidate();else canvas.Invalidate(new Rectangle(dirtyLeft*canvas.zoom,dirtyTop*canvas.zoom,(dirtyRight-dirtyLeft)*canvas.zoom+1,(dirtyBottom-dirtyTop)*canvas.zoom+1));}
 void PreviewShape(int x,int y){doc.layers[layerIndex].pixels=(string[])Decode(beforeStroke).layers[layerIndex].pixels.Clone();if(tool.SelectedIndex==4){int a=startX,b=startY,dx=Math.Abs(x-a),dy=-Math.Abs(y-b),sx=a<x?1:-1,sy=b<y?1:-1,err=dx+dy;for(;;){PaintPixel(a,b);if(a==x&&b==y)break;int z=2*err;if(z>=dy){err+=dy;a+=sx;}if(z<=dx){err+=dx;b+=sy;}}}else{int left=Math.Min(startX,x),right=Math.Max(startX,x),top=Math.Min(startY,y),bottom=Math.Max(startY,y);if(tool.SelectedIndex>=8){double rx=(right-left+1)/2.0,ry=(bottom-top+1)/2.0,cx=(left+right)/2.0,cy=(top+bottom)/2.0;Func<int,int,bool> inside=(i,j)=>Math.Pow((i-cx)/rx,2)+Math.Pow((j-cy)/ry,2)<=1.0;for(int j=top;j<=bottom;j++)for(int i=left;i<=right;i++)if(inside(i,j)&&(tool.SelectedIndex==9||!inside(i-1,j)||!inside(i+1,j)||!inside(i,j-1)||!inside(i,j+1)))PaintPixel(i,j);}else for(int j=top;j<=bottom;j++)for(int i=left;i<=right;i++)if(tool.SelectedIndex==6||i==left||i==right||j==top||j==bottom)PaintPixel(i,j);}}
 void PaintPixel(int x,int y){int size=tool.SelectedIndex<=1?brushSize:1;for(int j=0;j<size;j++)for(int i=0;i<size;i++){int a=x+i-(size-1)/2,b=y+j-(size-1)/2;if(a>=0&&b>=0&&a<doc.width&&b<doc.height)PaintSinglePixel(a,b);}}
 void PaintSinglePixel(int x,int y){var px=doc.layers[layerIndex].pixels;string c=tool.SelectedIndex==1?null:selected;px[y*doc.width+x]=c;if(mirrorX)px[y*doc.width+doc.width-1-x]=c;if(mirrorY)px[(doc.height-1-y)*doc.width+x]=c;if(mirrorX&&mirrorY)px[(doc.height-1-y)*doc.width+doc.width-1-x]=c;}
 void Fill(int x,int y){var px=doc.layers[layerIndex].pixels;string target=px[y*doc.width+x];if(String.Equals(target,selected,StringComparison.OrdinalIgnoreCase))return;var q=new Stack<Point>();q.Push(new Point(x,y));while(q.Count>0){var p=q.Pop();if(p.X<0||p.Y<0||p.X>=doc.width||p.Y>=doc.height)continue;int i=p.Y*doc.width+p.X;if(!String.Equals(px[i],target,StringComparison.OrdinalIgnoreCase))continue;px[i]=selected;q.Push(new Point(p.X-1,p.Y));q.Push(new Point(p.X+1,p.Y));q.Push(new Point(p.X,p.Y-1));q.Push(new Point(p.X,p.Y+1));}}
 void FinishStroke(){if(!drawing)return;drawing=false;canvas.Capture=false;try{if(beforeStroke!=Encode()){Commit(Decode(beforeStroke).revision);PushHistory(undo,beforeStroke);redo.Clear();Say("자동 저장됨");}}catch(Exception e){doc=Decode(beforeStroke);Error(e);Poll();}canvas.Invalidate();}
 void PushHistory(Stack<string> stack,string value){stack.Push(value);long chars=0;var keep=new List<string>();foreach(var item in stack){if(keep.Count>=32||(keep.Count>0&&chars+item.Length>16000000L))break;keep.Add(item);chars+=item.Length;}if(keep.Count!=stack.Count){stack.Clear();for(int i=keep.Count-1;i>=0;i--)stack.Push(keep[i]);}}
 void History(bool forward){if(drawing)FinishStroke();Poll();var from=forward?redo:undo;var to=forward?undo:redo;if(from.Count==0)return;string current=Encode(),target=from.Peek(),rev=doc.revision;try{doc=Decode(target);Commit(rev);selection=Rectangle.Empty;from.Pop();PushHistory(to,current);RefreshUI();Say(forward?"다시 실행됨":"되돌림 · 자동 저장됨");}catch{doc=Decode(current);throw;}}
 void NewProject(){if(MessageBox.Show("현재 캔버스를 새 캔버스로 바꿀까요? 필요한 작업은 ‘다른 이름 저장’으로 보관하세요. 되돌리기도 가능합니다.","새 프로젝트",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;Mutate(()=>{doc=Fresh((int)widthBox.Value,(int)heightBox.Value);selection=Rectangle.Empty;layerIndex=0;});FitCanvas();}
 void CleanPalette(){var used=new HashSet<string>(doc.layers.SelectMany(l=>l.pixels).Where(c=>c!=null),StringComparer.OrdinalIgnoreCase);used.Add(selected);int count=doc.palette.Count;var kept=doc.palette.Where(c=>used.Contains(c)).ToList();if(kept.Count==0||kept.Count==count){Say("정리할 색상이 없습니다.");return;}if(MessageBox.Show((count-kept.Count)+"개의 미사용 색상을 제거할까요?","팔레트 정리",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Mutate(()=>{doc.palette.Clear();doc.palette.AddRange(kept);});Say("미사용 색상 "+(count-kept.Count)+"개 제거");}
 void ImportPalette(){using(var d=new OpenFileDialog{Filter="GIMP Palette|*.gpl"})if(d.ShowDialog()==DialogResult.OK){if(new FileInfo(d.FileName).Length>1024*1024)throw new Exception("팔레트 파일이 너무 큽니다.");var lines=File.ReadAllLines(d.FileName);if(lines.Length==0||lines[0].Trim()!="GIMP Palette")throw new Exception("GPL 팔레트 형식이 아닙니다.");var incoming=new List<string>();foreach(var line in lines.Skip(1)){var parts=line.Trim().Split(new char[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);byte r,g,b;if(parts.Length>=3&&byte.TryParse(parts[0],out r)&&byte.TryParse(parts[1],out g)&&byte.TryParse(parts[2],out b)){string hex="#"+r.ToString("X2")+g.ToString("X2")+b.ToString("X2");if(!incoming.Contains(hex)&&!doc.palette.Contains(hex))incoming.Add(hex);}}if(incoming.Count==0){Say("추가할 새 색상이 없습니다.");return;}if(doc.palette.Count+incoming.Count>256)throw new Exception("팔레트는 최대 256색입니다.");Mutate(()=>doc.palette.AddRange(incoming));Say("팔레트 색상 "+incoming.Count+"개 추가");}}
 void ExportPalette(){using(var d=new SaveFileDialog{Filter="GIMP Palette|*.gpl",FileName="dotstudio.gpl"})if(d.ShowDialog()==DialogResult.OK){var lines=new List<string>{"GIMP Palette","Name: Dot Studio","Columns: 8","#"};foreach(var hex in doc.palette){var c=ColorTranslator.FromHtml(hex);lines.Add(c.R+" "+c.G+" "+c.B+" "+hex);}File.WriteAllLines(d.FileName,lines,new UTF8Encoding(false));Say("팔레트 저장 완료");}}
 void PickColor(){using(var d=new ColorDialog {Color=ColorTranslator.FromHtml(selected),FullOpen=true})if(d.ShowDialog()==DialogResult.OK){string c=ColorTranslator.ToHtml(Color.FromArgb(d.Color.R,d.Color.G,d.Color.B));c="#"+d.Color.R.ToString("X2")+d.Color.G.ToString("X2")+d.Color.B.ToString("X2");if(!doc.palette.Contains(c)){if(doc.palette.Count>=256)throw new Exception("팔레트는 최대 256색입니다.");Mutate(()=>doc.palette.Add(c));}selected=c;UpdatePaletteSelection();}}
 Rectangle ValidSelection(){return Rectangle.Intersect(selection,new Rectangle(0,0,doc.width,doc.height));}
 void ClearSelection(){var r=ValidSelection();if(r.Width<=0||r.Height<=0)return;Mutate(()=>{var px=doc.layers[layerIndex].pixels;for(int y=r.Top;y<r.Bottom;y++)Array.Clear(px,y*doc.width+r.Left,r.Width);});}
 void FlipSelection(bool horizontal){var r=ValidSelection();if(r.Width<=0||r.Height<=0)return;Mutate(()=>{var px=doc.layers[layerIndex].pixels;var old=(string[])px.Clone();for(int y=0;y<r.Height;y++)for(int x=0;x<r.Width;x++)px[(r.Y+y)*doc.width+r.X+x]=old[(r.Y+(horizontal?y:r.Height-1-y))*doc.width+r.X+(horizontal?r.Width-1-x:x)];});}
 void RotateSelection(){var r=ValidSelection();if(r.Width<=0||r.Height<=0)return;var dest=new Rectangle(r.X,r.Y,r.Height,r.Width);if(dest.Right>doc.width||dest.Bottom>doc.height){Say("회전할 공간이 부족합니다.");return;}Mutate(()=>{var px=doc.layers[layerIndex].pixels;var old=(string[])px.Clone();for(int y=r.Top;y<r.Bottom;y++)Array.Clear(px,y*doc.width+r.Left,r.Width);for(int y=0;y<r.Height;y++)for(int x=0;x<r.Width;x++)px[(dest.Y+x)*doc.width+dest.X+r.Height-1-y]=old[(r.Y+y)*doc.width+r.X+x];});selection=dest;canvas.Invalidate();}
 void MoveSelection(int dx,int dy){var r=ValidSelection();if(r.Width<=0||r.Height<=0)return;var dest=new Rectangle(r.X+dx,r.Y+dy,r.Width,r.Height);if(dest.Left<0||dest.Top<0||dest.Right>doc.width||dest.Bottom>doc.height)return;Mutate(()=>{var px=doc.layers[layerIndex].pixels;var old=(string[])px.Clone();for(int y=r.Top;y<r.Bottom;y++)Array.Clear(px,y*doc.width+r.Left,r.Width);for(int y=0;y<r.Height;y++)Array.Copy(old,(r.Y+y)*doc.width+r.X,px,(dest.Y+y)*doc.width+dest.X,r.Width);});selection=dest;canvas.Invalidate();}
 void CopySelection(){var r=ValidSelection();if(r.Width<=0||r.Height<=0)return;copyWidth=r.Width;copyHeight=r.Height;copied=new string[copyWidth*copyHeight];var px=doc.layers[layerIndex].pixels;for(int y=0;y<copyHeight;y++)Array.Copy(px,(r.Y+y)*doc.width+r.X,copied,y*copyWidth,copyWidth);Say("선택 영역 복사됨");}
 void PasteSelection(){if(copied==null)return;var r=ValidSelection();int ox=r.Width<=0||r.Height<=0?0:r.X,oy=r.Width<=0||r.Height<=0?0:r.Y;Mutate(()=>{var colors=new HashSet<string>(doc.palette,StringComparer.OrdinalIgnoreCase);foreach(var c in copied)if(c!=null&&colors.Add(c)){if(doc.palette.Count>=256)throw new Exception("팔레트 한도");doc.palette.Add(c);}var px=doc.layers[layerIndex].pixels;for(int y=0;y<copyHeight&&oy+y<doc.height;y++)for(int x=0;x<copyWidth&&ox+x<doc.width;x++)px[(oy+y)*doc.width+ox+x]=copied[y*copyWidth+x];});}
 void MergeLayerDown(){if(layerIndex<=0){Say("아래 레이어가 없습니다.");return;}if(!doc.layers[layerIndex].visible||!doc.layers[layerIndex-1].visible){Say("두 레이어를 표시한 후 병합하세요.");return;}if(MessageBox.Show("현재 레이어를 아래 레이어와 병합할까요?","레이어 병합",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Mutate(()=>{if(layerIndex<=0||!doc.layers[layerIndex].visible||!doc.layers[layerIndex-1].visible)throw new Exception("레이어 상태가 변경되었습니다.");var upper=doc.layers[layerIndex];var lower=doc.layers[layerIndex-1];for(int i=0;i<upper.pixels.Length;i++)if(upper.pixels[i]!=null)lower.pixels[i]=upper.pixels[i];doc.layers.RemoveAt(layerIndex);layerIndex--;});}
 void DuplicateLayer(){if(doc.layers.Count>=16)throw new Exception("최대 16개 레이어입니다.");Mutate(()=>{var l=doc.layers[layerIndex];doc.layers.Insert(layerIndex+1,new Layer{name=l.name+" 복사",visible=l.visible,pixels=(string[])l.pixels.Clone()});layerIndex++;});}
 void DeleteLayer(){if(doc.layers.Count<=1)return;if(MessageBox.Show("레이어를 삭제할까요?","레이어",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Mutate(()=>{doc.layers.RemoveAt(layerIndex);layerIndex=Math.Max(0,layerIndex-1);});}
 void MoveLayer(int delta){int next=layerIndex+delta;if(next<0||next>=doc.layers.Count)return;Mutate(()=>{var l=doc.layers[layerIndex];doc.layers.RemoveAt(layerIndex);doc.layers.Insert(next,l);layerIndex=next;});}
 void RenameLayer(){using(var d=new Form{Text="레이어 이름",Width=340,Height=140,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=bg,ForeColor=fg}){var t=new TextBox{Dock=DockStyle.Top,Text=doc.layers[layerIndex].name,MaxLength=80,BackColor=panelBg,ForeColor=fg,BorderStyle=BorderStyle.FixedSingle};var b=new Button{Text="확인",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat,BackColor=panelBg,ForeColor=fg};d.Controls.Add(t);d.Controls.Add(b);d.AcceptButton=b;if(d.ShowDialog(this)==DialogResult.OK&&!String.IsNullOrWhiteSpace(t.Text))Mutate(()=>doc.layers[layerIndex].name=t.Text.Trim());}}
 void AddLayer(){if(doc.layers.Count>=16)throw new Exception("최대 16개 레이어입니다.");Mutate(()=>{doc.layers.Add(new Layer {name="레이어 "+(doc.layers.Count+1),visible=true,pixels=new string[doc.width*doc.height]});layerIndex=doc.layers.Count-1;});}
 void WriteProjectAtomic(string path,string content,bool backup=false){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,content,new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,backup?path+".bak":null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 void RestoreBackup(){string backup=state+".bak";if(!File.Exists(backup)){Say("복구할 이전 자동 저장이 없습니다.");return;}var restored=Decode(File.ReadAllText(backup,Encoding.UTF8));if(MessageBox.Show("이전 자동 저장으로 복구할까요? 현재 작업은 되돌리기로 복원할 수 있습니다.","자동 저장 복구",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Mutate(()=>{doc=restored;selection=Rectangle.Empty;layerIndex=0;});Say("이전 자동 저장 복구 완료");}
 void SaveProject(){Poll();using(var d=new SaveFileDialog {Filter="Dot Studio 프로젝트|*.dot.json",FileName="artwork.dot.json"})if(d.ShowDialog()==DialogResult.OK){WriteProjectAtomic(d.FileName,Encode());Say("프로젝트 저장: "+d.FileName);}}
 void LoadProject(){using(var d=new OpenFileDialog {Filter="Dot Studio 프로젝트|*.json"})if(d.ShowDialog()==DialogResult.OK){if(new FileInfo(d.FileName).Length>16000000)throw new Exception("프로젝트 파일이 너무 큽니다.");var p=ReadProjectFile(d.FileName);if(MessageBox.Show("현재 작업을 선택한 프로젝트로 바꿀까요?","프로젝트 열기",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;Mutate(()=>{doc=p;selection=Rectangle.Empty;layerIndex=0;});}}
 Bitmap Render(int scale){var b=new Bitmap(doc.width*scale,doc.height*scale,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);foreach(var l in doc.layers)if(l.visible)for(int y=0;y<doc.height;y++)for(int x=0;x<doc.width;x++){string c=l.pixels[y*doc.width+x];if(c!=null)using(var brush=new SolidBrush(ColorTranslator.FromHtml(c)))g.FillRectangle(brush,x*scale,y*scale,scale,scale);}}return b;}
 NumericUpDown animationFps;
 public class AnimationData {public int fps{get;set;}public int width{get;set;} public int height{get;set;} public List<string> images{get;set;}}
 static void WriteAnimationFile(string path,string encoded){string temp=path+".tmp-"+Guid.NewGuid().ToString("N");try{File.WriteAllText(temp,encoded,new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 void SaveAnimation(){if(frames.Count==0)return;using(var d=new SaveFileDialog{Filter="Dot animation|*.dotanim.json"})if(d.ShowDialog()==DialogResult.OK){var data=new AnimationData{fps=(int)animationFps.Value,width=frames[0].Width,height=frames[0].Height,images=new List<string>()};foreach(var frame in frames)using(var ms=new MemoryStream()){frame.Save(ms,ImageFormat.Png);data.images.Add(Convert.ToBase64String(ms.ToArray()));}string encoded=json.Serialize(data);if(Encoding.UTF8.GetByteCount(encoded)>16000000)throw new Exception("애니메이션 파일은 최대 16MB입니다.");WriteAnimationFile(d.FileName,encoded);Say("애니메이션 저장 완료");}}
 List<Bitmap> DecodeAnimation(string encoded,out AnimationData data){data=json.Deserialize<AnimationData>(encoded);if(data==null||data.images==null||data.images.Count<1||data.images.Count>120||data.width<1||data.height<1||data.width>256||data.height>256)throw new Exception("잘못된 애니메이션 파일");var loaded=new List<Bitmap>();try{foreach(var item in data.images)using(var ms=new MemoryStream(Convert.FromBase64String(item)))using(var img=Image.FromStream(ms)){if(img.Width!=data.width||img.Height!=data.height)throw new Exception("프레임 크기 불일치");loaded.Add(new Bitmap(img));}}catch{foreach(var frame in loaded)frame.Dispose();throw;}return loaded;}
 void LoadAnimation(ListBox list){using(var d=new OpenFileDialog{Filter="Dot animation|*.dotanim.json"})if(d.ShowDialog()==DialogResult.OK){if(new FileInfo(d.FileName).Length>16000000)throw new Exception("파일이 너무 큽니다.");AnimationData data;var loaded=DecodeAnimation(File.ReadAllText(d.FileName),out data);foreach(var frame in frames)frame.Dispose();frames=loaded;animationFps.Value=data.fps>=1&&data.fps<=60?data.fps:12;RefreshFrames(list,0);}}
 void RefreshFrames(ListBox list,int index){list.BeginUpdate();try{list.Items.Clear();for(int i=0;i<frames.Count;i++)list.Items.Add("Frame "+(i+1));list.SelectedIndex=frames.Count==0?-1:Math.Max(0,Math.Min(index,frames.Count-1));}finally{list.EndUpdate();}onionIndex=list.SelectedIndex;canvas.Invalidate();}
 void ReorderFrame(ListBox list,int delta){int i=list.SelectedIndex,j=i+delta;if(i<0||j<0||j>=frames.Count)return;var frame=frames[i];frames.RemoveAt(i);frames.Insert(j,frame);RefreshFrames(list,j);}
 void PreviewAnimation(int fps){if(frames.Count==0)return;using(var d=new Form{Text="Animation Preview",Width=480,Height=480,StartPosition=FormStartPosition.CenterParent})using(var clock=new System.Windows.Forms.Timer{Interval=Math.Max(1,1000/fps)}){int index=0;var view=new PictureBox{Dock=DockStyle.Fill,BackColor=Color.FromArgb(40,45,57)};view.Paint+=(s,e)=>{var b=frames[index];int scale=Math.Max(1,Math.Min(view.Width/b.Width,view.Height/b.Height));e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;e.Graphics.DrawImage(b,new Rectangle((view.Width-b.Width*scale)/2,(view.Height-b.Height*scale)/2,b.Width*scale,b.Height*scale));};d.Controls.Add(view);clock.Tick+=(s,e)=>{index=(index+1)%frames.Count;view.Invalidate();};clock.Start();d.ShowDialog(this);clock.Stop();}}
 static void WritePngAtomic(string path, Bitmap image){
  string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
  try{
   image.Save(temp,ImageFormat.Png);
   if(File.Exists(path))File.Replace(temp,path,null);
   else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }

 void WriteArtwork(string path,int scale){
  using(var image=Render(scale))WritePngAtomic(path,image);
 }

 static void WriteSheet(string path,IList<Bitmap> images){
  int w=images[0].Width,h=images[0].Height;
  int cols=Math.Min(8,images.Count),rows=(images.Count+cols-1)/cols;
  using(var sheet=new Bitmap(w*cols,h*rows,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(sheet)){
    g.Clear(Color.Transparent);
    for(int i=0;i<images.Count;i++)
     g.DrawImageUnscaled(images[i],(i%cols)*w,(i/cols)*h);
   }
   WritePngAtomic(path,sheet);
  }
 }

 void ExportSheet(){
  if(frames.Count==0)return;
  using(var d=new SaveFileDialog{Filter="PNG|*.png",FileName="spritesheet.png"})
   if(d.ShowDialog()==DialogResult.OK){
    WriteSheet(d.FileName,frames);
    Say("Sprite Sheet 저장 완료");
   }
 }

 void ExportPng(){
  Poll();
  using(var d=new SaveFileDialog {Filter="PNG 이미지|*.png",FileName="artwork-"+scaleBox.Value+"x.png"})
   if(d.ShowDialog()==DialogResult.OK){
    WriteArtwork(d.FileName,(int)scaleBox.Value);
    Say("PNG 저장 완료 · 정수 배율 / 투명 배경");
   }
 }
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
 int DetectGrid(Bitmap source){if(source.Width>4096||source.Height>4096)return 1;int w=source.Width,h=source.Height;int gcd=0,nx=0,ny=0;var previous=new int[w];for(int y=0;y<h;y++){int left=0;for(int x=0;x<w;x++){var c=source.GetPixel(x,y);int v=c.A==0?0:c.ToArgb();if(x>0&&v!=left){gcd=Gcd(gcd,x);nx++;}if(y>0&&v!=previous[x]){gcd=Gcd(gcd,y);ny++;}left=v;previous[x]=v;if(gcd==1)return 1;}}if(nx<2||ny<2)return 1;gcd=Gcd(Gcd(gcd,w),h);return gcd>1&&gcd<=64?gcd:1;}
 int Gcd(int a,int b){while(b!=0){int t=a%b;a=b;b=t;}return a;}
 void ImportImage(){using(var d=new OpenFileDialog {Filter="이미지|*.png;*.jpg;*.jpeg;*.bmp;*.gif"})if(d.ShowDialog()==DialogResult.OK){if(doc.layers.Count>=16)throw new Exception("레이어 한도에 도달했습니다.");using(var source=new Bitmap(d.FileName)){Mutate(()=>{int cell=samplingMode.SelectedIndex==2?DetectGrid(source):1;var px=new string[doc.width*doc.height];double fit=Math.Min((double)doc.width/source.Width,(double)doc.height/source.Height);int w=Math.Max(1,(int)Math.Round(source.Width*fit)),h=Math.Max(1,(int)Math.Round(source.Height*fit)),ox=(doc.width-w)/2,oy=(doc.height-h)/2;var colors=doc.palette.Select(c=>ColorTranslator.FromHtml(c)).ToArray();for(int y=0;y<h;y++)for(int x=0;x<w;x++){var c=SampleImage(source,x,y,w,h,samplingMode.SelectedIndex==1||cell>1);if(c.A<(int)alphaThreshold.Value)continue;int best=0,dist=int.MaxValue;for(int i=0;i<colors.Length;i++){int r=c.R-colors[i].R,g=c.G-colors[i].G,b=c.B-colors[i].B,z=r*r+g*g+b*b;if(z<dist){best=i;dist=z;}}px[(y+oy)*doc.width+x+ox]=doc.palette[best];}doc.layers.Add(new Layer {name=Path.GetFileNameWithoutExtension(d.FileName),visible=true,pixels=px});layerIndex=doc.layers.Count-1;});}Say("이미지를 현재 격자와 팔레트로 변환했습니다. 비율 유지 / 새 레이어");}}
 CheckBox removeIsolated,cleanSpeckles; ComboBox samplingMode; NumericUpDown colorCount, alphaThreshold;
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
   File.WriteAllText(request,json.Serialize(new {model=model.Text,prompt=prompt.Text,revision=doc.revision,width=doc.width,height=doc.height,sampling=samplingMode.SelectedIndex==2?"auto":samplingMode.SelectedIndex==1?"nearest":"box",removeIsolated=removeIsolated.Checked,cleanSpeckles=cleanSpeckles.Checked,colors=(int)colorCount.Value,alphaThreshold=(int)alphaThreshold.Value,transparent=transparentBackground.Checked,seed=new Random().Next(1,100000000)}),new UTF8Encoding(false));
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
 static void Require(bool condition,string message){if(!condition)throw new Exception("Regression: "+message);}
 void CheckArtworkPng(){
  var original=doc;
  string path=Path.Combine(home,"test-artwork.png");
  try{
   doc=Fresh(9,8);
   var lower=doc.layers[0].pixels;
   lower[0]="#172238";
   lower[1]="#172238";
   lower[71]="#E84393";
   var upper=new string[72];
   upper[1]="#00B894";
   doc.layers.Add(new Layer{name="Top",visible=true,pixels=upper});
   doc.layers.Add(new Layer{name="Hidden",visible=false,pixels=Enumerable.Repeat("#FFFFFF",72).ToArray()});
   for(int scale=1;scale<=32;scale++){
    WriteArtwork(path,scale);
    using(var image=new Bitmap(path)){
     Require(image.RawFormat.Guid==ImageFormat.Png.Guid,"PNG format");
     Require(image.Width==9*scale && image.Height==8*scale,"PNG dimensions at "+scale);
     for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++){
      int index=(y/scale)*9+x/scale;
      int rgb=index==0?0x172238:index==1?0x00B894:index==71?0xE84393:-1;
      var actual=image.GetPixel(x,y);
      if(rgb<0 ? actual.A!=0 : actual.A!=255 || (actual.ToArgb()&0xFFFFFF)!=rgb)
       throw new Exception("PNG mismatch at "+scale+"x ("+x+","+y+")");
     }
    }
   }
   var before=File.ReadAllBytes(path);
   bool rejected=false;
   using(var guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){
    try{WriteArtwork(path,1);}
    catch(IOException){rejected=true;}
    catch(UnauthorizedAccessException){rejected=true;}
   }
   Require(rejected && before.SequenceEqual(File.ReadAllBytes(path)),"locked PNG preserved");
   Require(Directory.GetFiles(home,"test-artwork.png.tmp-*").Length==0,"PNG temp cleanup");
  }finally{
   doc=original;
   if(File.Exists(path))File.Delete(path);
  }
 }

 void CheckSheetPng(){
  string path=Path.Combine(home,"test-sheet.png");
  var images=new List<Bitmap>();
  try{
   for(int i=0;i<9;i++){
    var frame=new Bitmap(9,8,PixelFormat.Format32bppArgb);
    images.Add(frame);
    frame.SetPixel(0,0,Color.FromArgb(255,i+1,120,210));
    frame.SetPixel(8,7,Color.White);
    if(i!=2 && i!=8)continue;
    WriteSheet(path,images);
    using(var sheet=new Bitmap(path)){
     int columns=i==2?3:8, rows=i==2?1:2;
     Require(sheet.Width==9*columns && sheet.Height==8*rows,"sprite sheet size");
     for(int y=0;y<sheet.Height;y++)for(int x=0;x<sheet.Width;x++){
      int slot=y/8*columns+x/9;
      var pixel=sheet.GetPixel(x,y);
      if(slot<=i && x%9==0 && y%8==0)
       Require(pixel.ToArgb()==Color.FromArgb(255,slot+1,120,210).ToArgb(),"sprite order");
      else if(slot<=i && x%9==8 && y%8==7)
       Require(pixel.ToArgb()==Color.White.ToArgb(),"sprite edge");
      else Require(pixel.A==0,"sprite transparency and unused cells");
     }
    }
   }
  }finally{
   foreach(var image in images)image.Dispose();
   if(File.Exists(path))File.Delete(path);
  }
 }

 void CheckStartupFiles(){
  string folder=Path.Combine(home,"startup-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,"project.json"),backup=path+".bak";
  string lockPath=Path.Combine(folder,"project.lock");
  Func<bool> unexpected=()=>{throw new Exception("Unexpected recovery prompt");};
  try{
   File.WriteAllText(lockPath,"other writer");
   bool blocked=false;
   try{OpenStartupProject(path,unexpected);}catch(IOException){blocked=true;}
   Require(blocked && !File.Exists(path) && File.ReadAllText(lockPath)=="other writer","startup respects lock ownership");
   File.Delete(lockPath);
   var blank=OpenStartupProject(path,unexpected);
   Require(blank.width==32 && ReadProjectFile(path).revision==blank.revision && !File.Exists(backup),"first start");

   var edited=Fresh(9,8);
   edited.layers[0].pixels[71]=edited.palette[0];
   edited.layers[0].name="작업 레이어";
   string saved=Path.Combine(folder,"작업.dot.json");
   WriteProjectAtomic(saved,json.Serialize(blank));
   WriteProjectAtomic(saved,json.Serialize(edited));
   var loaded=ReadProjectFile(saved);
   Require(loaded.layers[0].name=="작업 레이어" && loaded.layers[0].pixels[71]==edited.palette[0] && loaded.width==9 && loaded.height==8,"project save and reopen");

   // Simulate the MCP bridge winning the race after the initial existence check.
   WriteProjectAtomic(path,json.Serialize(loaded),true);
   byte[] current=File.ReadAllBytes(path),previous=File.ReadAllBytes(backup);
   Require(InitializeOrRecover(path,unexpected).revision==edited.revision,"startup adopts competing project");
   Require(current.SequenceEqual(File.ReadAllBytes(path)) && previous.SequenceEqual(File.ReadAllBytes(backup)),"startup leaves both snapshots intact");
   Require(!File.Exists(lockPath),"startup releases lock");
  }finally{Directory.Delete(folder,true);}
 }

 void CheckStartupRecovery(){
  string folder=Path.Combine(home,"recovery-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,"project.json"),backup=path+".bak";
  string lockPath=Path.Combine(folder,"project.lock");
  try{
   var project=Fresh(12,8);
   project.layers[0].pixels[95]=project.palette[2];
   File.WriteAllText(path,"{broken");
   byte[] damaged=File.ReadAllBytes(path);
   project.layers[0].pixels[0]="#010203";
   File.WriteAllText(backup,json.Serialize(project));
   byte[] invalid=File.ReadAllBytes(backup);
   bool prompted=false,rejected=false;
   try{OpenStartupProject(path,()=>{prompted=true;return true;});}catch(Exception){rejected=true;}
   Require(rejected && !prompted && !File.Exists(lockPath),"invalid backup rejected before confirmation");
   Require(damaged.SequenceEqual(File.ReadAllBytes(path)) && invalid.SequenceEqual(File.ReadAllBytes(backup)),"invalid files preserved");

   project.layers[0].pixels[0]=null;
   File.WriteAllText(backup,json.Serialize(project));
   byte[] valid=File.ReadAllBytes(backup);
   bool cancelled=false;
   try{OpenStartupProject(path,()=>false);}catch(OperationCanceledException){cancelled=true;}
   Require(cancelled && !File.Exists(lockPath) && Directory.GetFiles(folder).Length==2,"cancel releases lock and creates no files");
   Require(damaged.SequenceEqual(File.ReadAllBytes(path)) && valid.SequenceEqual(File.ReadAllBytes(backup)),"cancel keeps both files");

   var recovered=OpenStartupProject(path,()=>true);
   string archive=Directory.GetFiles(folder,"project.json.corrupt-*").Single();
   Require(damaged.SequenceEqual(File.ReadAllBytes(archive)),"corrupt original archived intact");
   Require(recovered.revision!=project.revision && ReadProjectFile(path).revision==recovered.revision,"fresh recovery revision");
   Require(ReadProjectFile(path).layers[0].pixels[95]==project.palette[2],"recovered pixel");
   File.Delete(path);
   var restored=OpenStartupProject(path,()=>true);
   Require(restored.revision!=recovered.revision && ReadProjectFile(path).layers[0].pixels[95]==project.palette[2],"restore missing file");
   Require(valid.SequenceEqual(File.ReadAllBytes(backup)) && !File.Exists(lockPath) && Directory.GetFiles(folder).Length==3,"backup preserved and no leftover files");
  }finally{Directory.Delete(folder,true);}
 }

 void RunRegression(){CheckStartupRecovery();CheckStartupFiles();CheckSheetPng();CheckArtworkPng();Require(!File.Exists(state+".bak"),"test requires fresh isolated project");string color=doc.palette[0];selected=color;tool.SelectedIndex=0;brushSize=2;Mutate(()=>PaintPixel(0,0));Require(doc.layers[0].pixels.Count(p=>p==color)==4,"2x2 brush");Require(Read().layers[0].pixels[0]==color,"persisted pixel");History(false);Require(doc.layers[0].pixels.All(p=>p==null),"undo");History(true);Require(doc.layers[0].pixels.Count(p=>p==color)==4,"redo");selection=new Rectangle(0,0,2,2);ClearSelection();Require(doc.layers[0].pixels.All(p=>p==null),"clear selection");Mutate(()=>Fill(0,0));Require(doc.layers[0].pixels.All(p=>p==color),"flood fill");Require(File.Exists(state+".bak"),"backup exists");Require(Decode(File.ReadAllText(state+".bak",Encoding.UTF8)).layers[0].pixels.All(p=>p==null),"backup previous state");Mutate(()=>{doc=Fresh(8,8);doc.layers[0].pixels[0]=color;});selection=new Rectangle(0,0,2,3);RotateSelection();Require(doc.layers[0].pixels[2]==color&&doc.layers[0].pixels[0]==null,"clockwise rotation");Require(Read().layers[0].pixels[2]==color,"rotation persisted");Size=new Size(1000,740);Application.DoEvents();FitCanvas();Application.DoEvents();Require(canvas.Width==doc.width*canvas.zoom+1,"canvas integer zoom");Require(canvas.Left>=0&&canvas.Top>=0,"canvas visible after fit");Require(Math.Abs(canvas.Left-(viewport.ClientSize.Width-canvas.Width)/2)<=20,"canvas centered horizontally");Size=new Size(1360,900);Application.DoEvents();FitCanvas();Application.DoEvents();Require(Math.Abs(canvas.Top-(viewport.ClientSize.Height-canvas.Height)/2)<=20,"canvas centered vertically");tool.SelectedIndex=8;Require(tool.SelectedIndex==8,"ellipse tool selection");Require(selectedColorLabel.Text.Contains(selected),"active color label");Require(selectedColorSwatch.BackColor.ToArgb()==ColorTranslator.FromHtml(selected).ToArgb(),"active color swatch");var firstSwatch=palette.Controls[0];selected=doc.palette[doc.palette.Count-1];UpdatePaletteSelection();Require(Object.ReferenceEquals(firstSwatch,palette.Controls[0]),"palette selection preserves controls");Require(selectedColorLabel.Text.Contains(selected),"palette selection updates label");zoomBox.SelectedIndex=2;Require(canvas.zoom==4&&canvasInfo.Text.Contains("4×"),"zoom status synchronization");Say("regression status");CanvasMove(canvas,new MouseEventArgs(MouseButtons.None,0,4,4,0));Require(status.Text=="regression status","persistent status message");Require(cursorInfo.Text=="X: 1  Y: 1","cursor coordinate status");FitCanvas();Require(canvasInfo.Text.Contains(canvas.zoom+"×"),"fit status synchronization");using(var testList=new ListBox()){frames.Add(new Bitmap(8,8));frames.Add(new Bitmap(8,8));var firstFrame=frames[0];RefreshFrames(testList,0);ReorderFrame(testList,1);Require(Object.ReferenceEquals(frames[1],firstFrame)&&testList.SelectedIndex==1,"animation reorder");Require((string)testList.Items[0]=="Frame 1"&&(string)testList.Items[1]=="Frame 2","animation frame numbering");Require(onionIndex==1,"animation onion selection");frames[1].Dispose();frames.RemoveAt(1);RefreshFrames(testList,1);Require(testList.SelectedIndex==0&&onionIndex==0,"animation deletion selection");frames[0].Dispose();frames.Clear();RefreshFrames(testList,0);Require(onionIndex==-1&&testList.Items.Count==0,"empty animation selection");}AnimationData invalidAnimation;bool invalidRejected=false;try{var invalidFrames=DecodeAnimation("{\"width\":8,\"height\":8,\"fps\":12,\"images\":[\"invalid base64\"]}",out invalidAnimation);foreach(var frame in invalidFrames)frame.Dispose();}catch(FormatException){invalidRejected=true;}Require(invalidRejected,"invalid animation payload rejected");string animationTestPath=Path.Combine(Path.GetTempPath(),"dotstudio-test-"+Guid.NewGuid().ToString("N")+".json");try{WriteAnimationFile(animationTestPath,"first");Require(File.ReadAllText(animationTestPath)=="first","animation file create");WriteAnimationFile(animationTestPath,"second");Require(File.ReadAllText(animationTestPath)=="second","animation file replace");using(var locked=new FileStream(animationTestPath,FileMode.Open,FileAccess.Read,FileShare.None)){bool rejected=false;try{WriteAnimationFile(animationTestPath,"third");}catch(IOException){rejected=true;}catch(UnauthorizedAccessException){rejected=true;}Require(rejected,"locked animation file rejects overwrite");}Require(File.ReadAllText(animationTestPath)=="second","failed overwrite preserves animation");Require(Directory.GetFiles(Path.GetDirectoryName(animationTestPath),Path.GetFileName(animationTestPath)+".tmp-*").Length==0,"animation temp cleanup");}finally{if(File.Exists(animationTestPath))File.Delete(animationTestPath);}var historyTest=new Stack<string>();for(int i=0;i<40;i++)PushHistory(historyTest,i.ToString());Require(historyTest.Count==32&&historyTest.Peek()=="39","history count limit");historyTest.Clear();var largeSnapshot=new string('x',9000000);PushHistory(historyTest,largeSnapshot);PushHistory(historyTest,largeSnapshot);Require(historyTest.Count==1,"history memory limit");PushHistory(historyTest,new string('y',16000001));Require(historyTest.Count==1&&historyTest.Peek().Length==16000001,"oversized newest snapshot retained");}
 void CheckRepeatedEdits(){
  Mutate(()=>{doc=Fresh(16,16);layerIndex=0;selection=Rectangle.Empty;});
  undo.Clear();
  redo.Clear();
  tool.SelectedIndex=0;
  brushSize=1;
  mirrorX=mirrorY=false;
  selected=doc.palette[0];
  var swatches=palette.Controls.Cast<Control>().ToArray();
  for(int i=0;i<96;i++){
   int x=i%16,y=i/16;
   Mutate(()=>PaintPixel(x,y));
  }
  Require(undo.Count==32 && redo.Count==0,"bounded repeated edits");
  for(int i=0;i<32;i++)History(false);
  Require(undo.Count==0 && redo.Count==32,"undo limit after repeated edits");
  var pixels=Read().layers[0].pixels;
  Require(pixels.Take(64).All(c=>c==selected) && pixels.Skip(64).All(c=>c==null),"undo persisted prefix");
  for(int i=0;i<32;i++)History(true);
  pixels=Read().layers[0].pixels;
  Require(pixels.Take(96).All(c=>c==selected) && pixels.Skip(96).All(c=>c==null),"redo persisted prefix");
  Require(swatches.SequenceEqual(palette.Controls.Cast<Control>()),"unchanged palette reuses buttons");
  History(false);
  tool.SelectedIndex=1;
  Mutate(()=>PaintPixel(0,0));
  Require(redo.Count==0 && Read().layers[0].pixels[0]==null,"eraser branches history");

  DuplicateLayer();
  tool.SelectedIndex=0;
  mirrorX=mirrorY=true;
  selected=doc.palette[1];
  Mutate(()=>PaintPixel(0,0));
  mirrorX=mirrorY=false;
  var saved=Read();
  Require(saved.layers.Count==2 && saved.layers[0].pixels[0]==null,"duplicate independent of source");
  Require(new int[]{0,15,240,255}.All(i=>saved.layers[1].pixels[i]==selected),"mirrored corners");
  Mutate(()=>doc.palette.Reverse());
  Require(swatches.All(control=>control.IsDisposed),"reordered palette releases old buttons");
  Require(palette.Controls[0].AccessibleName==doc.palette[0],"reordered palette reflects document");
 }

 void CheckMixedCaseColors(){
  Mutate(()=>{
   doc=Fresh(8,8);
   layerIndex=0;
   while(doc.palette.Count<256)doc.palette.Add("#"+doc.palette.Count.ToString("X6"));
   var pixels=doc.layers[0].pixels;
   pixels[0]="#00b894";
   pixels[1]="#00B894";
   pixels[3]="#00B894";
  });
  selection=new Rectangle(0,0,2,1);
  CopySelection();
  selection=new Rectangle(0,1,2,1);
  PasteSelection();
  var pasted=Read();
  Require(pasted.palette.Count==256 && pasted.layers[0].pixels[8]=="#00b894" && pasted.layers[0].pixels[9]=="#00B894","paste into full palette");
  selected=doc.palette[0];
  Mutate(()=>Fill(0,0));
  var result=Read().layers[0].pixels;
  Require(new int[]{0,1,8,9}.All(i=>result[i]==selected) && result[2]==null && result[3]=="#00B894","mixed case connected fill");
 }

 [STAThread] public static void Main(string[] args){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);if(args.Length==1&&args[0]=="--regression-test")Environment.SetEnvironmentVariable("DOTSTUDIO_HOME",Path.Combine(Path.GetTempPath(),"dotstudio-regression-"+Guid.NewGuid().ToString("N")));if(args.Length==1&&(args[0]=="--smoke-test"||args[0]=="--regression-test")){try{using(var studio=new Studio()){studio.Show();Application.DoEvents();if(args[0]=="--regression-test"){studio.RunRegression();studio.CheckRepeatedEdits();studio.CheckMixedCaseColors();}studio.Close();}Environment.ExitCode=0;}catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"dotstudio-smoke-error.txt"),e.ToString());Environment.ExitCode=1;}return;}try{Application.Run(new Studio());}catch(Exception e){MessageBox.Show(e.Message,"Dot Studio 시작 오류");}}
}
