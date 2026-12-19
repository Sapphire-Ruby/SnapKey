using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using RectD = System.Drawing.Rectangle;

namespace SnapKey
{
    internal static class Tests
    {
        private static int count;
        private static void Check(bool good, string name)
        {
            if (!good) throw new Exception("Failed: " + name);
            count++;
        }
        private static Display Screen(string name, int x, int y, int w, int h)
        {
            return new Display(name, new RectD(x,y,w,h), new RectD(x,y,w,h-42), name == "main");
        }
        private static void Geometry()
        {
            foreach (var work in new[] { new RectD(0,0,1920,1040), new RectD(-1919,-337,1919,1079),
                new RectD(78,0,2482,1440), new RectD(840,-1920,1080,1873) })
            {
                Func<Zone,RectD> p = z => Layout.Place(work,z);
                var left = p(Zone.Left); var right = p(Zone.Right);
                Check(left.Right == right.Left && RectD.Union(left,right) == work, "halves");
                Check(p(Zone.TopLeft).Bottom == p(Zone.BottomLeft).Top &&
                    RectD.Union(p(Zone.TopLeft),p(Zone.BottomLeft)) == left, "left quarters");
                Check(p(Zone.TopRight).Bottom == p(Zone.BottomRight).Top &&
                    RectD.Union(p(Zone.TopRight),p(Zone.BottomRight)) == right, "right quarters");
                Check(p(Zone.ThirdLeft).Right == p(Zone.ThirdCenter).Left &&
                    p(Zone.ThirdCenter).Right == p(Zone.ThirdRight).Left &&
                    RectD.Union(p(Zone.ThirdLeft),p(Zone.ThirdRight)) == work, "thirds");
            }
            var main = Screen("main",0,0,1920,1080);
            var leftScreen = Screen("left",-1080,-440,1080,1920);
            var above = Screen("top",110,-1440,2560,1440);
            var lower = Screen("bottom",0,1080,1920,1080);
            var rightScreen = Screen("right",1920,180,2560,1440);
            var far = Screen("far",4480,180,1080,1920);
            var monitors = new [] { far, above, rightScreen, lower, leftScreen, main };
            Check(Layout.Neighbour(monitors,main, Direction.Up) == above, "top screen");
            Check(Layout.Neighbour(monitors,main, Direction.Down) == lower, "bottom screen");
            Check(Layout.Neighbour(monitors,main, Direction.Right) == rightScreen, "offset right");
            Check(Layout.Neighbour(monitors,main, Direction.Left) == leftScreen, "portrait left");
            Check(Layout.Neighbour(monitors,leftScreen,Direction.Left) == null, "edge");
            Check(Layout.Neighbour(new[] {main},main,Direction.Right) == null, "single screen");
            Check(Layout.Neighbour(new[] {main, Screen("nw",-1920,-1080,1920,1080)},main,Direction.Left) != null, "diagonal");
            Check(Layout.Neighbour(new[] { main, above },main,Direction.Right) == null, "above is not right");
            foreach (Zone z in Enum.GetValues(typeof(Zone))) if (z != Zone.Keep)
                Check(Layout.Transfer(Layout.Place(main.Work,z),main.Work,leftScreen.Work) ==
                    Layout.Place(leftScreen.Work,z), "transfer " + z);
            Check(leftScreen.Work.Contains(Layout.Transfer(new RectD(-100,0,2150,1300),main.Work,leftScreen.Work)), "clamp");
            var g = new Gesture();
            foreach (char c in "DDDDQ") g.Add(c);
            Check(g.Destination(monitors,main) == far && g.Target == Zone.TopLeft, "two hops");
            g = new Gesture();
            foreach (char c in "AAWWD") g.Add(c);
            Check(g.Destination(new[] {main, leftScreen},main) == null, "atomic path failure");
            g = new Gesture();
            foreach (char c in "WWC") g.Add(c);
            Check(g.Destination(monitors,main) == above && g.Target == Zone.BottomRight, "upper screen bottom right");
            g = new Gesture();
            foreach (char c in "SSZ") g.Add(c);
            Check(g.Destination(monitors,main) == lower && g.Target == Zone.BottomLeft, "lower screen bottom left");
        }

