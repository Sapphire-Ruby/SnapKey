using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Draw = System.Drawing;

[assembly: AssemblyTitle("SnapKey")]
[assembly: AssemblyProduct("SnapKey")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace SnapKey
{
    internal sealed class PanelView
    {
        internal readonly Window Window;
        internal T Find<T>(string name) where T : class { return (T)Window.FindName(name); }

        internal PanelView(Preferences prefs)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SnapKey.Main.xaml"))
                Window = (Window)XamlReader.Load(stream);
            var work = SystemParameters.WorkArea;
            Window.Width = Math.Min(Window.Width, work.Width);
            Window.Height = Math.Min(Window.Height, work.Height);
            Refresh(prefs);
            RefreshDisplays(Desktop.Displays());
        }

        internal void Refresh(Preferences prefs)
        {
            BuildTiles(prefs);
            string trigger = Bindings.Label(prefs.Trigger);
            Func<Zone,string> name = z => Bindings.Label(prefs.Keys[z]);
            Find<TextBlock>("TriggerTitle").Text = "按住 "+trigger;
            Find<TextBlock>("Hint").Text = "选择位置，松开 "+trigger+" 执行。";
            Find<TextBlock>("MaxKey").Text = prefs.Keys[Zone.Maximize] == 0 ? "未设" : trigger+" + "+name(Zone.Maximize);
            Find<TextBlock>("Example").Text = Editor.Example(prefs);
            Find<TextBlock>("MoveHint").Text = string.Join("    ",Enumerable.Range(0,4).Select(i =>
                Bindings.Directions[i]+" "+prefs.MoveLabel(i)));
            Find<TextBlock>("ThirdHint").Text = name(Zone.ThirdLeft)+" 左栏　 "+name(Zone.ThirdCenter)+" 中栏　 "+name(Zone.ThirdRight)+" 右栏";
            Find<TextBlock>("Note").Text = prefs.Trigger == 20 ? "单点 CapsLock 仍切换大小写。" : "当前触发键为 "+trigger+"。";
            Find<CheckBox>("Preview").IsChecked = prefs.Preview;
            Find<CheckBox>("Thirds").IsChecked = prefs.Thirds;
            Find<TextBlock>("Footer").Text = "按 "+Bindings.Label(prefs.Cancel)+" 取消本次分屏。关闭窗口后在托盘继续运行。";
        }

        private static Brush Ink(string color)
        {
            return (Brush)new BrushConverter().ConvertFromString(color);
        }

        internal void SetStatus(bool enabled)
        {
            Find<TextBlock>("Status").Text = enabled ? "快捷键已启用" : "快捷键已暂停";
            Find<System.Windows.Shapes.Ellipse>("Indicator").Fill = Ink(enabled ? "#12A37C" : "#8495AB");
            Find<Button>("Pause").Content = enabled ? "暂停" : "启用";
        }

        private void BuildTiles(Preferences prefs)
        {
            Panel tiles = Find<Panel>("Tiles");
            tiles.Children.Clear();
            Zone[] positions = { Zone.TopLeft, Zone.TopRight, Zone.Left, Zone.Right, Zone.BottomLeft, Zone.BottomRight };
            string[] titles = { "左上角", "右上角", "左半屏", "右半屏", "左下角", "右下角" };
            if (prefs.Ratios[0] != prefs.Ratios[1]) { titles[2]="左侧"; titles[3]="右侧"; }
            for (int i = 0; i < positions.Length; i++)
            {
                Zone zone = positions[i];
                string key = Bindings.Label(prefs.Keys[zone]);
                var row = new StackPanel { Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var symbol = new Canvas { Width = 40, Height = 28, Background = Ink("#DFE8F7") };
                var area = Layout.Place(new Draw.Rectangle(0, 0, 40, 28), zone, prefs.Ratios);
                var fill = new Border { Background = Ink("#346AE6"), Width = Math.Max(1,area.Width - 2), Height = Math.Max(1,area.Height - 2),
                    CornerRadius = new CornerRadius(2) };
                Canvas.SetLeft(fill, area.Left + 1); Canvas.SetTop(fill, area.Top + 1);
                symbol.Children.Add(fill);
                row.Children.Add(new Border { Child = symbol, BorderBrush = Ink("#BBCBE5"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4), Padding = new Thickness(2), Background = Brushes.White });
                row.Children.Add(new TextBlock { Text = titles[i], FontSize = 13, FontWeight = FontWeights.Medium,
                    Margin = new Thickness(9,0,9,0), VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new Border { CornerRadius = new CornerRadius(5), Width = key.Length > 2 ? 54 : 32, Height = 30,
                    Background = Brushes.White, BorderBrush = Ink("#CAD6E9"), BorderThickness = new Thickness(1,1,1,2),
                    Child = new TextBlock { Text = key, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold,
                    FontSize = key.Length > 2 ? 12 : 16, Foreground = Ink("#254F9F"), HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center } });
                tiles.Children.Add(new Border { Background = Ink("#F6F8FD"), Margin = new Thickness(4),
                    CornerRadius = new CornerRadius(9), Child = row });
            }
        }

        internal void RefreshDisplays(List<Display> screens)
        {
            Canvas canvas = Find<Canvas>("Map");
            canvas.Children.Clear();
            Find<TextBlock>("Count").Text = "已识别 " + screens.Count + " 块屏幕";
            Find<TextBlock>("CrossHint").Text = screens.Count == 1
                ? "当前为单屏。接入扩展屏幕后自动识别排列。"
                : "按系统排列选择相邻屏幕。松手前可再按一个位置键。";
            if (screens.Count == 0) return;
            var union = screens[0].Bounds;
            foreach (var s in screens) union = Draw.Rectangle.Union(union, s.Bounds);
            double scale = Math.Min((canvas.Width - 24) / union.Width, (canvas.Height - 18) / union.Height);
            foreach (var d in screens)
            {
                var rect = d.Bounds;
                double w = Math.Max(2, rect.Width * scale - 4), h = Math.Max(2, rect.Height * scale - 4);
                string res = rect.Width + " × " + rect.Height;
                string id = d.Id.Replace(@"\\.\DISPLAY", "");
                string label = d.Primary ? "主屏 " + id : "屏幕 " + id;
                if (w < 52) label = id;
                if (w > 93 && h > 47) label += "\n" + res;
                var panel = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(5),
                    Background = Ink(d.Primary ? "#295FDA" : "#D5E3FC"), ToolTip = d.Id + "   " + res,
                    Child = new TextBlock { Text = label, FontSize = 12, TextAlignment = TextAlignment.Center,
                        Foreground = d.Primary ? Brushes.White : Ink("#244679"), VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 20 } };
                Canvas.SetLeft(panel, (canvas.Width - union.Width * scale) / 2 + (rect.Left - union.Left) * scale + 2);
                Canvas.SetTop(panel, (canvas.Height - union.Height * scale) / 2 + (rect.Top - union.Top) * scale + 2);
                canvas.Children.Add(panel);
            }
        }
    }


    internal sealed class PanelSession : IDisposable
    {
        private readonly string options;
        private readonly Action<string> send;
        private readonly LoginStart startup;
        private readonly PanelView view;
        private readonly DispatcherTimer signal = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        private Preferences prefs;
        internal readonly Editor Editor;
        internal Window MainWindow { get { return view.Window; } }

        internal PanelSession(bool enabled, string path, Action<string> send, LoginStart startup)
        {
            this.options=path;
            this.send=send;
            this.startup=startup;
            string warning=null;
            try { prefs=Preferences.Load(options); }
            catch (Exception e) { prefs=new Preferences(); warning="无法读取设置。"+e.Message; }
            view = new PanelView(prefs);
            view.SetStatus(enabled);
            Editor = new Editor(view,Store,delegate { send(Editor.IsOpen ? "edit" : "resume"); });
            var window=MainWindow;
            view.Find<Button>("Edit").Click += delegate { Editor.Open(prefs); };
            view.Find<Button>("Pause").Click += delegate { send("toggle"); };
            view.Find<Button>("Hide").Click += delegate { window.Close(); };
            view.Find<Button>("Quit").Click += delegate { send("quit"); window.Close(); };
            view.Find<CheckBox>("Preview").Click += Save;
            view.Find<CheckBox>("Thirds").Click += Save;
            view.Find<CheckBox>("AutoStart").Click += SetStartup;
            window.StateChanged += delegate { if (window.WindowState==WindowState.Minimized) window.Close(); };
            window.Activated += delegate { view.RefreshDisplays(Desktop.Displays()); ReadStartup(); };
            signal.Tick += delegate { signal.Stop(); view.RefreshDisplays(Desktop.Displays()); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplaysChanged;
            ReadStartup();
            if (warning!=null) view.Find<TextBlock>("Footer").Text=warning;
        }

        private void ReadStartup()
        {
            var box=view.Find<CheckBox>("AutoStart");
            try
            {
                bool other;
                box.IsChecked=startup.Enabled(out other);
                box.IsEnabled=true;
                box.Content=other ? "开机自启动（切换到本版）" : "开机自启动";
                box.ToolTip=other ? "另一版本已设置自启动。打开可改为使用当前文件。" :
                    "当前用户登录 Windows 后自动启动到托盘。移动 EXE 后请重新开启。";
            }
            catch (Exception e)
            {
                box.IsChecked=false;
                box.IsEnabled=false;
                box.Content="开机自启动（不可用）";
                box.ToolTip=e.Message;
                ToolTipService.SetShowOnDisabled(box,true);
            }
        }

        private void SetStartup(object sender, RoutedEventArgs args)
        {
            bool on=view.Find<CheckBox>("AutoStart").IsChecked==true;
            try
            {
                startup.Set(on);
                view.Find<TextBlock>("Footer").Text=on ?
                    "已启用。登录 Windows 后自动启动到托盘，请保留当前 EXE 的位置。" :
                    "已关闭开机自启动。当前会话仍可继续使用。";
            }
            catch (Exception e) { view.Find<TextBlock>("Footer").Text="未能更改开机自启动。"+e.Message; }
            ReadStartup();
        }

        private string Store(Preferences updated)
        {
            try { updated.Save(options); }
            catch (Exception e) { return "设置未保存。"+e.Message; }
            prefs=updated;
            view.Refresh(prefs);
            send("saved");
            return null;
        }

        private void Save(object sender, RoutedEventArgs args)
        {
            var next=prefs.Copy();
            next.Preview=view.Find<CheckBox>("Preview").IsChecked==true;
            next.Thirds=view.Find<CheckBox>("Thirds").IsChecked==true;
            string error=(next.Thirds ? Bindings.Occupied(next) : null) ?? Store(next);
            if (error!=null)
            {
                view.Refresh(prefs);
                view.Find<TextBlock>("Footer").Text=error;
            }
        }

        private void DisplaysChanged(object sender, EventArgs args)
        {
            MainWindow.Dispatcher.BeginInvoke(new Action(delegate { signal.Stop(); signal.Start(); }));
        }

        internal void Receive(string command)
        {
            switch (command)
            {
                case "on": view.SetStatus(true); break;
                case "off": view.SetStatus(false); break;
                case "show": MainWindow.Activate(); break;
                case "close": MainWindow.Close(); break;
            }
        }

        public void Dispose()
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            signal.Stop();
        }

        internal static void Run(bool enabled)
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
            using (var output=new StreamWriter(Console.OpenStandardOutput(),System.Text.Encoding.ASCII) { AutoFlush=true })
            using (var panel=new PanelSession(enabled,Program.Options,delegate(string message) {
                try { output.WriteLine(message); }
                catch (IOException) { app.Shutdown(); }
            },new LoginStart()))
            {
                // The pipe closes automatically if the host exits unexpectedly.
                var reader=new Thread(delegate() {
                    try
                    {
                        using (var input=new StreamReader(Console.OpenStandardInput()))
                        {
                            string line;
                            while ((line=input.ReadLine())!=null)
                            {
                                string command=line;
                                app.Dispatcher.BeginInvoke(new Action(delegate { panel.Receive(command); }));
                            }
                        }
                    }
                    catch (IOException) { }
                    finally { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }
                }) { IsBackground=true, Name="SnapKey panel messages" };
                reader.Start();
                app.Run(panel.MainWindow);
            }
        }
    }
}
