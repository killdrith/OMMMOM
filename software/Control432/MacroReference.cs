using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Main {
 Window reference;
 void MacroHeading(){
  var row=Add(new DockPanel(),0);
  var link=ButtonFor("Reference",OpenReference);
  link.Content=new TextBlock{Text="Reference",TextDecorations=TextDecorations.Underline,Foreground=B(Gold)};
  link.Background=Brushes.Transparent;link.Padding=new(8,5,0,5);
  DockPanel.SetDock(link,Dock.Right);row.Children.Add(link);
  row.Children.Add(new TextBlock{Text="Macro editor",FontSize=23,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});
 }
 void OpenReference(){
  if(reference!=null){
   if(reference.WindowState==WindowState.Minimized)reference.WindowState=WindowState.Normal;
   reference.Activate();return;
  }
  var window=new Window{Owner=this,Title="OMMMOM Control   /   Script reference",Icon=Icon,
   Width=Math.Min(650,SystemParameters.WorkArea.Width),Height=Math.Min(680,SystemParameters.WorkArea.Height),
   MinWidth=410,MinHeight=340,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=B("#10141C"),Foreground=Brushes.White,FontFamily=FontFamily,FontSize=15,
   Content=ReferenceContent(),ShowInTaskbar=false};
  window.Resources.MergedDictionaries.Add(Resources);
  window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)window.Close();};
  window.Closed+=(_,_)=>reference=null;
  window.Show();reference=window;
 }
 DockPanel ReferenceContent(){
  var root=new DockPanel{Background=B("#10141C")};
  var header=new StackPanel{Margin=new(22,17,22,10)};
  DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  header.Children.Add(new TextBlock{Text="Script reference",Foreground=Brushes.White,FontSize=24,FontWeight=FontWeights.SemiBold});
  var tabs=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new(0,14,0,0)};
  header.Children.Add(tabs);
  var body=new StackPanel{Margin=new(22,0,22,22)};
  var scrollView=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  root.Children.Add(scrollView);
  void Line(string text,bool heading=false){
   body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=heading?17:14,
    FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,Foreground=heading?Brushes.White:B("#C0CDDE"),Margin=new(0,heading?13:5,0,0)});
  }
  void Code(string script){
   if(testing)Profile.Parse(script);
   body.Children.Add(new TextBox{Text=script,IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=15,
    Background=B("#202937"),Foreground=B("#FFE0AC"),BorderThickness=new(0),Padding=new(12,8,12,8),Margin=new(0,7,0,0)});
  }
  void Entry(string example,string description){
   var row=new DockPanel{Margin=new(0,6,0,0),Background=B("#1B2330")};
   row.Children.Add(new TextBlock{Text=example,Width=127,Foreground=B(Gold),FontFamily=new FontFamily("Consolas"),Margin=new(12,11,0,9)});
   row.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,FontSize=14,Foreground=Brushes.White,Margin=new(0,9,12,9)});
   body.Children.Add(row);
  }
  void Select(int index){
   for(int i=0;i<tabs.Children.Count;i++){
    var tab=(Button)tabs.Children[i];tab.Foreground=B(i==index?Gold:Dim);tab.Background=B(i==index?"#352D24":"#1B2330");
   }
   body.Children.Clear();scrollView.ScrollToTop();
   if(index==0){
    Line("Writing a script",true);
    Line("Write one command per line. Separate the command and its value with a space. Capitalization is optional. Blank lines and spaces around + are ignored.");
    Entry("Tap Ctrl+C","Press the keys together for 30 ms, then release them in reverse order.");
    Entry("Down Shift","Hold a key or combination across later steps.");
    Entry("Up Shift","Release a held key or combination. Use Up before the next step that should run without it.");
    Entry("Wait 250","Pause for 250 milliseconds. Held keys stay down. Use a whole number from 1 to 10,000.");
    Line("Combining keys",true);
    Line("Join up to five distinct key names with +. Type combinations directly in the editor. To keep Ctrl held across taps, use Down Ctrl, then tap just the other keys.");
    Code("Down Ctrl\nTap A\nWait 150\nTap C\nUp Ctrl");
    Line("Scripts run from top to bottom. Comments, quoted text, loops, variables and conditions are unsupported.");
   }else if(index==1){
    Line("Accepted key names",true);
    Line("Use these names with Tap, Down or Up. Back means Backspace. In Up Up, the first word releases the Up arrow.");
    string[] starts={"Ctrl","A","0","F1","Space","PrintScreen","OemMinus","VolumeUp","LButton"};
    string[] groups={"Modifiers","Letters","Digits","Function keys","Editing and navigation","System keys","Punctuation","Media and browser","Mouse buttons"};
    for(int i=0;i<starts.Length;i++){
     int start=Array.IndexOf(Profile.Keys,starts[i]);
     int end=i+1<starts.Length?Array.IndexOf(Profile.Keys,starts[i+1]):Profile.Keys.Length;
     Line(groups[i],true);Line(string.Join("   ",Profile.Keys[start..end]));
     if(starts[i]=="OemMinus")Line("On a US keyboard these correspond to −, =, comma, period, /, [ , ] and the grave accent key, in order. Layouts vary.");
    }
    Line("LButton, RButton and MButton are left, right and middle click. XButton1 and XButton2 are the two extra mouse buttons.");
   }else if(index==2){
    Line("Select a script, press Ctrl+C, then paste it into the editor with Ctrl+V. Each example is a separate script.");
    Line("Screenshots",true);Code("Tap PrintScreen\nWait 250\nTap Windows+Shift+S");
    Line("Copy and paste",true);Code("Tap Ctrl+C\nWait 150\nTap Ctrl+V");
    Line("Hold Shift for two right arrows",true);Code("Down Shift\nTap Right\nWait 100\nTap Right\nUp Shift");
    Line("Send two extended function keys",true);Code("Tap Ctrl+F15\nWait 250\nTap F24");
    Line("Double left click",true);Code("Tap LButton\nWait 100\nTap LButton");
   }else{
    Line("Playback",true);
    Line("Press a thumb button once to start its macro. Releasing the button lets the sequence finish. Holding it does not repeat it. Another press of that button during playback is ignored.");
    Line("The mouse releases any keys still held by that macro at the end. A Tap releases every key in its combination, even a modifier held by an earlier Down.");
    Line("Timing and limits",true);
    Line("Each macro accepts 1–128 steps and up to 5,000 characters. A profile holds up to 64 macros. Choose a unique name of up to 36 characters.");
    Line("The whole profile must fit in 16,352 bytes. Each assigned macro can use 1,023 instructions. Wait uses one. Down and Up use one per key plus one delay. Tap uses two per key plus two delays.");
    Line("The editor allows a 60,000 ms timing budget. It counts each Wait at its stated duration and each Tap, Down or Up as 35 ms.");
    Line("Actual timing depends on the report rate. The mouse adds a short gap after each key command, at least 6 ms or one report interval plus 1 ms, whichever is longer.");
    Line("A combination accepts five distinct keys. Across simultaneous actions the mouse reports up to ten ordinary keyboard keys, with modifiers handled separately.");
    Line("Editing and saving",true);
    Line("Use Create macro for a new script. Under Thumb buttons, choose Macro and select its name. Valid edits to existing macros go live automatically. Invalid edits stay in the editor as drafts.");
    Line("Use Save to mouse to keep the profile after a restart. Saved macros run on the mouse with Control closed.");
   }
  }
  foreach(var caption in new[]{"Syntax","Keys","Examples","Playback"}){
   int index=tabs.Children.Count;
   var tab=ButtonFor(caption,()=>Select(index));tab.Margin=new(0,0,4,0);tab.Padding=new(2,8,2,8);
   tabs.Children.Add(tab);
  }
  Select(0);
  return root;
 }
}

