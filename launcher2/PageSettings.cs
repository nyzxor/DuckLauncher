// Duck Launcher 2.0: the Graphics and Advanced pages. Every option here is a line of Larp's own files
// (data\<title>\settings.ini and menu_style.ini, the ones the F10 menu writes), so both stay in step.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DuckLauncher2
{
    sealed partial class MainWindow
    {
        sealed class OptionBox
        {
            public Opt Opt;
            public ComboBox Box;
        }
        readonly List<OptionBox> optionBoxes = new List<OptionBox>();
        readonly List<FrameworkElement> optionPanels = new List<FrameworkElement>();
        readonly List<Border> runningBanners = new List<Border>();
        readonly List<FrameworkElement> allRows = new List<FrameworkElement>();
        bool loadingOptions;

        // Launch options (the launcher's own)
        CheckBox swIntro, swDred, swHdr, swUpdates, swOnline, swDev;
        ComboBox cbThreads, cbWave;
        TextBox envBox;
        TextBlock envPreview;

        static readonly Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "xess", "Intel XeSS" },
            { "off", "Desligado" }, { "on", "Ligado" }, { "windowed", "Janela" }, { "borderless", "Tela cheia sem bordas" },
            { "series-x", "Xbox Series X" }, { "series-s", "Xbox Series S" }, { "dlss", "NVIDIA DLSS" }, { "fsr", "AMD FSR" },
            { "dittosr", "DittoSR" }, { "ditto", "DittoSR" }, { "mvfg", "MVFG (qualquer placa)" }, { "native", "Nativo" },
            { "ultra quality", "Ultra qualidade" }, { "quality", "Qualidade" }, { "balanced", "Equilibrado" }, { "performance", "Desempenho" },
            { "ultra performance", "Ultra desempenho" }, { "full", "Completo" }, { "1 level down", "1 nível abaixo" },
            { "2 levels down", "2 níveis abaixo" }, { "boost", "Ligado + Boost" }, { "low", "Baixo" }, { "medium", "Médio" },
            { "high", "Alto" }, { "ultra", "Ultra" }, { "auto", "Automático" }, { "mini", "Pequeno" }, { "centered", "Centralizado" },
            { "screen edges", "Bordas da tela" }, { "mnk", "Mouse e teclado" }, { "pad", "Controle" }, { "keys", "Teclas" },
            { "strong", "Forte" }, { "weak", "Fraco" }, { "dynamic", "Dinâmico" }, { "ngx", "Larp (NGX)" },
        };

        static string Display(Opt o, string v)
        {
            double n;
            bool number = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n);
            if (o.Key == "frame_rate" || o.Key == "desired_fps") return v + " fps";
            if (o.Key == "stream_budget" || o.Key == "card_budget") return v + " MB";
            if (o.Key == "panel_scale" || o.Key == "panel_opacity") return v.TrimEnd('%') + "%";
            if (o.Key == "haptics_gain") return "+" + v + " dB";
            if (o.Key == "perf_overlay" || o.Key == "panel_shown") return v == "0" ? "Desligado" : v == "1" ? "Médio" : "Pequeno";
            if ((v == "0" || v == "1") && o.Values.Contains("0") && o.Values.Contains("1") && o.Values.Length == 2) return v == "1" ? "Ligado" : "Desligado";
            string word;
            if (!number && Words.TryGetValue(v, out word)) return word;
            return v;
        }

        IniDoc DocOf(Opt o) { return o.Store == "settings" ? settingsDoc : menuDoc; }

        // "" for an option left at its default.
        string ReadOpt(Opt o)
        {
            string v = DocOf(o).Get(o.Key);
            if (v == null || v.Length == 0) return "";
            if (o.Store == "settings" && v.Equals("default", StringComparison.OrdinalIgnoreCase)) return "";
            return v;
        }

        void StoreOpt(Opt o, string v)
        {
            var doc = DocOf(o);
            if (v.Length == 0)
            {
                if (o.Store != "settings") doc.Remove(o.Key);
                else if (doc.Get(o.Key) != null) doc.Set(o.Key, "default", o.Page);
            }
            else doc.Set(o.Key, v, o.Store == "settings" ? o.Page : null);
        }

        void WriteOpts(IEnumerable<KeyValuePair<Opt, string>> changes, string said)
        {
            if (!larp.Valid || updating) { Toast("Instale o port antes de editar as opções.", true); return; }
            if (session.Active) { Toast("Com o jogo aberto, mude pelo F10: o launcher acompanha.", true); RefreshOptions(); return; }
            try
            {
                if (settingsDoc.ChangedOnDisk()) settingsDoc.Reload();
                if (menuDoc.ChangedOnDisk()) menuDoc.Reload();
                foreach (var c in changes) StoreOpt(c.Key, c.Value);
                settingsDoc.Save();
                menuDoc.Save();
                Toast(said);
            }
            catch (Exception ex) { Toast("Não consegui salvar: " + ex.Message, true); Log.Write("opções: " + ex); }
            RefreshOptions();
            RefreshState();
            RefreshEnvPreview();
        }

        ComboBox OptionCombo(Opt o, double width)
        {
            var c = Ui.Combo(width);
            string first = o.Values.FirstOrDefault(v => v.Length > 0) ?? "";
            c.Items.Add(Ui.Item(o.Store == "settings" || o.Values[0].Length == 0 ? "Padrão" : "Padrão (" + Display(o, first) + ")", ""));
            foreach (var v in o.Values.Where(v => v.Length > 0)) c.Items.Add(Ui.Item(Display(o, v), v));
            c.SelectionChanged += (s, e) =>
            {
                if (loadingOptions) return;
                string v = Ui.Tag(c);
                WriteOpts(new[] { new KeyValuePair<Opt, string>(o, v) }, Path.GetFileName(DocOf(o).FilePath) + ": " + o.Key + " = " + (v.Length > 0 ? v : "padrão"));
            };
            optionBoxes.Add(new OptionBox { Opt = o, Box = c });
            return c;
        }

        void RefreshOptions()
        {
            loadingOptions = true;
            try
            {
                foreach (var ob in optionBoxes)
                {
                    string v = ReadOpt(ob.Opt);
                    bool known = v.Length == 0 || ob.Box.Items.Cast<ComboBoxItem>().Any(i => string.Equals(i.Tag as string, v, StringComparison.OrdinalIgnoreCase));
                    if (!known && !larp.Vodka) ob.Box.Items.Add(Ui.Item(v, v));   // a value written by hand
                    Ui.Select(ob.Box, v);
                }
            }
            finally { loadingOptions = false; }
            MarkPreset();
        }

        // Which preset the files hold right now, if any: every line of it as written. Of two that fit, the one that
        // says more. "Padrão do Larp" (no lines) fits only when every option of the page is at its default.
        static string[] PresetHeld(IEnumerable<string[]> presets, Func<string, string, string> read)
        {
            string[] best = null;
            foreach (var sets in presets)
            {
                var lines = sets ?? CuratedKeys.Select(k => k + "=").ToArray();
                bool fits = lines.All(entry =>
                {
                    int eq = entry.IndexOf('='), slash = entry.IndexOf('/');
                    string have = read(entry.Substring(0, slash), entry.Substring(slash + 1, eq - slash - 1));
                    return have != null && string.Equals(have, entry.Substring(eq + 1), StringComparison.OrdinalIgnoreCase);
                });
                if (fits && sets != null && (best == null || sets.Length > best.Length)) best = sets;
                if (fits && sets == null) return null;   // all at default: that is the default preset, whatever else fits
            }
            return best ?? NoPreset;
        }
        static readonly string[] NoPreset = new string[0];

        // A new install starts on "Estável": once, and only where neither the frame rate nor the frame generation was
        // ever chosen (so an install with the player's own settings, or one that came from an older Larp, is left as
        // it is). Waits while a game is open: its settings are F10's then.
        void DefaultPresetOnce()
        {
            if (cfg.Flag("preset_default", false) || !larp.Valid || session.Active) return;
            Opt rate = Schema.Find("settings", "frame_rate"), generation = Schema.Find("settings", "frame_generation");
            if (rate != null && generation != null && ReadOpt(rate).Length == 0 && ReadOpt(generation).Length == 0)
            {
                try
                {
                    foreach (var entry in PresetStable)
                    {
                        int eq = entry.IndexOf('='), slash = entry.IndexOf('/');
                        var o = Schema.Find(entry.Substring(0, slash), entry.Substring(slash + 1, eq - slash - 1));
                        if (o != null) StoreOpt(o, entry.Substring(eq + 1));
                    }
                    settingsDoc.Save();
                    menuDoc.Save();
                    Log.Write("primeira abertura: preset Estável aplicado (30 fps, sem geração de quadros)");
                }
                catch (Exception ex) { Log.Write("preset inicial não aplicado: " + ex.Message); return; }
                RefreshOptions();
            }
            cfg.Set("preset_default", true);
        }

        sealed class PresetCard { public Border Card; public UIElement Mark; public string[] Sets; public bool On; }
        readonly List<PresetCard> presetCards = new List<PresetCard>();

        // The card of the preset in use is outlined and ticked; it stops being so when an option of it is changed
        // (here or by F10 in the game).
        void MarkPreset()
        {
            if (presetCards.Count == 0) return;
            var held = PresetHeld(presetCards.Select(p => p.Sets), (store, key) =>
            {
                var o = Schema.Find(store, key);
                return o == null ? "" : ReadOpt(o);
            });
            foreach (var p in presetCards)
            {
                p.On = ReferenceEquals(p.Sets, held);
                p.Card.BorderBrush = Ui.B(p.On ? "Pink" : "Edge");
                p.Card.BorderThickness = new Thickness(p.On ? 2 : 1);
                p.Card.Padding = new Thickness(p.On ? 14 : 15);   // the thicker edge does not move what is inside
                p.Mark.Visibility = p.On ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        void ReloadOptionsFromDisk()
        {
            settingsDoc.Reload();
            menuDoc.Reload();
            RefreshOptions();
            RefreshState();
        }

        void SetOptionsEnabled(bool on)
        {
            foreach (var p in optionPanels) p.IsEnabled = on;
            foreach (var b in runningBanners) b.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        }

        Border RunningBanner()
        {
            var b = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x24, 0x18)), BorderBrush = Ui.B("Warn"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 11, 16, 11), Margin = new Thickness(0, 0, 0, 14), Visibility = Visibility.Collapsed,
                Child = Ui.H(Ui.Icon(Glyph.Info, 15, "Warn"), Ui.Text(larp.Valid ? "O jogo está aberto. Use o F10 para alterar os gráficos." : "Instale o " + larp.PortName + " em Início para editar as opções.", 13, "Text", false, true).M(10, 0, 0, 0)),
            };
            runningBanners.Add(b);
            return b;
        }

        StackPanel Header(string title, string sub)
        {
            var h = Ui.V(Ui.Title(title, 28), Ui.Text(sub, 13.5, "Sub", false, true).M(0, 4, 0, 0));
            h.Margin = new Thickness(0, 0, 0, 20);
            return h;
        }

        Border Section(string caption, string glyph, out StackPanel rows)
        {
            rows = new StackPanel();
            var body = Ui.V(Ui.H(Ui.Icon(glyph, 15, "Pink"), Ui.Caps(caption).M(9, 1, 0, 0)).M(0, 0, 0, 8), rows);
            var card = Ui.Card(body, 20);
            card.Margin = new Thickness(0, 0, 0, 14);
            return card;
        }

        void AddOption(StackPanel rows, string store, string key, string label, string hint)
        {
            var o = Schema.Find(store, key);
            if (o == null) return;
            if (rows.Children.Count > 0) rows.Children.Add(new Border { Height = 1, Background = Ui.B("Edge"), Opacity = 0.55, Margin = new Thickness(0, 4, 0, 4) });
            rows.Children.Add(Ui.Row(label, hint, OptionCombo(o, 230)));
        }

        // ---------------------------------------------------------------- Graphics

        FrameworkElement BuildGraphics()
        {
            StackPanel col;
            var page = Ui.Page(out col);
            col.Children.Add(Header("Gráficos · " + larp.PortName, "As alterações valem na próxima abertura deste port. O launcher também acompanha os ajustes salvos pelo F10."));
            col.Children.Add(RunningBanner());

            var panel = new StackPanel();
            optionPanels.Add(panel);
            col.Children.Add(panel);

            // presets
#if RTX5090_EDITION
            panel.Children.Add(Ui.Text("Feito para o Babyporo · RTX 5090", 18, "Text", true).M(0, 0, 0, 12));
#endif
            var presets = Ui.Columns("*", "*");
            presets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            presets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            presets.Margin = new Thickness(-6, -6, -6, 8);
            presets.Children.Add(Preset("Estável", "30 fps, sem geração de quadros", Glyph.Shield, PresetStable).At(0, 0));
            // the AMD package has FSR where the NVIDIA one has DLSS, and no use for the top-card preset
            bool amd = larp.Vodka || !larp.Valid ? Gpu.Best.Vendor == "amd" : larp.Amd;
            presets.Children.Add((amd ? Preset("Fluido", "30 fps de base + geração de quadros 2x (FSR)", Glyph.Bolt, PresetSmoothAmd)
                                      : Preset("Fluido", "30 fps de base + geração de quadros 2x (DLSS)", Glyph.Bolt, PresetSmooth)).At(0, 1));
            var top = Preset("RTX 5090  ·  Máximo", "4K com DLAA, 60 fps de base e geração de quadros 4x (até 240 fps), Reflex, texturas e streaming cheios. Para placas de ponta; a resolução e o streaming valem na próxima abertura.", Glyph.Chip, PresetTopCard);
            var back = Preset("Padrão do " + larp.PortName, "Devolve as opções desta página ao padrão", Glyph.Restore, null);
            if (amd)
            {
                presetCards.RemoveAll(p => ReferenceEquals(p.Card, top));   // made, but not shown nor marked on AMD
                Grid.SetColumnSpan(back, 2);
                presets.Children.Add(back.At(1, 0));
            }
            else
            {
#if RTX5090_EDITION
                presets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                presets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                presets.Children.Add(Preset("5090 · 1. Leve", "4K · DLSS Ultra Desempenho · 4x. Menor carga de renderização.", Glyph.Chip, Preset5090Light).At(1, 0));
                presets.Children.Add(Preset("5090 · 2. Equilibrado", "4K · DLSS Equilibrado · 4x. Mais detalhe que o Leve.", Glyph.Chip, Preset5090Balanced).At(1, 1));
                presets.Children.Add(Preset("5090 · 3. Qualidade", "4K · DLSS Qualidade · 4x. Imagem interna maior.", Glyph.Chip, Preset5090Quality).At(2, 0));
                presets.Children.Add(top.At(2, 1));
                Grid.SetColumnSpan(back, 2);
                presets.Children.Add(back.At(3, 0));
#else
                presets.Children.Add(top.At(1, 0));
                presets.Children.Add(back.At(1, 1));
                presets.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var target60 = Preset("RTX 5070 Ti · 1080p / 60", "Alvo de 30 fps de base + DLSS 2x para monitor de 60 Hz. DLSS Qualidade, Reflex e texturas completas.", Glyph.Chip, Preset5070Ti);
                Grid.SetColumnSpan(target60, 2);
                presets.Children.Add(target60.At(2, 0));
#endif
            }
            panel.Children.Add(presets);

            StackPanel rows;
            panel.Children.Add(Section("Imagem", Glyph.Tune, out rows));
            AddOption(rows, "settings", "resolution", "Resolução", "Tamanho em que o jogo renderiza a saída. Vale no próximo início.");
            AddOption(rows, larp.Vodka ? "settings" : "menu", "display_mode", "Modo de tela", "Alt+Enter troca dentro do jogo.");
            if (larp.Vodka) AddOption(rows, "settings", "hdr", "HDR10", "Requer HDR ativo no Windows.");
            AddOption(rows, "settings", "frame_rate", "Limite de quadros", "Quadros por segundo que o jogo busca. O padrão do jogo é 30.");
            AddOption(rows, "settings", "upscaler", "Upscaler", "Quem amplia a imagem. Desligado usa o do próprio jogo (2/3 da saída).");
            AddOption(rows, "settings", "upscaler_mode", "Qualidade do upscaler", "Tamanho interno da imagem: de Nativo (1,0) a Ultra desempenho (0,33).");
            AddOption(rows, "settings", "upscaler_sharpening", "Nitidez", "Nitidez aplicada depois do upscaler.");
            AddOption(rows, "settings", "exposure", "Exposição (EV)", "Clareia ou escurece a imagem final.");

            panel.Children.Add(Section("Fluidez", Glyph.Bolt, out rows));
            AddOption(rows, "settings", "frame_generation", "Geração de quadros", larp.Vodka ? "Até 4x com DLSS. FSR e XeSS em placas NVIDIA ou AMD: até 2x." : "Quadros gerados entre os do jogo. Precisa de DLSS, FSR ou DittoSR como upscaler.");
            AddOption(rows, "settings", "frame_generator", "Gerador", "Quem gera os quadros extras.");
            AddOption(rows, "settings", "reflex", "NVIDIA Reflex", "Reduz o atraso entre o controle e a tela. Placas NVIDIA.");

            panel.Children.Add(Section("Memória", Glyph.Chip, out rows));
            AddOption(rows, "menu", "console", "Console emulado", "Series S reserva menos memória e pede menos textura. Vale no próximo início.");
            AddOption(rows, "menu", "stream_budget", "Orçamento de streaming", "Memória que o jogo usa para texturas e geometria. O padrão é 6236 MB no Series X.");
            AddOption(rows, "menu", "card_budget", "Orçamento da placa", "Limite de VRAM para dividir a placa com outros programas.");
            AddOption(rows, "settings", "texture_detail", "Detalhe das texturas", "Níveis abaixo economizam VRAM em placas que enchem (linha VRAM do painel F9).");

            panel.Children.Add(Section("Câmera e painel", Glyph.Pad, out rows));
            AddOption(rows, "settings", "motion_blur", "Desfoque de movimento", "O desfoque do próprio jogo.");
            AddOption(rows, "settings", "first_person", "Primeira pessoa", "Visão pelos olhos do personagem. F7 troca dentro do jogo.");
            AddOption(rows, "menu", "perf_overlay", "Painel de desempenho ao abrir", "O painel do F9 já visível desde o início.");
            AddOption(rows, "menu", "prompts", "Ícones dos botões", "Estilo dos botões mostrados no jogo.");
            return page;
        }

        static readonly string[] CuratedKeys =
        {
            "settings/resolution", "menu/display_mode", "settings/display_mode", "settings/hdr", "settings/frame_rate", "settings/upscaler", "settings/upscaler_mode", "settings/upscaler_sharpening",
            "settings/exposure", "settings/frame_generation", "settings/frame_generator", "settings/reflex", "menu/stream_budget", "menu/card_budget",
            "settings/texture_detail", "settings/motion_blur", "settings/first_person", "menu/perf_overlay", "menu/prompts",
        };

        // `sets` null: every option of the Graphics page back to default (the console is left as it is).
        // The presets: "store/key=value" (an empty value takes the line out of Larp's file, back to its default).
        // Each one says the frame rate, the upscaler's render size and the frame generation, so going from one to
        // another leaves nothing of the first behind (the resolution is the player's own, except in the top-card one).
        static readonly string[] PresetStable = { "settings/frame_rate=30", "settings/frame_generation=off", "settings/upscaler_mode=" };
        static readonly string[] PresetSmooth = { "settings/frame_rate=30", "settings/upscaler=dlss", "settings/upscaler_mode=", "settings/frame_generation=2x", "settings/frame_generator=dlss" };
        static readonly string[] PresetSmoothAmd = { "settings/frame_rate=30", "settings/upscaler=fsr", "settings/upscaler_mode=", "settings/frame_generation=2x", "settings/frame_generator=fsr" };
        // For a card with room to spare (an RTX 5090 sits under half its load at 30 fps): the card's time goes into a
        // 4K picture rendered at full size (DLSS as anti-aliasing only), a 60 fps base, and three generated frames to
        // each of the game's. The base of 60 is the processor's to hold; the rest is the card's.
        static readonly string[] PresetTopCard = Preset5090("native");
