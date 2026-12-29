using System;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.CompilerServices;
class OwnerCheck{
 static Type driver;
 [MethodImpl(MethodImplOptions.NoInlining)]
 static WeakReference One(){
   var c=new Control();
   var d=Activator.CreateInstance(driver,new object[]{c,new Action(delegate{})});
   driver.GetMethod("Wake").Invoke(d,null);
   driver.GetMethod("Sleep").Invoke(d,null);
   c.Dispose();
   return new WeakReference(c);
 }
 static int Count(){ using(var p=Process.GetCurrentProcess())return p.Threads.Count; }
 [STAThread] static void Main(string[] args){
   driver=Assembly.LoadFrom(args[0]).GetType("VineDock.VsyncDriver",true);
   One();Thread.Sleep(250);
   int before=Count();
   var all=new WeakReference[12];
   for(int i=0;i<all.Length;i++)all[i]=One();
   Thread.Sleep(650);GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
   Console.WriteLine("threads {0} -> {1}, controls retained {2}/12",before,Count(),Array.FindAll(all,w=>w.IsAlive).Length);
 }
}
