Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Collections.Generic; using System.IO;
public static class Ico {
  static bool Navy(Color c){ return c.A>200 && c.B>c.R+40; }
  // the shield alone: in each row everything outside the first and last navy pixel is removed (that is only the motto)
  public static Bitmap Shield(string f){ var b=new Bitmap(f); for(int y=0;y<b.Height;y++){ int a=-1,z=-1; for(int x=0;x<b.Width;x++) if(Navy(b.GetPixel(x,y))){ if(a<0)a=x; z=x; } for(int x=0;x<b.Width;x++) if(a<0||x<a||x>z) b.SetPixel(x,y,Color.Transparent); } return b; }
  public static Rectangle Bounds(Bitmap b){ int l=9999,t=9999,r=0,d=0; for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++) if(b.GetPixel(x,y).A>40){ l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);d=Math.Max(d,y);} return Rectangle.FromLTRB(l,t,r+1,d+1); }
  // small sizes: the inner shield with the letters, on navy
  public static Bitmap Inner(Bitmap s){ var o=new Bitmap(s.Width,s.Height,PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(o)){ g.SmoothingMode=SmoothingMode.AntiAlias; var p=new GraphicsPath(); p.AddLines(new[]{new PointF(512,176),new PointF(786,244)}); p.AddBezier(786,244,772,480,690,640,512,752); p.AddBezier(512,752,334,640,252,480,238,244); p.CloseFigure(); g.SetClip(p); g.DrawImage(s,0,0,s.Width,s.Height); } return o; }
  public static Bitmap Fit(Bitmap s,Rectangle r,int n,float pad){ var cur=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(cur)) g.DrawImage(s,new Rectangle(0,0,r.Width,r.Height),r,GraphicsUnit.Pixel);
    while(Math.Max(cur.Width,cur.Height)>n*2){ var h=new Bitmap(Math.Max(1,cur.Width/2),Math.Max(1,cur.Height/2),PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(h)){ g.InterpolationMode=InterpolationMode.HighQualityBilinear; g.PixelOffsetMode=PixelOffsetMode.HighQuality; g.DrawImage(cur,0,0,h.Width,h.Height);} cur=h; }
    var o=new Bitmap(n,n,PixelFormat.Format32bppArgb); float k=n*(1-2*pad)/Math.Max(cur.Width,cur.Height), w=cur.Width*k,hh=cur.Height*k; using(var g=Graphics.FromImage(o)){ g.InterpolationMode=InterpolationMode.HighQualityBicubic; g.PixelOffsetMode=PixelOffsetMode.HighQuality; g.DrawImage(cur,(n-w)/2,(n-hh)/2,w,hh);} return o; }
  public static void Save(string crest,string dir,string ico){ var s=Shield(crest); var rb=Bounds(s); var i=Inner(s); var ri=Bounds(i); var parts=new List<byte[]>(); int[] all={16,24,32,48,64,128,256};
    foreach(int n in new[]{16,24,32,48,64,128,256,512,1024}){ var b= n<=32? Fit(i,ri,n,0): Fit(s,rb,n,.02f); b.Save(Path.Combine(dir,"icon_"+n+".png"),ImageFormat.Png); if(n<=256){ var m=new MemoryStream(); b.Save(m,ImageFormat.Png); parts.Add(m.ToArray()); } }
    using(var w=new BinaryWriter(File.Create(ico))){ w.Write((short)0);w.Write((short)1);w.Write((short)all.Length); int at=6+16*all.Length; for(int q=0;q<all.Length;q++){ byte z=(byte)(all[q]==256?0:all[q]); w.Write(z);w.Write(z);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(parts[q].Length);w.Write(at); at+=parts[q].Length; } foreach(var p in parts) w.Write(p); }
    var sheet=new Bitmap(1000,340); using(var g=Graphics.FromImage(sheet)){ g.Clear(Color.FromArgb(243,243,243)); g.FillRectangle(new SolidBrush(Color.FromArgb(32,32,32)),500,0,500,340); g.InterpolationMode=InterpolationMode.NearestNeighbor; for(int side=0;side<2;side++){ int x=10+side*500; foreach(int n in new[]{256,64,48,32,24,16}){ using(var b=new Bitmap(Path.Combine(dir,"icon_"+n+".png"))) g.DrawImage(b,x,20,n,n); x+=n+8; } using(var b=new Bitmap(Path.Combine(dir,"icon_16.png"))) g.DrawImage(b,280+side*500,120,96,96); using(var b=new Bitmap(Path.Combine(dir,"icon_32.png"))) g.DrawImage(b,384+side*500,120,96,96); } } sheet.Save(Path.Combine(Path.GetDirectoryName(ico),"icon sheet.png")); }
}
"@
$assets=(Resolve-Path "$PSScriptRoot\..\RasulCampus\Assets").Path
[Ico]::Save("$assets\Resources\Crest\crest.png","$assets\Icon","$PSScriptRoot\app.ico")
Get-ChildItem "$assets\Icon" | Select-Object Name,Length
