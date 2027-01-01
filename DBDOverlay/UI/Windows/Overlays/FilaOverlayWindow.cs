using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Shapes;
using System.Windows.Documents;
using Rectangle = System.Drawing.Rectangle;

namespace DBDOverlay.UI.Windows.Overlays
{
    // Barra da fila de pedidos (etapa 3h-5), no canto de baixo a esquerda: a pilula "N na fila" e uma pilula por killer
    // (retrato redondo, nome em ingles como no Compacto, feitos/total). Estilo BR (EstiloBR.xaml, PaletaBR.cs): osso sobre
    // quase-preto, borda 1 px, Oswald. Montada em codigo, sem XAML. Arrastavel e com posicao salva, como os outros overlays.
    public class FilaOverlayWindow : Window
    {
        public const int LarguraPadrao = BarraFila.LarguraMaxima, AlturaPadrao = 56;
        public int DefaultStyle { get; set; }
        public Rectangle CurrentRect { get; set; }
        public BarraFila BarraAtual { get; private set; }

        private readonly Border moldura;
        private readonly Viewbox vista;
        private readonly bool aoVivo;

        // aoVivo=false: modo de teste (nao le posicao, nao escuta o controller, nao grava nada)
        public FilaOverlayWindow(bool aoVivo = true)
        {
            this.aoVivo = aoVivo;
            Title = NomeApp.JanelaFila;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; ShowInTaskbar = false; Topmost = true;
            Background = Brushes.Transparent; Cursor = Cursors.Hand;
            Width = LarguraPadrao; Height = AlturaPadrao;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(10) });
            vista = new Viewbox { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
            moldura = new Border { BorderBrush = PaletaBR.Pincel(PaletaBR.Destaque), BorderThickness = new Thickness(0), Child = vista };
            Content = moldura;
            Core.Utils.ArrastoLimitado.Ligar(this); // 3h-10a (item 4)
            MouseLeftButtonDown += (s, e) => { Cursor = Cursors.SizeAll; DragMove(); };
            MouseLeftButtonUp += (s, e) => { Cursor = Cursors.Hand; SaveBounds(); };
            if (!aoVivo) return;
            SetBounds();
            FilaController.Instance.Mudou += (s, e) => PintarAgora();
            Killers.IdiomaDosNomesMudou += (s, e) => PintarAgora(); // 3h-3b
            StreakController.Instance.Mudou += (s, e) => PintarAgora(); // pasta dos retratos pode ter mudado
            PintarAgora();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            if (aoVivo) DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(this);
        }

        public void SetOverlayVisible(bool isVisible)
        {
            if (!Settings.Default.FilaBarraAberta) return;
            Visibility = isVisible ? Visibility.Visible : Visibility.Hidden;
        }

        public void MostrarMoldura(bool sim) => moldura.BorderThickness = new Thickness(sim ? 2 : 0);

        public void PintarAgora()
        {
            var pasta = StreakController.Instance.PastaRetratos;
            Pintar(FilaController.Instance.Fila, k => Survivors.ProcurarRetratoDe(pasta, k)); // 3h-11 etapa 3
        }

        // Tambem usado pelo modo de teste (mesma janela, sem mostrar)
        public BarraFila Pintar(FilaPedidos fila, Func<Killer, string> achar)
        {
            BarraAtual = new BarraFila(fila, achar);
            vista.Child = BarraAtual;
            return BarraAtual;
        }

        // ---------- posicao e tamanho ----------
        public void SaveBounds()
        {
            if (!aoVivo) return;
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
            Settings.Default.FilaOverlayRect = $"{CurrentRect.X},{CurrentRect.Y},{CurrentRect.Width},{CurrentRect.Height}";
            Settings.Default.Save();
        }

        public void ResetBounds()
        {
            SetDefaultBounds();
            SaveBounds();
        }

        private void SetBounds()
        {
            var r = Settings.Default.FilaOverlayRect;
            if (Core.Utils.PosicaoSalva.Ler(r, "fila", out var salvo)) // 3h-8c: formato errado ou fora de toda tela -> padrao
            {
                try
                {
                    CurrentRect = salvo;
                    Width = CurrentRect.Width; Height = CurrentRect.Height;
                    Left = CurrentRect.X; Top = CurrentRect.Y;
                    // 3h-7b: o tamanho vem da escala; o retangulo salvo da o lugar (preso embaixo)
                    var t = TamanhoEscalado; var baixo = Top + Height;
                    Width = t.Width; Height = t.Height; Top = Math.Round(baixo - t.Height);
                    return;
                }
                catch (Exception) { /* posicao estragada: volta pro padrao */ }
            }
            SetDefaultBounds();
        }

