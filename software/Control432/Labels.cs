using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

partial class Main {
 // Surface points in display coordinates, sampled on the nine H3 caps.
 static readonly Point3D[] centers={
  new(-10.2,44.96,22.22),new(-1.1,44.09,20.32),new(11.75,44.1,19.18),
  new(-6.1,36.34,23.38),new(2.7,35.64,23.42),new(15.9,35.69,23.39),
  new(-10.45,28.88,29),new(-1.27,29.63,29.43),new(11.79,29.37,30.64)
 };
 readonly TextBlock[] legends=new TextBlock[9];
 void SetupLabels(){
  for(int i=0;i<9;i++){
   var text=legends[i]=new TextBlock{FontSize=12,FontWeight=FontWeights.Bold,
    Foreground=B("#101828"),TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
   // Keep text layout and glyph rasterization independent of the camera angle.
   var box=new Image{Stretch=Stretch.Fill,RenderTransform=new MatrixTransform()};
   RenderOptions.SetBitmapScalingMode(box,BitmapScalingMode.HighQuality);
   labels.Children.Add(box);
  }
  SetupWheelLabels();
  UpdateLabels();
 }
 string BindingName(int i){
  var value=P.Map[i];
  return value=="Original"?"F"+(13+i):value.StartsWith("Macro · ")?value[8..]:value;
 }
 void UpdateLabels(){
  UpdateWheelLabels();
  for(int i=0;i<9;i++){
   string name=BindingName(i);
   if(P.Map[i]=="Disabled")name="—";
   else if(!P.Map[i].StartsWith("Macro · ")){
    name=name.Replace("Ctrl+","⌃").Replace("Shift+","⇧").Replace("Alt+","⎇").Replace("Windows+","Win+").Replace("PrintScreen","PrtSc").Replace("ScrollLock","ScrLk").Replace("Pause/Break","Pause");
   }

   legends[i].Tag=P.Map[i];
   if(legends[i].Text!=name){
    legends[i].Text=name;
    ((Image)labels.Children[i]).Source=null;
   }
  }
  PositionLabels();
 }
 void PositionLabels(){
  if(scene.ActualWidth<=0||legends[0]==null)return;
  var look=camera.LookDirection;look.Normalize();
  var right=Vector3D.CrossProduct(look,camera.UpDirection);right.Normalize();
  var up=Vector3D.CrossProduct(right,look);
  PositionWheelLabels(look,right,up,scene.ActualWidth/camera.Width);
  double facing=-Vector3D.DotProduct(look,new Vector3D(.02,.458,.889));
  labels.Opacity=Math.Clamp((facing-.56)/.19,0,1);
  if(labels.Opacity==0)return;
  double scale=scene.ActualWidth/camera.Width;
  for(int i=0;i<9;i++){
   var offset=centers[i]-camera.Position;
   double x=scene.ActualWidth/2+scale*Vector3D.DotProduct(offset,right);
   double y=scene.ActualHeight/2-scale*Vector3D.DotProduct(offset,up);
   var box=(Image)labels.Children[i];
   double w=(i%3==2?13:6.45)*scale,h=4.1*scale;
   if(box.Width!=w||box.Source==null){
    legends[i].MaxWidth=Math.Max(w*14/h*1.45,w*1.3);
    box.Width=w;box.Height=h;
    var raster=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(w*3),(int)Math.Ceiling(h*3),288,288,PixelFormats.Pbgra32);
    var fit=new Viewbox{Child=legends[i],Stretch=Stretch.Uniform,Width=w,Height=h};
    fit.Measure(new Size(w,h));fit.Arrange(new Rect(0,0,w,h));
    raster.Render(fit);raster.Freeze();fit.Child=null;box.Source=raster;
   }
   // Project from a fixed center with fractional pixels, without rearranging the canvas.
   double sx=Math.Max(.62,Math.Abs(right.X)),sy=Math.Min(1,facing/.8);
   ((MatrixTransform)box.RenderTransform).Matrix=new Matrix(sx,0,0,sy,x-w*sx/2,y-h*sy/2);
  }
 }
}



