using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
partial class Main {
 readonly GeometryModel3D[] models=new GeometryModel3D[16];
 readonly OrthographicCamera camera=new();
 double yaw,pitch,width;
 Point anchor,last;
 bool dragging;
 void ResetView(){yaw=-.24;pitch=0;width=145;CameraUpdate();}
 const double SecondsPerTurn=90;
 readonly System.Windows.Threading.DispatcherTimer spinTimer=new(){Interval=TimeSpan.FromMilliseconds(33)};
 readonly System.Diagnostics.Stopwatch rotationClock=new();
 bool rotating,buttonView;
 double idleSeconds;
 System.Windows.Controls.ComboBox assignmentMenu;
 void PausePreview(bool assignment=false){
  buttonView=assignment;
  Rotate(false);
 }
 void WatchAssignment(System.Windows.Controls.ComboBox menu){
  menu.DropDownOpened+=(_,_)=>{assignmentMenu=menu;PausePreview(true);};
  menu.DropDownClosed+=(_,_)=>{
   if(assignmentMenu==menu){assignmentMenu=null;PausePreview(true);}
  };
 }
 void Rotate(bool on){
  if(on){pitch=0;CameraUpdate();}
  rotating=on;
  idleSeconds=0;
  rotationClock.Restart();

 }
 void Advance(double elapsed){
  if(dragging)return;
  if(!rotating){
   if(assignmentMenu!=null||(page==0&&draftError!=null))return;
   idleSeconds+=elapsed;
   if(idleSeconds>=5){buttonView=false;Rotate(true);}
   return;
  }
  yaw=Math.IEEERemainder(yaw+elapsed*2*Math.PI/SecondsPerTurn,2*Math.PI);
  CameraUpdate();
 }
 void ChooseThumb(int index){
  selected=index;
  PausePreview(true);
  yaw=pitch=0;width=145;CameraUpdate();
  Page(0);
 }
 void CameraUpdate(){
  Vector3D vec=new(Math.Sin(yaw)*Math.Cos(pitch),Math.Sin(pitch),Math.Cos(yaw)*Math.Cos(pitch));
  camera.Position=new Point3D(0,38.4,0)+vec*220;camera.LookDirection=-vec;camera.UpDirection=new(0,1,0);
  camera.Width=width*Math.Max(1,scene.ActualWidth/Math.Max(1,scene.ActualHeight)/1.52);
  PositionLabels();
 }
 void Setup3D(){
  scene.Camera=camera;
  SetupLabels();
  var group=new Model3DGroup();
  group.Children.Add(new AmbientLight(Color.FromRgb(96,103,125)));
  group.Children.Add(new DirectionalLight(Colors.White,new(.35,-1,-.6)));
  group.Children.Add(new DirectionalLight(Color.FromRgb(145,170,210),new(-1,-.3,.3)));
  using var f=new BinaryReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Control.mouse.bin")??Assembly.GetExecutingAssembly().GetManifestResourceStream(Assembly.GetExecutingAssembly().GetManifestResourceNames().First(x=>x.EndsWith("mouse.bin"))));
  for(int i=0;i<models.Length;i++){
   var mesh=new MeshGeometry3D();
   int count=f.ReadInt32();
   for(int j=0;j<count;j++)mesh.Positions.Add(new(f.ReadSingle(),f.ReadSingle(),f.ReadSingle()));

   var byPoint=new Dictionary<Point3D,List<Vector3D>>();
   var normals=new List<Vector3D>();
   for(int k=0;k<count;k+=3){
    var p=mesh.Positions[k];var n=Vector3D.CrossProduct(mesh.Positions[k+1]-p,mesh.Positions[k+2]-p);
    if(n.LengthSquared>0)n.Normalize();
    for(int j=0;j<3;j++){
     var q=mesh.Positions[k+j];normals.Add(n);
     if(!byPoint.TryGetValue(q,out var list))byPoint[q]=list=new();
     list.Add(n);
    }
   }
   for(int k=0;k<count;k++){
    var sum=new Vector3D();
    foreach(var n in byPoint[mesh.Positions[k]])if(Vector3D.DotProduct(n,normals[k])>.84)sum+=n;
    if(sum.LengthSquared>0)sum.Normalize();mesh.Normals.Add(sum);
   }
   mesh.Freeze();
   models[i]=new(){Geometry=mesh};
   group.Children.Add(models[i]);
  }
  scene.Children.Add(new ModelVisual3D{Content=group});
  ResetView();
  spinTimer.Tick+=(_,_)=>{
   double elapsed=rotationClock.Elapsed.TotalSeconds;
   rotationClock.Restart();
   if(IsVisible&&WindowState!=WindowState.Minimized)Advance(Math.Min(elapsed,.1));
  };
  Closed+=(_,_)=>spinTimer.Stop();
  if(!testing)spinTimer.Start();
  home.Click+=(_,_)=>{buttonView=false;ResetView();Rotate(true);};
  Rotate(true);
  scene.SizeChanged+=(_,_)=>CameraUpdate();
  scene.MouseLeftButtonDown+=(_,e)=>{anchor=last=e.GetPosition(scene);scene.CaptureMouse();dragging=true;};
  scene.MouseMove+=(_,e)=>{
   if(!dragging||e.LeftButton!=MouseButtonState.Pressed)return;
   var pt=e.GetPosition(scene);
   if((pt-anchor).Length<=5&&last==anchor)return;
   PausePreview();
   yaw-=(pt.X-last.X)*.009;pitch=Math.Clamp(pitch+(pt.Y-last.Y)*.009,-1.48,1.48);last=pt;CameraUpdate();
  };
  scene.MouseLeftButtonUp+=(_,e)=>{
   scene.ReleaseMouseCapture();dragging=false;var p=e.GetPosition(scene);
   if((p-anchor).Length>5)return;
   if(VisualTreeHelper.HitTest(scene,p) is RayMeshGeometry3DHitTestResult hit){
    int i=Array.IndexOf(models,hit.ModelHit);
    if(i>=1&&i<=9)ChooseThumb(i-1);
    else if(i==13||i==14)ChooseWheel(11);
   }
  };
  scene.LostMouseCapture+=(_,_)=>dragging=false;
  scene.MouseWheel+=(_,e)=>{PausePreview();width=Math.Clamp(width*Math.Pow(.88,e.Delta/120d),48,230);CameraUpdate();};
 }
 void Paint(){
  for(int i=0;i<models.Length;i++){
   if(i==15){
    var black=new DiffuseMaterial(B("#070910"));black.Freeze();
    models[i].Material=models[i].BackMaterial=black;continue;
   }
   bool pressed=i switch{10=>held[12],11=>held[13],13 or 14=>held[9]||held[10]||held[11],_=>false};
   var tint=pressed?Mint:i is >0 and <10?held[i-1]?"#47E7BE":i-1==selected?Gold:"#CAD5E3":i==0?"#526074":i==12?"#344057":i==13?"#171B23":i==14?"#454B54":"#8999AB";
   var mat=new MaterialGroup();mat.Children.Add(new DiffuseMaterial(B(tint)));mat.Children.Add(new SpecularMaterial(B("#222637"),36));mat.Freeze();
   models[i].Material=models[i].BackMaterial=mat;
  }
 }
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Get_Device_ID_List_SizeW(out int size,string filter,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] ids,int size,uint flags);
 static bool? Receiver(){
  if(CM_Get_Device_ID_List_SizeW(out int size,null,256)!=0)return null;
  var ids=new char[size];
  if(CM_Get_Device_ID_ListW(null,ids,size,256)!=0)return null;
  return new string(ids).Contains(@"HID\VID_2FE3&PID_0001",StringComparison.OrdinalIgnoreCase);
 }
}



