using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using System;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Application = System.Windows.Application;

namespace DBDOverlay.UI.Windows.Overlays
{
    public partial class DueloOverlayWindow : Window
    {
        public const int LarguraPadrao = 480, AlturaPadrao = 160;
        public int DefaultStyle { get; set; }
        public Rectangle CurrentRect { get; set; }

        private readonly DispatcherTimer relogioTela;
        private readonly char delimitador;
        private readonly bool aoVivo;

        // aoVivo=false: modo de teste (nao le posicao, nao escuta o controller, nao grava nada)
        public DueloOverlayWindow(bool aoVivo = true)
        {
            InitializeComponent();
            Core.Utils.ArrastoLimitado.Ligar(this); // 3h-10a (item 4)
            this.aoVivo = aoVivo;
            delimitador = 0.1.ToString().ReplaceRegex(@"\d", string.Empty).FirstOrDefault();
            if (!aoVivo) return;
            SetBounds();
            relogioTela = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(40) };
            relogioTela.Tick += (s, e) => PintarAgora();
            DueloController.Instance.Mudou += (s, e) => PintarAgora();
            PintarAgora();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            if (aoVivo) DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(this);
        }

        private void OverlayMouseDown(object sender, MouseButtonEventArgs e)
        {
            Cursor = Cursors.SizeAll;
            DragMove();
        }

        private void OverlayMouseUp(object sender, MouseButtonEventArgs e)
        {
            Cursor = Cursors.Hand;
            SaveBounds();
        }

        public void SetOverlayVisible(bool isVisible)
        {
            if (!Settings.Default.DueloOverlayAberto) return;
            Visibility = isVisible ? Visibility.Visible : Visibility.Hidden;
        }

        public void MostrarMoldura(bool sim) => Moldura.BorderThickness = new Thickness(sim ? 2 : 0);

        // ---------- desenho ----------
        public void PintarAgora()
        {
            var c = DueloController.Instance;
            Pintar(c.Duelo, c.Nome1, c.Nome2, Settings.Default.DueloMostrarHistorico);
            if (relogioTela == null) return;
            if (c.Duelo.Correndo && !relogioTela.IsEnabled) relogioTela.Start();
            if (!c.Duelo.Correndo && relogioTela.IsEnabled) relogioTela.Stop();
        }

        // Tambem usado pelo modo de teste --teste-x1 (mesma janela, sem mostrar)
        public void Pintar(Duelo d, string nome1, string nome2, bool mostrarHistorico)
        {
            var plaq = KillerOverlayController.PlaquinhaBrush;
            var linha = Pincel("LinhaBrush");
            long ms1 = d.Ms1Agora, ms2 = d.Ms2Agora;
            bool fim = d.Fase == FaseDuelo.Fim;

            Nome1.Text = nome1;
            Nome2.Text = nome2;
            Tempo1.Text = Duelo.Formatar(ms1, delimitador);
            Tempo2.Text = Duelo.Formatar(ms2, delimitador);

            PintarPlaca(Placa1, Nome1, Tempo1, d.Fase == FaseDuelo.Lado1Correndo, fim, fim ? d.Vencedor : -1, 1,
                d.Fase != FaseDuelo.Pronto, plaq, linha);
            PintarPlaca(Placa2, Nome2, Tempo2, d.Fase == FaseDuelo.Lado2Correndo, fim, fim ? d.Vencedor : -1, 2,
                d.Fase == FaseDuelo.Lado2Correndo || fim, plaq, linha);

            Centro.Background = plaq;
            Centro.BorderBrush = linha;
            Placar.Text = $"{d.Vitorias1} : {d.Vitorias2}";
            Placar.Foreground = Palette.TextoBrush;
            if (fim && d.Vencedor != 0)
            {
                Diferenca.Text = "por " + Duelo.FormatarDiferenca(ms1, ms2, delimitador);
                Diferenca.Foreground = Palette.LataoBrush;
            }
            else if (fim)
            {
                Diferenca.Text = "empate";
                Diferenca.Foreground = Palette.LataoBrush;
            }
            else if (d.Fase == FaseDuelo.Lado2Correndo)
            {
                Diferenca.Text = "dif. " + Duelo.FormatarDiferenca(ms1, ms2, delimitador);
                Diferenca.Foreground = Palette.Texto2Brush;
            }
            else
            {
                Diferenca.Text = "X1";
                Diferenca.Foreground = Palette.Texto2Brush;
            }

            PintarHistorico(d, mostrarHistorico, plaq, linha);
        }