        // Embaixo a esquerda da tela principal, como na referencia
        // 3h-7b: a barra e desenhada em px de 1080p; a janela = barra x escala x Tela (DIP por px de 1080p)
        public static double EscalaTotal => Core.Utils.EscalaOverlay.Tela * Core.Utils.EscalaOverlay.Fator(Core.Utils.EscalaOverlay.Fila);
        public static Size TamanhoEscalado => new Size(Math.Round(BarraFila.LarguraMaxima * EscalaTotal), Math.Round(BarraFila.Altura * EscalaTotal));
        public const double X1080 = 42, Base1080 = 1075; // referencia: pilula "N na fila" em x 42, base em y 1075

        // Escala mudou: novo tamanho preso pelo canto de baixo a esquerda
        public void AplicarEscala()
        {
            var baixo = Top + Height;
            var t = TamanhoEscalado;
            Width = t.Width; Height = t.Height; Top = (baixo - t.Height).Round();
            SaveBounds();
        }

        private void SetDefaultBounds()
        {
            var t = TamanhoEscalado;
            Width = t.Width; Height = t.Height;
            Left = Math.Round(X1080 * Core.Utils.EscalaOverlay.Tela);
            Top = Math.Round(Base1080 * Core.Utils.EscalaOverlay.Tela - t.Height);
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
        }
    }

    // A barra em si (sem janela). Ordem da fila; os que nao cabem em LarguraMaxima viram uma pilula "+N" no fim.
    public class BarraFila : StackPanel
    {
        public const int LarguraMaxima = 1180, Altura = 46, AlturaFila = 38, Vao = 11; // 3h-7b: px de 1080p (folha do design)
        public const double NomePx = 17, NumeroPx = 18, NumeroFilaPx = 22, TotalPx = 13, RetratoPx = 35, Borda = 3;

        public int NaFila { get; }
        public int Visiveis { get; }
        public int Escondidos { get; }
        // As pilulas de killer mostradas (Tag = slug), na ordem; o teste le
        public IList<Border> Pilulas { get; } = new List<Border>();
        public Border PilulaFila { get; }
        public Border PilulaMais { get; }

        private static readonly FontFamily fonte = CartaoCompacto.Oswald;
        private static readonly Color fundo = PaletaBR.Hex("#0B0809"), borda = PaletaBR.Hex("#7F393E"), sangue = PaletaBR.Hex("#9F1425"),
            texto2 = PaletaBR.Hex("#BDC2C5"), numero = PaletaBR.Hex("#E5E7ED"); // 3h-7b: cores do print de referencia

        public BarraFila(FilaPedidos fila, Func<Killer, string> achar)
        {
            Orientation = Orientation.Horizontal;
            VerticalAlignment = VerticalAlignment.Bottom;
            MinHeight = Altura; // 3h-10a (L2#2): so com a pilula "N na fila" (38) o Viewbox esticava a barra a 46 (21% maior)
            NaFila = fila.NaFila;
            PilulaFila = Pilula(sangue, Linha(Texto(NaFila.ToString(), NumeroFilaPx, FontWeights.Bold, numero), Texto(" na fila", TotalPx, FontWeights.Normal, texto2)), altura: Altura, espessura: 2); // 3h-11 (item 7): mesma altura das pilulas dos killers (era AlturaFila, 38)
            Children.Add(PilulaFila);
            double usado = Largura(PilulaFila);

            var naBarra = fila.NaBarra;
            var pilulas = naBarra.Select(p => PilulaKiller(p, achar)).ToList();
            int cabem = 0;
            for (int i = 0; i < pilulas.Count; i++)
            {
                double w = Vao + Largura(pilulas[i]);
                // se nao e a ultima, precisa sobrar lugar pro "+N"
                double reserva = i < pilulas.Count - 1 ? Vao + Largura(Pilula(borda, Texto("+" + (pilulas.Count - i - 1), NumeroPx, FontWeights.Bold, PaletaBR.Osso))) : 0;
                if (usado + w + reserva > LarguraMaxima) break;
                usado += w; cabem++;
            }
            // a ultima que cabia pode precisar sair pra dar lugar ao "+N"
            while (cabem < pilulas.Count && cabem > 0 && usado + Vao + Largura(Pilula(borda, Texto("+" + (pilulas.Count - cabem), NumeroPx, FontWeights.Bold, PaletaBR.Osso))) > LarguraMaxima)
            {
                cabem--; usado -= Vao + Largura(pilulas[cabem]);
            }
            Visiveis = cabem; Escondidos = pilulas.Count - cabem;
            foreach (var p in pilulas.Take(cabem)) { p.Margin = new Thickness(Vao, 0, 0, 0); Children.Add(p); Pilulas.Add(p); }
            if (Escondidos > 0)
            {
                PilulaMais = Pilula(borda, Texto("+" + Escondidos, NumeroPx, FontWeights.Bold, PaletaBR.Osso));
                PilulaMais.Margin = new Thickness(Vao, 0, 0, 0);
                Children.Add(PilulaMais);
            }
        }

        private static Border PilulaKiller(PedidoFila p, Func<Killer, string> achar)
        {
            var linha = Linha(
                Retrato(p.Killer, achar?.Invoke(p.Killer)),
                Texto(CartaoCompacto.NomeDe(p.Killer), NomePx, FontWeights.Bold, PaletaBR.Osso, new Thickness(8, 0, 10, 0)),
                Texto(p.Feitos.ToString(), NumeroPx, FontWeights.Bold, numero),
                Texto("/" + p.Total, TotalPx, FontWeights.Normal, texto2));
            var b = Pilula(borda, linha, esquerda: 3, espessura: Borda);
            b.Tag = p.Slug;
            return b;
        }

        private static FrameworkElement Retrato(Killer k, string arquivo)
        {
            var img = arquivo == null ? null : StreakOverlayWindow.Carregar(arquivo);
            var anel = new Border
            {
                Width = RetratoPx, Height = RetratoPx, CornerRadius = new CornerRadius(RetratoPx / 2),
                BorderBrush = PaletaBR.Pincel(PaletaBR.Destaque), BorderThickness = new Thickness(1.5),
                Background = PaletaBR.Pincel(PaletaBR.RetratoCentro), VerticalAlignment = VerticalAlignment.Center,
            };
            if (img != null)
            {
                var d = RetratoPx - 3;
                anel.Child = new Ellipse
                {
                    Width = d, Height = d,
                    Fill = new ImageBrush(img) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top },
                };
            }
            else
            {
                // sem o arquivo: a inicial do nome, como o cartao neutro do Compacto
                anel.Child = Texto(k.NomeSemArtigo.Substring(0, 1), 14, FontWeights.Bold, PaletaBR.Osso);
                ((TextBlock)anel.Child).HorizontalAlignment = HorizontalAlignment.Center;
            }
            return anel;
        }

        private static Border Pilula(Color corBorda, FrameworkElement miolo, double esquerda = 14, double altura = Altura, double espessura = Borda) => new Border
        {
            Height = altura, CornerRadius = new CornerRadius(altura / 2.0), BorderThickness = new Thickness(espessura),
            BorderBrush = PaletaBR.Pincel(corBorda), Background = PaletaBR.Pincel(PaletaBR.ComAlfa(fundo, 0.92)),
            Padding = new Thickness(esquerda, 0, 14, 0), Child = miolo, VerticalAlignment = VerticalAlignment.Bottom,
        };

        private static StackPanel Linha(params FrameworkElement[] filhos)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var f in filhos) s.Children.Add(f);
            return s;
        }

        private static TextBlock Texto(string t, double tam, FontWeight peso, Color cor, Thickness? margem = null)
        {
            var tb = new TextBlock
            {
                Text = t, FontFamily = fonte, FontSize = tam, FontWeight = peso, Foreground = PaletaBR.Pincel(cor),
                VerticalAlignment = VerticalAlignment.Center, Margin = margem ?? new Thickness(0),
            };
            Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
            return tb;
        }

        public static double Largura(FrameworkElement e)
        {
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return e.DesiredSize.Width;
        }
    }
}
