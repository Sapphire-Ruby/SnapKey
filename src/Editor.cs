using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RectD = System.Drawing.Rectangle;

namespace SnapKey
{
    // Changes live in a draft until Save. Reset takes effect immediately and can be undone.
    internal sealed class Editor
    {
        private readonly PanelView view;
        private readonly Func<Preferences,string> persist;
        private readonly Action hookChanged;
        private Preferences draft, undo;
        private readonly Button[] tabs;
        private readonly StackPanel[] pages;
        private readonly Dictionary<Button, Func<int>> readKeys = new Dictionary<Button, Func<int>>();
        private readonly Dictionary<Button, Action<int>> writeKeys = new Dictionary<Button, Action<int>>();
        private readonly TextBox[] weights = new TextBox[7];
        private readonly ComboBox[] counts = new ComboBox[4];
        private readonly ComboBox trigger,landing;
        private readonly CheckBox wrap;
        private Button recording;
        private bool filling;
        private static readonly Brush Blue = Paint("#285EDF"), Light = Paint("#EAF1FF"),
            Muted = Paint("#526784"), Tile = Paint("#F4F7FC");
        private static Brush Paint(string s) { return (Brush)new BrushConverter().ConvertFromString(s); }
        private T Get<T>(string id) where T:class { return view.Find<T>(id); }
        internal bool IsOpen { get { return draft != null; } }

        internal Editor(PanelView view, Func<Preferences,string> store, Action hookChanged)
        {
            this.view = view;
            this.persist = store;
            this.hookChanged = hookChanged;
            tabs = new[] {Get<Button>("KeysTab"),Get<Button>("RatioTab"),Get<Button>("CrossTab")};
            pages = new[] {Get<StackPanel>("KeysPage"),Get<StackPanel>("RatioPage"),Get<StackPanel>("CrossPage")};
            for (int i=0;i<3;i++)
            {
                int index=i;
                tabs[i].Click += delegate { Page(index); };
            }
            trigger = Get<ComboBox>("Trigger");
            trigger.ItemsSource = Bindings.Triggers.Select(Bindings.Label).ToArray();
            trigger.SelectionChanged += delegate {
                if (filling || !IsOpen || trigger.SelectedIndex<0) return;
                draft.Trigger = Bindings.Triggers[trigger.SelectedIndex];
                Refresh();
            };
            var keyGrid = Get<Panel>("KeyGrid");
            foreach (Zone z in Bindings.Positions)
            {
                Zone zone = z;
                keyGrid.Children.Add(Row(Bindings.Name(zone), "Bind"+zone,
                    ()=>draft.Keys[zone], k=>draft.Keys[zone]=k, -1));
            }
            keyGrid.Children.Add(Row("取消本次操作", "BindCancel", ()=>draft.Cancel, k=>draft.Cancel=k, -1));
            keyGrid.Children.Add(new TextBlock { Text="三竖栏按键需在首页启用后生效。",
                Foreground=Muted, FontSize=12, Margin=new Thickness(16,0,0,0), VerticalAlignment=VerticalAlignment.Center });
            for (int i=0;i<4;i++)
            {
                int d=i;
                Get<Panel>("MoveGrid").Children.Add(Row("向"+Bindings.Directions[d]+"跨屏","Move"+(Direction)d,
                    ()=>draft.Cross[d],k=>draft.Cross[d]=k,d));
            }
            wrap = Get<CheckBox>("Wrap");
            wrap.Click += delegate { draft.Wrap = wrap.IsChecked==true; Refresh(); };
            landing = Get<ComboBox>("Landing");
            landing.ItemsSource = Enum.GetValues(typeof(Zone)).Cast<Zone>().Select(Bindings.Name).ToArray();
            landing.SelectionChanged += delegate {
                if (!filling && IsOpen && landing.SelectedIndex>=0)
                { draft.Landing = (Zone)landing.SelectedIndex; Refresh(); }
            };
            WeightRow("左右宽度",0,2);
            WeightRow("上下高度",2,2);
            WeightRow("三竖栏宽度",4,3);
            view.Window.PreviewKeyDown += Capture;
            view.Window.Deactivated += delegate { if (recording != null) { recording=null; Refresh(); } };
            Get<Button>("Restore").Click += delegate { Reset(); };
            Get<Button>("Back").Click += delegate { Close(); };
            Get<Button>("Cancel").Click += delegate { Close(); };
            Get<Button>("Save").Click += delegate { Save(); };
        }

