// Duck Launcher 2.0: the window. This file: start-up, the frame (side bar, caption, dialogs) and the Home page.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace DuckLauncher2
{
    static class Program
    {
        public const string Version = "2.2.0";

        [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32")] static extern bool ShowWindow(IntPtr h, int cmd);

        [STAThread]
        static int Main()
        {
            bool first;
            using (var one = new Mutex(true, "Local\\DuckLauncher2", out first))
            {
                if (!first)
                {
                    int me = Process.GetCurrentProcess().Id;
                    foreach (var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))
                        if (p.Id != me && p.MainWindowHandle != IntPtr.Zero) { ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); }
                    return 0;
                }
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    app.DispatcherUnhandledException += (s, e) =>
                    {
                        Log.Write("erro: " + e.Exception);
                        e.Handled = true;
                        var w = app.MainWindow as MainWindow;
                        if (w != null) w.Toast("Algo deu errado: " + e.Exception.Message, true);
                    };
                    using (var s = typeof(Program).Assembly.GetManifestResourceStream("DuckLauncher2.Theme.xaml"))
                        app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
                    Schema.Load();
                    Log.Write("Duck Launcher " + Version + " aberto");
                    return app.Run(new MainWindow());
                }
                catch (Exception ex)
                {
                    Log.Write("falha ao abrir: " + ex);
                    MessageBox.Show("O Duck Launcher não abriu:\n\n" + ex.Message + "\n\nDetalhes em " + Paths.LogFile, "Duck Launcher");
                    return 1;
                }
            }
        }
    }

    sealed class InfoCard
    {
        public Border Root;
        public TextBlock Value, Note, Glyph;
        public StackPanel Actions;
    }

    sealed partial class MainWindow : Window
    {
        readonly Config cfg;
        LarpInstall larp;
        readonly GameSession session;
        IniDoc settingsDoc, menuDoc;

        Grid frame, overlay;
        Border toast;
        TextBlock toastText;
        DispatcherTimer toastTimer;
        readonly Dictionary<string, FrameworkElement> pages = new Dictionary<string, FrameworkElement>();
        readonly Dictionary<string, RadioButton> navButtons = new Dictionary<string, RadioButton>();
        TextBlock sideState;
        Ellipse sideDot;

        // community, in the side bar: launchers open now, and the Discord
        readonly OnlineCounter online;
        Border onlineRow;
        TextBlock onlineText, onlineNote;
        Ellipse onlineDot;
        bool onlinePulsing;
        static readonly System.Globalization.CultureInfo PtBr = new System.Globalization.CultureInfo("pt-BR");

        // Home
        Button playButton, stopButton;
        TextBlock playText, playIcon, heroSub, heroStatus, progressText, chipStateText, chipVersionText;
        Ellipse chipStateDot;
        ProgressBar progress;
        InfoCard cardSave, cardTrainer, cardDriver, cardLast, cardVersion, cardFolders;
        CheckBox homeTrainerSwitch;
        Button driverFix;
        string heapState = "";     // "", "ok 2048", "low", "unknown"
        string latestTag = "", latestUrl = "";

        public MainWindow()
        {
            cfg = Config.Load();
            string folder = cfg.LarpFolder;
            if (!new LarpInstall(folder).Valid) folder = LarpInstall.Detect();
            larp = new LarpInstall(folder);
            if (larp.Valid && cfg.LarpFolder != larp.Folder) cfg.LarpFolder = larp.Folder;
            session = new GameSession(cfg, larp);
            online = new OnlineCounter(cfg.Get("online_url", ""));
            LoadDocs();

            Title = "Duck Launcher";
            Width = 1220; Height = 800; MinWidth = 1040; MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ui.B("Bg");
            FontFamily = Ui.Font("Ui");
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 40, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
            });
            try { Icon = LogoImage(); } catch { }
            Build();
            StateChanged += (s, e) => frame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);

            session.Changed += () => Dispatcher.BeginInvoke((Action)RefreshState);
            session.Lines += lines => Dispatcher.BeginInvoke((Action)(() => AppendGameLog(lines)));
            session.Ended += r => Dispatcher.BeginInvoke((Action)(() => OnSessionEnded(r)));
            Log.Written += line => Dispatcher.BeginInvoke((Action)(() => AppendLauncherLog(line)));
            online.Changed += () => Dispatcher.BeginInvoke((Action)RefreshOnline);

            Loaded += (s, e) =>
            {
                // --page <name>: open on that page (home, graphics, advanced, saves, trainer, logs)
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "--page");
                RefreshDevMode();
                string first = at >= 0 && at + 1 < args.Length && pages.ContainsKey(args[at + 1]) ? args[at + 1] : "home";
                ShowPage(first == "mods" && ModsReady && !DevMode ? "home" : first);
                RefreshEverything();
                session.Adopt();
                DefaultPresetOnce();
                if (Array.IndexOf(args, "--play") >= 0 && !session.Active) Play();   // a shortcut straight into the game
                CheckDriver();
                if (cfg.Flag("check_updates", true)) CheckUpdate(false);
                if (cfg.Flag("online_counter", true)) online.Start();
                RefreshOnline();
                var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                tick.Tick += (s2, e2) => Poll();
                tick.Start();
            };
            Closing += (s, e) =>
            {
                if (session.Active) Log.Write("launcher fechado com o jogo aberto: o jogo continua; o backup automático desta sessão não será feito");
                online.Close();
            };
        }

        void LoadDocs()
        {
            settingsDoc = new IniDoc(larp.SettingsIni);
            menuDoc = new IniDoc(larp.MenuIni);
        }

        static BitmapImage logo;
        static BitmapImage LogoImage()
        {
            if (logo != null) return logo;
            using (var s = typeof(MainWindow).Assembly.GetManifestResourceStream("DuckLauncher2.logo.png"))
            {
                var ms = new MemoryStream();
                s.CopyTo(ms);
                ms.Position = 0;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.EndInit();
                bi.Freeze();
                logo = bi;
            }
            return logo;
        }

        // ---------------------------------------------------------------- frame

        void Build()
        {
            frame = Ui.Columns("232", "*");
            Content = frame;

            // side bar
            var side = new Border { Background = Ui.B("Side"), BorderBrush = Ui.B("Edge"), BorderThickness = new Thickness(0, 0, 1, 0) };
            var sideGrid = Ui.Rows("auto", "*", "auto", "auto");
            side.Child = sideGrid;
            var brand = Ui.H(
                new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(11), Background = new ImageBrush(LogoImage()) { Stretch = Stretch.UniformToFill } },
                Ui.V(new TextBlock { Text = "DUCK LAUNCHER", FontFamily = Ui.Font("Display"), FontWeight = FontWeights.Black, FontSize = 15, Foreground = Ui.B("Accent") },
                     Ui.Text("versão " + Program.Version + "  ·  Larp", 11, "Dim")).M(12, 2, 0, 0));
            sideGrid.Children.Add(brand.M(20, 22, 12, 26).At(0, 0));

            var nav = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
            sideGrid.Children.Add(nav.At(1, 0));
            Action<string, string, string> add = (key, label, glyph) =>
            {
                var rb = new RadioButton { Style = Ui.Sty("Nav"), Content = label, Tag = glyph, GroupName = "nav" };
                rb.Checked += (s, e) => ShowPage(key);
                WindowChrome.SetIsHitTestVisibleInChrome(rb, true);
                nav.Children.Add(rb);
                navButtons[key] = rb;
            };
            add("home", "Início", Glyph.Home);
            add("graphics", "Gráficos", Glyph.Tune);
            add("advanced", "Avançado", Glyph.Advanced);
            add("saves", "Saves", Glyph.Save);
            add("trainer", "Duck Trainer", Glyph.Pad);
            add("mods", "Mods", Glyph.Mods);   // developer mode only (RefreshDevMode)
            add("logs", "Registro", Glyph.Log);

            sideDot = new Ellipse { Width = 9, Height = 9, Fill = Ui.B("Good"), Margin = new Thickness(0, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            sideState = Ui.Text("Pronto", 12.5, "Text", true);
            var foot = new Border
            {
                Margin = new Thickness(14, 0, 14, 16), Padding = new Thickness(14, 11, 14, 11), CornerRadius = new CornerRadius(12),
                Background = Ui.B("Card"), BorderBrush = Ui.B("Edge"), BorderThickness = new Thickness(1), Child = Ui.H(sideDot, sideState),
            };
            sideGrid.Children.Add(foot.At(3, 0));

            // community: how many launchers are open now (live), and the Discord
            onlineDot = new Ellipse { Width = 8, Height = 8, Fill = Ui.B("Dim"), Margin = new Thickness(1, 5, 10, 0), VerticalAlignment = VerticalAlignment.Top };
            onlineText = Ui.Text("", 13, "Text", true);
            onlineNote = Ui.Text("", 11.5, "Dim");
            onlineRow = new Border { Background = Brushes.Transparent, Margin = new Thickness(2, 0, 0, 12), Child = Ui.H(onlineDot, Ui.V(onlineText, onlineNote)) };
            onlineRow.Tip("Quantas pessoas estão com o Duck Launcher aberto agora, no mundo todo, ao vivo.\n\nAnônimo: o launcher só mantém uma conexão aberta com o contador, sem mandar nada que identifique você ou o PC, e o contador não guarda nada. Dá para desligar em Avançado.");
            var discord = Ui.DiscordButton("Entrar no Discord", (s, e) => OpenDiscord());
            discord.Height = 38;
            discord.Tip("Abre o convite do servidor do Duck Launcher no Discord.");
            var community = new Border
            {
                Margin = new Thickness(14, 0, 14, 10), Padding = new Thickness(12), CornerRadius = new CornerRadius(12),
                Background = Ui.B("Card"), BorderBrush = Ui.B("Edge"), BorderThickness = new Thickness(1), Child = Ui.V(onlineRow, discord),
            };
            sideGrid.Children.Add(community.At(2, 0));
            frame.Children.Add(side.At(0, 0));

            // content: caption buttons over the pages
            var content = Ui.Rows("40", "*");
            frame.Children.Add(content.At(0, 1));
            var caption = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            Func<string, string, RoutedEventHandler, Button> cap = (glyph, style, click) =>
            {
                var b = new Button { Content = glyph, Style = Ui.Sty(style) };
                b.Click += click;
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                caption.Children.Add(b);
                return b;
            };
            cap(Glyph.Min, "BtnCaption", (s, e) => WindowState = WindowState.Minimized);
            var max = cap(Glyph.Max, "BtnCaption", (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            StateChanged += (s, e) => max.Content = WindowState == WindowState.Maximized ? Glyph.Unmax : Glyph.Max;
            cap(Glyph.Close, "BtnCaptionClose", (s, e) => Close());
            content.Children.Add(caption.At(0, 0));

            var host = new Grid();
            content.Children.Add(host.At(1, 0));
            pages["home"] = BuildHome();
            pages["graphics"] = BuildGraphics();
            pages["advanced"] = BuildAdvanced();
            pages["saves"] = BuildSaves();
            pages["trainer"] = BuildTrainer();
            pages["mods"] = BuildMods();
            pages["logs"] = BuildLogs();
            foreach (var p in pages.Values) { p.Visibility = Visibility.Collapsed; host.Children.Add(p); }

            // toast
            toastText = Ui.Text("", 13, "Text", true);
            toast = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x26, 0x22, 0x40)), BorderBrush = Ui.B("EdgeHi"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 11, 18, 11), Child = toastText, Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 24),
                Effect = Ui.Shadow(Colors.Black, 24, 6, 0.5), MaxWidth = 720,
            };
            content.Children.Add(toast.At(1, 0));
            toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            toastTimer.Tick += (s, e) => { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; };

            // dialogs
            overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB8, 0x05, 0x04, 0x0C)), Visibility = Visibility.Collapsed };
            WindowChrome.SetIsHitTestVisibleInChrome(overlay, true);
            Grid.SetColumnSpan(overlay, 2);
            frame.Children.Add(overlay);
        }

        // The side bar's count: live, "Contando...", out of reach, or hidden when switched off.
        void RefreshOnline()
        {
            if (onlineRow == null) return;
            onlineRow.Visibility = online.Enabled ? Visibility.Visible : Visibility.Collapsed;
            int? n = online.Count;
            bool live = n.HasValue;
            if (live) onlineText.Text = n.Value.ToString("N0", PtBr) + (n.Value == 1 ? " pessoa online" : " pessoas online");
            else onlineText.Text = online.Unreachable ? "Contador fora do ar" : "Contando...";
            onlineText.Foreground = Ui.B(live ? "Text" : "Sub");
            onlineNote.Text = live ? "com o launcher aberto agora" : online.Unreachable ? "tentando de novo sozinho" : "quem está com o launcher aberto";
            onlineDot.Fill = Ui.B(live ? "Good" : online.Unreachable ? "Bad" : "Dim");
            if (live == onlinePulsing) return;
            onlinePulsing = live;
            if (!live) { onlineDot.BeginAnimation(UIElement.OpacityProperty, null); return; }
            onlineDot.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(1.2))
            {
                AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, EasingFunction = new System.Windows.Media.Animation.SineEase(),
            });
        }

        void OpenDiscord()
        {
            Files.Open(OnlineCounter.Discord);
        }

        void ShowPage(string key)
        {
            foreach (var kv in pages) kv.Value.Visibility = kv.Key == key ? Visibility.Visible : Visibility.Collapsed;
            if (navButtons[key].IsChecked != true) navButtons[key].IsChecked = true;
            if (key == "saves") RefreshSaves();
            if (key == "logs") RefreshHistory();
            if (key == "trainer") RefreshTrainer();
            if (key == "mods") RefreshMods();
            if (key == "advanced") RefreshEnvPreview();
        }

        public void Toast(string text, bool bad = false)
        {
            toastText.Text = text;
            toast.BorderBrush = Ui.B(bad ? "Bad" : "EdgeHi");
            toast.Visibility = Visibility.Visible;
            toastTimer.Stop();
            toastTimer.Interval = TimeSpan.FromSeconds(bad ? 7 : 3.5);
            toastTimer.Start();
        }

        // A question over the window. `input` null: a yes/no; else a text box starting with it. Null back: cancelled.
        Task<string> Ask(string title, string body, string ok, bool danger, string input)
        {
            var done = new TaskCompletionSource<string>();
            TextBox box = null;
            var col = new StackPanel { Width = 440 };
            col.Children.Add(Ui.Title(title, 19));
            col.Children.Add(Ui.Text(body, 13.5, "Sub", false, true).M(0, 10, 0, 0));
            if (input != null)
            {
                box = new TextBox { Text = input, MaxLength = 40 };
                col.Children.Add(box.M(0, 16, 0, 0));
            }
            Action<string> close = result =>
            {
                overlay.Visibility = Visibility.Collapsed;
                overlay.Children.Clear();
                done.TrySetResult(result);
            };
            var yes = Ui.Btn(ok, null, danger ? "BtnDanger" : "BtnPrimary", (s, e) => close(box != null ? box.Text.Trim() : "yes"));
            yes.MinWidth = 120;
            var no = Ui.Btn("Cancelar", null, "Btn", (s, e) => close(null));
            col.Children.Add(Ui.H(no.M(0, 0, 10, 0), yes).Right().M(0, 24, 0, 0));
            var card = Ui.Card(col, 26);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Effect = Ui.Shadow(Colors.Black, 40, 10, 0.6);
            card.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) close(null);
                else if (e.Key == Key.Enter && box != null) close(box.Text.Trim());
            };
            overlay.Children.Clear();
            overlay.Children.Add(card);
            overlay.Visibility = Visibility.Visible;
            if (box != null) { box.Focus(); box.SelectAll(); } else yes.Focus();
            return done.Task;
        }
        async Task<bool> Confirm(string title, string body, string ok, bool danger = false)
        {
            return await Ask(title, body, ok, danger, null) != null;
        }

        string PickFolder(string description, string start)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = description, ShowNewFolderButton = false })
            {
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) d.SelectedPath = start;
                return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
            }
        }

        // ---------------------------------------------------------------- Home

        FrameworkElement BuildHome()
        {
            StackPanel col;
            var page = Ui.Page(out col);

            // the hero: sunset, logo, play
            var hero = new Grid { Height = 330 };
            Ui.ClipRound(hero, 22);
            var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.9) };
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(0x1A, 0x12, 0x38), 0));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(0x38, 0x18, 0x5A), 0.45));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(0x8A, 0x26, 0x66), 0.8));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(0xE6, 0x55, 0x45), 1));
            hero.Children.Add(new Border { Background = sky });
            // (a brush over the whole hero, not an oversized ellipse: layout would cut that into a hard-edged box)
            var sun = new RadialGradientBrush { Center = new Point(0.82, 0.60), GradientOrigin = new Point(0.82, 0.60), RadiusX = 0.30, RadiusY = 0.82 };
            sun.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0xFF, 0xB0, 0x5A), 0));
            sun.GradientStops.Add(new GradientStop(Color.FromArgb(0x90, 0xFF, 0x4D, 0x8A), 0.55));
            sun.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0x4D, 0x8A), 1));
            hero.Children.Add(new Border { Background = sun, IsHitTestVisible = false });
            hero.Children.Add(new Border
            {
                Width = 216, Height = 216, CornerRadius = new CornerRadius(40), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 64, 0), Background = new ImageBrush(LogoImage()) { Stretch = Stretch.UniformToFill },
                Effect = Ui.Shadow(Color.FromRgb(0x10, 0x04, 0x20), 40, 14, 0.65), IsHitTestVisible = false,
            });

            var left = new StackPanel { Margin = new Thickness(40, 34, 320, 0), VerticalAlignment = VerticalAlignment.Top };
            hero.Children.Add(left);
            TextBlock versionText;
            Ellipse unusedDot;
            var chipState = Ui.Chip("Pronto para jogar", "Good", out chipStateText, out chipStateDot);
            var chipVersion = Ui.Chip("LarpCity", "Orange", out versionText, out unusedDot);
            chipVersionText = versionText;
            left.Children.Add(Ui.H(chipState, chipVersion.M(8, 0, 0, 0)));
            left.Children.Add(new TextBlock
            {
                Text = "GTA VI", FontFamily = Ui.Font("Display"), FontWeight = FontWeights.Black, FontSize = 64, Foreground = Brushes.White,
                Margin = new Thickness(-3, 14, 0, 0), Effect = Ui.Shadow(Color.FromRgb(0x20, 0x08, 0x30), 18, 4, 0.6),
            });
            heroSub = Ui.Text("", 14, "Text");
            heroSub.Opacity = 0.85;
            left.Children.Add(heroSub.M(2, -2, 0, 0));

            playIcon = new TextBlock { Text = Glyph.Play, FontFamily = Ui.Font("Icons"), FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 14, 0) };
            playText = new TextBlock { Text = "JOGAR", FontFamily = Ui.Font("Display"), FontWeight = FontWeights.Black, FontSize = 21, VerticalAlignment = VerticalAlignment.Center };
            playButton = new Button { Style = Ui.Sty("BtnPrimary"), Content = Ui.H(playIcon, playText), Width = 236, Height = 64 };
            playButton.Click += (s, e) => Play();
            stopButton = Ui.Btn("Fechar o jogo", Glyph.Stop, "BtnDanger", async (s, e) =>
            {
                if (await Confirm("Fechar o jogo agora?", "O que não foi salvo dentro do jogo se perde.", "Fechar o jogo", true)) session.Stop();
            });
            stopButton.Height = 46;
            stopButton.Visibility = Visibility.Collapsed;
            left.Children.Add(Ui.H(playButton, stopButton.M(16, 0, 0, 0)).M(0, 22, 0, 0));

            heroStatus = Ui.Text("", 13, "Text", false, true);
            heroStatus.Opacity = 0.92;
            left.Children.Add(heroStatus.M(2, 16, 0, 0));
            progress = new ProgressBar { Width = 420, Minimum = 0, Maximum = 1, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
            progressText = Ui.Text("", 12, "Text");
            progressText.Visibility = Visibility.Collapsed;
            left.Children.Add(Ui.H(progress, progressText.M(12, 0, 0, 0)).M(2, 10, 0, 0));
            col.Children.Add(hero);

            // six cards
            var grid = new Grid { Margin = new Thickness(-8, 12, -8, 0) };
            for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition());
            cardSave = Info(grid, 0, 0, Glyph.Save, "Save");
            cardSave.Actions.Children.Add(Ui.Btn("Fazer backup", Glyph.Add, "Btn", (s, e) => BackupNow("Manual")));
            cardSave.Actions.Children.Add(Ui.Btn("Ver saves", null, "BtnGhost", (s, e) => ShowPage("saves")));

            cardTrainer = Info(grid, 0, 1, Glyph.Pad, "Duck Trainer");
            homeTrainerSwitch = Ui.Switch(cfg.Flag("trainer", true), on => { cfg.Set("trainer", on); RefreshEverything(); });
            cardTrainer.Actions.Children.Add(homeTrainerSwitch);
            cardTrainer.Actions.Children.Add(Ui.Text("Carregar ao abrir o jogo", 12.5, "Sub").M(10, 0, 0, 0));

            cardDriver = Info(grid, 0, 2, Glyph.Chip, "Placa de vídeo");
            driverFix = Ui.Btn("Corrigir (administrador)", Glyph.Shield, "Btn", (s, e) => FixDriver());
            cardDriver.Actions.Children.Add(driverFix);

            cardLast = Info(grid, 1, 0, Glyph.History, "Última sessão");
            cardLast.Actions.Children.Add(Ui.Btn("Abrir o log", Glyph.Open, "Btn", (s, e) =>
            {
                string f = cfg.Get("last_log", "");
                if (File.Exists(f)) Files.Open(f); else ShowPage("logs");
            }));

            cardVersion = Info(grid, 1, 1, Glyph.Rocket, "Versão do Larp");
            updateButton = Ui.Btn("Atualizar", Glyph.Download, "BtnPrimary", (s, e) => OfferLarpUpdate(false));
            updateButton.Tip("Baixa a versão nova do LarpCity do release oficial, confere o SHA-256, faz backup dos saves e instala numa pasta nova, levando saves, opções e cache. A versão atual continua instalada.");
            updateButton.Padding = new Thickness(14, 0, 16, 0);
            updateButton.Margin = new Thickness(0, 0, 8, 0);
            updateButton.Visibility = Visibility.Collapsed;
            cardVersion.Actions.Children.Add(updateButton);
            cardVersion.Actions.Children.Add(Ui.Btn("Verificar", Glyph.Refresh, "Btn", (s, e) => CheckUpdate(true)));
            cardVersion.Actions.Children.Add(Ui.Btn("Página de versões", null, "BtnGhost", (s, e) => Files.Open(latestUrl.Length > 0 ? latestUrl : "https://github.com/larpcity/larp/releases")));

            cardFolders = Info(grid, 1, 2, Glyph.Folder, "Pastas");
            cardFolders.Actions.Children.Add(Ui.Btn("Jogo...", null, "Btn", (s, e) => ChooseGame()));
            cardFolders.Actions.Children.Add(Ui.Btn("Larp...", null, "Btn", (s, e) => ChooseLarp()).M(8, 0, 0, 0));
            cardFolders.Actions.Children.Add(Ui.Btn(null, Glyph.Open, "BtnGhost", (s, e) => { if (larp.Valid) Files.Open(larp.Folder); }).Tip("Abrir a pasta do Larp"));
            col.Children.Add(grid);
            return page;
        }

        InfoCard Info(Grid grid, int row, int column, string glyph, string caption)
        {
            var c = new InfoCard();
            c.Glyph = Ui.Icon(glyph, 15, "Pink");
            c.Value = Ui.Text("", 16, "Text", true, true);
            c.Value.FontFamily = Ui.Font("Display");
            c.Note = Ui.Text("", 12.5, "Sub", false, true);
            c.Actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            var body = Ui.Rows("auto", "auto", "*", "auto");
            body.Children.Add(Ui.H(c.Glyph, Ui.Caps(caption).M(9, 1, 0, 0)).At(0, 0));
            body.Children.Add(c.Value.M(0, 10, 0, 0).At(1, 0));
            c.Note.VerticalAlignment = VerticalAlignment.Top;
            body.Children.Add(c.Note.M(0, 4, 0, 0).At(2, 0));
            body.Children.Add(c.Actions.At(3, 0));
            c.Root = Ui.Card(body, 18);
            c.Root.Margin = new Thickness(8);
            c.Root.MinHeight = 164;
            grid.Children.Add(c.Root.At(row, column));
            return c;
        }

        // ---------------------------------------------------------------- actions

        void Play()
        {
            if (session.Active) return;
            if (cfg.Game.Length == 0 || !File.Exists(System.IO.Path.Combine(cfg.Game, Paths.TitleExe)))
            {
                if (!ChooseGame()) return;
            }
            if (!larp.Valid && !ChooseLarp()) return;
            string why = session.Start();
            if (why != null) Toast(why, true);
            RefreshState();
        }

        bool ChooseGame()
        {
            string picked = PickFolder("Escolha a pasta do jogo (a que contém " + Paths.TitleExe + ").", cfg.Game);
            if (picked == null) return false;
            if (!File.Exists(System.IO.Path.Combine(picked, Paths.TitleExe))) { Toast("Essa pasta não tem " + Paths.TitleExe + ".", true); return false; }
            cfg.Game = picked;
            RefreshEverything();
            return true;
        }

        bool ChooseLarp()
        {
            if (session.Active) { Toast("Feche o jogo antes de trocar a pasta do Larp.", true); return false; }
            string picked = PickFolder("Escolha a pasta do Larp (a que contém bin\\larp.exe).", larp.Valid ? larp.Folder : Paths.Ports);
            if (picked == null) return false;
            if (!new LarpInstall(picked).Valid) { Toast("Essa pasta não tem bin\\larp.exe.", true); return false; }
            larp = new LarpInstall(picked);
            session.Larp = larp;
            cfg.LarpFolder = larp.Folder;
            heapState = "";
            LoadDocs();
            RefreshEverything();
            CheckDriver();
            return true;
        }

        void BackupNow(string name)
        {
            if (SaveManager.Current(larp).Files == 0) { Toast("Ainda não há save nesta pasta do Larp.", true); return; }
            Task.Run(() =>
            {
                try
                {
                    var b = SaveManager.Create(larp, cfg.BackupDir, name, "manual");
                    Log.Write("backup do save: " + System.IO.Path.GetFileName(b.File));
                    Dispatcher.BeginInvoke((Action)(() => { Toast("Backup do save criado (" + b.Files + " arquivos)."); RefreshSaves(); RefreshHomeCards(); }));
                }
                catch (Exception ex) { Dispatcher.BeginInvoke((Action)(() => Toast("Backup falhou: " + ex.Message, true))); }
            });
        }

        // NVIDIA's shader heap for larp.exe: 512 MiB by default, which Larp's own advisor ties to 0x887A0005.
        void CheckDriver()
        {
            if (!larp.Valid) return;
            if (larp.Amd) { heapState = "amd"; RefreshHomeCards(); return; }   // nv-profile is the NVIDIA driver's: nothing to check
            var install = larp;
            Task.Run(() =>
            {
                string state;
                try
                {
                    string o = install.Run("nv-profile", 20000);
                    var m = Regex.Match(o, @"shader heap (\d+) MiB");
                    if (m.Success) state = int.Parse(m.Groups[1].Value) >= 1024 ? "ok " + m.Groups[1].Value : "low";
                    else state = o.IndexOf("not set", StringComparison.OrdinalIgnoreCase) >= 0 ? "low" : "unknown";
                }
                catch (Exception ex) { state = "unknown"; Log.Write("nv-profile: " + ex.Message); }
                Dispatcher.BeginInvoke((Action)(() => { heapState = state; RefreshHomeCards(); }));
            });
        }
        void FixDriver()
        {
            if (session.Active) { Toast("Feche o jogo antes: o ajuste vale a partir da próxima abertura.", true); return; }
            var install = larp;
            Task.Run(() =>
            {
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo(install.Exe, "nv-profile --mb 2048") { UseShellExecute = true, Verb = "runas", WorkingDirectory = install.Bin, WindowStyle = ProcessWindowStyle.Hidden }))
                        p.WaitForExit(60000);
                    Log.Write("nv-profile --mb 2048 executado");
                }
                catch (Exception ex) { Log.Write("nv-profile --mb 2048: " + ex.Message); }
                Dispatcher.BeginInvoke((Action)CheckDriver);
            });
        }

        void CheckUpdate(bool byHand)
        {
            Task.Run(() =>
            {
                string tag = "", url = "", error = null;
                LarpUpdater.Release release = null;
                try
                {
                    release = LarpUpdater.Latest(larp.Amd);   // the same package as the one in use: NVIDIA or AMD
                    tag = release.Tag;
                    url = release.Page;
                }
                catch (Exception ex) { error = ex.Message; }
                Dispatcher.BeginInvoke((Action)(() =>
                {
                    if (tag.Length > 0) { latestTag = tag; latestUrl = url; latestRelease = release; }
                    RefreshHomeCards();
                    bool newer = error == null && LarpUpdater.Newer(release, larp);
                    if (!byHand)
                    {
                        // a new version, not refused before: ask once (the card keeps the button either way)
                        if (newer && cfg.Get("update_declined", "") != tag) OfferLarpUpdate(true);
                        return;
                    }
                    if (error != null) Toast("Não consegui consultar o GitHub: " + error, true);
                    else if (newer) Toast("Há uma versão nova do Larp: " + tag + ". Clique em Atualizar para instalar.");
                    else Toast("Você já está na versão mais recente (" + larp.Version + ").");
                }));
            });
        }

        void OnSessionEnded(SessionResult r)
        {
            cfg.Set("last_summary", r.Summary);
            cfg.Set("last_detail", r.Detail);
            cfg.Set("last_end", r.Ended.ToString("s"));
            cfg.Set("last_minutes", ((int)(r.Ended - r.Started).TotalMinutes).ToString());
            cfg.Set("last_crash", r.Crashed);
            cfg.Set("last_log", r.LogCopy);
            if (r.Crashed) Toast(r.Summary + ". O log desta sessão foi guardado.", true);
            ReloadOptionsFromDisk();
            RefreshEverything();
            RefreshHistory();
        }

        // ---------------------------------------------------------------- refresh

        // Every two seconds: what F10 wrote to Larp's files, and the cards that tell time.
        void Poll()
        {
            if (settingsDoc.ChangedOnDisk() || menuDoc.ChangedOnDisk()) ReloadOptionsFromDisk();
            if (updatePending && !session.Active) { updatePending = false; OfferLarpUpdate(true); }   // the update question that had to wait
            if (pages["home"].Visibility == Visibility.Visible) RefreshHomeCards();
        }

        void RefreshEverything()
        {
            RefreshState();
            RefreshHomeCards();
            RefreshOptions();
            RefreshLaunchOptions();
            RefreshEnvPreview();
            RefreshSaves();
            RefreshTrainer();
        }

        void RefreshState()
        {
            var phase = session.Phase;
            bool active = phase != Phase.Idle;
            playButton.IsEnabled = !active;
            playText.Text = phase == Phase.Idle ? "JOGAR" : phase == Phase.Starting ? "ABRINDO..." : phase == Phase.Loading ? "PREPARANDO" : "EM JOGO";
            playIcon.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
            stopButton.Visibility = active ? Visibility.Visible : Visibility.Collapsed;

            string state = phase == Phase.Idle ? "Pronto para jogar" : phase == Phase.Starting ? "Abrindo" : phase == Phase.Loading ? "Compilando pipelines"
                         : "Em jogo" + (session.Fps.Length > 0 ? "  ·  " + session.Fps + " fps" : "");
            string dot = phase == Phase.Idle ? "Good" : phase == Phase.Playing ? "Cyan" : "Warn";
            if (!larp.Valid) { state = "Larp não encontrado"; dot = "Bad"; }
            chipStateText.Text = state; chipStateDot.Fill = Ui.B(dot);
            sideState.Text = state; sideDot.Fill = Ui.B(dot);
            chipVersionText.Text = larp.Valid ? larp.Name : "Larp não encontrado";

            string console = (menuDoc.Get("console") ?? "") == "series-s" ? "Xbox Series S" : "Xbox Series X";
            heroSub.Text = (larp.Valid ? larp.Name : "Escolha a pasta do Larp") + "  ·  " + console + "  ·  jogo 1.0.2.1";

            if (active) heroStatus.Text = session.Status;
            else if (!larp.Valid) heroStatus.Text = "Não achei o Larp. Clique em Larp... no cartão Pastas e escolha a pasta que contém bin\\larp.exe.";
            else if (cfg.Game.Length == 0 || !File.Exists(System.IO.Path.Combine(cfg.Game, Paths.TitleExe))) heroStatus.Text = "Escolha a pasta do jogo (a que contém " + Paths.TitleExe + ") para começar.";
            else if (!Directory.Exists(System.IO.Path.Combine(larp.Cache, "pipelines"))) heroStatus.Text = "Primeira abertura desta versão: o Larp monta o cache de shaders uma vez (pode levar de minutos a uma hora).";
            else heroStatus.Text = "Tudo pronto. As opções de Gráficos valem para a próxima abertura; no jogo, F10 muda as mesmas opções.";

            int left = session.PipelinesLeft, total = session.PipelinesTotal;
            bool compiling = active && left > 0 && total > 0;
            progress.Visibility = progressText.Visibility = compiling ? Visibility.Visible : Visibility.Collapsed;
            if (compiling)
            {
                progress.Value = Math.Max(0, Math.Min(1, 1.0 - left / (double)total));
                progressText.Text = (total - left).ToString("N0") + " de " + total.ToString("N0");
            }
            SetOptionsEnabled(!active);
            RefreshTrainerState();
        }

        void RefreshHomeCards()
        {
            // save
            var save = SaveManager.Current(larp);
            if (save.Files == 0)
            {
                cardSave.Value.Text = "Nenhum save ainda";
                cardSave.Note.Text = "O jogo salva sozinho nos pontos de save; depois da primeira missão dá para salvar pelo menu.";
            }
            else
            {
                cardSave.Value.Text = "Salvo " + Files.Ago(save.Newest);
                var newest = SaveManager.List(cfg.BackupDir).FirstOrDefault();
                cardSave.Note.Text = save.Newest.ToString("dd/MM/yyyy HH:mm") + "  ·  " + save.Files + " arquivos  ·  " + Files.Size(save.Bytes)
                    + (newest != null ? "\nÚltimo backup: " + Files.Ago(newest.Created) + (newest.Newest >= save.Newest.AddSeconds(-1) ? " (em dia)" : " (anterior ao save atual)") : "\nNenhum backup ainda.");
            }

            // trainer
            bool want = cfg.Flag("trainer", true);
            homeTrainerSwitch.IsChecked = want;
            if (session.Active && session.TrainerLoaded) { cardTrainer.Value.Text = "Carregado no jogo"; cardTrainer.Note.Text = "F4 abre o menu. No controle: segure LB + RB."; }
            else if (session.Active && session.TrainerNote.Length > 0) { cardTrainer.Value.Text = "Não carregou"; cardTrainer.Note.Text = session.TrainerNote; }
            else if (!TrainerFiles.Installed && !TrainerFiles.SourcePresent) { cardTrainer.Value.Text = "Arquivos ausentes"; cardTrainer.Note.Text = "Não achei profile\\shvi ao lado do launcher."; }
            else if (want) { cardTrainer.Value.Text = "Ligado"; cardTrainer.Note.Text = "Entra sozinho quando o jogo chega ao menu. F4 no teclado; LB + RB no controle."; }
            else { cardTrainer.Value.Text = "Desligado"; cardTrainer.Note.Text = "O jogo abre sem o trainer."; }

            // the card, and for NVIDIA its driver's shader heap
            var gpu = Gpu.Best;
            string gpuLine = gpu.Name.Length > 0 ? gpu.Name + (gpu.VramMb >= 1024 ? "  ·  " + (gpu.VramMb / 1024.0).ToString("0.#") + " GB" : "") : "";
            // the wrong package for the card: it starts, but without what was made for that card
            bool wrongPackage = larp.Valid && gpu.Dedicated && larp.Amd != (gpu.Vendor == "amd");
            string wrongNote = wrongPackage ? "\nEste é o pacote " + (larp.Amd ? "AMD" : "NVIDIA") + " do LarpCity, e a placa é " + (gpu.Vendor == "amd" ? "AMD" : "NVIDIA") + ": rode o instalador do Duck Launcher de novo para trocar." : "";
            driverFix.Visibility = heapState == "low" ? Visibility.Visible : Visibility.Collapsed;
            if (larp.Valid && larp.Amd)
            {
                cardDriver.Value.Text = gpu.Vendor == "amd" && gpuLine.Length > 0 ? gpuLine : "Pacote AMD do LarpCity";
                cardDriver.Note.Text = "Pacote AMD Radeon do LarpCity em uso (FSR para ampliar e gerar quadros). Não há ajuste de driver a fazer." + wrongNote;
                cardDriver.Glyph.Foreground = Ui.B(wrongPackage ? "Warn" : "Good");
            }
            else if (heapState.StartsWith("ok"))
            {
                cardDriver.Value.Text = "Heap de shaders: " + heapState.Substring(3) + " MiB";
                cardDriver.Note.Text = (gpuLine.Length > 0 ? gpuLine + "\n" : "") + "Perfil do larp.exe no driver configurado; o launcher confere a cada abertura." + wrongNote;
                cardDriver.Glyph.Foreground = Ui.B(wrongPackage ? "Warn" : "Good");
            }
            else if (heapState == "low")
            {
                cardDriver.Value.Text = "Heap de shaders no padrão (512 MiB)";
                cardDriver.Note.Text = (gpuLine.Length > 0 ? gpuLine + "\n" : "") + "O próprio Larp avisa que esse limite pode causar a queda 0x887A0005. A correção cria um perfil de 2048 MiB." + wrongNote;
                cardDriver.Glyph.Foreground = Ui.B("Warn");
            }
            else
            {
                cardDriver.Value.Text = heapState.Length == 0 ? "Conferindo..." : "Não consegui conferir";
                cardDriver.Note.Text = (gpuLine.Length > 0 ? gpuLine + "\n" : "") + (heapState.Length == 0 ? "" : "O larp.exe nv-profile não respondeu como esperado (veja o Registro).") + wrongNote;
                cardDriver.Glyph.Foreground = Ui.B("Sub");
            }

            // last session
            string summary = cfg.Get("last_summary", "");
            DateTime end;
            if (session.Active)
            {
                var span = DateTime.Now - session.Started;
                cardLast.Value.Text = "Sessão em andamento";
                cardLast.Note.Text = "Aberta há " + (span.TotalHours >= 1 ? (int)span.TotalHours + " h " : "") + span.Minutes + " min.";
                cardLast.Glyph.Foreground = Ui.B("Cyan");
            }
            else if (summary.Length > 0 && DateTime.TryParse(cfg.Get("last_end", ""), out end))
            {
                cardLast.Value.Text = summary;
                string detail = cfg.Get("last_detail", "");
                cardLast.Note.Text = Files.Ago(end) + "  ·  durou " + cfg.Get("last_minutes", "0") + " min" + (detail.Length > 0 ? "\n" + detail : "");
                cardLast.Glyph.Foreground = Ui.B(cfg.Flag("last_crash", false) ? "Bad" : "Good");
            }
            else
            {
                cardLast.Value.Text = "Nenhuma sessão ainda";
                cardLast.Note.Text = "Ao fechar o jogo, o launcher diz como a sessão terminou e guarda o log dela.";
                cardLast.Glyph.Foreground = Ui.B("Sub");
            }

            // version
            cardVersion.Value.Text = larp.Valid ? larp.Name : "Larp não encontrado";
            bool newerLarp = latestTag.Length > 0 && LarpInstall.VersionOf(latestTag) > LarpInstall.VersionOf(larp.Version);
            updateButton.Visibility = newerLarp && latestRelease != null && latestRelease.Installable ? Visibility.Visible : Visibility.Collapsed;
            updateButton.IsEnabled = !updating;
            if (latestTag.Length == 0) cardVersion.Note.Text = "Versões oficiais: github.com/larpcity/larp/releases";
            else if (newerLarp)
            {
                cardVersion.Note.Text = updateButton.Visibility == Visibility.Visible
                    ? "Versão nova disponível: " + latestTag + ". O launcher baixa, confere e instala, levando os seus saves."
                    : "Versão nova disponível: " + latestTag + ". Baixe o zip FULL na página de versões.";
                cardVersion.Glyph.Foreground = Ui.B("Warn");
            }
            else { cardVersion.Note.Text = "É a versão mais recente publicada (" + latestTag + ")."; cardVersion.Glyph.Foreground = Ui.B("Good"); }

            // folders
            cardFolders.Value.Text = cfg.Game.Length > 0 ? System.IO.Path.GetFileName(cfg.Game.TrimEnd('\\')) : "Jogo não escolhido";
            cardFolders.Value.ToolTip = cfg.Game;
            cardFolders.Note.Text = "Jogo: " + (cfg.Game.Length > 0 ? cfg.Game : "—") + "\nLarp: " + (larp.Valid ? larp.Folder : "—");
        }
    }
}