        private static void PintarPlaca(Border placa, TextBlock nome, TextBlock tempo, bool correndo, bool fim, int vencedor, int lado,
            bool temTempo, SolidColorBrush plaq, SolidColorBrush linha)
        {
            if (correndo)
            {
                placa.Background = plaq; placa.BorderBrush = Palette.LataoBrush;
                nome.Foreground = Palette.TextoBrush; tempo.Foreground = Palette.LataoBrush;
            }
            else if (fim && vencedor == lado)
            {
                placa.Background = Palette.LataoBrush; placa.BorderBrush = Palette.LataoBrush;
                nome.Foreground = Palette.NoiteBrush; tempo.Foreground = Palette.NoiteBrush;
            }
            else if (fim && vencedor != 0)
            {
                placa.Background = plaq; placa.BorderBrush = linha;
                nome.Foreground = Palette.Texto2Brush; tempo.Foreground = Palette.Texto2Brush;
            }
            else
            {
                placa.Background = plaq; placa.BorderBrush = fim ? Palette.LataoBrush : linha;
                nome.Foreground = Palette.TextoBrush; tempo.Foreground = temTempo ? Palette.TextoBrush : Palette.Texto2Brush;
            }
        }

        private void PintarHistorico(Duelo d, bool mostrar, SolidColorBrush plaq, SolidColorBrush linha)
        {
            HistoricoLinhas.Children.Clear();
            bool ver = mostrar && d.Historico.Count > 0;
            HistoricoCaixa.Visibility = ver ? Visibility.Visible : Visibility.Collapsed;
            if (!ver) return;
            HistoricoCaixa.Background = plaq;
            HistoricoCaixa.BorderBrush = linha;
            // as 3 ultimas, a mais nova em cima
            foreach (var r in d.Historico.Reverse().Take(3))
            {
                var g = new Grid { Height = 20 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var esq = Celula($"{r.Nome1}   {Duelo.Formatar(r.Ms1, delimitador)}", r.Vencedor, 1, HorizontalAlignment.Right);
                var meio = new TextBlock { Text = "x", FontSize = 12, Foreground = Palette.Texto2Brush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var dir = Celula($"{Duelo.Formatar(r.Ms2, delimitador)}   {r.Nome2}", r.Vencedor, 2, HorizontalAlignment.Left);
                Grid.SetColumn(meio, 1);
                Grid.SetColumn(dir, 2);
                g.Children.Add(esq); g.Children.Add(meio); g.Children.Add(dir);
                HistoricoLinhas.Children.Add(g);
            }
        }

        private static TextBlock Celula(string texto, int vencedor, int lado, HorizontalAlignment alinhamento)
        {
            var t = new TextBlock
            {
                Text = texto,
                FontSize = 12,
                HorizontalAlignment = alinhamento,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = vencedor == lado ? Palette.LataoBrush : vencedor == 0 ? Palette.TextoBrush : Palette.Texto2Brush,
                FontWeight = vencedor == lado ? FontWeights.SemiBold : FontWeights.Normal,
            };
            System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
            return t;
        }

        private static SolidColorBrush Pincel(string chave) => (SolidColorBrush)Application.Current.FindResource(chave);

        // ---------- posicao e tamanho ----------
        public void SaveBounds()
        {
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
            Settings.Default.DueloOverlayRect = $"{CurrentRect.X},{CurrentRect.Y},{CurrentRect.Width},{CurrentRect.Height}";
            Settings.Default.Save();
        }

        public void ResetBounds()
        {
            SetDefaultBounds();
            SaveBounds();
        }

        private void SetBounds()
        {
            var r = Settings.Default.DueloOverlayRect;
            if (Core.Utils.PosicaoSalva.Ler(r, "X1", out var salvo)) // 3h-8c: formato errado ou fora de toda tela -> padrao
            {
                CurrentRect = salvo;
                Width = CurrentRect.Width; Height = CurrentRect.Height;
                Left = CurrentRect.X; Top = CurrentRect.Y;
            }
            else SetDefaultBounds();
        }

        // Em cima, no meio da tela principal
        private void SetDefaultBounds()
        {
            // 3h-10b (L1#2): o padrao respeita o "Tamanho do X1" escolhido (era sempre 100%, e a escala seguinte multiplicava errado)
            double k = Core.Utils.EscalaOverlay.Porcento(Core.Utils.EscalaOverlay.X1) / 100.0;
            Width = Math.Round(LarguraPadrao * k); Height = Math.Round(AlturaPadrao * k);
            Left = ((SystemParameters.PrimaryScreenWidth - Width) / 2).Round();
            Top = 16;
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
        }
    }
}