        private static void Shortcuts()
        {
            int taps = 0;
            var prefs = new Preferences();
            var commits = new List<Gesture>();
            var previews = new List<Gesture>();
            var state = new KeyState(prefs, delegate(Gesture g, bool done) {
                if (!g.Cancelled && g.HasAction) (done ? commits : previews).Add(g);
            }, delegate { taps++; }, delegate { return new IntPtr(123); });
            Func<int,bool> down = key => state.Process(key,false,false);
            Func<int,bool> up = key => state.Process(key,true,false);
            int caps = KeyState.Caps;
            Check(down(caps) && down(caps) && up(caps) && taps == 1, "standalone caps");
            Check(!state.Process(caps,false,true) && !state.Process(caps,true,true), "modified caps");
            foreach (int mod in new[] { 0xa2,0xa3,0xa4,0xa5,0x5b,0x10 })
            {
                Check(!down(mod), "modifier passes");
                foreach (char c in "QAZEDCWXS123") Check(!down(c) && !up(c),"regular shortcut " + c);
                Check(!up(mod), "modifier passes up");
            }
            Action<string, Zone, int> verify = (sequence, zone, moves) =>
            {
                int n = commits.Count;
                down(caps);
                foreach (char c in sequence) Check(down(c) && down(c) && up(c), "consume repeat " + c);
                Check(commits.Count == n, "wait for release");
                up(caps);
                Check(commits.Count == n + 1 && commits[n].Target == zone && commits[n].Window.ToInt32() == 123
                    && commits[n].Moves.Count == moves, sequence);
            };
            verify("Q",Zone.TopLeft,0); verify("E",Zone.TopRight,0);
            verify("A",Zone.Left,0); verify("D",Zone.Right,0);
            verify("Z",Zone.BottomLeft,0); verify("C",Zone.BottomRight,0);
            verify("DDQ",Zone.TopLeft,1); verify("AA",Zone.Keep,1); verify("AASSC",Zone.BottomRight,2);
            Check(commits[6].Moves[0] == Direction.Right && commits[8].Moves[1] == Direction.Down, "route");
            verify("S",Zone.Maximize,0); verify("SS",Zone.Keep,1); verify("DDS",Zone.Maximize,1);
            Check(commits[10].Moves[0]==Direction.Down,"S S is down");
            int baseline = commits.Count;
            down(caps); down('A'); up('A'); Check(down(27) && up(27), "cancel key"); up(caps);
            down(caps); down('D'); up('D'); Check(!down(0xa2) && !down('C') && !up('C'), "Ctrl during preview"); up(0xa2); up(caps);
            down(caps); Check(!down('1') && !up('1'), "third disabled"); up(caps);
            down(caps); down('W'); up('W'); up(caps);
            Check(commits.Count == baseline && taps == 1, "cancel, disabled and incomplete inputs");
            prefs.Thirds = true;
            verify("1", Zone.ThirdLeft,0); verify("2", Zone.ThirdCenter,0); verify("3", Zone.ThirdRight,0);
            verify("DD2",Zone.ThirdCenter,1);
            down(caps); down('Q'); up(caps); Check(up('Q') && !down('Q') && !up('Q'), "release caps first");
            Check(taps == 1 && previews.Count > commits.Count, "no case change during gestures");
        }


        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h,int id,int modifiers,int key);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h,int id);

        private static void Customization()
        {
            var cfg = new Preferences();
            Check(cfg.Error()==null && cfg.Keys[Zone.Maximize]=='S',"recommended");
            Check(Bindings.Name(Zone.Maximize)=="最大化" && Bindings.Name(Zone.ThirdLeft)=="左栏","action labels");
            cfg.Keys[Zone.Left]='Q';
            Check(cfg.Error()!=null,"duplicate keys");
            cfg.Keys[Zone.Left]='A';
            cfg.Cross[0]='W';
            Check(cfg.Error()!=null,"duplicate direction");
            cfg.Cross[0]='A';
            cfg.Twice[0]=false;
            Check(cfg.Error()!=null,"same single");
            cfg.Cross[0]=37;
            cfg.Cancel='Q';
            Check(cfg.Error()!=null,"cancel overlap");
            cfg.Cancel='P';
            cfg.Keys[Zone.Maximize]=124; cfg.Trigger=124;
            Check(cfg.Error()!=null,"trigger overlap");
            cfg.Keys[Zone.Maximize]='M'; cfg.Trigger=Bindings.CtrlAlt;
            cfg.Keys[Zone.TopLeft]=46;
            Check(cfg.Error()!=null,"secure desktop key");
            cfg.Keys[Zone.TopLeft]='Q';
            cfg.Ratios=new[]{2,1,3,2,1,2,1};
            cfg.Wrap=true; cfg.Thirds=true; cfg.Preview=false;
            cfg.Landing=Zone.Maximize;
            Check(cfg.Error()==null,"custom preset");
            var desk=new RectD(-1920,0,1920,1030);
            Check(Layout.Place(desk,Zone.TopRight,cfg.Ratios)==new RectD(-640,0,640,618),"weighted corner");
            Check(Layout.Place(desk,Zone.ThirdCenter,cfg.Ratios)==new RectD(-1440,0,960,1030),"weighted columns");
            var b=Screen("main",0,0,1920,1080); var a=Screen("a",-1600,0,1600,900); var c=Screen("c",1920,0,1920,1080);
            var all=new[]{a,b,c};
            var g=new Gesture(cfg); g.Add(37);
            Check(g.Target==Zone.Maximize && g.Destination(all,a)==c,"wrap to far end");
            g.Add('Q');
            Check(g.Target==Zone.TopLeft && g.Destination(all,a)==c,"override after move");
            Check(g.Destination(new[]{a},a)==null,"wrap with one screen");
            g=new Gesture(cfg); g.Add('D'); g.Add('D');
            Check(g.Destination(all,c)==a,"right wrap");
            var opposite=Screen("bottom",0,1080,1920,1080);
            g=new Gesture(cfg); g.Add('S'); g.Add('S');
            Check(g.Destination(new[]{b,opposite},opposite)==b,"vertical wrap");
            var path = Path.Combine(Path.GetTempPath(), "SnapKey-"+Guid.NewGuid().ToString("N")+".txt");
            try
            {
                File.WriteAllText(path,"preview=off\r\nthirds=on\r\n");
                var old=Preferences.Load(path);
                Check(!old.Preview && old.Thirds && old.Keys[Zone.Maximize]=='S' && old.Trigger==20,"legacy");
                cfg.Save(path);
                var round=Preferences.Load(path);
                Check(round.Wrap && round.Trigger==cfg.Trigger && round.Landing==Zone.Maximize &&
                    round.Cancel=='P' && round.Keys[Zone.Maximize]=='M' && round.Ratios[2]==3 &&
                    round.Ratios[5]==2 && round.Cross[0]==37 && !round.Twice[0] && !round.Preview && round.Thirds,"roundtrip");
                cfg.Ratios[2]=0;
                bool failed=false;
                try { cfg.Save(path); } catch (InvalidDataException) { failed=true; }
                Check(failed && Preferences.Load(path).Ratios[2]==3,"invalid never replaces good settings");
            }
            finally { File.Delete(path); }
            foreach (var trigger in Bindings.Triggers)
            {
                var p=new Preferences { Trigger=trigger };
                var commits=new List<Gesture>();
                int tap=0;
                var ks=new KeyState(p,delegate(Gesture action,bool done){if(done && !action.Cancelled) commits.Add(action);},
                    delegate{tap++;},delegate{return new IntPtr(8);});
                int mask=Bindings.Modifiers(trigger);
                int first=trigger<256 ? trigger : (mask&2)!=0?162:164;
                int second=trigger==Bindings.CtrlAlt ? 164:160;
                bool native=mask!=0;
                Check(ks.Handle(first,false,0)!=native,"trigger pass-through "+trigger);
                if (trigger>=256) ks.Handle(second,false,Bindings.Modifiers(first));
                Check(ks.Handle('S',false,mask) && ks.Handle('S',true,mask),"custom trigger "+trigger);
                if (trigger>=256) ks.Handle(second,true,mask);
                ks.Handle(first,true,Bindings.Modifiers(first));
                Check(commits.Count==1 && commits[0].Target==Zone.Maximize && tap==0,"custom release "+trigger);
                Check(!ks.Handle('S',false,0) && !ks.Handle('S',true,0),"no sticky trigger");
            }
            var test=new Preferences { Trigger=Bindings.CtrlAlt };
            foreach (var z in Bindings.Positions) test.Keys[z]=0;
            test.Cross=new int[4]; test.Keys[Zone.Maximize]=135;
            if (RegisterHotKey(IntPtr.Zero,0x4b44,3,135))
            {
                try { Check(Bindings.Occupied(test)!=null,"native conflict"); }
                finally { UnregisterHotKey(IntPtr.Zero,0x4b44); }
                Check(Bindings.Occupied(test)==null && Bindings.Occupied(test)==null,"native probe releases");
            }
        }

        private static void Render(PanelView view, string path)
        {
            FrameworkElement root = (FrameworkElement)view.Window.Content;
            var size = new Size(790,595);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var image = new RenderTargetBitmap(790,595,96,96,PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(view.Window.Background,null,new Rect(size));
                dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None },null,new Rect(size));
            }
            image.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(path)) png.Save(stream);
        }

        private sealed class Sample : Forms.Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        private static async Task DesktopSmoke()
        {
            var screens = Desktop.Displays();
            Check(screens.Count > 0, "monitor enumeration");
            foreach (var s in screens) Console.WriteLine("Screen " + s.Id + " " + s.Bounds + " Work " + s.Work);
            var view = new PanelView(new Preferences());
            var editor = new Editor(view, delegate { return null; }, delegate { });
            Check(view.Find<System.Windows.Controls.Panel>("Tiles").Children.Count == 6, "six cards");
            Render(view, "obj/panel.png");
            view.RefreshDisplays(new List<Display> { new Display("1",new RectD(0,0,1920,1080),new RectD(0,0,1920,1030),true), Screen("2",1920,-400,2560,1440),
                Screen("3",-1080,-840,1080,1920) });
            Render(view, "obj/panel-multi.png");
            editor.Open(new Preferences());
            Render(view,"obj/keys.png");
            Click(view.Window, "RatioTab");
            Render(view,"obj/ratios.png");
            Click(view.Window, "CrossTab");
            Render(view,"obj/cross.png");
            editor.Close();
            using (var sample = new Sample { ShowInTaskbar = false, Opacity = 0.02, Text = "SnapKey test window" })
            using (var overlay = new Overlay())
            {
                sample.Show();
                await Task.Delay(70);
                var origin = Desktop.Source(sample.Handle);
                var focus = Desktop.GetForegroundWindow();
                overlay.Opacity = 0.02;
                overlay.Present(Layout.Place(origin.Work, Zone.TopRight));
                await Task.Delay(60);
                Check(Desktop.GetForegroundWindow() == focus, "preview preserves focus");
                overlay.Hide();
                foreach (char c in "QAEZDC123")
                {
                    var g = new Gesture(new Preferences { Thirds=true }) { Window = sample.Handle };
                    g.Add(c);
                    var result = await Desktop.Apply(g, false);
                    var expected = Layout.Place(origin.Work, g.Target);
                    var actual = Desktop.Frame(sample.Handle);
                    Console.WriteLine("Window " + c + " " + actual);
                    Check(result == null && Layout.Near(expected,actual,2), "window " + c + " " + result);
                }
                var max = new Gesture { Window=sample.Handle };
                max.Add('S');
                Check(await Desktop.Apply(max,false)==null && Desktop.IsZoomed(sample.Handle),"native S maximize");
                Check(await Desktop.Apply(max,false)==null && Desktop.IsZoomed(sample.Handle),"S does not restore");
                var corner = new Gesture { Window = sample.Handle };
                corner.Add('Z');
                var error = await Desktop.Apply(corner, false);
                Check(error == null && Layout.Near(Desktop.Frame(sample.Handle),Layout.Place(origin.Work,Zone.BottomLeft),2),
                    "maximized to lower-left " + error);
                var custom = new Gesture(new Preferences { Ratios=new[]{2,1,3,2,1,2,1} }) { Window = sample.Handle };
                custom.Add('Q');
                Check(await Desktop.Apply(custom,false)==null && Layout.Near(Desktop.Frame(sample.Handle),
                    Layout.Place(origin.Work,Zone.TopLeft,custom.Config.Ratios),2),"weighted desktop corner");
                sample.Close();
            }
            var id=Guid.NewGuid().ToString("N");
            string options=Path.Combine(Path.GetTempPath(),"SnapKey-"+id+".txt");
            string sandbox=@"Software\SnapKeyTesting-"+id;
            string testExe=Path.Combine(Path.GetTempPath(),"SnapKey 测试 #2","SnapKey-v0.3.0.exe");
            var login=new LoginStart(sandbox,testExe);
            try
            {
                bool other;
                Check(!login.Enabled(out other) && !other,"login defaults off");
                using (var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset))
                using (var host=new TrayHost(signal,true,options))
                {
                    Check(host.Active,"install native hook");
                    PanelSession panel=null;
                    Action<string> dispatch=delegate(string command) {
                        host.Control(command);
                        if (panel!=null) panel.Receive(host.Enabled?"on":"off");
                    };
                    using (panel=new PanelSession(true,options,dispatch,login))
                    {
                        var window=panel.MainWindow;
                        window.ShowInTaskbar=false;
                        window.ShowActivated=false;
                        window.Opacity=0;
                        window.Show();
                        var pause=(Button)window.FindName("Pause");
                        Check(pause.Content.ToString()=="暂停","active UI status");
                        Click(window,"Pause");
                        Check(!host.Active && pause.Content.ToString()=="启用","pause and release native hook");
                        await Task.Delay(80);
                        var scroll=(ScrollViewer)window.Content;
                        Check(scroll.ScrollableHeight < 1 && scroll.ScrollableWidth < 1,"panel fits desktop DPI");
                        var box=(CheckBox)window.FindName("AutoStart");
                        Check(box.IsChecked==false && box.IsEnabled,"startup switch defaults off");
                        box.IsChecked=true;
                        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                        Check(login.Enabled(out other) && !other,"enable sign-in");
                        Check((string)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+sandbox,"SnapKey",null)
                            == "\""+testExe+"\" --tray","quoted file and tray argument");
                        var alternate=new LoginStart(sandbox,Path.Combine(Path.GetTempPath(),"SnapKey-v0.4.0.exe"));
                        Check(!alternate.Enabled(out other) && other,"recognize another version");
                        EditorTests(panel,options);
                        Check(login.Enabled(out other),"reset shortcuts leaves startup alone");
                        box.IsChecked=false;
                        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                        Check(!login.Enabled(out other) && !other,"disable sign-in");
                        Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\"+sandbox,"SnapKey","unrelated");
                        bool refused=false;
                        try { login.Set(true); } catch (InvalidOperationException) { refused=true; }
                        Check(refused && (string)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+sandbox,"SnapKey",null)
                            =="unrelated","unrelated item is never overwritten");
                        Click(window,"Pause");
                        Check(host.Active && pause.Content.ToString()=="暂停","resume global shortcuts");
                        Click(window,"Edit");
                        Check(host.Editing && !host.Active,"editing suspends shortcuts");
                        Click(window,"Back");
                        Check(!host.Editing && host.Active,"closing editor resumes shortcuts");
                        Click(window,"Hide");
                        Check(!window.IsVisible && host.Active,"dismiss panel but leave host active");
                    }
                }
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(sandbox,false);
                File.Delete(options);
            }
        }

        private static void Click(Window window, string id)
        {
            var button=(Button)window.FindName(id);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static void EditorTests(PanelSession instance,string path)
        {
            var w=instance.MainWindow;
            var editor=instance.Editor;
            Click(w,"Edit");
            Check(editor.IsOpen,"settings opened");
            Click(w,"BindMaximize"); editor.Assign('Q');
            Check(!((Button)w.FindName("Save")).IsEnabled && ((TextBlock)w.FindName("Feedback")).Text.Contains("最大化"),"duplicate warning");
            Click(w,"BindMaximize"); editor.Assign('T');
            ((ComboBox)w.FindName("Trigger")).SelectedIndex=Array.IndexOf(Bindings.Triggers,124);
            Click(w,"RatioTab");
            ((TextBox)w.FindName("Weight0")).Text="0";
            Check(!((Button)w.FindName("Save")).IsEnabled,"invalid input");
            ((TextBox)w.FindName("Weight0")).Text="2";
            Click(w,"CrossTab");
            ((ComboBox)w.FindName("CountRight")).SelectedIndex=0;
            Check(!((Button)w.FindName("Save")).IsEnabled,"single D conflict");
            Click(w,"MoveRight"); editor.Assign('R');
            ((ComboBox)w.FindName("Landing")).SelectedIndex=(int)Zone.Maximize;
            Click(w,"Save");
            var loaded=Preferences.Load(path);
            Check(!editor.IsOpen && loaded.Trigger==124 && loaded.Keys[Zone.Maximize]=='T' &&
                loaded.Cross[1]=='R' && !loaded.Twice[1] && loaded.Landing==Zone.Maximize && loaded.Ratios[0]==2,"editor save");
            Check(((TextBlock)w.FindName("MaxKey")).Text=="F13 + T","home reflects settings");
            Click(w,"Edit"); Click(w,"Restore");
            Check(Preferences.Load(path).Trigger==20 && Preferences.Load(path).Keys[Zone.Maximize]=='S',"reset stored");
            Click(w,"Restore");
            Check(Preferences.Load(path).Trigger==124,"undo reset");
            Click(w,"Restore"); Click(w,"Back");
            Check(((Button)w.FindName("Pause")).Content.ToString()=="启用","pause maintained");
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                Geometry();
                Shortcuts();
                Customization();
                if (args.Length > 0 && args[0] == "--desktop")
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    Exception failure = null;
                    app.Dispatcher.BeginInvoke(new Action(async delegate
                    {
                        try { await DesktopSmoke(); }
                        catch (Exception e) { failure = e; }
                        finally { app.Shutdown(); }
                    }));
                    app.Run();
                    if (failure != null) throw failure;
                }
                Console.WriteLine("PASS " + count + " checks.");
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
