using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

public class GeneratedCandidate {
 public string original {get;set;} public string preview {get;set;}
 public List<string> palette {get;set;} public string[] pixels {get;set;} public int seed {get;set;}
}
public class GeneratedImages {
 public int width {get;set;} public int height {get;set;} public string revision {get;set;}
 public string prompt {get;set;} public List<GeneratedCandidate> candidates {get;set;}
}
public class NativePreview:Control {
 public GeneratedImages result; public GeneratedCandidate candidate;
 public NativePreview(){DoubleBuffered=true;BackColor=Color.FromArgb(25,29,39);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(result==null||candidate==null)return;int z=Math.Max(1,Math.Min(ClientSize.Width/result.width,ClientSize.Height/result.height));int ox=(ClientSize.Width-result.width*z)/2,oy=(ClientSize.Height-result.height*z)/2;
  var brushes=new Dictionary<string,SolidBrush>();try{for(int y=0;y<result.height;y++)for(int x=0;x<result.width;x++){string c=candidate.pixels[y*result.width+x]??((x+y)%2==0?"#373C46":"#2B303A");SolidBrush brush;if(!brushes.TryGetValue(c,out brush)){brush=new SolidBrush(ColorTranslator.FromHtml(c));brushes.Add(c,brush);}e.Graphics.FillRectangle(brush,ox+x*z,oy+y*z,z,z);}}finally{foreach(var brush in brushes.Values)brush.Dispose();}
 }
}
public class GenerationPreview:Form {
 GeneratedImages result; ComboBox choices; PictureBox original; NativePreview pixel; Label details;
 public GeneratedCandidate Selected {get{return result.candidates[choices.SelectedIndex];}}
 public GenerationPreview(GeneratedImages value){result=value;Text="생성 결과 비교 · 적용 전 미리보기";Size=new Size(1000,680);MinimumSize=new Size(800,580);StartPosition=FormStartPosition.CenterParent;Font=new Font("맑은 고딕",10);BackColor=Color.FromArgb(25,29,39);ForeColor=Color.White;
  var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(16)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,46));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,60));Controls.Add(layout);
  choices=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=280,ForeColor=Color.Black,BackColor=Color.White};for(int i=0;i<result.candidates.Count;i++)choices.Items.Add("후보 "+(i+1)+" · 시드 "+result.candidates[i].seed);layout.Controls.Add(choices,0,0);layout.SetColumnSpan(choices,2);
  layout.Controls.Add(new Label {Text="AI 원본 이미지",Dock=DockStyle.Fill},0,1);details=new Label {Dock=DockStyle.Fill};layout.Controls.Add(details,1,1);
  original=new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};pixel=new NativePreview {Dock=DockStyle.Fill,result=result};layout.Controls.Add(original,0,2);layout.Controls.Add(pixel,1,2);
  var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,10,0,0)};var apply=new Button {Text="선택한 후보를 새 레이어로 적용",Width=290,Height=38,DialogResult=DialogResult.OK,BackColor=Color.FromArgb(48,56,73),ForeColor=Color.White,UseVisualStyleBackColor=false};var cancel=new Button {Text="적용 안 함",Width=130,Height=38,DialogResult=DialogResult.Cancel,BackColor=Color.FromArgb(48,56,73),ForeColor=Color.White,UseVisualStyleBackColor=false};buttons.Controls.Add(apply);buttons.Controls.Add(cancel);var save=new Button{Text="PNG 저장",Width=110,Height=38};save.Click+=(s,e)=>{using(var d=new SaveFileDialog{Filter="PNG|*.png",FileName="candidate-"+Selected.seed+".png"})if(d.ShowDialog(this)==DialogResult.OK){using(var bitmap=new Bitmap(result.width,result.height)){for(int y=0;y<result.height;y++)for(int x=0;x<result.width;x++){var c=Selected.pixels[y*result.width+x];if(c!=null)bitmap.SetPixel(x,y,ColorTranslator.FromHtml(c));}bitmap.Save(d.FileName,System.Drawing.Imaging.ImageFormat.Png);}}};buttons.Controls.Add(save);layout.Controls.Add(buttons,0,3);layout.SetColumnSpan(buttons,2);AcceptButton=apply;CancelButton=cancel;
  choices.SelectedIndexChanged+=(s,e)=>{if(original.Image!=null)original.Image.Dispose();using(var stream=File.OpenRead(Selected.original))using(var image=Image.FromStream(stream))original.Image=new Bitmap(image);pixel.candidate=Selected;details.Text=result.width+" × "+result.height+" · "+Selected.palette.Count+"색 · 불투명 "+Math.Round(100.0*Array.FindAll(Selected.pixels,c=>c!=null).Length/Selected.pixels.Length)+"%";pixel.Invalidate();};choices.SelectedIndex=0;
 }
 protected override void Dispose(bool disposing){if(disposing&&original!=null&&original.Image!=null){original.Image.Dispose();original.Image=null;}base.Dispose(disposing);}
}
