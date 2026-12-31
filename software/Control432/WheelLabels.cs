using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

partial class Main {
 // Center of the exposed tread in the same world coordinates as the thumb caps.
 static readonly Point3D tread=new(-37.9,41.8,-5.1);
 const double cardWidth=180,cardHeight=92;
 readonly Border wheelCard=new(){Width=cardWidth,Height=cardHeight,CornerRadius=new(9),
  Background=B("#F2111721"),BorderBrush=B("#64758F"),BorderThickness=new(1),
  Padding=new(3),RenderTransform=new TranslateTransform()};
 readonly Line wheelLeader=new(){Stroke=B("#E1E8F4"),StrokeThickness=1.5,IsHitTestVisible=false};
 readonly Ellipse wheelPin=new(){Width=9,Height=9,Fill=B(Gold),Stroke=B("#101828"),StrokeThickness=1.5,
  IsHitTestVisible=false,RenderTransform=new TranslateTransform()};
 readonly TextBlock[] wheelValues=new TextBlock[3];
 readonly Border[] wheelRows=new Border[3];
 void SetupWheelLabels(){
  var rows=new StackPanel();
  wheelCard.Child=rows;
  wheelLayer.Children.Add(wheelLeader);
  wheelLayer.Children.Add(wheelPin);
  wheelLayer.Children.Add(wheelCard);
  foreach(int index in new[]{9,11,10}){
   int j=index-9;
   var line=new DockPanel{Margin=new Thickness(7,0,7,0),VerticalAlignment=VerticalAlignment.Center};
   line.Children.Add(new TextBlock{Text=new[]{"↑  Up","↓  Down","•  Click"}[j],Width=56,FontSize=13});
   var value=wheelValues[j]=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,
    TextAlignment=TextAlignment.Right,TextTrimming=TextTrimming.CharacterEllipsis};
   line.Children.Add(value);
   var row=wheelRows[j]=new Border{Height=28,CornerRadius=new(6),Child=line,
    Cursor=System.Windows.Input.Cursors.Hand};
   row.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;ChooseWheel(index);};
   rows.Children.Add(row);
  }
  wheelCard.PreviewMouseWheel+=(_,e)=>scene.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(
   e.MouseDevice,e.Timestamp,e.Delta){RoutedEvent=System.Windows.Input.Mouse.MouseWheelEvent});
 }
 void UpdateWheelLabels(){
  for(int j=0;j<3;j++){
   int index=9+j;
   var row=wheelRows[j];
   var value=P[index];
   wheelValues[j].Text=value=="Original"?new[]{"Scroll up","Scroll down","Middle click"}[j]:ActionLabel(index);
   row.ToolTip=InputName(index)+"  ·  "+(value=="Original"?"Default":value);
   bool chosen=selected==index&&page==0;
   row.Background=held[index]?B(Mint):chosen?B(Gold):Brushes.Transparent;
   TextBlock.SetForeground(row,held[index]||chosen?B(Dark):B("#F0F4FA"));
  }
 }
 void PositionWheelLabels(Vector3D look,Vector3D right,Vector3D up,double scale){
  var offset=tread-camera.Position;
  double x=scene.ActualWidth/2+scale*Vector3D.DotProduct(offset,right);
  double y=scene.ActualHeight/2-scale*Vector3D.DotProduct(offset,up);
  double facing=-Vector3D.DotProduct(look,new Vector3D(0,.48,-.877));
  double edge=Math.Min(Math.Min(x,scene.ActualWidth-x),Math.Min(y,scene.ActualHeight-y));
  double opacity=Math.Clamp(Math.Min((facing-.58)/.19,edge/18),0,1);
  wheelLayer.Opacity=opacity;
  wheelLayer.IsHitTestVisible=opacity>.6;
  if(opacity<=0)return;
  // Keep the entire card on one side of the wheel, clear of the tread.
  double gap=Math.Min(105,14*scale+10);
  bool left=x>=cardWidth+gap+4||x>=scene.ActualWidth/2;
  double cx=Math.Clamp(left?x-gap-cardWidth:x+gap,4,Math.Max(4,scene.ActualWidth-cardWidth-4));
  double cy=Math.Clamp(y-cardHeight/2,4,Math.Max(4,scene.ActualHeight-cardHeight-4));
  ((TranslateTransform)wheelCard.RenderTransform).X=cx;
  ((TranslateTransform)wheelCard.RenderTransform).Y=cy;
  ((TranslateTransform)wheelPin.RenderTransform).X=x-4.5;
  ((TranslateTransform)wheelPin.RenderTransform).Y=y-4.5;
  wheelLeader.X1=left?cx+cardWidth:cx;wheelLeader.Y1=cy+cardHeight/2;
  wheelLeader.X2=x;wheelLeader.Y2=y;
 }
}
