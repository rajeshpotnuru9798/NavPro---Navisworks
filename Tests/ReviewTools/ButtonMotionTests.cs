using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NavPro.Frontend.Ui;

internal static partial class Program
{
    private sealed class MotionButton : ActionButton
    {
        internal void Hover() => OnMouseEnter(EventArgs.Empty);
        internal void Press() => OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
        internal void Release() => OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
        internal void LeaveHover() => OnMouseLeave(EventArgs.Empty);
        internal void PressSpace() => OnKeyDown(new KeyEventArgs(Keys.Space));
        internal void KeyRelease() => OnKeyUp(new KeyEventArgs(Keys.Space));
    }
    private static void ButtonMotionChecks()
    {
        using(var form=new Form { Name="ButtonMotionChecks",Size=new Size(500,220),StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000),ShowInTaskbar=false })
            using(var button=new MotionButton {Text="&Export Excel",Size=new Size(160,34),Location=new Point(20,20)})
        {
            form.Controls.Add(button); DialogTheme.Apply(form,button);form.Show();Application.DoEvents();
            var state=ButtonPresentation.Attach(button,true);
            Check(ReferenceEquals(state,ButtonPresentation.Attach(button,true)),"button presentation attaches once without duplicate subscriptions");
            Check(!state.IsAnimating,"buttons allocate no running animation timer at idle");
            int clicks=0;button.Click+=(_,__)=>clicks++;
            var bounds=button.Bounds;string text=button.Text;
            button.Hover();button.Press();button.Release();
            int before=clicks;button.PerformClick();
            Check(clicks==before+1,"presentation dispatches each programmatic Click exactly once");
            before=clicks;button.PressSpace();button.KeyRelease();
            Check(clicks==before+1,"Space retains native single-click keyboard activation");
            Check(button.Bounds==bounds&&button.Text==text,"animation preserves control bounds and mnemonic labels");
            var clock=Stopwatch.StartNew();while(state.IsAnimating&&clock.ElapsedMilliseconds<600){Application.DoEvents();System.Threading.Thread.Sleep(10);}
            Check(!state.IsAnimating,"hover/press animation stops after its bounded transition");
            button.Press();button.Enabled=false;
            Check(!state.IsAnimating,"disabling a busy action immediately stops presentation work");
            before=clicks;button.PerformClick();Check(clicks==before,"disabled buttons cannot dispatch an action");
            button.Enabled=true;button.Hover();button.Visible=false;
            Check(!state.IsAnimating,"hidden tools stop button animation timers");
            button.Visible=true;button.Hover();button.Dispose();
            Check(!state.IsAnimating,"disposing a dialog disposes its animation timer");
            form.Close();
        }
    }
    // Test-owned forms only. No Autodesk model or UI is accessed by this benchmark.
    private static void ButtonPerformance(string[] args)
    {
        var label = args.Last();
        var folder = Path.GetFullPath("Tests/Artifacts/ButtonPerformance"); Directory.CreateDirectory(folder);
        System.Reflection.MethodInfo baselineTheme = null;
        if (label.StartsWith("baseline"))
        {
            var baselineAssembly=System.Reflection.Assembly.LoadFile(Path.Combine(folder,"BaselineTestRunner.exe"));
            baselineAssembly.GetType("NavPro.Frontend.Ui.WindowPreferences").GetField("StorageRoot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).SetValue(null,WindowPreferences.StorageRoot);
            baselineTheme=baselineAssembly.GetType("NavPro.Frontend.Ui.DialogTheme").GetMethod("Apply");
        }
        Application.EnableVisualStyles();
        var setup = new List<double>(); var paint = new List<double>(); var dispatch = new List<double>();
        long clickCount = 0;
        for (int sample = -2; sample < 9; sample++)
        {
            using (var form = new Form { Name="ButtonPerformance", ClientSize=new Size(1000,420), ShowInTaskbar=false, StartPosition=FormStartPosition.Manual, Location=new Point(-20000,-20000) })
            {
                var buttons = Enumerable.Range(0, 64).Select(i => {
                    Button button=baselineTheme!=null?new Button():new ActionButton();
                    button.Text=i%2==0?"Export Excel":"Apply checked";button.Size=new Size(118,32);button.Location=new Point(i%8*124,i/8*42);button.TabIndex=i;
                    return button;
                }).ToArray();
                foreach(var button in buttons) { button.Click += (_,__)=>clickCount++; form.Controls.Add(button); }
                var primary=buttons.Where((b,i)=>i%2==1).ToArray();
                var clock=Stopwatch.StartNew();
                if(baselineTheme!=null)baselineTheme.Invoke(null,new object[]{form,primary});else DialogTheme.Apply(form,primary);
                clock.Stop();
                if(sample>=0)setup.Add(clock.Elapsed.TotalMilliseconds);
                form.Show(); Application.DoEvents();
                using(var bitmap=new Bitmap(118,32))
                {
                    clock.Restart();for(int i=0;i<128;i++)buttons[i%64].DrawToBitmap(bitmap,new Rectangle(0,0,118,32));clock.Stop();
                    if(sample>=0)paint.Add(clock.Elapsed.TotalMilliseconds/128);
                }
                clock.Restart();for(int i=0;i<500;i++)buttons[i%64].PerformClick();clock.Stop();
                if(sample>=0)dispatch.Add(clock.Elapsed.TotalMilliseconds/500);
                if(sample==0){using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(folder,label+".png"));}}
                form.Close();
                if(sample==0&&args.Contains("--render-only"))return;
            }
        }
        Func<List<double>,double> median=values=>values.OrderBy(v=>v).ElementAt(values.Count/2);
        var result=new {label,process=Environment.Is64BitProcess?"x64":"x86",samples=9,buttons=64,repaintsPerSample=128,clicksPerSample=500,setup64Milliseconds=median(setup),paintButtonMilliseconds=median(paint),dispatchClickMilliseconds=median(dispatch),clickCount,scope="Detached WinForms UI only; no native Navisworks performance measured"};
        string json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(result);
        File.WriteAllText(Path.Combine(folder,label+".json"),json);Console.WriteLine(json);
        Check(clickCount==5500,"benchmark dispatches each click exactly once without artificial delay");
    }
}
