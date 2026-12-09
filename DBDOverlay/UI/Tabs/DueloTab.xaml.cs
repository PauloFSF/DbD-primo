using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using UserControl = System.Windows.Controls.UserControl;

namespace DBDOverlay.UI.Tabs
{
    // Aba do X1 local (etapa 3d). Tudo grava so na configuracao do usuario; nada vai pra rede.
    public partial class DueloTabView : UserControl
    {
        private readonly Dictionary<ModifierKeys, string> modificadores = new Dictionary<ModifierKeys, string>
        {
            { ModifierKeys.None, "-Nenhum-" }, { ModifierKeys.Alt, "Alt" }, { ModifierKeys.Control, "Ctrl" }, { ModifierKeys.Shift, "Shift" },
        };
        private static readonly string[] criterios = { "Menor tempo", "Maior tempo" };
        private bool carregando = true;

        public DueloTabView()
        {
            InitializeComponent();
            DueloRaiz.Children.Insert(0, Core.Utils.EscalaOverlay.Controle(Core.Utils.EscalaOverlay.X1, "Tamanho do X1")); // 3h-7b
            AbertoToggleButton.IsChecked = Settings.Default.DueloOverlayAberto;
            Nome1TextBox.Text = Settings.Default.DueloNome1;
            Nome2TextBox.Text = Settings.Default.DueloNome2;
            CriterioComboBox.ItemsSource = criterios;
            CriterioComboBox.SelectedIndex = Settings.Default.DueloMenorTempoVence ? 0 : 1;
            HistoricoToggleButton.IsChecked = Settings.Default.DueloMostrarHistorico;
            AvancarModificadorComboBox.ItemsSource = modificadores.Values;
            ZerarModificadorComboBox.ItemsSource = modificadores.Values;
            AvancarModificadorComboBox.SelectedIndex = IndiceModificador(Settings.Default.DueloAvancarModificador);
            ZerarModificadorComboBox.SelectedIndex = IndiceModificador(Settings.Default.DueloZerarModificador);
            AvancarTeclaTextBox.Text = NomeDaTecla((Keys)Settings.Default.DueloAvancarTecla);
            ZerarTeclaTextBox.Text = NomeDaTecla((Keys)Settings.Default.DueloZerarTecla);
            WindowsServices.Instance.DueloOverlayMoveModeOff += (s, e) => MoverToggleButton.IsChecked = false;
            DueloController.Instance.Mudou += (s, e) => AtualizarBotao();
            AtualizarBotao();
            carregando = false;
        }

        private int IndiceModificador(uint valor)
        {
            var i = modificadores.Keys.ToList().IndexOf((ModifierKeys)valor);
            return i < 0 ? 0 : i;
        }

        // F9, Insert e afins nao tem letra: mostra o nome da tecla
        public static string NomeDaTecla(Keys tecla)
        {
            if (tecla == Keys.None) return "-";
            var c = KeyboardHook.Instance.GetCharFromKey(tecla);
            return char.IsLetterOrDigit(c) || char.IsPunctuation(c) || char.IsSymbol(c) ? c.ToString().ToUpper() : tecla.ToString();
        }

        private void AtualizarBotao()
        {
            var c = DueloController.Instance;
            AvancarButton.Content = c.Duelo.ProximaAcao(c.Nome1, c.Nome2);
        }

        private void Gravar(Action mudar)
        {
            if (carregando) return;
            mudar();
            Settings.Default.Save();
            DueloController.Instance.Avisar();
        }

        private void Aberto_Checked(object sender, RoutedEventArgs e) => Gravar(() =>
        {
            Settings.Default.DueloOverlayAberto = true;
            DueloController.Overlay.Show();
            DueloController.Overlay.Visibility = Visibility.Visible;
        });

        private void Aberto_Unchecked(object sender, RoutedEventArgs e) => Gravar(() =>
        {
            Settings.Default.DueloOverlayAberto = false;
            MoverToggleButton.IsChecked = false;
            if (DueloController.OverlayCriado) DueloController.Overlay.Hide();
        });

        private void Nome_LostFocus(object sender, RoutedEventArgs e) => GravarNomes();

        private void Nome_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) GravarNomes();
        }

        private void GravarNomes() => Gravar(() =>
        {
            Settings.Default.DueloNome1 = Nome1TextBox.Text.Trim();
            Settings.Default.DueloNome2 = Nome2TextBox.Text.Trim();
        });

        private void Criterio_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
            Gravar(() => Settings.Default.DueloMenorTempoVence = CriterioComboBox.SelectedIndex != 1);

        private void Historico_Checked(object sender, RoutedEventArgs e) => Gravar(() => Settings.Default.DueloMostrarHistorico = true);

        private void Historico_Unchecked(object sender, RoutedEventArgs e) => Gravar(() => Settings.Default.DueloMostrarHistorico = false);

        private void AvancarModificador_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
            Gravar(() => Settings.Default.DueloAvancarModificador = (uint)ModificadorEscolhido((ComboBox)sender));

        private void ZerarModificador_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
            Gravar(() => Settings.Default.DueloZerarModificador = (uint)ModificadorEscolhido((ComboBox)sender));

        private ModifierKeys ModificadorEscolhido(ComboBox combo) =>
            modificadores.FirstOrDefault(x => x.Value.Equals(combo.SelectedItem?.ToString())).Key;

        // A tecla nova vale na proxima vez que o jogo vier pra frente (os atalhos so ficam registrados com o jogo ativo)
        private void AvancarTecla_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var tecla = TeclaDe(e);
            e.Handled = true;
            ((TextBox)sender).Text = NomeDaTecla(tecla);
            Gravar(() => Settings.Default.DueloAvancarTecla = (uint)tecla);
            Logger.Info($"X1 advance key is now '{tecla}'");
        }

        private void ZerarTecla_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var tecla = TeclaDe(e);
            e.Handled = true;
            ((TextBox)sender).Text = NomeDaTecla(tecla);
            Gravar(() => Settings.Default.DueloZerarTecla = (uint)tecla);
            Logger.Info($"X1 reset key is now '{tecla}'");
        }

        // Delete/Backspace = sem atalho. F10 chega como Key.System no WPF.
        private static Keys TeclaDe(KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.Delete || k == Key.Back) return Keys.None;
            return (Keys)KeyInterop.VirtualKeyFromKey(k);
        }

        private void Mover_Checked(object sender, RoutedEventArgs e)
        {
            if (!Settings.Default.DueloOverlayAberto) { MoverToggleButton.IsChecked = false; return; }
            var o = DueloController.Overlay;
            o.MostrarMoldura(true);
            DueloController.Instance.CanBeMoved = true;
            WindowsServices.Instance.RevertWindowExTransparent(o, o.DefaultStyle);
        }

        private void Mover_Unchecked(object sender, RoutedEventArgs e)
        {
            if (!DueloController.Instance.CanBeMoved) return;
            var o = DueloController.Overlay;
            o.MostrarMoldura(false);
            o.DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(o);
            DueloController.Instance.CanBeMoved = false;
        }

        private void Restaurar_Click(object sender, RoutedEventArgs e) => DueloController.Overlay.ResetBounds();

        private void Avancar_Click(object sender, RoutedEventArgs e) => DueloController.Instance.Avancar();

        private void ZerarRodada_Click(object sender, RoutedEventArgs e) => DueloController.Instance.ZerarRodada();

        private void ZerarPlacar_Click(object sender, RoutedEventArgs e) => DueloController.Instance.ZerarPlacar();

        private void LimparHistorico_Click(object sender, RoutedEventArgs e) => DueloController.Instance.LimparHistorico();
    }
}