        private Border Row(string name, string id, Func<int> read, Action<int> write, int direction)
        {
            var grid = new Grid();
            grid.Children.Add(new TextBlock { Text=name, VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(13,0,0,0), FontWeight=FontWeights.Medium });
            var button = new Button { Name=id, HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,9,0), MinWidth=86,
                Padding=new Thickness(7,5,7,5), FontWeight=FontWeights.SemiBold,
                ToolTip="点击后按下新键。按 Esc 放弃录入，右键清空。" };
            view.Window.RegisterName(id,button);
            readKeys.Add(button,read);
            writeKeys.Add(button,write);
            button.Click += delegate { recording = recording == button ? null : button; Refresh(); };
            button.PreviewMouseRightButtonUp += delegate(object s,MouseButtonEventArgs e) {
                e.Handled=true; recording=null; write(id=="BindCancel" ? 27 : 0); Refresh();
            };
            grid.Children.Add(button);
            if (direction>=0)
            {
                var combo = new ComboBox { ItemsSource=new[]{"单按","连按两次"}, VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,0,106,0),
                    Height=31, Width=103, Padding=new Thickness(7,3,0,3), VerticalContentAlignment=VerticalAlignment.Center };
                combo.SelectionChanged += delegate {
                    if (filling || !IsOpen) return;
                    draft.Twice[direction] = combo.SelectedIndex==1; Refresh();
                };
                counts[direction]=combo;
                view.Window.RegisterName("Count"+(Direction)direction,combo);
                grid.Children.Add(combo);
            }
            return new Border { Child=grid, CornerRadius=new CornerRadius(8), Background=Tile, Margin=new Thickness(6,4,6,4) };
        }

        private void Capture(object sender, KeyEventArgs e)
        {
            if (!IsOpen) return;
            var key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            if (recording != null)
            {
                e.Handled=true;
                if (!e.IsRepeat) Assign(KeyInterop.VirtualKeyFromKey(key));
            }
            else if (key==Key.Escape && !trigger.IsDropDownOpen && !landing.IsDropDownOpen && !counts.Any(c=>c.IsDropDownOpen))
            { e.Handled = true; Close(); }
        }

        internal void Assign(int code)
        {
            if (recording == null) return;
            if (code!=27)
            {
                if (!Bindings.Allowed(code)) { Message("请按单个字母、数字、标点、方向键或功能键。",true); return; }
                writeKeys[recording](code);
            }
            recording=null;
            Refresh();
        }

        private void WeightRow(string label,int start,int size)
        {
            var block = new StackPanel { Margin=new Thickness(0,5,0,15) };
            var head = new Grid();
            head.Children.Add(new TextBlock { Text=label, FontWeight=FontWeights.SemiBold, VerticalAlignment=VerticalAlignment.Center });
            var presets = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
            foreach (string preset in size==2 ? new[]{"1:1","2:1","1:2","3:2"} : new[]{"1:1:1","1:2:1","2:3:2"})
            {
                var choice = new Button { Content=preset, Margin=new Thickness(5,0,0,0), FontSize=12,
                    Padding=new Thickness(9,4,9,4), Background=Light };
                var parts=preset.Split(':');
                choice.Click += delegate {
                    filling = true;
                    for (int j=0;j<size;j++) weights[start+j].Text=parts[j];
                    filling = false; ReadRatios();
                };
                presets.Children.Add(choice);
            }
            head.Children.Add(presets);
            block.Children.Add(head);
            var row = new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,9,0,0) };
            for (int i=start; i<start+size; i++)
            {
                if (i != start) row.Children.Add(new TextBlock { Text="∶", Width=24, TextAlignment=TextAlignment.Center,
                    Foreground=Muted, VerticalAlignment=VerticalAlignment.Center });
                var box = new TextBox { Width=size==3?86:141, Height=35, MaxLength=3, FontSize=15,
                    BorderBrush=Paint("#C3D1E6"), Background=Tile, TextAlignment=TextAlignment.Center,
                    VerticalContentAlignment=VerticalAlignment.Center };
                view.Window.RegisterName("Weight"+i,box);
                box.TextChanged += delegate { if (!filling && IsOpen) ReadRatios(); };
                box.GotKeyboardFocus += delegate { box.SelectAll(); };
                weights[i]=box;
                row.Children.Add(box);
            }
            block.Children.Add(row);
            Get<Panel>("WeightRows").Children.Add(block);
        }

        private void ReadRatios()
        {
            for (int i=0;i<7;i++)
                if (!Int32.TryParse(weights[i].Text,out draft.Ratios[i])) draft.Ratios[i]=0;
            Refresh();
        }

        private void Draw(Canvas canvas, bool columns)
        {
            canvas.Children.Clear();
            Zone[] zones = columns ? new[]{Zone.ThirdLeft,Zone.ThirdCenter,Zone.ThirdRight} :
                new[]{Zone.TopLeft,Zone.TopRight,Zone.BottomLeft,Zone.BottomRight};
            var full = new RectD(0,0,(int)canvas.Width,(int)canvas.Height);
            for (int i=0;i<zones.Length;i++)
            {
                RectD rect=Layout.Place(full,zones[i],draft.Ratios);
                string caption = columns ? Bindings.Name(zones[i]) :
                    Bindings.Name(zones[i]).Replace("角","");
                int[] r=draft.Ratios;
                double share=columns ? (double)r[4+i]/(r[4]+r[5]+r[6]) : (double)r[i%2]/(r[0]+r[1]);
                string percent = String.Format("{0:0.#}%",100*share);
                if (!columns) percent += " × "+String.Format("{0:0.#}%",100.0*r[2+i/2]/(r[2]+r[3]));
                var tile = new Border { CornerRadius=new CornerRadius(6), Background=i==0 ? Blue : Paint("#D6E4FD"),
                    Width=Math.Max(1,rect.Width-4), Height=Math.Max(1,rect.Height-4), ToolTip=caption+"   "+percent };
                tile.Child = new Viewbox { StretchDirection=StretchDirection.DownOnly, Margin=new Thickness(3),
                    Child = new TextBlock { Text=caption+"\n"+percent, LineHeight=21, TextAlignment=TextAlignment.Center,
                        FontSize=12, Foreground=i==0 ? Brushes.White : Paint("#244C9F") } };
                Canvas.SetLeft(tile,rect.Left+2); Canvas.SetTop(tile,rect.Top+2);
                canvas.Children.Add(tile);
            }
        }

        internal static string Example(Preferences p)
        {
            int i = p.Cross[1]!=0 ? 1 : Array.FindIndex(p.Cross,k=>k!=0);
            if (i<0) return "尚未设置跨屏快捷键。";
            string step = Bindings.Label(p.Cross[i]);
            string path = p.Twice[i] ? step+" "+step : step;
            Zone target = Bindings.Positions.FirstOrDefault(z=>p.Active(z) && p.Keys[z]!=0 && p.Keys[z]!=p.Cross[i]);
            string place = target==Zone.Keep ? "" : " "+Bindings.Label(p.Keys[target]);
            string effect = target==Zone.Keep ? "" : "并"+(target==Zone.Maximize ? "最大化" : "放到"+Bindings.Name(target));
            return "按住 "+Bindings.Label(p.Trigger)+"，按 "+path+place+"，移到"+Bindings.Directions[i]+"侧屏幕"+effect+"。";
        }

        internal void Open(Preferences prefs)
        {
            if (IsOpen) return;
            undo=null;
            previous=prefs.Copy();
            SetEditorVisible(true);
            Load(prefs);
            hookChanged();
            Page(0);
        }
        private void SetEditorVisible(bool visible)
        {
            Grid editor = Get<Grid>("Editor");
            foreach (UIElement e in Get<Grid>("Body").Children)
                e.Visibility = (e==editor)==visible ? Visibility.Visible : Visibility.Collapsed;
        }
        internal void Close()
        {
            if (!IsOpen) return;
            draft=undo=null;
            recording=null;
            SetEditorVisible(false);
            hookChanged();
        }
        private void Page(int index)
        {
            recording=null;
            for (int i=0;i<3;i++)
            {
                pages[i].Visibility = i==index ? Visibility.Visible : Visibility.Collapsed;
                tabs[i].Background = i==index ? Blue : Light;
                tabs[i].Foreground = i==index ? Brushes.White : Paint("#264779");
            }
            Refresh();
        }

        private void Load(Preferences prefs)
        {
            filling=true;
            draft=prefs.Copy();
            recording=null;
            trigger.SelectedIndex=Array.IndexOf(Bindings.Triggers,draft.Trigger);
            landing.SelectedIndex=(int)draft.Landing;
            wrap.IsChecked=draft.Wrap;
            for (int i=0;i<4;i++) counts[i].SelectedIndex=draft.Twice[i]?1:0;
            for (int i=0;i<7;i++) weights[i].Text=draft.Ratios[i].ToString();
            filling=false;
            Refresh();
        }

        private void Message(string text, bool error)
        {
            var feedback = Get<TextBlock>("Feedback");
            feedback.Text=text;
            feedback.Foreground=error ? Paint("#BD3E29") : Muted;
        }

        private void Refresh()
        {
            if (filling || !IsOpen) return;
            foreach (var kv in readKeys)
            {
                bool active=recording==kv.Key;
                kv.Key.Content=active?"请按键…":Bindings.Label(kv.Value());
                kv.Key.Background=active?Blue:Brushes.White;
                kv.Key.Foreground=active?Brushes.White:Blue;
            }
            Get<TextBlock>("MoveExample").Text=Example(draft);
            bool standard=Bindings.Modifiers(draft.Trigger)!=0;
            var warning = Get<TextBlock>("KeyWarning");
            warning.Text=standard ? "这个触发键可能覆盖输入和应用快捷键。保存时会检查可检测的系统全局快捷键。" :
                "单点触发键保留原作用。单按和连按两次可以共用一个键，Esc 始终可取消分屏。";
            if (standard)
            {
                int mask=Bindings.Modifiers(draft.Trigger);
                var reserved=draft.Keys.Where(kv=>draft.Active(kv.Key)).Select(kv=>kv.Value).Concat(draft.Cross).Distinct();
                string common=string.Join("、",reserved.Where(k=>k!=0 &&
                    (mask==2 && "ACSZVYXWPQFTRNED".Contains((char)k) || mask==1 && (k==115 || k==9 || k==32)))
                    .Take(5).Select(k=>(mask==1?"Alt+":"Ctrl+")+Bindings.Label(k)));
                if (common.Length>0) warning.Text="将接管 "+common+" 等常用快捷键。换用 CapsLock 可以保留这些操作。";
                if (mask==4) warning.Text="使用 Shift 可能影响输入大写字母和符号。换用 CapsLock 可以保留这些操作。";
            }
            warning.Foreground=standard ? Paint("#A45716") : Muted;
            string problem=draft.Error();
            if (problem==null)
            {
                Draw(Get<Canvas>("RatioPreview"),false);
                Draw(Get<Canvas>("ColumnPreview"),true);
            }
            Get<Button>("Save").IsEnabled=problem==null && recording==null;
            Get<Button>("Save").Opacity=problem==null && recording==null ? 1:0.45;
            Get<Button>("Restore").Content=undo==null?"恢复推荐配置":"撤销恢复";
            Message(problem ?? (recording==null ? "编辑时暂停分屏快捷键。保存后生效。" : "按下新键，或按 Esc 放弃录入。"),problem!=null);
        }

        private Preferences previous;
        private void Reset()
        {
            var next=undo ?? new Preferences();
            var error=Bindings.Occupied(next) ?? persist(next);
            if (error!=null) { Message(error,true); return; }
            undo=undo==null ? previous : null;
            Load(next);
            Message(undo==null?"已撤销恢复。":"已恢复并保存推荐配置，含预览和三竖栏开关。",false);
        }

        private void Save()
        {
            string error=draft.Error() ?? Bindings.Occupied(draft) ?? persist(draft.Copy());
            if (error!=null) { Message(error,true); return; }
            Close();
        }
    }
}
