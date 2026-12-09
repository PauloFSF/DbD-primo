using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using System;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Linq;
using Application = System.Windows.Application;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;
using Size = System.Windows.Size;

namespace DBDOverlay.UI.Windows.Overlays
{
    public partial class StreakOverlayWindow : Window
    {
        public const int LarguraPadrao = 320, AlturaPadrao = 150;
        public int DefaultStyle { get; set; }
        public Rectangle CurrentRect { get; set; }

        // O que o retrato mostrou na ultima pintura: retrato | faltando | sem_killer | erro | oculto (o teste le)
        public string EstadoRetrato { get; private set; } = "oculto";

        private readonly bool aoVivo;

        // aoVivo=false: modo de teste (nao le posicao, nao escuta o controller, nao grava nada)
        public StreakOverlayWindow(bool aoVivo = true)
        {
            InitializeComponent();
            this.aoVivo = aoVivo;
            if (!aoVivo) return;
            SetBounds();
            StreakController.Instance.Mudou += (s, e) => PintarAgora();
            EstiloOverlay.Mudou += (s, e) => { TrocarArranjo(); };
            Core.WindowControllers.Streak.Killers.IdiomaDosNomesMudou += (s, e) => { TrocarArranjo(); PintarAgora(); }; // 3h-3b
            rodizio = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Core.Utils.ModoTeste.DiagRodizioMs ?? 1000) }; // 3h-8c: o teste acelera
            rodizio.Tick += (s, e) => PassoRodizio();
            rodizio.Start();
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
            if (mostrandoRanking) VoltarCartao(); // arrastou durante o ranking: o cartao volta pro lugar salvo
            SaveBounds();
        }

        public void SetOverlayVisible(bool isVisible)
        {
            if (!Settings.Default.StreakOverlayAberto) return;
            Visibility = isVisible ? Visibility.Visible : Visibility.Hidden;
        }

        public void MostrarMoldura(bool sim) => Moldura.BorderThickness = new Thickness(sim ? 2 : 0);

        // ---------- desenho ----------
        public void PintarAgora()
        {
            var c = StreakController.Instance;
            if (!EstiloOverlay.EhBR) { Pintar(c.Streak, c.Killer, c.ArquivoRetrato, Settings.Default.StreakMostrarContador, Settings.Default.StreakMostrarRetrato); return; }
            if (mostrandoRanking) PintarRanking(Recordes.Top(c.RecordesKiller), k => Killers.ProcurarRetrato(c.PastaRetratos, k));
            else PintarBR(c.Streak, c.Killer, c.ArquivoRetrato, Settings.Default.LayoutCartao, Settings.Default.StreakMostrarContador, Settings.Default.StreakMostrarRetrato);
        }

        // ---------- estilo BR (3h-3a) ----------
        // O que esta no BRHost agora: o cartao (Classico/Lateral) ou o ranking (o teste le)
        public CartaoBRBase CartaoAtual => BRHost.Content as CartaoBRBase;
        public RankingBR RankingAtual => BRHost.Content as RankingBR;

        // pb/wr/escala so valem no Compacto (3h-4a); null = os do app (recorde do killer, WR digitado, tamanho da configuracao)
        public CartaoBRBase PintarBR(StreakLogica s, Killer killer, string arquivo, string layout, bool mostrarContador, bool mostrarRetrato,
                                     int? pb = null, int? wr = null, double? escala = null, bool wrDoApp = true)
        {
            var img = arquivo == null ? null : Carregar(arquivo);
            var c = StreakController.Instance;
            var cartao = CriarCartao(layout, s, killer, arquivo, img, mostrarContador, mostrarRetrato,
                pb ?? c.PBDe(killer, s), wr ?? (wrDoApp ? c.WRDe(killer) : null), escala ?? CartaoCompacto.EscalaDe(Settings.Default.CompactoTamanho));
            MostrarBR(cartao);
            EstadoRetrato = cartao.EstadoRetrato;
            return cartao;
        }

        public RankingBR PintarRanking(System.Collections.Generic.IList<ItemRanking> itens, Func<Killer, string> achar)
        {
            var r = new RankingBR(itens, achar);
            MostrarBR(r);
            return r;
        }

        public static CartaoBRBase CriarCartao(string layout, StreakLogica s, Killer killer, string arquivo, BitmapSource img, bool contador, bool retrato, int pb, int? wr, double escala)
        {
            layout = EstiloOverlay.NormalizarLayout(layout);
            // 3h-7b: escala = a do usuario (1 = 100%); o cartao sai em px de 1080p x fator da peca x Tela (DIP por px de 1080p)
            var total = escala * Core.Utils.EscalaOverlay.Tela;
            if (EstiloOverlay.EhCompacto(layout)) return new CartaoCompacto(layout, s.Atual, pb, wr, killer, arquivo, img, contador, retrato, total * CartaoCompacto.FatorPeca);
            CartaoBRBase c;
            double f;
            if (layout == EstiloOverlay.Lateral) { c = new CartaoBRLateral(s.Atual, s.Recorde, killer, arquivo, img, contador, retrato); f = CartaoBRLateral.FatorPeca; }
            else { c = new CartaoBRClassico(s.Atual, s.Recorde, killer, arquivo, img, contador, retrato); f = CartaoBRClassico.FatorPeca; }
            c.LayoutTransform = new ScaleTransform(total * f, total * f);
            return c;
        }

        private void MostrarBR(FrameworkElement peca)
        {
            // o Compacto mora no canto de cima a ESQUERDA (referencia); os outros ficam presos a direita.
            // 3h-8c: o ranking fica do lado do ultimo cartao mostrado
            if (peca is CartaoBRBase) ultimoCompacto = peca is CartaoCompacto;
            BRVista.HorizontalAlignment = (peca is CartaoCompacto || (peca is RankingBR && ultimoCompacto)) ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            BRHost.Content = peca;
            BRVista.Visibility = Visibility.Visible;
            PrimoVista.Visibility = Visibility.Collapsed;
        }

        // Tamanho natural de uma peca (sem escala), pro tamanho padrao da janela
        public static Size TamanhoNatural(FrameworkElement peca)
        {
            peca.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return new Size(Math.Ceiling(peca.DesiredSize.Width), Math.Ceiling(peca.DesiredSize.Height));
        }

        // Tamanho padrao do cartao no estilo e layout da configuracao (o Primo continua 320x150)
        public static Size TamanhoPadraoCartao()
        {
            if (!EstiloOverlay.EhBR) return new Size(LarguraPadrao, AlturaPadrao);
            return TamanhoPadraoCartao(Settings.Default.LayoutCartao, CartaoCompacto.EscalaDe(Settings.Default.CompactoTamanho));
        }

        // Compacto: a largura do nome mais longo (The Skull Merchant) com streak e valores de 3 digitos, pra nenhum killer
        // passar da janela (a Viewbox encolheria o cartao calada); a altura nao muda com o nome
        public static Size TamanhoPadraoCartao(string layout, double escala)
        {
            var nenhum = new StreakLogica(888, 888);
            var k = EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(layout)) ? Killers.PorSlug(MaisLongo) : null;
            return TamanhoNatural(CriarCartao(layout, nenhum, k, null, null, true, true, 888, 888, escala));
        }

        // Trocou o estilo ou o layout: a janela vai pro tamanho padrao do arranjo novo, presa pelo canto de cima a direita
        private bool? eraCompacto; private double? ancoraGuardada; private double entradaLeft = double.NaN, entradaTop = double.NaN; // 3h-7b parte 3
        private double topoPedido = double.NaN; // 3h-8c parte 3

        public void TrocarArranjo()
        {
            if (!aoVivo) return;
            if (mostrandoRanking) RetanguloDoCartao(); // 3h-8c: com o ranking na tela, a conta (e o que se grava) parte do cartao
            mostrandoRanking = false; segundos = 0;
            var direita = Left + Width;
            // o Compacto fica preso a esquerda (mora no canto de cima a esquerda); os outros a direita
            var agoraCompacto = EstiloOverlay.EhBR && EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(Settings.Default.LayoutCartao));
            var antesCompacto = eraCompacto ?? (BRVista.Visibility == Visibility.Visible && ultimoCompacto); // 3h-8c: o ultimo CARTAO (o ranking pode estar na tela)
            // 3h-7b parte 3: trocou o lado da ancora (Compacto <-> Classico/Lateral) e a janela nao foi arrastada desde a ultima troca:
            // volta pra ancora guardada, senao a ida e volta faz a janela andar a diferenca de largura entre os arranjos
            double? volta = null;
            var parado = Math.Abs(Left - entradaLeft) < 0.5 && Math.Abs(Top - entradaTop) < 0.5; // nao foi arrastada desde a ultima troca
            if (antesCompacto != agoraCompacto)
            {
                if (parado) volta = ancoraGuardada;
                ancoraGuardada = antesCompacto ? Left : direita;
            }
            if (!parado || double.IsNaN(topoPedido)) topoPedido = Top; // 3h-8c parte 3: o topo que o usuario deixou
            var t = TamanhoPadraoCartao();
            Width = t.Width; Height = t.Height;
            if (!agoraCompacto) Left = ((volta ?? direita) - t.Width).Round();
            else if (volta.HasValue) Left = volta.Value.Round();
            // 3h-8c parte 3: a janela inteira fica dentro da tela (Compacto em 200,100 -> Classico dava x=-46). A ancora
            // guardada e o topo pedido continuam os de antes, entao a volta pro arranjo anterior devolve o lugar de antes.
            Top = topoPedido;
            var r = Core.Utils.PosicaoSalva.DentroDaTela(new Rect(Left, Top, Width, Height), new Rect(Left, Top, Width, Height));
            Left = r.X.Round(); Top = r.Y.Round();
            eraCompacto = agoraCompacto; entradaLeft = Left; entradaTop = Top;
            SaveBounds();
            PintarAgora();
        }

        // Rodizio cartao -> ranking (so no estilo BR, com a opcao ligada, com pelo menos 1 recorde e fora do modo mover).
        // O ranking ocupa o mesmo canto do cartao (3h-8c: Compacto em cima a esquerda, os outros em cima a direita), na mesma
        // escala, sem sair da tela; volta pro retangulo do cartao.
        public const int SegundosCartao = 30, SegundosRanking = 15;
        private DispatcherTimer rodizio;
        private bool mostrandoRanking;
        public bool MostrandoRanking => mostrandoRanking; // o teste le
        private bool ultimoCompacto; // 3h-8c: o ultimo cartao mostrado era o Compacto (lado da ancora do ranking)
        private int segundos;

        public const string MaisLongo = "the-skull-merchant";

        public static bool RodizioPode(bool ehBR, bool opcao, int recordes, bool movendo) => ehBR && opcao && recordes > 0 && !movendo;

        private void PassoRodizio()
        {
            var c = StreakController.Instance;
            bool pode = RodizioPode(EstiloOverlay.EhBR, Settings.Default.RankingRodizio, Recordes.Top(c.RecordesKiller).Count, c.CanBeMoved);
            if (!pode) { if (mostrandoRanking) VoltarCartao(); segundos = 0; return; }
            segundos++;
            if (!mostrandoRanking && segundos >= SegundosCartao) MostrarRanking();
            else if (mostrandoRanking && segundos >= SegundosRanking) VoltarCartao();
        }

        private void MostrarRanking()
        {
            segundos = 0; mostrandoRanking = true;
            var escala = Core.Utils.EscalaOverlay.Tela * Core.Utils.EscalaOverlay.Fator(Core.Utils.EscalaOverlay.Streak) * RankingBR.FatorPeca; // 3h-7b
            var c = StreakController.Instance;
            var cartao = new Rect(Left, Top, Width, Height);
            var r = PintarRanking(Recordes.Top(c.RecordesKiller), k => Killers.ProcurarRetrato(c.PastaRetratos, k));
            var t = TamanhoNatural(r);
            // 3h-8c: preso pelo canto do arranjo (Compacto: esquerda; os outros: direita) e inteiro dentro da tela do cartao
            double w = (t.Width * escala).Round(), h = (t.Height * escala).Round();
            var lugar = Core.Utils.PosicaoSalva.DentroDaTela(new Rect(ultimoCompacto ? cartao.Left : cartao.Right - w, cartao.Top, w, h), cartao);
            Width = w; Height = h; Left = lugar.X.Round(); Top = lugar.Y.Round();
        }

        private void VoltarCartao()
        {
            segundos = 0; mostrandoRanking = false;
            RetanguloDoCartao();
            PintarAgora();
        }

        private void RetanguloDoCartao() { Width = CurrentRect.Width; Height = CurrentRect.Height; Left = CurrentRect.X; Top = CurrentRect.Y; }

        // Tambem usado pelo modo de teste --teste-streak-desenho (mesma janela, sem mostrar)
        public void Pintar(StreakLogica s, Killer killer, string arquivo, bool mostrarContador, bool mostrarRetrato)
        {
            var plaq = KillerOverlayController.PlaquinhaBrush;
            var linha = Pincel("LinhaBrush");
            PrimoVista.Visibility = Visibility.Visible;
            BRVista.Visibility = Visibility.Collapsed;
            BRHost.Content = null;
            // nada ligado: mostra o contador, pra o overlay nao sumir calado
            if (!mostrarContador && !mostrarRetrato) mostrarContador = true;

            StreakCaixa.Visibility = mostrarContador ? Visibility.Visible : Visibility.Collapsed;
            StreakCaixa.Margin = new Thickness(mostrarRetrato ? 8 : 0, 0, 0, 0);
            StreakCaixa.Background = plaq;
            StreakCaixa.BorderBrush = s.Atual > 0 && s.Atual >= s.Recorde ? Palette.LataoBrush : linha;
            StreakRotulo.Text = "STREAK";
            StreakRotulo.Foreground = Palette.Texto2Brush;
            StreakNumero.Text = s.Atual.ToString();
            StreakNumero.Foreground = s.Atual > 0 ? Palette.LataoBrush : Palette.TextoBrush;
            RecordeTexto.Text = $"recorde {s.Recorde}";
            RecordeTexto.Foreground = Palette.Texto2Brush;

            RetratoCaixa.Visibility = mostrarRetrato ? Visibility.Visible : Visibility.Collapsed;
            if (!mostrarRetrato) { EstadoRetrato = "oculto"; RetratoImagem.Source = null; return; }
            RetratoCaixa.Background = plaq;
            RetratoCaixa.BorderBrush = linha;

            var img = arquivo == null ? null : Carregar(arquivo);
            RetratoImagem.Source = img;
            RetratoImagem.Visibility = img != null ? Visibility.Visible : Visibility.Collapsed;
            Cartao.Visibility = img != null ? Visibility.Collapsed : Visibility.Visible;
            if (img != null) { EstadoRetrato = "retrato"; return; }

            CartaoTitulo.Foreground = Palette.TextoBrush;
            CartaoKiller.Foreground = Palette.Texto2Brush;
            CartaoArquivo.Foreground = Palette.LataoBrush;
            if (killer == null)
            {
                EstadoRetrato = "sem_killer";
                CartaoTitulo.Text = "Nenhum killer escolhido";
                CartaoKiller.Text = "Escolha na aba Streak e retrato";
                CartaoArquivo.Text = string.Empty;
                return;
            }
            EstadoRetrato = arquivo == null ? "faltando" : "erro";
            CartaoTitulo.Text = arquivo == null ? "Retrato não encontrado" : "Retrato não abriu";
            CartaoKiller.Text = killer.NomeExibido;
            CartaoArquivo.Text = arquivo == null ? killer.ArquivoEsperado : Path.GetFileName(arquivo);
        }

        // Le o arquivo inteiro na hora e solta (o usuario pode trocar a imagem com o app aberto). Estragado: null.
        public static BitmapSource Carregar(string arquivo)
        {
            try
            {
                using (var f = File.OpenRead(arquivo))
                {
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    // 3h-8b: sem DecodePixelWidth. Decodificar em 300 px e reduzir de novo na tela borrava o retrato (medido no
                    // tmp\scripts_3h8\medir_3h8b.py); os retratos tem 512 px e cada cartao carrega um so
                    b.StreamSource = f;
                    b.EndInit();
                    b.Freeze();
                    return b;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static SolidColorBrush Pincel(string chave) => (SolidColorBrush)Application.Current.FindResource(chave);

        // ---------- posicao e tamanho ----------
        public void SaveBounds()
        {
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
            Settings.Default.StreakOverlayRect = $"{CurrentRect.X},{CurrentRect.Y},{CurrentRect.Width},{CurrentRect.Height}";
            Settings.Default.Save();
        }

        public void ResetBounds()
        {
            SetDefaultBounds();
            SaveBounds();
        }

        private void SetBounds()
        {
            var r = Settings.Default.StreakOverlayRect;
            if (Core.Utils.PosicaoSalva.Ler(r, "streak", out var salvo)) // 3h-8c: formato errado ou fora de toda tela -> padrao
            {
                CurrentRect = salvo;
                Width = CurrentRect.Width; Height = CurrentRect.Height;
                Left = CurrentRect.X; Top = CurrentRect.Y;
                // 3h-7b: no estilo BR o tamanho vem da escala (o retangulo salvo so da o lugar)
                if (EstiloOverlay.EhBR) { var t = TamanhoPadraoCartao(); Width = t.Width; Height = t.Height; }
                // 3h-8c: o retangulo guardado fica com o tamanho da escala, senao a volta do ranking traz o tamanho gravado
                CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
            }
            else SetDefaultBounds();
        }

        // Canto de cima, a direita da tela principal (o X1 fica em cima no meio)
        private void SetDefaultBounds()
        {
            var t = TamanhoPadraoCartao(); // 3h-3a: o tamanho do arranjo do estilo (Primo = 320x150)
            Width = t.Width; Height = t.Height;
            Left = (SystemParameters.PrimaryScreenWidth - t.Width - 16).Round();
            Top = 16;
            // 3h-7b: o Compacto nasce no canto de cima a esquerda, colado (a margem da nevoa ja esta no cartao)
            if (EstiloOverlay.EhBR && EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(Settings.Default.LayoutCartao))) { Left = 0; Top = 0; }
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), Width.Round(), Height.Round());
        }
    }
}
