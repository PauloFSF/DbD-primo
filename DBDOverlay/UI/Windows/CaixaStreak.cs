using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.UI.Styles;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DBDOverlay.UI.Windows
{
    // 3h-4b: a caixinha do Set (sequencia e recorde) e a pergunta do "zerar recorde". Uma janela pequena, montada em codigo,
    // sempre na frente (Topmost) e com foco, porque o atalho vem com o app minimizado e o jogo na tela. Esc cancela.
    // Ao fechar, o foco volta pra janela que estava na frente (o jogo), pra os atalhos voltarem a valer.
    // Cores do estilo BR (PaletaBR); botoes e campos com os estilos do app. Nada aqui fala com a rede.
    public class CaixaStreak : Window
    {
        // A caixinha aberta agora (o modo de teste olha esta), ou null
        public static CaixaStreak Aberta { get; private set; }

        public TextBox SequenciaTextBox { get; private set; }
        public TextBox RecordeTextBox { get; private set; }
        public TextBlock AvisoTextBlock { get; private set; }
        public Button OkButton { get; private set; }
        public Button CancelarButton { get; private set; }
        public bool EhSet { get; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);

        private CaixaStreak(bool set, string pergunta, string titulo = null, string botao = null)
        {
            EhSet = set;
            Title = NomeApp.JanelaCaixaStreak; // 3h-10b: titulo proprio; o da principal trazia a caixinha na 2a instancia
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            ShowInTaskbar = true;
            ShowActivated = true;
            Background = PaletaBR.Pincel(PaletaBR.PainelBaixo);
            BorderBrush = PaletaBR.Pincel(PaletaBR.Destaque);
            BorderThickness = new Thickness(1);
            if (TryFindResource("CfgFonte") is FontFamily) SetResourceReference(FontFamilyProperty, "CfgFonte"); /* tema */

            var corpo = new StackPanel { Margin = new Thickness(18, 14, 18, 14), Width = 300 };
            corpo.Children.Add(new TextBlock
            {
                Text = set ? "Editar streak" : titulo ?? "Zerar recorde",
                FontSize = 18, FontWeight = FontWeights.Bold, Foreground = PaletaBR.Pincel(PaletaBR.Osso), Margin = new Thickness(0, 0, 0, 10),
                }.Ref(System.Windows.Documents.TextElement.FontFamilyProperty, "CfgFonteTitulo"));
            if (set)
            {
                var c = StreakController.Instance;
                SequenciaTextBox = Campo(corpo, "Sequência", c.Streak.Atual);
                RecordeTextBox = Campo(corpo, "Recorde", c.Streak.Recorde);
            }
            else
            {
                corpo.Children.Add(new TextBlock
                {
                    Text = pergunta, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = PaletaBR.Pincel(PaletaBR.Osso),
                });
            }
            AvisoTextBlock = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 6, 0, 0),
                Foreground = PaletaBR.Pincel(PaletaBR.Hex("#E0525C")), Visibility = Visibility.Collapsed,
            };
            corpo.Children.Add(AvisoTextBlock);

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            OkButton = Botao(set ? "Gravar" : botao ?? "Zerar", 96);
            CancelarButton = Botao("Cancelar", 96);
            // No Set o Enter grava; na pergunta o Enter cancela (zerar o recorde nao pode sair de um Enter sem querer)
            OkButton.IsDefault = set;
            CancelarButton.IsDefault = !set;
            OkButton.Click += (o, e) => Ok();
            CancelarButton.Click += (o, e) => Fechar(false);
            botoes.Children.Add(OkButton);
            botoes.Children.Add(CancelarButton);
            corpo.Children.Add(botoes);
            Content = corpo;

            PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) { e.Handled = true; Fechar(false); } };
            MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (InvalidOperationException) { } };
            Loaded += (o, e) =>
            {
                Activate();
                var alvo = set ? (Control)SequenciaTextBox : CancelarButton;
                alvo.Focus();
                Keyboard.Focus(alvo);
                if (set) SequenciaTextBox.SelectAll();
            };
        }

        private TextBox Campo(Panel pai, string rotulo, int valor)
        {
            var linha = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            linha.Children.Add(new TextBlock { Text = rotulo, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Foreground = PaletaBR.Pincel(PaletaBR.Rotulo) });
            var tb = new TextBox
            {
                Text = valor.ToString(), Width = 110, Height = 30, FontSize = 16, MaxLength = 6, TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            if (TryFindResource("TextBoxInputStyle") is Style) tb.SetResourceReference(FrameworkElement.StyleProperty, "TextBoxInputStyle");
            // so digitos ao digitar; o que vier colado passa pela mesma validacao do controller
            tb.PreviewTextInput += (o, e) => e.Handled = !e.Text.All(char.IsDigit);
            tb.GotKeyboardFocus += (o, e) => tb.SelectAll();
            Grid.SetColumn(tb, 1);
            linha.Children.Add(tb);
            pai.Children.Add(linha);
            return tb;
        }

        public const double FolgaBotao = 14; // 3h-9d: espaco minimo entre o texto do botao e a borda, de cada lado

        private Button Botao(string texto, double largura)
        {
            var b = new Button { Content = texto, Width = largura, Height = 30, FontSize = 14, Margin = new Thickness(8, 0, 0, 0) };
            if (TryFindResource("ButtonStyle") is Style) b.SetResourceReference(FrameworkElement.StyleProperty, "ButtonStyle");
            if (TryFindResource("CfgTintaBotaoBrush") is Brush) b.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTintaBotaoBrush");
            // 3h-9d: largura fixa deixava o texto comprido encostar na borda; mede o texto com a fonte do botao e deixa 14 de cada lado
            var medida = new TextBlock { Text = texto, FontFamily = b.FontFamily, FontSize = b.FontSize, FontWeight = b.FontWeight, FontStyle = b.FontStyle };
            medida.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // nos Flyrie o texto do botao e desenhado pelo TextoEspacado, com CfgEspBotao entre as letras (sem espaco depois da
            // ultima): a medida soma esse espacamento, pra folga continuar de 14. No Classico a chave nao existe e nada muda
            double esp = TryFindResource("CfgEspBotao") is double e && e > 0 ? e : 0;
            double letras = new System.Globalization.StringInfo(texto).LengthInTextElements;
            b.Width = Math.Max(largura, Math.Ceiling(medida.DesiredSize.Width + Math.Max(0, letras - 1) * esp) + 2 * FolgaBotao);
            return b;
        }

        // Gravar (Set) ou Zerar (pergunta). No Set, valor invalido nao grava: mostra o aviso e a caixinha fica aberta.
        public void Ok()
        {
            if (EhSet)
            {
                var erro = StreakController.Instance.Definir(SequenciaTextBox.Text, RecordeTextBox.Text);
                if (erro != null)
                {
                    AvisoTextBlock.Text = erro;
                    AvisoTextBlock.Visibility = Visibility.Visible;
                    SequenciaTextBox.Focus();
                    return;
                }
            }
            Fechar(true);
        }

        public void Fechar(bool resposta)
        {
            DialogResult = resposta;
        }

        // Abre a caixinha e espera. Se ja tem uma aberta, so traz ela pra frente (atalho apertado duas vezes).
        private static bool Mostrar(CaixaStreak caixa)
        {
            if (Aberta != null) { Aberta.Activate(); return false; }
            var antes = GetForegroundWindow();
            var dona = Application.Current?.MainWindow;
            if (dona != null && dona != caixa && dona.IsVisible && dona.WindowState != WindowState.Minimized) caixa.Owner = dona;
            Aberta = caixa;
            bool? r;
            try { r = caixa.ShowDialog(); }
            finally { Aberta = null; }
            if (antes != IntPtr.Zero) SetForegroundWindow(antes);
            return r == true;
        }

        public static void AbrirSet() => Mostrar(new CaixaStreak(true, null));

        // 3h-9c: Enter cancela (o botao padrao e o Cancelar, como nas outras perguntas)
        public static bool ConfirmarDesinstalar() =>
            Mostrar(new CaixaStreak(false, Core.Utils.Desinstalador.TextoConfirmar(), "Desinstalar", "Apagar e fechar"));

        public static bool ConfirmarZerarRecorde() =>
            Mostrar(new CaixaStreak(false, TextoZerarRecorde()));

        // 3h-8c: o P. BEST e a linha do ranking do killer escolhido voltam junto (o teste le este texto)
        public static string TextoZerarRecorde()
        {
            var c = StreakController.Instance;
            var k = c.Killer;
            return $"Zerar o recorde? Ele volta pro streak atual ({c.Streak.Atual})" +
                   (k == null ? "." : $", e o BEST e o ranking de {k.NomeExibido} também.") + " A sequência não muda.";
        }

        // 3h-5: limpar a fila de pedidos inteira (mesma caixinha, foco no Cancelar)
        public static bool ConfirmarLimparFila() =>
            Mostrar(new CaixaStreak(false, $"Limpar a fila inteira? Sai(em) {Core.WindowControllers.Fila.FilaController.Instance.Fila.Itens.Count} pedido(s), feitos e concluídos.", "Limpar a fila", "Limpar"));
    }
}
