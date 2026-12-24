using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using NetSpeedMeter;
using Map = System.Collections.Generic.Dictionary<string, NetSpeedMeter.MainForm.Counters>;
using Count = NetSpeedMeter.MainForm.Counters;
class Test {
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern int GetWindowLong(IntPtr window, int index);
 static void Click(MainForm f, string field){
     ((ToolStripMenuItem)typeof(MainForm).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f)).PerformClick();
 }
 static void Measure(MainForm f){
     var process=System.Diagnostics.Process.GetCurrentProcess();
     var start=process.TotalProcessorTime;
     var watch=System.Diagnostics.Stopwatch.StartNew();
     long initial=process.WorkingSet64;
     int handles=process.HandleCount;
     while(watch.Elapsed.TotalSeconds<60){
         Application.DoEvents();
         System.Threading.Thread.Sleep(50);
     }
     process.Refresh();
     Console.WriteLine("CPU {0:F3}% of machine, working set {1:F1} to {2:F1} MiB, handles {3} to {4}",
         100*(process.TotalProcessorTime-start).TotalSeconds/watch.Elapsed.TotalSeconds/Environment.ProcessorCount,
         initial/1048576d,process.WorkingSet64/1048576d,handles,process.HandleCount);
 }

 static void Check(Map a, Map b, double seconds, double expectedDown, double expectedUp){
     double down, up;
     MainForm.Rates(a,b,seconds,out down,out up);
     if(down!=expectedDown || up!=expectedUp) throw new Exception("Unexpected rate");
 }
 [STAThread] static void Main(string[] args){
 var a=new Map{{"A",new Count(100,40)},{"B",new Count(500,50)}};
 var b=new Map{{"B",new Count(800,60)},{"A",new Count(5,55)}};
 var c=new Map{{"B",new Count(900,0)},{"C",new Count(999999,888888)}};
 Check(a,b,0.5,600,50);
 Check(b,c,2,50,0);
 Check(b,c,6,0,0);
 Check(c,a,1,0,50);
 Check(new Map(),c,1,0,0);
 System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
 Environment.CurrentDirectory=AppDomain.CurrentDomain.BaseDirectory;
 if(System.IO.File.Exists("settings.ini")) throw new Exception("Use build.bat test");
 Application.EnableVisualStyles();
 var f=new MainForm();
 var flags=BindingFlags.NonPublic|BindingFlags.Instance;
 var t=f.GetType();
 f.Show();
 Application.DoEvents();
 if(!f.Visible) throw new Exception("visibility");
 f.Location=new Point(-30000,-30000);
 foreach(ToolStripItem item in f.ContextMenuStrip.Items)
     if(item.Text=="Snap to Taskbar") item.PerformClick();
 if(!Screen.PrimaryScreen.Bounds.Contains(f.Bounds)) throw new Exception("snap");
 var fmt=t.GetMethod("FormatSpeed",flags);
 if((string)fmt.Invoke(f,new object[]{1024d})!="1.0 KB/s")throw new Exception("rate");
 ((ToolStripMenuItem)t.GetField("itemBits",flags).GetValue(f)).PerformClick();
 if((string)fmt.Invoke(f,new object[]{12500000d})!="100 Mbps")throw new Exception("Mbps");
 if((string)fmt.Invoke(f,new object[]{125000000d})!="1 Gbps")throw new Exception("Gbps");
 if((string)fmt.Invoke(f,new object[]{12500d})!="100 Kbps")throw new Exception("Kbps");
 var menu=(ToolStripMenuItem)t.GetField("itemAdapter",flags).GetValue(f);
 for(int open=0;open<2;open++){
     if(!menu.HasDropDownItems)throw new Exception("adapter menu is not expandable");
     f.ContextMenuStrip.Show(f,Point.Empty);
     menu.Select();
     menu.ShowDropDown();
     Application.DoEvents();
     if(!menu.DropDown.Visible || !menu.DropDownItems[0].Enabled ||
        !((ToolStripMenuItem)menu.DropDownItems[0]).Checked)throw new Exception("adapter menu");
     f.ContextMenuStrip.Close();
 }
 var select=t.GetMethod("SelectAdapter",flags);
 select.Invoke(f,new object[]{"missing"});
 if(((Map)t.GetMethod("ReadCounters",flags).Invoke(f,null)).Count!=0)throw new Exception("adapter isolation");
 select.Invoke(f,new object[]{""});
 for(int i=0;i<15;i++){ System.Threading.Thread.Sleep(100); Application.DoEvents(); }
 Console.WriteLine(((NotifyIcon)t.GetField("trayIcon",flags).GetValue(f)).Text);
 t.GetField("downSpeed",flags).SetValue(f,124875000d);
 t.GetField("upSpeed",flags).SetValue(f,100d);
 using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,f.ClientRectangle);bmp.Save("sample.png");}
 int full=f.Width;
 Click(f,"itemCompact");
 if(f.Width>=full)throw new Exception("compact");
 using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,f.ClientRectangle);bmp.Save("compact.png");}
 Click(f,"itemPass");
 if((GetWindowLong(f.Handle,-20)&32)!=0)throw new Exception("unlocked");
 Click(f,"itemLock");
 if((GetWindowLong(f.Handle,-20)&0x80020)!=0x80020)throw new Exception("layered pass");
 t.GetMethod("ToggleOverlayVisibility",flags).Invoke(f,null);
 if(f.Visible)throw new Exception("hide");
 t.GetField("allowRealExit",flags).SetValue(f,true);f.Close();
 f=new MainForm();f.Show();
 if(f.Visible||!(bool)t.GetField("bits",flags).GetValue(f))throw new Exception("restore");
 t.GetMethod("ToggleOverlayVisibility",flags).Invoke(f,null);
 if(!f.Visible || f.Width>=full || (GetWindowLong(f.Handle,-20)&32)==0)throw new Exception("restore compact lock");
 Click(f,"itemLock");
 if((GetWindowLong(f.Handle,-20)&32)!=0)throw new Exception("unlock");
 Click(f,"itemCompact");
 if(args.Length>0 && args[0]=="measure"){ Click(f,"itemLock"); Measure(f); }
 t.GetField("allowRealExit",flags).SetValue(f,true);f.Close();
 Console.WriteLine("PASS");
 }}