#if !RTX5090_EDITION
        static readonly string[] Preset5070Ti = {
            "settings/resolution=1920x1080", "settings/frame_rate=30", "settings/upscaler=dlss", "settings/upscaler_mode=quality",
            "settings/frame_generation=2x", "settings/frame_generator=dlss", "settings/reflex=on", "settings/texture_detail=full"
        };
#endif
#if RTX5090_EDITION
        static readonly string[] Preset5090Light = Preset5090("ultra performance");
        static readonly string[] Preset5090Balanced = Preset5090("balanced");
        static readonly string[] Preset5090Quality = Preset5090("quality");
#endif
        static string[] Preset5090(string scale)
        {
            return new[] {
            "settings/resolution=3840x2160", "settings/frame_rate=60", "settings/upscaler=dlss", "settings/upscaler_mode=" + scale,
            "settings/frame_generation=4x", "settings/frame_generator=dlss", "settings/reflex=boost", "settings/texture_detail=full",
            "menu/stream_budget=", "menu/card_budget=",
            };
        }

        Border Preset(string name, string what, string glyph, string[] sets)
        {
            var body = Ui.Columns("auto", "*", "auto");
            var icon = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Background = Ui.B("Field"), Child = Ui.Icon(glyph, 17, "Orange") };
            ((TextBlock)icon.Child).HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(icon.At(0, 0));
            body.Children.Add(Ui.V(Ui.Text(name, 14.5, "Text", true), Ui.Text(what, 12, "Sub", false, true).M(0, 2, 0, 0)).M(13, 0, 0, 0).At(0, 1));
            // shown on the preset in use (MarkPreset)
            var mark = new Border
            {
                Background = Ui.B("Accent"), CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 3, 10, 3), Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
                Child = Ui.H(Ui.Icon(Glyph.Check, 11, "Text"), Ui.Text("Em uso", 11.5, "Text", true).M(6, 0, 0, 0)),
            };
            body.Children.Add(mark.At(0, 2));
            var card = Ui.Card(body, 15);
            card.Margin = new Thickness(6);
            card.Cursor = System.Windows.Input.Cursors.Hand;
            var entry0 = new PresetCard { Card = card, Mark = mark, Sets = sets };
            presetCards.Add(entry0);
            card.MouseEnter += (s, e) => card.BorderBrush = Ui.B("Pink");
            card.MouseLeave += (s, e) => card.BorderBrush = Ui.B(entry0.On ? "Pink" : "Edge");
            card.MouseLeftButtonUp += (s, e) =>
            {
                var changes = new List<KeyValuePair<Opt, string>>();
                foreach (var entry in sets ?? CuratedKeys.Select(k => k + "=").ToArray())
                {
                    int eq = entry.IndexOf('='), slash = entry.IndexOf('/');
                    var o = Schema.Find(entry.Substring(0, slash), entry.Substring(slash + 1, eq - slash - 1));
                    if (o != null) changes.Add(new KeyValuePair<Opt, string>(o, entry.Substring(eq + 1)));
                }
                WriteOpts(changes, "Preset " + name + " aplicado.");
            };
            return card;
        }

        // ---------------------------------------------------------------- Advanced

        FrameworkElement BuildAdvanced()
        {
            StackPanel col;
            var page = Ui.Page(out col);
            col.Children.Add(Header("Avançado · " + larp.PortName, larp.Vodka ? "Configure a inicialização do VODKA. Gerencie seus plugins na aba Mods." : "Como o launcher inicia o larp.exe e as opções que o LarpCity guarda nos arquivos dele."));

            var tabStart = new RadioButton { Style = Ui.Sty("Tab"), Content = "Inicialização", GroupName = "adv", IsChecked = true };
            var tabAll = new RadioButton { Style = Ui.Sty("Tab"), Content = "Opções do " + larp.PortName, GroupName = "adv" };
            col.Children.Add(Ui.H(tabStart, tabAll).M(0, 0, 0, 16));
            var start = new StackPanel();
            var all = new StackPanel { Visibility = Visibility.Collapsed };
            col.Children.Add(start);
            col.Children.Add(all);
            tabStart.Checked += (s, e) => { start.Visibility = Visibility.Visible; all.Visibility = Visibility.Collapsed; };
            tabAll.Checked += (s, e) => { start.Visibility = Visibility.Collapsed; all.Visibility = Visibility.Visible; };

            // --- how larp.exe is started
            StackPanel rows;
            start.Children.Add(Section("Abertura", Glyph.Play, out rows));
            swIntro = Ui.Switch(false, on => { cfg.Set("intro", on); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Vídeo de introdução", "Desligado, o jogo vai direto ao menu (-skipToIIS).", swIntro));
            rows.Children.Add(Ui.Line());
            cbThreads = Ui.Combo(230);
            foreach (var t in new[] { "auto|Automático (recomendado)", "low|Baixo (1/4 dos núcleos)", "medium|Médio (metade)", "high|Alto (3/4)", "max|Máximo", "4|4 threads", "6|6 threads", "8|8 threads", "12|12 threads", "16|16 threads" })
                cbThreads.Items.Add(Ui.Item(t.Split('|')[1], t.Split('|')[0]));
            cbThreads.SelectionChanged += (s, e) => { if (!loadingOptions) { cfg.Set("threads", Ui.Tag(cbThreads)); RefreshEnvPreview(); } };
            rows.Children.Add(Ui.Row("Threads de compilação", "Quantas threads compilam shaders e pipelines (LARP_PRELOAD_THREADS). Automático segue os núcleos e a memória do PC.", cbThreads));
            if (!larp.Vodka) rows.Children.Add(Ui.Line());
            cbWave = Ui.Combo(230);
            foreach (var t in new[] { "auto|Automático (recomendado)", "32|32", "64|64" }) cbWave.Items.Add(Ui.Item(t.Split('|')[1], t.Split('|')[0]));
            cbWave.SelectionChanged += (s, e) => { if (!loadingOptions) { cfg.Set("wave", Ui.Tag(cbWave)); RefreshEnvPreview(); } };
            if (!larp.Vodka) rows.Children.Add(Ui.Row("Largura de onda dos shaders", "LARP_HOST_MAX_WAVE. Mudar refaz o cache de shaders inteiro na próxima abertura.", cbWave));

            start.Children.Add(Section("Tela e diagnóstico", Glyph.Shield, out rows));
            swHdr = Ui.Switch(false, on => { cfg.Set("hdr", on); RefreshEnvPreview(); });
            if (!larp.Vodka)
            {
                var osd = Ui.Switch(cfg.Flag("afterburner_osd", false), on => cfg.Set("afterburner_osd", on));
                rows.Children.Add(Ui.Row("MSI Afterburner no jogo", "Abre o RTSS e o Afterburner antes do jogo para mostrar os sensores marcados no OSD. Desligar não fecha programas já abertos.", osd));
                rows.Children.Add(Ui.Line());
                rows.Children.Add(Ui.Row("HDR10", "Saída HDR quando o HDR do Windows está ligado (LARP_HDR=1).", swHdr));
                rows.Children.Add(Ui.Line());
            }
            swDred = Ui.Switch(false, on => { cfg.Set("dred", on); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Diagnóstico de queda da GPU", "LARP_D3D12_DRED=1: numa queda 0x887A0005, o log passa a dizer em que comando a placa parou. Custa um pouco de CPU; use só para investigar.", swDred));
            swUpdates = Ui.Switch(true, on => cfg.Set("check_updates", on));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("Procurar atualizações do " + larp.PortName,
                larp.Vodka ? "Ao abrir, ao entrar neste perfil e a cada hora. Você escolhe quando instalar." :
                "Consulta as versões oficiais no GitHub ao abrir o launcher ou entrar neste perfil.", swUpdates));

            start.Children.Add(Section("Comunidade", Glyph.Heart, out rows));
            swOnline = Ui.Switch(true, on =>
            {
                cfg.Set("online_counter", on);
                if (on) online.Start(); else online.Stop();
                RefreshOnline();
            });
            rows.Children.Add(Ui.Row("Aparecer no contador de online",
                "Com o launcher aberto, ele mantém uma conexão com o contador e só manda \"ping\" a cada 45 segundos: nada que identifique você ou o PC, e o contador não guarda nada. Desligado, o launcher não fala com o contador e o número some da barra lateral.", swOnline));
            rows.Children.Add(Ui.Line());
            var join = Ui.DiscordButton("Entrar", (s, e) => OpenDiscord());
            join.Padding = new Thickness(16, 0, 18, 0);
            rows.Children.Add(Ui.Row("Discord do Duck Launcher", "Novidades, ajuda e a comunidade: " + OnlineCounter.Discord.Replace("https://", "") + ".", join));

            var devSection = Section("Desenvolvedor", Glyph.Mods, out rows);
            if (!larp.Vodka) start.Children.Add(devSection);
            swDev = Ui.Switch(false, on => { cfg.Set("dev_mode", on); RefreshDevMode(); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Modo desenvolvedor", "Mostra as ferramentas avançadas do LarpCity na aba Mods, incluindo o loader de arquivos do openrage e o servidor de desenvolvimento do trainer.", swDev));

            var extraSection = Section("Variáveis de ambiente extras", Glyph.Advanced, out rows);
            if (!larp.Vodka) start.Children.Add(extraSection);
            rows.Children.Add(Ui.Text("Uma por linha, no formato NOME=valor. Valem para toda abertura feita pelo launcher e têm prioridade sobre os arquivos do Larp.", 12.5, "Sub", false, true));
            envBox = new TextBox
            {
                AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, Height = 110, FontFamily = Ui.Font("Mono"), FontSize = 12.5,
                VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 8, 10, 8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            rows.Children.Add(envBox.M(0, 10, 0, 0));
            rows.Children.Add(Ui.H(
                Ui.Btn("Salvar variáveis", Glyph.Check, "Btn", (s, e) => { cfg.ExtraEnv = envBox.Text; RefreshEnvPreview(); Toast("Variáveis salvas. Valem na próxima abertura."); }),
                Ui.Btn("Lista de variáveis do Larp", Glyph.Open, "BtnGhost", (s, e) => Files.Open("https://github.com/larpcity/larp/blob/main/docs/environment-variables.md")).M(8, 0, 0, 0)).M(0, 10, 0, 0));

            start.Children.Add(Section("O que o launcher executa", Glyph.Log, out rows));
            envPreview = new TextBlock { FontFamily = Ui.Font("Mono"), FontSize = 12, Foreground = Ui.B("Sub"), TextWrapping = TextWrapping.Wrap };
            rows.Children.Add(envPreview);

            // --- every option of Larp's files
            all.Children.Add(RunningBanner());
            var search = new TextBox { Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
            var hint = Ui.Text("Buscar opção (ex.: shadow, hud, haptics)...", 13, "Dim");
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(13, 0, 0, 0);
            var searchGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
            searchGrid.Children.Add(search);
            searchGrid.Children.Add(hint);
            all.Children.Add(searchGrid.M(0, 0, 0, 14));
            var list = new StackPanel();
            optionPanels.Add(list);
            all.Children.Add(list);

            var groups = new[]
            {
                new { Name = "Imagem e camada  ·  settings.ini [picture]", Glyph = Glyph.Tune, Opts = Schema.All.Where(o => o.Store == "settings" && o.Page == "picture") },
                new { Name = "Inicialização, controle e painel  ·  " + Path.GetFileName(larp.MenuIni), Glyph = Glyph.Pad, Opts = Schema.All.Where(o => o.Store == "menu" && o.Key != "graphics_preset" && o.Key != "panel_shown") },
                new { Name = "Opções do jogo sem efeito confirmado  ·  settings.ini [untested]", Glyph = Glyph.Warning, Opts = Schema.All.Where(o => o.Store == "settings" && o.Page == "untested") },
            };
            var sections = new List<Border>();
            foreach (var g in groups)
            {
                if (!g.Opts.Any()) continue;
                var card = Section(g.Name, g.Glyph, out rows);
                sections.Add(card);
                list.Children.Add(card);
                foreach (var o in g.Opts)
                {
                    string label = o.Store == "settings" || larp.Vodka ? o.Label : char.ToUpper(o.Key[0]) + o.Key.Substring(1).Replace('_', ' ');
                    var parts = new List<string>();
                    if (o.About.Length > 0) parts.Add(o.About);
                    parts.Add(o.When == "now" ? "Efeito imediato no jogo." : o.When == "reset" ? "O jogo refaz os recursos de imagem ao mudar." : "Vale no próximo início.");
                    if (o.Env.Length > 0) parts.Add((o.Env.StartsWith("--") ? "Opção " : "Variável ") + o.Env + " tem prioridade.");
                    var row = Ui.Row(label + "   ·   " + o.Key, string.Join(" ", parts), OptionCombo(o, 220));
                    row.Tag = (label + " " + o.Key + " " + o.About + " " + o.Env).ToLowerInvariant();
                    row.Margin = new Thickness(0, 8, 0, 8);
                    rows.Children.Add(row);
                    allRows.Add(row);
                }
            }
            search.TextChanged += (s, e) =>
            {
                string q = search.Text.Trim().ToLowerInvariant();
                hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (var row in allRows) row.Visibility = q.Length == 0 || ((string)row.Tag).Contains(q) ? Visibility.Visible : Visibility.Collapsed;
                foreach (var card in sections)
                {
                    var inner = (StackPanel)((StackPanel)card.Child).Children[1];
                    card.Visibility = inner.Children.Cast<FrameworkElement>().Any(r => r.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            return page;
        }

        void RefreshLaunchOptions()
        {
            loadingOptions = true;
            try
            {
                swIntro.IsChecked = cfg.Flag("intro", false);
                swDred.IsChecked = cfg.Flag("dred", false);
                swHdr.IsChecked = cfg.Flag("hdr", false);
                swUpdates.IsChecked = cfg.Flag("check_updates", true);
                swOnline.IsChecked = cfg.Flag("online_counter", true);
                swDev.IsChecked = cfg.Flag("dev_mode", false);
                Ui.Select(cbThreads, cfg.Get("threads", "auto"));
                Ui.Select(cbWave, cfg.Get("wave", "auto"));
                envBox.Text = cfg.ExtraEnv.Replace("\r\n", "\n").Replace("\n", "\r\n");
            }
            finally { loadingOptions = false; }
        }

        void RefreshEnvPreview()
        {
            if (envPreview == null) return;
            if (!larp.Valid) { envPreview.Text = larp.PortName + " não encontrado."; return; }
            var sb = new StringBuilder();
            sb.Append(larp.ExeName).Append(' ').Append(GameSession.BuildArguments(cfg, larp)).Append("\n\n");
            foreach (var kv in GameSession.BuildEnv(cfg, larp)) sb.Append(kv.Key).Append(" = ").Append(kv.Value).Append('\n');
            sb.Append("\nArquivos de configuração:\n").Append(larp.SettingsIni).Append('\n').Append(larp.MenuIni);
            envPreview.Text = sb.ToString();
        }
    }
}
