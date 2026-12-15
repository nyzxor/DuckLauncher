// Duck Launcher 2.0: the Saves, Duck Trainer and Log pages.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DuckLauncher2
{
    sealed partial class MainWindow
    {
        // ---------------------------------------------------------------- Saves

        TextBlock saveNow, saveNowNote, backupsCaption;
        StackPanel backupList;
        CheckBox swAutoBackup;
        ComboBox cbKeep;

        FrameworkElement BuildSaves()
        {
            StackPanel col;
            var page = Ui.Page(out col);
            col.Children.Add(Header("Saves · " + larp.PortName, "Cada port tem seus próprios saves e backups. Importar cria uma cópia nesta lista. Só Restaurar troca o progresso em uso."));

            // the save in use
            saveNow = Ui.Title("", 20);
            saveNowNote = Ui.Text("", 12.5, "Sub", false, true);
            var icon = new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(15), Background = Ui.B("Accent"), Child = Ui.Icon(Glyph.Save, 22, "Text") };
            ((TextBlock)icon.Child).HorizontalAlignment = HorizontalAlignment.Center;
            var top = Ui.Columns("auto", "*", "auto");
            top.Children.Add(icon.At(0, 0));
            top.Children.Add(Ui.V(Ui.Caps("Save em uso"), saveNow.M(0, 3, 0, 0), saveNowNote.M(0, 3, 0, 0)).M(16, 0, 16, 0).At(0, 1));
            var backup = Ui.Btn("Fazer backup agora", Glyph.Add, "BtnPrimary", async (s, e) =>
            {
                string name = await Ask("Novo backup do save", "Dê um nome para reconhecer esta cópia depois (opcional).", "Criar backup", false, "");
                if (name != null) BackupNow(name.Length > 0 ? name : "Manual");
            });
            backup.Height = 44;
            backup.Padding = new Thickness(20, 0, 20, 0);
            top.Children.Add(Ui.H(backup,
                Ui.Btn("Importar...", Glyph.Import, "Btn", (s, e) => ImportSave(null)).M(10, 0, 0, 0).Tip("Importar de uma pasta com saves ou de outra instalação."),
                Ui.Btn(null, Glyph.Open, "Btn", (s, e) => { if (Directory.Exists(larp.TitleData)) Files.Open(larp.TitleData); }).M(10, 0, 0, 0).Tip("Abrir a pasta do save")).At(0, 2));
            var card = Ui.Card(top, 20);
            card.Margin = new Thickness(0, 0, 0, 14);
            col.Children.Add(card);

            StackPanel rows;
            var source = new LarpInstall(larp.Vodka ? cfg.LarpFolder : cfg.VodkaFolder, !larp.Vodka);
            if (source.Valid && larp.Valid)
            {
                col.Children.Add(Section("Transferência entre ports", Glyph.Import, out rows));
                rows.Children.Add(Ui.Row("Trazer progresso do " + source.PortName,
                    "Copia o save para os backups do " + larp.PortName + ". O original continua no " + source.PortName + ".",
                    Ui.Btn("Importar do " + source.PortName, Glyph.Import, "Btn", (s, e) => ImportSave(source.Folder))));
            }

            // automatic backups
            col.Children.Add(Section("Backup automático", Glyph.Clock, out rows));
            swAutoBackup = Ui.Switch(true, on => cfg.Set("auto_backup", on));
            rows.Children.Add(Ui.Row("Guardar o save ao fechar o jogo", "Só quando a sessão gravou um save novo. Precisa do launcher aberto até o jogo fechar.", swAutoBackup));
            rows.Children.Add(Ui.Line());
            cbKeep = Ui.Combo(230);
            foreach (var n in new[] { 1, 3, 5, 10, 20 }) cbKeep.Items.Add(Ui.Item(n == 1 ? "Só o mais recente" : "Os " + n + " mais recentes", n.ToString()));
            cbKeep.SelectionChanged += (s, e) => { if (!loadingOptions) cfg.Set("auto_keep", Ui.Tag(cbKeep)); };
            rows.Children.Add(Ui.Row("Quantos automáticos manter", "Cada backup automático novo substitui o anterior. Backups manuais e importados nunca são apagados pelo launcher.", cbKeep));

            // the list
            backupsCaption = Ui.Caps("Backups");
            var open = Ui.Btn("Abrir a pasta dos backups", Glyph.Folder, "BtnGhost", (s, e) => { Directory.CreateDirectory(cfg.BackupDir); Files.Open(cfg.BackupDir); });
            var head = Ui.Columns("*", "auto");
            head.Children.Add(backupsCaption.M(4, 0, 0, 0).At(0, 0));
            backupsCaption.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(open.At(0, 1));
            col.Children.Add(head.M(0, 8, 0, 8));
            backupList = new StackPanel();
            col.Children.Add(backupList);
            return page;
        }

        void RefreshSaves()
        {
            if (saveNow == null) return;
            loadingOptions = true;
            swAutoBackup.IsChecked = cfg.Flag("auto_backup", true);
            Ui.Select(cbKeep, cfg.Int("auto_keep", 1).ToString());
            loadingOptions = false;

            var save = SaveManager.Current(larp);
            if (save.Files == 0)
            {
                saveNow.Text = "Nenhum save nesta pasta";
                saveNowNote.Text = larp.Valid ? larp.TitleData : larp.PortName + " não encontrado.";
            }
            else
            {
                saveNow.Text = "Salvo " + Files.Ago(save.Newest) + "  ·  " + save.Newest.ToString("dd/MM/yyyy HH:mm");
                saveNowNote.Text = save.Files + " arquivos  ·  " + Files.Size(save.Bytes) + "  ·  " + larp.Name + "\n" + larp.TitleData;
            }

            var backups = SaveManager.List(cfg.BackupDir);
            backupsCaption.Text = ("Backups  ·  " + backups.Count).ToUpperInvariant();
            backupList.Children.Clear();
            if (backups.Count == 0)
            {
                var empty = Ui.Card(Ui.Text("Nenhum backup ainda. Use \"Fazer backup agora\" ou deixe o automático ligado.", 13, "Sub", false, true), 22);
                backupList.Children.Add(empty);
                return;
            }
            foreach (var b in backups) backupList.Children.Add(BackupRow(b, save));
        }

        Border BackupRow(SaveBackup b, SaveInfo current)
        {
            string glyph = b.Kind == "auto" ? Glyph.Clock : b.Kind == "import" ? Glyph.Import : b.Kind == "safety" ? Glyph.Shield : Glyph.Save;
            string kind = b.Kind == "auto" ? "Automático" : b.Kind == "import" ? "Importado" : b.Kind == "safety" ? "Segurança" : "Manual";
            var icon = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Background = Ui.B("Field"), Child = Ui.Icon(glyph, 16, b.Kind == "auto" ? "Sub" : "Orange") };
            ((TextBlock)icon.Child).HorizontalAlignment = HorizontalAlignment.Center;

            var tag = new Border
            {
                Background = Ui.B("Field"), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center, Child = Ui.Text(kind, 11, "Sub", true),
            };
            var title = Ui.H(Ui.Text(b.Name, 14.5, "Text", true), tag);
            bool same = b.Newest != DateTime.MinValue && current.Files > 0 && Math.Abs((b.Newest - current.Newest).TotalSeconds) < 2;
            if (same)
                title.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x16, 0x33, 0x26)), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center, Child = Ui.Text("igual ao save em uso", 11, "Good", true),
                });
            string line = b.Created.ToString("dd/MM/yyyy HH:mm") + "  ·  " + b.Files + " arquivos  ·  " + Files.Size(b.Bytes)
                + (b.Newest != DateTime.MinValue ? "  ·  jogo salvo em " + b.Newest.ToString("dd/MM HH:mm") : "") + (b.Larp.Length > 0 ? "  ·  " + b.Larp : "");

            var g = Ui.Columns("auto", "*", "auto");
            g.Children.Add(icon.At(0, 0));
            g.Children.Add(Ui.V(title, Ui.Text(line, 12, "Sub").M(0, 3, 0, 0)).M(14, 0, 14, 0).At(0, 1));
            var restore = Ui.Btn("Restaurar", Glyph.Restore, "Btn", (s, e) => RestoreSave(b));
            var show = Ui.Btn(null, Glyph.Folder, "BtnGhost", (s, e) =>
            {
                try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + b.File + "\""); } catch { }
            }).Tip("Mostrar o arquivo");
            var delete = Ui.Btn(null, Glyph.Delete, "BtnGhost", async (s, e) =>
            {
                if (!await Confirm("Excluir este backup?", "\"" + b.Name + "\" de " + b.Created.ToString("dd/MM/yyyy HH:mm") + " vai para a Lixeira.", "Excluir", true)) return;
                try { SaveManager.Delete(b); Toast("Backup enviado para a Lixeira."); }
                catch (Exception ex) { Toast("Não excluí: " + ex.Message, true); }
                RefreshSaves();
                RefreshHomeCards();
            }).Tip("Excluir (vai para a Lixeira)");
            g.Children.Add(Ui.H(restore, show.M(6, 0, 0, 0), delete).At(0, 2));
            var card = Ui.Card(g, 14);
            card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }

        async void RestoreSave(SaveBackup b)
        {
            if (Busy || session.Active || LarpInstall.AnyRunning()) { Toast("Feche o jogo e aguarde as operações antes de restaurar.", true); return; }
            if (!larp.Valid) { Toast(larp.PortName + " não encontrado.", true); return; }
            var install = larp;
            string dir = cfg.BackupDir;
            if (!string.Equals(Path.GetDirectoryName(b.File), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            bool has = SaveManager.Current(larp).Files > 0;
            if (!await Confirm("Restaurar \"" + b.Name + "\"?",
                "O " + install.PortName + " vai usar esta cópia (" + b.Created.ToString("dd/MM/yyyy HH:mm") + ")."
                + (has ? " Antes, o save atual é guardado como um backup de segurança, então dá para voltar." : ""), "Restaurar")) return;
            if (install != larp || Busy || session.Active || LarpInstall.AnyRunning() || !install.Valid) return;
            saveBusy = true;
            try
            {
                await Task.Run(() =>
                {
                    if (SaveManager.Current(install).Files > 0) SaveManager.Create(install, dir, "Antes de restaurar", "safety");
                    SaveManager.Restore(install, b);
                });
                Log.Write("save restaurado de " + Path.GetFileName(b.File));
                Toast("Save restaurado. O jogo abre a partir dele.");
            }
            catch (Exception ex)
            {
                Log.Write("restauração falhou: " + ex);
                Toast("Não restaurei: " + ex.Message, true);
            }
            finally { saveBusy = false; }
            RefreshSaves();
            RefreshHomeCards();
        }

        async void ImportSave(string picked)
        {
            if (Busy || session.Active || LarpInstall.AnyRunning()) { Toast("Feche o jogo e aguarde as operações antes de importar.", true); return; }
            if (!larp.Valid) { Toast("Instale o " + larp.PortName + " antes de importar.", true); return; }
            if (picked == null) picked = PickFolder("Escolha uma instalação, a pasta data ou uma pasta que contenha saves.", Paths.Ports);
            if (picked == null) return;
            string data = SaveManager.FindTitleData(picked);
            if (data == null) { Toast("Não achei uma pasta saves aí (procurei em data\\" + Paths.TitleId + " também).", true); return; }
            var info = SaveManager.Info(data);
            if (info.Newest == DateTime.MinValue) { Toast("Essa pasta não tem arquivos de save.", true); return; }
            var from = new LarpInstall(picked, File.Exists(Path.Combine(picked, "vodka.exe")));
            string origin = from.Valid ? from.Name : Path.GetFileName(picked.TrimEnd('\\'));
            string dir = cfg.BackupDir;
            saveBusy = true;
            try
            {
                var b = await Task.Run(() => SaveManager.CreateFrom(data, dir, "De " + origin, "import", origin));
                Log.Write("save importado de " + data);
                RefreshSaves();
                Toast("Cópia criada: " + b.Name + ". Clique em Restaurar para usar esse progresso no " + larp.PortName + ".");
            }
            catch (Exception ex) { Toast("Não importei: " + ex.Message, true); }
            finally { saveBusy = false; }
        }

        // ---------------------------------------------------------------- Duck Trainer

        CheckBox swTrainer, swVehicleSpawn;
        TextBlock trainerState, trainerFiles;
        Ellipse2 trainerDot;
        IniDoc trainerDoc;
        readonly List<Action> trainerLoaders = new List<Action>();

        // (a named dot, so the page can recolour it)
        sealed class Ellipse2 { public System.Windows.Shapes.Ellipse Shape; }

        FrameworkElement BuildTrainer()
        {
            StackPanel col;
            var page = Ui.Page(out col);
            col.Children.Add(Header("Duck Trainer · " + larp.PortName,
                "O launcher carrega o Duck Trainer quando o jogo chega ao menu. Pressione F4 para abrir."));

            trainerDot = new Ellipse2 { Shape = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = Ui.B("Good"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 10, 0) } };
            trainerState = Ui.Title("", 19);
            trainerFiles = Ui.Text("", 12.5, "Sub", false, true);
            swTrainer = Ui.Switch(true, on => { cfg.Set("trainer", on); RefreshEverything(); });
            var top = Ui.Columns("*", "auto");
            top.Children.Add(Ui.V(Ui.H(trainerDot.Shape, trainerState), trainerFiles.M(0, 6, 0, 0)).At(0, 0));
            top.Children.Add(Ui.H(Ui.Text("Carregar ao abrir o jogo", 13, "Sub").M(0, 0, 12, 0), swTrainer).At(0, 1));
            var body = Ui.V(top, Ui.H(
                Ui.Btn("Reinstalar arquivos", Glyph.Refresh, "Btn", (s, e) =>
                {
                    if (session.Active) { Toast("Feche o jogo antes de trocar os arquivos do trainer.", true); return; }
                    try
                    {
                        int n = TrainerFiles.Sync(larp, true);
                        TrainerFiles.CheckProfile(larp);
                        Toast(n > 0 ? n + " arquivo(s) do trainer reinstalados." : "Não achei os arquivos de origem (profile\\shvi).", n == 0);
                    }
                    catch (Exception ex) { Toast("Não reinstalei: " + ex.Message, true); }
                    RefreshTrainer();
                }),
                Ui.Btn("Abrir o log do trainer", Glyph.Open, "Btn", (s, e) => { if (File.Exists(larp.TrainerLog)) Files.Open(larp.TrainerLog); else Toast("O trainer ainda não escreveu um log.", true); }).M(8, 0, 0, 0),
                Ui.Btn("Pasta", Glyph.Folder, "BtnGhost", (s, e) => { if (Directory.Exists(larp.TrainerDir)) Files.Open(larp.TrainerDir); else Toast("Os arquivos serão instalados na primeira abertura do jogo."); }).M(4, 0, 0, 0)).M(0, 16, 0, 0));
            var card = Ui.Card(body, 20);
            card.Margin = new Thickness(0, 0, 0, 14);
            col.Children.Add(card);

            StackPanel rows;
            // what the trainer only reads when the game starts: sent by the launcher in the game's environment
            col.Children.Add(Section("Ao abrir o jogo", Glyph.Play, out rows));
            swVehicleSpawn = Ui.Switch(true, on => { cfg.Set("vehicle_spawn", on); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Liberar o gerador de veículos",
                "Sem isto, \"Gerar veículo\" e a prévia aparecem como BLOQUEADO no menu do trainer. Vale a partir da próxima abertura do jogo (SHVI_EXPERIMENTAL_VEHICLE=1).", swVehicleSpawn));

            // the trainer's own settings file (the one its Settings page in game writes)
            col.Children.Add(Section("Opções do trainer  ·  duck_trainer.cfg", Glyph.Tune, out rows));
            TrainerChoice(rows, "language", "Idioma do menu", "", new[] { "0|English", "1|Português (BR)", "2|Español" }, "1");
            rows.Children.Add(Ui.Line());
            TrainerChoice(rows, "menu_left", "Lado do menu", "", new[] { "0|Direita", "1|Esquerda" }, "0");
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "gamepad", "Abrir pelo controle", "Segurar LB + RB abre o menu.", true);
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "sound", "Sons do menu", "", true);
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "status_line", "Linha de posição e velocidade", "As coordenadas no canto da tela.", true);
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "experimental", "Permitir funções experimentais", "As marcadas com EXP no menu: usam funções do jogo ainda não confirmadas.", true);
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "discord", "Presença no Discord", "Mostra personagem, veículo e fps no seu perfil.", true);
            rows.Children.Add(Ui.Line());
            TrainerToggle(rows, "discord_money", "Mostrar o dinheiro no Discord", "", true);

            col.Children.Add(Section("Como usar", Glyph.Info, out rows));
            rows.Children.Add(Ui.Text("F4 abre e fecha o menu; no controle, segure LB + RB.\nSetas ou D-pad movem, Enter ou A escolhe, Backspace ou B volta.\nJogador → Progresso da história: perfil profissional de Jason e Lucia e o coração do relacionamento.\nJogador → Dinheiro: soma à carteira (o bolso leva até $20.000).", 13, "Sub", false, true));
            return page;
        }

        void TrainerSave(string key, string value)
        {
            if (session.Active) { Toast("Com o jogo aberto, mude pelo menu do trainer (F4 → Ajustes).", true); RefreshTrainer(); return; }
            try
            {
                TrainerFiles.CheckFolders(larp);
                if (trainerDoc == null || trainerDoc.FilePath != larp.TrainerCfg || trainerDoc.ChangedOnDisk()) trainerDoc = new IniDoc(larp.TrainerCfg);
                trainerDoc.Set(key, value, null);
                trainerDoc.Save();
                Toast("duck_trainer.cfg: " + key + " = " + value);
            }
            catch (Exception ex) { Toast("Não salvei: " + ex.Message, true); }
        }
        void TrainerToggle(StackPanel rows, string key, string label, string hint, bool fallback)
        {
            CheckBox sw = null;
            sw = Ui.Switch(fallback, on => TrainerSave(key, on ? "1" : "0"));
            rows.Children.Add(Ui.Row(label, hint, sw));
            trainerLoaders.Add(() => { string v = trainerDoc.Get(key); sw.IsChecked = v == null ? fallback : v != "0"; });
        }
        void TrainerChoice(StackPanel rows, string key, string label, string hint, string[] items, string fallback)
        {
            var cb = Ui.Combo(230);
            foreach (var i in items) cb.Items.Add(Ui.Item(i.Split('|')[1], i.Split('|')[0]));
            cb.SelectionChanged += (s, e) => { if (!loadingOptions) TrainerSave(key, Ui.Tag(cb)); };
            rows.Children.Add(Ui.Row(label, hint, cb));
            trainerLoaders.Add(() => Ui.Select(cb, trainerDoc.Get(key) ?? fallback));
        }

        void RefreshTrainer()
        {
            if (trainerState == null) return;
            trainerDoc = new IniDoc(larp.TrainerCfg);
            loadingOptions = true;
            try { foreach (var load in trainerLoaders) load(); }
            finally { loadingOptions = false; }
            swTrainer.IsChecked = cfg.Flag("trainer", true);
            swVehicleSpawn.IsChecked = cfg.Flag("vehicle_spawn", true);
            RefreshTrainerState();
        }

        void RefreshTrainerState()
        {
            if (trainerState == null) return;
            bool want = cfg.Flag("trainer", true);
            string state, dot;
            if (session.Active && session.TrainerLoaded) { state = "Carregado no jogo"; dot = "Cyan"; }
            else if (session.Active && session.TrainerNote.Length > 0) { state = "Não carregou nesta sessão"; dot = "Bad"; }
            else if (session.Active && want) { state = "Esperando o menu do jogo"; dot = "Warn"; }
            else if (!TrainerFiles.Available(larp)) { state = "Arquivos do trainer ausentes"; dot = "Bad"; }
            else if (want) { state = "Ligado"; dot = "Good"; }
            else { state = "Desligado"; dot = "Dim"; }
            trainerState.Text = state;
            trainerDot.Shape.Fill = Ui.B(dot);
            var parts = new List<string>();
            if (session.Active && session.TrainerNote.Length > 0) parts.Add(session.TrainerNote);
            if (File.Exists(larp.TrainerPlugin)) parts.Add("duck_trainer.asi de " + File.GetLastWriteTime(larp.TrainerPlugin).ToString("dd/MM/yyyy HH:mm") + "  ·  " + Files.Size(new FileInfo(larp.TrainerPlugin).Length));
            else if (TrainerFiles.SourcePresent) parts.Add("Os arquivos são copiados na primeira abertura do jogo.");
            parts.Add(larp.TrainerDir);
            trainerFiles.Text = string.Join("\n", parts);
        }

        // ---------------------------------------------------------------- Log

        TextBox gameLog, launcherLog;
        StackPanel historyList;
        CheckBox swOnlyProblems;
        int gameLogLines;

        FrameworkElement BuildLogs()
        {
            // (not a scrolling page: the log boxes scroll themselves)
            var outer = Ui.Rows("auto", "auto", "*");
            outer.Margin = new Thickness(34, 6, 34, 28);
            outer.Children.Add(Header("Registro · " + larp.PortName, "As sessões deste port ficam guardadas aqui, inclusive as que terminam em queda.").At(0, 0));

            var tabGame = new RadioButton { Style = Ui.Sty("Tab"), Content = "Jogo (sessão atual)", GroupName = "log", IsChecked = true };
            var tabLauncher = new RadioButton { Style = Ui.Sty("Tab"), Content = "Launcher", GroupName = "log" };
            var tabHistory = new RadioButton { Style = Ui.Sty("Tab"), Content = "Sessões anteriores", GroupName = "log" };
            swOnlyProblems = Ui.Switch(false, null);
            var bar = Ui.Columns("*", "auto");
            bar.Children.Add(Ui.H(tabGame, tabLauncher, tabHistory).At(0, 0));
            bar.Children.Add(Ui.H(
                Ui.Text("Só avisos e erros", 12.5, "Sub").M(0, 0, 10, 0), swOnlyProblems,
                Ui.Btn("Copiar", Glyph.Copy, "Btn", (s, e) =>
                {
                    var box = gameLog.Visibility == Visibility.Visible ? gameLog : launcherLog;
                    try { Clipboard.SetText(box.Text); Toast("Log copiado."); } catch { }
                }).M(16, 0, 0, 0),
                Ui.Btn("Pasta de logs", Glyph.Folder, "Btn", (s, e) => { if (Directory.Exists(larp.Logs)) Files.Open(larp.Logs); else Toast("Ainda não há logs deste port.", true); }).M(8, 0, 0, 0)).At(0, 1));
            outer.Children.Add(bar.M(0, 0, 0, 12).At(1, 0));

            Func<TextBox> makeBox = () => new TextBox
            {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontFamily = Ui.Font("Mono"), FontSize = 12,
                Background = Ui.B("Card"), Foreground = Ui.B("Sub"), VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(12, 10, 12, 10),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            gameLog = makeBox();
            gameLog.Text = "O log do jogo aparece aqui quando você clica em JOGAR.\r\n";
            launcherLog = makeBox();
            launcherLog.Visibility = Visibility.Collapsed;
            historyList = new StackPanel();
            var history = new ScrollViewer { Content = historyList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed, Focusable = false };
            var host = new Grid();
            host.Children.Add(gameLog);
            host.Children.Add(launcherLog);
            host.Children.Add(history);
            outer.Children.Add(host.At(2, 0));
            Action<FrameworkElement> show = which =>
            {
                gameLog.Visibility = which == gameLog ? Visibility.Visible : Visibility.Collapsed;
                launcherLog.Visibility = which == launcherLog ? Visibility.Visible : Visibility.Collapsed;
                history.Visibility = which == history ? Visibility.Visible : Visibility.Collapsed;
            };
            tabGame.Checked += (s, e) => { show(gameLog); gameLog.ScrollToEnd(); };
            tabLauncher.Checked += (s, e) => { show(launcherLog); launcherLog.ScrollToEnd(); };
            tabHistory.Checked += (s, e) => { show(history); RefreshHistory(); };
            return outer;
        }

        static bool Problem(string line)
        {
            return line.Contains(" WARN ") || line.Contains("ERROR") || line.StartsWith("larp:") || line.StartsWith("vodka:") || line.StartsWith("[advisor]");
        }

        void AppendGameLog(List<string> lines)
        {
            if (gameLog == null) return;
            bool only = swOnlyProblems.IsChecked == true;
            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                if (only && !Problem(line)) continue;
                sb.Append(line.Length > 600 ? line.Substring(0, 600) + " ..." : line).Append("\r\n");
                gameLogLines++;
            }
            if (sb.Length == 0) return;
            if (gameLogLines > 4000 || gameLog.Text.Length > 600000)
            {
                string t = gameLog.Text;
                gameLog.Text = t.Substring(Math.Max(0, t.Length - 200000));
                gameLogLines = 1500;
            }
            bool atEnd = gameLog.VerticalOffset + gameLog.ViewportHeight >= gameLog.ExtentHeight - 30;
            gameLog.AppendText(sb.ToString());
            if (atEnd && gameLog.Visibility == Visibility.Visible) gameLog.ScrollToEnd();
        }

        void AppendLauncherLog(string line)
        {
            if (launcherLog == null) return;
            if (line.Contains("  > " + larp.ExeName + " ")) { gameLog.Clear(); gameLogLines = 0; }
            if (launcherLog.Text.Length > 300000) launcherLog.Text = launcherLog.Text.Substring(150000);
            launcherLog.AppendText(line + "\r\n");
            if (launcherLog.Visibility == Visibility.Visible) launcherLog.ScrollToEnd();
        }

        void RefreshHistory()
        {
            if (historyList == null) return;
            historyList.Children.Clear();
            FileInfo[] files = new FileInfo[0];
            try { if (Directory.Exists(larp.History)) files = new DirectoryInfo(larp.History).GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).ToArray(); }
            catch { }
            if (files.Length == 0)
            {
                historyList.Children.Add(Ui.Card(Ui.Text("Ainda não há sessões guardadas. Ao fechar o jogo, o log da sessão vem para cá (o launcher mantém as 20 mais recentes).", 13, "Sub", false, true), 22));
                return;
            }
            foreach (var f in files)
            {
                bool failed = f.Name.Contains("-falha");
                string path = f.FullName;
                var g = Ui.Columns("auto", "*", "auto");
                g.Children.Add(Ui.Icon(failed ? Glyph.Warning : Glyph.Check, 16, failed ? "Bad" : "Good").At(0, 0));
                g.Children.Add(Ui.V(Ui.Text(f.LastWriteTime.ToString("dd/MM/yyyy HH:mm") + (failed ? "  ·  terminou em queda" : "  ·  encerrada normalmente"), 13.5, "Text", true),
                                    Ui.Text(f.Name + "  ·  " + Files.Size(f.Length), 12, "Sub").M(0, 2, 0, 0)).M(14, 0, 14, 0).At(0, 1));
                g.Children.Add(Ui.Btn("Abrir", Glyph.Open, "Btn", (s, e) => Files.Open(path)).At(0, 2));
                var card = Ui.Card(g, 14);
                card.Margin = new Thickness(0, 0, 0, 8);
                historyList.Children.Add(card);
            }
        }
    }
}
