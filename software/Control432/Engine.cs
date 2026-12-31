using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

class Engine {
 delegate IntPtr Hook(int n,IntPtr w,IntPtr l);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Hook callback,IntPtr module,uint thread);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int n,IntPtr w,IntPtr l);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint p,ref int value,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")] static extern bool SetSpeed(uint action,uint p,IntPtr value,uint flags);
 [StructLayout(LayoutKind.Explicit,Size=40)]struct Input{
  [FieldOffset(0)]public uint type;
  [FieldOffset(8)]public ushort vk;
  [FieldOffset(12)]public uint flags;
  [FieldOffset(16)]public int data;
  [FieldOffset(20)]public int mouseFlags;
 }
 [DllImport("user32.dll")]static extern uint SendInput(uint count,Input[] input,int size);
 public Action<int,bool> Changed;
 public Action<string> Error;
 public Profile Current;
 public bool Enabled;
 readonly Hook cb;
 IntPtr handle;
 Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
 int original;
 public int Speed {get{int s=10;SystemParametersInfo(112,0,ref s,0);return s;}}
 public Engine(){cb=Handle;}
 public bool Start(){handle=SetWindowsHookEx(13,cb,GetModuleHandle(null),0);return handle!=IntPtr.Zero;}
 Dictionary<int,int> held=new();
 Dictionary<int,int[]> active=new();
 HashSet<int> physical=new(), suppressed=new();
 CancellationTokenSource source=new();
 int runs;
 public Action<int,bool> Mock;
 void Emit(int key,bool down){
  if(Mock!=null){Mock(key,down);return;}
  Input v=new();
  if(key is 1 or 2 or 4 or 5 or 6){
    v.mouseFlags=(key switch{1=>2,2=>8,4=>32,_=>128})*(down?1:2);
    if(key>=5)v.data=key-4;
  }else{
   v.type=1;v.vk=(ushort)key;v.flags=(uint)((down?0:2)|((key>=33&&key<=46)||key>=166&&key<=179?1:0));
  }
  if(SendInput(1,new[]{v},40)==0)Error?.Invoke("Windows blocked this action. Check the target application.");
 }
 void Press(int k){
  if(held.TryGetValue(k,out int n)){held[k]=n+1;return;}
  held[k]=1;Emit(k,true);
 }
 void Release(int k){
  if(!held.ContainsKey(k))return;
  if(--held[k]==0){held.Remove(k);Emit(k,false);}
 }
 async Task Run(string text,CancellationToken token){
  if(runs>=9||token.IsCancellationRequested)return;
  runs++;var local=new List<int>();
  try{
   foreach(var step in Profile.Parse(text)){
    token.ThrowIfCancellationRequested();
    if(step.cmd=="wait"){await Task.Delay(step.ms,token);continue;}
    if(step.cmd!="up")foreach(int k in step.keys){Press(k);local.Add(k);}
    if(step.cmd=="tap")await Task.Delay(30,token);
    if(step.cmd!="down")foreach(int k in step.keys.Reverse())if(local.Remove(k))Release(k);
    await Task.Delay(5,token);
   }
  }catch(OperationCanceledException){}finally{if(!token.IsCancellationRequested)foreach(int k in local.AsEnumerable().Reverse())Release(k);runs--;}
 }
 public bool InputKey(int i,bool down){
  if(!down){
   physical.Remove(i);Changed?.Invoke(i,false);
   if(active.Remove(i,out var keys))foreach(int k in keys.Reverse())Release(k);
   return suppressed.Remove(i);
  }
  if(!physical.Add(i))return suppressed.Contains(i);
  Changed?.Invoke(i,true);
  string a=Current.Map[i];
  if(!Enabled||a=="Original")return false;
  suppressed.Add(i);
  if(a.StartsWith("Macro · ")){var t=source.Token;var text=Current.Macros[a[8..]];dispatcher.InvokeAsync(()=>Run(text,t));}
  else if(a!="Disabled"){
   var keys=Profile.Chord(a);active[i]=keys;
   foreach(var k in keys)Press(k);
  }
  return true;
 }
 IntPtr Handle(int code,IntPtr w,IntPtr l){
  if(code>=0){
   int i=Marshal.ReadInt32(l)-124;
   if(i>=0&&i<9&&(Marshal.ReadInt32(l,8)&16)==0){
    bool down=(long)w==256||(long)w==260;
    if(InputKey(i,down))return new IntPtr(1);
   }
  }
  return CallNextHookEx(handle,code,w,l);
 }
 public void Reset(){
  source.Cancel();source.Dispose();source=new();
  foreach(int k in held.Keys.Reverse().ToArray())Emit(k,false);
  held.Clear();active.Clear();
  if(original!=0){SetSpeed(113,0,new IntPtr(original),0);original=0;}
 }
 public void Apply(Profile p,bool enable){
  Reset();Current=p;Enabled=enable;
  if(enable&&p.UseSpeed&&Mock==null){original=Speed;SetSpeed(113,0,new IntPtr(p.Speed),0);}
 }
 public void Close(){if(handle!=IntPtr.Zero)UnhookWindowsHookEx(handle);Reset();}
}


