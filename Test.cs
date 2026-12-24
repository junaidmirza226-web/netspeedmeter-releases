using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using NetSpeedMeter;
class Test {
 [STAThread] static void Main(){
 Application.EnableVisualStyles();
 var f=new MainForm();
 var flags=BindingFlags.NonPublic|BindingFlags.Instance;
 var t=f.GetType();
 f.Show();
 Application.DoEvents();
 if(!f.Visible) throw new Exception("visibility");
 var fmt=t.GetMethod("FormatSpeed",flags);
 if((string)fmt.Invoke(f,new object[]{1024d})!="1.0 KB/s")throw new Exception("rate");
 ((ToolStripMenuItem)t.GetField("itemBits",flags).GetValue(f)).PerformClick();
 if((string)fmt.Invoke(f,new object[]{12500000d})!="100 Mbps")throw new Exception("Mbps");
 for(int i=0;i<15;i++){ System.Threading.Thread.Sleep(100); Application.DoEvents(); }
 Console.WriteLine(((NotifyIcon)t.GetField("trayIcon",flags).GetValue(f)).Text);
 t.GetField("downSpeed",flags).SetValue(f,124875000d);
 t.GetField("upSpeed",flags).SetValue(f,100d);
 using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save("sample.png");}
 t.GetMethod("ToggleOverlayVisibility",flags).Invoke(f,null);
 if(f.Visible)throw new Exception("hide");
 t.GetField("allowRealExit",flags).SetValue(f,true);f.Close();
 f=new MainForm();f.Show();
 if(f.Visible||!(bool)t.GetField("bits",flags).GetValue(f))throw new Exception("restore");
 t.GetMethod("ToggleOverlayVisibility",flags).Invoke(f,null);
 if(!f.Visible)throw new Exception("show");
 t.GetField("allowRealExit",flags).SetValue(f,true);f.Close();
 Console.WriteLine("PASS");
 }}
