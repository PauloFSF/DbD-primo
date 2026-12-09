using DBDOverlay.Core.Utils;
using System.Diagnostics;
using System.Windows;
using UserControl = System.Windows.Controls.UserControl;

namespace DBDOverlay.UI.Tabs
{
    public partial class AboutTabView : UserControl
    {
        public AboutTabView()
        {
            InitializeComponent();
            VersionTextBlock.Text = NomeApp.Versao;
        }

        // Único endereço que o app abre, e só quando a pessoa clica: o repositório original (crédito)
        private void Click_RepoOriginal(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = NomeApp.RepoOriginal,
                UseShellExecute = true
            });
        }
    }
}
