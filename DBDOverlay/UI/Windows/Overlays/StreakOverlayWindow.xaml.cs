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
    // 3h-9b (item 2): o ranking no "Mover o overlay": janela propria com moldura, arrasta e grava StreakRankingPos ao soltar
    public sealed class RankingMoverWindow : Window
    {
        public RankingMoverWindow()
        {
            Title = Core.Utils.NomeApp.JanelaRanking; // 3h-10a (L1#1): o titulo mora no NomeApp e esta na lista de janelas do app
            Core.Utils.ArrastoLimitado.Ligar(this); // 3h-10a (item 4): a janela do ranking tambem
            WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; Topmost = true; ShowActivated = false; Cursor = Cursors.Hand;
            // quase transparente (e nao Transparent): o retangulo todo pega o clique, nao so o painel
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
            MouseLeftButtonDown += (s, e) => { Cursor = Cursors.SizeAll; DragMove(); };
            MouseLeftButtonUp += (s, e) => { Cursor = Cursors.Hand; Salvar(); };
        }

        public void Mostrar(RankingBR r, Rect lugar)
        {
            Content = new System.Windows.Controls.Border { BorderBrush = Palette.LataoBrush, BorderThickness = new Thickness(2),
                Child = new System.Windows.Controls.Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = r } };
            Width = lugar.Width; Height = lugar.Height; Left = lugar.X; Top = lugar.Y;
            if (!IsVisible) Show();
        }

        // o mesmo formato do cartao (x,y,largura,altura); a largura e a altura gravadas nao mandam (vem da escala)
        public void Salvar()
        {
            Settings.Default.StreakRankingPos = $"{Left.Round()},{Top.Round()},{Width.Round()},{Height.Round()}";
            Settings.Default.Save();
        }
    }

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
            Core.Utils.ArrastoLimitado.Ligar(this); // 3h-10a (item 4): o cartao
            this.aoVivo = aoVivo;
            if (!aoVivo) return;
            SetBounds();
            StreakController.Instance.Mudou += (s, e) => StreakMudou(); // 3h-9a (item 1)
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
            // 3h-10c (L1#6): puxar a borda no Mover redimensiona pelo laco de tamanho do Windows, que nao gera MouseLeftButtonUp
            // no conteudo; sem isto o CurrentRect ficava o de antes e o rodizio do ranking devolvia o cartao ao tamanho antigo
            if (aoVivo) System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle)?.AddHook(FimDoLaco);
        }

        private const int WM_EXITSIZEMOVE = 0x0232;
        private IntPtr FimDoLaco(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_EXITSIZEMOVE && StreakController.Instance.CanBeMoved)
            {
                if (mostrandoRanking) VoltarCartao(); // mesma regra do arrastar (OverlayMouseUp)
                SaveBounds();
            }
            return IntPtr.Zero;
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
            if (rankingMover != null) rankingMover.Visibility = Visibility; // 3h-9b
        }

        public void MostrarMoldura(bool sim) => Moldura.BorderThickness = new Thickness(sim ? 2 : 0);

        // ---------- desenho ----------
        public void PintarAgora()
        {
            var c = StreakController.Instance;
            if (!EstiloOverlay.EhBR) { Pintar(c.Streak, c.NoCartao, c.ArquivoRetrato, Settings.Default.StreakMostrarContador, Settings.Default.StreakMostrarRetrato); return; }
            if (mostrandoRanking) PintarRanking(Recordes.Top(c.RecordesKiller), k => Killers.ProcurarRetrato(c.PastaRetratos, k));
            else PintarBR(c.Streak, c.Killer, c.ArquivoRetrato, Settings.Default.LayoutCartao, Settings.Default.StreakMostrarContador, Settings.Default.StreakMostrarRetrato, nome: c.NoCartao);
        }

        // ---------- estilo BR (3h-3a) ----------
        // O que esta no BRHost agora: o cartao (Classico/Lateral) ou o ranking (o teste le)
        public CartaoBRBase CartaoAtual => BRHost.Content as CartaoBRBase;
        public RankingBR RankingAtual => BRHost.Content as RankingBR;

        // pb/wr/escala so valem no Compacto (3h-4a); null = os do app (recorde do killer, WR digitado, tamanho da configuracao)
        public CartaoBRBase PintarBR(StreakLogica s, Killer killer, string arquivo, string layout, bool mostrarContador, bool mostrarRetrato,
                                     int? pb = null, int? wr = null, double? escala = null, bool wrDoApp = true, Killer nome = null)
        {
            var img = arquivo == null ? null : Carregar(arquivo);
            var c = StreakController.Instance;
            // 3h-11 etapa 3: "nome" = de quem e o nome no cartao (StreakController.NoCartao); o BEST e o WR seguem o "killer"
            var cartao = CriarCartao(layout, s, nome ?? killer, arquivo, img, mostrarContador, mostrarRetrato,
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

        // 3h-9b: texto/foto/corPB null = os da configuracao (aba Streak); 1 = 100%
        public static CartaoBRBase CriarCartao(string layout, StreakLogica s, Killer killer, string arquivo, BitmapSource img, bool contador, bool retrato, int pb, int? wr, double escala,
                                               double? texto = null, double? foto = null, string corPB = null, string textoBest = null, double? tamanhoBest = null)
        {
            layout = EstiloOverlay.NormalizarLayout(layout);
            double tx = texto ?? PartesCartao.Texto, ft = foto ?? PartesCartao.Foto;
            var cor = PartesCartao.LerCor(corPB ?? Settings.Default.StreakCorPBest);
            // 3h-7b: escala = a do usuario (1 = 100%); o cartao sai em px de 1080p x fator da peca x Tela (DIP por px de 1080p)
            var total = escala * Core.Utils.EscalaOverlay.Tela;
            if (EstiloOverlay.EhCompacto(layout)) return new CartaoCompacto(layout, s.Atual, pb, wr, killer, arquivo, img, contador, retrato, total * CartaoCompacto.FatorPeca, tx, ft, cor,
                PartesCartao.TextoBest(textoBest ?? Settings.Default.StreakTextoBest), tamanhoBest ?? PartesCartao.TamanhoBest); // 3h-11 etapa 2
            CartaoBRBase c;
            double f;
            if (layout == EstiloOverlay.Lateral) { c = new CartaoBRLateral(s.Atual, s.Recorde, killer, arquivo, img, contador, retrato, tx, ft); f = CartaoBRLateral.FatorPeca; }
            else { c = new CartaoBRClassico(s.Atual, s.Recorde, killer, arquivo, img, contador, retrato, tx, ft); f = CartaoBRClassico.FatorPeca; }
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
        public static Size TamanhoPadraoCartao(string layout, double escala, double? texto = null, double? foto = null)
        {
            var nenhum = new StreakLogica(888, 888);
            var k = EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(layout)) ? Killers.PorSlug(MaisLongo) : null;
            var t = TamanhoNatural(CriarCartao(layout, nenhum, k, null, null, true, true, 888, 888, escala, texto, foto));
            if ((texto ?? PartesCartao.Texto) == 1 && (foto ?? PartesCartao.Foto) == 1)
            {
                // 100%: o tamanho de sempre. 3h-10c (L1#8): no Lateral o nome mais longo do idioma ("Negociante de Cranios")
                // passava da largura medida com "SEM KILLER" e a Viewbox encolhia o cartao inteiro; o nome longo so alarga a
                // janela quando nao cabe (no ingles e no Classico fica igual)
                if (EstiloOverlay.NormalizarLayout(layout) == EstiloOverlay.Lateral)
                    foreach (var slug in new[] { MaisLongo, OutroLongo })
                    {
                        var o = TamanhoNatural(CriarCartao(layout, nenhum, Killers.PorSlug(slug), null, null, true, true, 888, 888, escala, texto, foto));
                        t = new Size(Math.Max(t.Width, o.Width), Math.Max(t.Height, o.Height));
                    }
                if (MedeSurvivors(layout)) t = Maior(t, MaiorSurvivor(layout, escala, texto, foto)); // 3h-11 etapa 4
                return t;
            }
            // 3h-9b: com texto/foto mudados, o nome entra na largura em todo layout; vale o mais largo dos nomes longos
            if (MedeSurvivors(layout)) t = Maior(t, MaiorSurvivor(layout, escala, texto, foto)); // 3h-11 etapa 4 (texto/foto mudados)
            foreach (var slug in new[] { MaisLongo, OutroLongo })
            {
                var o = TamanhoNatural(CriarCartao(layout, nenhum, Killers.PorSlug(slug), null, null, true, true, 888, 888, escala, texto, foto));
                t = new Size(Math.Max(t.Width, o.Width), Math.Max(t.Height, o.Height));
            }
            return t;
        }

        // Trocou o estilo ou o layout: a janela vai pro tamanho padrao do arranjo novo, presa pelo canto de cima a direita
        private bool? eraCompacto; private double? ancoraGuardada; private double entradaLeft = double.NaN, entradaTop = double.NaN; // 3h-7b parte 3
        private double topoPedido = double.NaN; // 3h-8c parte 3

        public void TrocarArranjo()
        {
            if (!aoVivo) return;
            // 3h-8c: com o ranking na tela, a conta (e o que se grava) parte do cartao. 3h-11 p10: a conta e feita num
            // retangulo e a janela vai uma vez so pro lugar final (passar pelo cartao antigo mostrava o cartao de antes)
            var de = mostrandoRanking ? new Rect(CurrentRect.X, CurrentRect.Y, CurrentRect.Width, CurrentRect.Height) : new Rect(Left, Top, Width, Height);
            mostrandoRanking = false; segundos = 0;
            double esq = de.X, topo = de.Y;
            var direita = esq + de.Width;
            // o Compacto fica preso a esquerda (mora no canto de cima a esquerda); os outros a direita
            var agoraCompacto = EstiloOverlay.EhBR && EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(Settings.Default.LayoutCartao));
            var antesCompacto = eraCompacto ?? (BRVista.Visibility == Visibility.Visible && ultimoCompacto); // 3h-8c: o ultimo CARTAO (o ranking pode estar na tela)
            // 3h-7b parte 3: trocou o lado da ancora (Compacto <-> Classico/Lateral) e a janela nao foi arrastada desde a ultima troca:
            // volta pra ancora guardada, senao a ida e volta faz a janela andar a diferenca de largura entre os arranjos
            double? volta = null;
            var parado = Math.Abs(esq - entradaLeft) < 0.5 && Math.Abs(topo - entradaTop) < 0.5; // nao foi arrastada desde a ultima troca
            if (antesCompacto != agoraCompacto)
            {
                if (parado) volta = ancoraGuardada;
                ancoraGuardada = antesCompacto ? esq : direita;
            }
            if (!parado || double.IsNaN(topoPedido)) topoPedido = topo; // 3h-8c parte 3: o topo que o usuario deixou
            var t = TamanhoPadraoCartao();
            if (!agoraCompacto) esq = ((volta ?? direita) - t.Width).Round();
            else if (volta.HasValue) esq = volta.Value.Round();
            // 3h-8c parte 3: a janela inteira fica dentro da tela (Compacto em 200,100 -> Classico dava x=-46). A ancora
            // guardada e o topo pedido continuam os de antes, entao a volta pro arranjo anterior devolve o lugar de antes.
            var novo = new Rect(esq, topoPedido, t.Width, t.Height);
            var r = Core.Utils.PosicaoSalva.DentroDaTela(novo, novo);
            PorRetangulo(r.X.Round(), r.Y.Round(), t.Width, t.Height);
            eraCompacto = agoraCompacto; entradaLeft = Left; entradaTop = Top;
            SaveBounds();
            PintarAgora();
            if (rankingMover != null) MoverRanking(true); // 3h-9b: o ranking do modo mover acompanha estilo, layout e escala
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

        public const string MaisLongo = "the-skull-merchant", OutroLongo = "the-judgment";
        // 3h-11 etapa 4: o survivor de nome mais longo em letras (o teste e o OBS usam). A janela NAO usa so ele: no Lateral o mais
        // largo e "William 'Bill' Overbeck" (letra de largura diferente); por isso a janela mede os 55 survivors, uma vez por arranjo
        public static readonly string SurvivorLongo = Killers.Slug("Aestri Yazar & Baermar Uraz");
        private static readonly System.Collections.Generic.Dictionary<string, Size> maiorSurvivor = new System.Collections.Generic.Dictionary<string, Size>();
        public const double FolgaNomeLateral = 4;
        // So o teste do P1 (conferir_3h11b) liga: a janela volta a ser medida so pelos killers, pra comparar o desenho com o antes
        public static bool JanelaSoKillers;
        // 3h-11 etapa 4 parte 5: o Compacto volta a janela medida pelos killers (o nome de survivor que passa encolhe a letra,
        // CartaoCompacto); so o Classico e o Lateral medem os survivors
        public static bool MedeSurvivors(string layout) => StreakController.NomeSegueSurvivor && !JanelaSoKillers && !EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(layout));
        private static Size Maior(Size a, Size b) => new Size(Math.Max(a.Width, b.Width), Math.Max(a.Height, b.Height));
        public static Size MaiorSurvivor(string layout, double escala, double? texto, double? foto)
        {
            var chave = string.Join("|", EstiloOverlay.NormalizarLayout(layout), escala, texto ?? PartesCartao.Texto, foto ?? PartesCartao.Foto, Settings.Default.StreakTextoBest,
                                    PartesCartao.TamanhoBest, Core.Utils.EscalaOverlay.Tela, Killers.NomesEmIngles);
            if (maiorSurvivor.TryGetValue(chave, out var t)) return t;
            var cheio = new StreakLogica(888, 888); t = new Size(0, 0);
            foreach (var s in Survivors.Todos)
                t = Maior(t, TamanhoNatural(CriarCartao(layout, cheio, s, null, null, true, true, 888, 888, escala, texto, foto)));
            // 3h-11 etapa 4 parte 2: no Lateral, 4 px de sobra pro cartao mais largo (o corte do nome era o MaxWidth 220 do CartaoBRLateral, consertado na parte 3)
            if (EstiloOverlay.NormalizarLayout(layout) == EstiloOverlay.Lateral) t = new Size(t.Width + FolgaNomeLateral, t.Height);
            maiorSurvivor[chave] = t;
            return t;
        }

        public static bool RodizioPode(bool ehBR, bool opcao, int recordes, bool movendo) => ehBR && opcao && recordes > 0 && !movendo;

        private void PassoRodizio()
        {
            Passos++;
            var c = StreakController.Instance;
            bool pode = RodizioPode(EstiloOverlay.EhBR, Settings.Default.RankingRodizio, Recordes.Top(c.RecordesKiller).Count, c.CanBeMoved);
            if (!pode) { if (mostrandoRanking) VoltarCartao(); segundos = 0; return; }
            segundos++;
            if (!mostrandoRanking && segundos >= SegundosCartao) MostrarRanking();
            else if (mostrandoRanking && segundos >= SegundosRanking) VoltarCartao();
        }

        internal void MostrarRanking()
        {
            segundos = 0; mostrandoRanking = true;
            var c = StreakController.Instance;
            var cartao = new Rect(Left, Top, Width, Height);
            var r = PintarRanking(Recordes.Top(c.RecordesKiller), k => Killers.ProcurarRetrato(c.PastaRetratos, k));
            var t = TamanhoRanking(r);
            var lugar = LugarRanking(t.Width, t.Height, cartao);
            PorRetangulo(lugar.X.Round(), lugar.Y.Round(), t.Width, t.Height);
        }

        // 3h-11 p10: tamanho e posicao numa chamada so. Posto um por vez (Width, Height, Left, Top), cada um vira um
        // SetWindowPos, e o layout do conteudo novo roda no meio: a janela ficava >= 90 ms com o tamanho novo no canto
        // velho (o ranking nascia preso pelo lado errado, ou fora da tela, e so depois pulava pro lugar certo)
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr depois, int x, int y, int cx, int cy, uint flags);
        private const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;

        private void PorRetangulo(double x, double y, double w, double h)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            var alvo = PresentationSource.FromVisual(this)?.CompositionTarget;
            if (hwnd != IntPtr.Zero && alvo != null)
            {
                var m = alvo.TransformToDevice; // DIP -> pixel da tela
                SetWindowPos(hwnd, IntPtr.Zero, (int)Math.Round(x * m.M11), (int)Math.Round(y * m.M22),
                    (int)Math.Round(w * m.M11), (int)Math.Round(h * m.M22), SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            }
            // as propriedades ficam com os mesmos valores (a janela ja esta la; sem HWND, e so isto que vale)
            Width = w; Height = h; Left = x; Top = y;
        }

        // Tamanho do ranking na tela (3h-7b: a escala do streak)
        public static Size TamanhoRanking(RankingBR r)
        {
            var escala = Core.Utils.EscalaOverlay.Tela * Core.Utils.EscalaOverlay.Fator(Core.Utils.EscalaOverlay.Streak) * RankingBR.FatorPeca;
            var t = TamanhoNatural(r);
            return new Size((t.Width * escala).Round(), (t.Height * escala).Round());
        }

        // 3h-9b (item 2): o ranking tem lugar proprio (StreakRankingPos, gravado pelo "Mover o overlay"), inteiro dentro da tela.
        // Sem lugar salvo (ou salvo fora de toda tela): 3h-8c, preso pelo canto do arranjo (Compacto: esquerda; os outros:
        // direita) e inteiro dentro da tela do cartao
        public Rect LugarRanking(double w, double h, Rect cartao)
        {
            if (Core.Utils.PosicaoSalva.Ler(Settings.Default.StreakRankingPos, "ranking", out var salvo))
            {
                var r = new Rect(salvo.X, salvo.Y, w, h);
                return Core.Utils.PosicaoSalva.PeloMenosVisivel(r); // 3h-10a (item 4): o lugar que o usuario salvou pode sair da tela ate sobrar 40
            }
            return Core.Utils.PosicaoSalva.DentroDaTela(new Rect(ultimoCompacto ? cartao.Left : cartao.Right - w, cartao.Top, w, h), cartao);
        }

        // 3h-9b (item 2): no "Mover o overlay" o ranking aparece numa janela propria, que se arrasta sozinha e grava o lugar dele.
        // So no estilo BR com o rodizio ligado (senao o ranking nunca aparece). Fora do modo mover o ranking continua nesta
        // janela (o rodizio e o PNG do OBS nao mudam): ele so vai pro lugar dele quando aparece.
        private RankingMoverWindow rankingMover;
        public RankingMoverWindow RankingMover => rankingMover; // o teste le

        public void MoverRanking(bool sim)
        {
            if (!sim || !aoVivo || !EstiloOverlay.EhBR || !Settings.Default.RankingRodizio)
            {
                if (rankingMover != null) { rankingMover.Close(); rankingMover = null; }
                return;
            }
            var c = StreakController.Instance;
            var r = new RankingBR(Recordes.Top(c.RecordesKiller), k => Killers.ProcurarRetrato(c.PastaRetratos, k));
            var t = TamanhoRanking(r);
            var cartao = new Rect(CurrentRect.X, CurrentRect.Y, CurrentRect.Width, CurrentRect.Height);
            ultimoCompacto = EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(Settings.Default.LayoutCartao));
            var lugar = LugarRanking(t.Width, t.Height, cartao);
            if (rankingMover == null) rankingMover = new RankingMoverWindow { Owner = this };
            rankingMover.Mostrar(r, new Rect(lugar.X.Round(), lugar.Y.Round(), t.Width, t.Height));
        }

        internal void VoltarCartao()
        {
            segundos = 0; mostrandoRanking = false;
            RetanguloDoCartao();
            PintarAgora();
        }

        // 3h-9a (item 1): qualquer mudanca do streak (killer, venci, perdi, set, zerar) com o ranking na tela volta pro cartao
        // NA HORA; e a contagem dos 30 s do cartao recomeca, pra a mudanca ficar na tela antes do proximo ranking
        private void StreakMudou()
        {
            if (mostrandoRanking) VoltarCartao();
            else { segundos = 0; PintarAgora(); }
            // 3h-10b (L1#7): no Mover, a janela do ranking segue a chave "ranking" (liga/desliga) e a lista nova do streak
            if (aoVivo && StreakController.Instance.CanBeMoved) MoverRanking(true);
        }
        public int Segundos => segundos; // o teste le
        public int Passos { get; private set; } // passos do rodizio desde que abriu (o teste conta)

        private void RetanguloDoCartao() => PorRetangulo(CurrentRect.X, CurrentRect.Y, CurrentRect.Width, CurrentRect.Height);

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
                    // script de teste); os retratos tem 512 px e cada cartao carrega um so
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
            Settings.Default.StreakRankingPos = ""; // 3h-9b: "Restaurar" volta o ranking pro canto do cartao tambem
            SetDefaultBounds();
            SaveBounds();
            if (rankingMover != null) MoverRanking(true);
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
