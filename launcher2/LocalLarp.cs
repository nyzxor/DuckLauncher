using System.Windows;
using System.Windows.Controls;

namespace DuckLauncher2
{
    sealed partial class MainWindow
    {
        Button locateLarp;
        TextBlock larpStatus;
        bool haveLarp;

        void AddLarpStatus(Grid row)
        {
            ToolTipService.SetShowOnDisabled(larpTab, true);
            larpStatus = Ui.Text("", 12.5, "Sub", false, true);
            larpStatus.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(larpStatus.Right().M(14, 0, 6, 0).At(0, 1));
            locateLarp = Ui.Btn("Localizar LarpCity", Glyph.Folder, "Btn", (s, e) => ChoosePortFolder(false));
            locateLarp.Tip(@"Já tem o LarpCity? Selecione a pasta que contém bin\larp.exe.");
            row.Children.Add(locateLarp.M(6, 0, 0, 0).At(0, 2));
        }

        void ShowLarpStatus(LarpInstall city)
        {
            haveLarp = city.Valid;
            larpTab.Content = haveLarp ? (city.Version.Length > 0 ? city.Name : city.PortName) : "LarpCity · Indisponível";
            larpTab.ToolTip = LarpUpdater.Paused;
            larpTab.Opacity = haveLarp ? 1 : 0.75;
            locateLarp.Visibility = haveLarp ? Visibility.Collapsed : Visibility.Visible;
            larpStatus.Text = haveLarp ? "LarpCity local · Atualizações temporariamente suspensas."
                : "Novas instalações do LarpCity estão suspensas. Use o VODKA.";
            larpStatus.Foreground = Ui.B("Warn");
            SetPortControls(!session.Active && !updating);
        }

        void SetPortControls(bool enabled)
        {
            larpTab.IsEnabled = haveLarp && enabled;
            locateLarp.IsEnabled = vodkaTab.IsEnabled = enabled;
        }

        // A removable drive can disappear after startup. Don't change profiles during a session.
        void CheckLarpPresence()
        {
            if (Busy || session.Active || overlay.Visibility == Visibility.Visible) return;
            var city = new LarpInstall(cfg.LarpFolder);
            if (city.Valid == haveLarp) return;
            if (!city.Valid && !larp.Vodka)
            {
                if (!LarpInstall.AnyRunning()) SwitchPort(true);
            }
            else ShowLarpStatus(city);
        }
    }
}
