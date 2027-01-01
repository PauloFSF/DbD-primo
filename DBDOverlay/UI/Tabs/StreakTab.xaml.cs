using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using UserControl = System.Windows.Controls.UserControl;
using MessageBox = System.Windows.MessageBox;

namespace DBDOverlay.UI.Tabs
{
    // Aba do streak e do retrato (etapa 3f). Tudo grava so na configuracao do usuario; nada vai pra rede e nada e baixado.
    public partial class StreakTabView : UserControl
    {
        private readonly Dictionary<ModifierKeys, string> modificadores = new Dictionary<ModifierKeys, string>
        {
            { ModifierKeys.None, "-Nenhum-" }, { ModifierKeys.Alt, "Alt" }, { ModifierKeys.Control, "Ctrl" }, { ModifierKeys.Shift, "Shift" },
        };
        private static readonly string[] atalhos = { "StreakVenci", "StreakPerdi", "RetratoProximo", "RetratoAnterior",
            "StreakMais", "StreakMenos", "StreakReset", "StreakSet", "StreakZerarRecorde", "FilaMais", "FilaMenos" };
        private bool carregando = true;
        // Itens do seletor de layout (nome na tela -> valor da configuracao); o modo de teste le esta mesma lista
        public static readonly IReadOnlyDictionary<string, string> Layouts = new Dictionary<string, string>
        {
            { "Clássico", EstiloOverlay.Classico }, { "Lateral", EstiloOverlay.Lateral },
            { "Compacto · fiel", EstiloOverlay.CompactoFiel }, { "Compacto · BR", EstiloOverlay.CompactoBR },
        };
        private static readonly IReadOnlyDictionary<string, string> layouts = Layouts;

        public StreakTabView()
        {
            InitializeComponent();
            // 3h-7b: controles simples (o painel novo e a 3h-7c). 3h-10c: entram como linha dos cartoes, no estilo dos outros
            // (o nome do streak no cartao Streak, o tamanho da fila no cartao Fila de pedidos); o que fazem e as chaves nao mudam
            ColocarControlesSimples();
            var s = Settings.Default;
            AbertoToggleButton.IsChecked = s.StreakOverlayAberto;
            ContadorToggleButton.IsChecked = s.StreakMostrarContador;
            RetratoToggleButton.IsChecked = s.StreakMostrarRetrato;
            RankingToggleButton.IsChecked = s.RankingRodizio;
            LayoutComboBox.ItemsSource = layouts.Keys.ToList();
            LayoutComboBox.SelectedIndex = layouts.Values.ToList().IndexOf(EstiloOverlay.NormalizarLayout(s.LayoutCartao));
            TamanhoSlider.Value = Math.Round(CartaoCompacto.EscalaDe(s.CompactoTamanho) * 100);
            TamanhoTextBlock.Text = $"{TamanhoSlider.Value:0}%";
            TextoSlider.Value = PartesCartao.Limitar(s.StreakTextoTamanho); TextoTextBlock.Text = $"{TextoSlider.Value:0}%"; // 3h-9b
            FotoSlider.Value = PartesCartao.Limitar(s.StreakFotoTamanho); FotoTextBlock.Text = $"{FotoSlider.Value:0}%";
            BestTextBox.Text = PartesCartao.TextoBest(s.StreakTextoBest); // 3h-11 etapa 2
            BestSlider.Value = PartesCartao.Limitar(s.StreakBestTamanho); BestTamanhoTextBlock.Text = $"{BestSlider.Value:0}%";
            MontarCoresPB();
            // o combo escondido so espelha a configuracao (os testes 3f/3g leem a lista); quem escolhe e a grade
            KillerComboBox.ItemsSource = new[] { "-Nenhum-" }.Concat(Killers.Todos.Select(k => k.NaLista)).ToList();
            KillerComboBox.SelectedIndex = Killers.Indice(s.RetratoKiller) + 1;
            MontarGrade();
            foreach (var a in atalhos)
            {
                var combo = (ComboBox)FindName(a + "ModificadorComboBox");
                combo.ItemsSource = modificadores.Values;
                var i = modificadores.Keys.ToList().IndexOf((ModifierKeys)(uint)s[a + "Modificador"]);
                combo.SelectedIndex = i < 0 ? 0 : i;
                ((TextBox)FindName(a + "TeclaTextBox")).Text = DueloTabView.NomeDaTecla((Keys)(uint)s[a + "Tecla"]);
            }
            WindowsServices.Instance.StreakOverlayMoveModeOff += (o, e) => MoverToggleButton.IsChecked = false;
            StreakController.Instance.Mudou += (o, e) => Atualizar();
            Atualizar();
            // 3h-5: fila de pedidos
            FilaBarraToggleButton.IsChecked = s.FilaBarraAberta;
            WindowsServices.Instance.FilaOverlayMoveModeOff += (o, e) => FilaMoverToggleButton.IsChecked = false;
            FilaController.Instance.Mudou += (o, e) => AtualizarFila();
            Killers.IdiomaDosNomesMudou += (o, e) => { MontarGrade(); Atualizar(); AtualizarFila(); MontarListaFila(); }; // 3h-3b
            AtualizarFila();
            MontarListaFila(); // 3h-10b (item 5)
            // 3h-10b (item 1/2-A): o "Esconder da minha tela" e a mesma chave do "So no OBS" das Configuracoes
            OcultarToggleButton.IsChecked = Core.Utils.EscalaOverlay.Oculto;
            Core.Utils.EscalaOverlay.OcultarMudou += () => { var a = carregando; carregando = true; OcultarToggleButton.IsChecked = Core.Utils.EscalaOverlay.Oculto; carregando = a; };
            carregando = false;
        }

        private void Ocultar_Mudou(object sender, RoutedEventArgs e)
        {
            if (carregando) return;
            bool sim = OcultarToggleButton.IsChecked == true;
            if (Core.Utils.EscalaOverlay.Oculto != sim) Core.Utils.EscalaOverlay.DefinirOculto(sim);
        }

        // ---------- 3h-10b (item 5): killer da fila, separado do killer do streak ----------
        private readonly List<Button> filaKillers = new List<Button>();
        public string FilaEscolhido { get; private set; } = string.Empty; // slug; vazio = nenhum
        public IReadOnlyList<Button> FilaKillers => filaKillers; // o teste le
        // 3h-11 etapa 3: os cartoes de survivor das duas grades, em listas proprias (as dos killers nao mudam)
        private readonly List<Button> filaSurvivors = new List<Button>(), cartoesSurvivors = new List<Button>();
        public IReadOnlyList<Button> FilaSurvivors => filaSurvivors;
        public IReadOnlyList<Button> CartoesSurvivors => cartoesSurvivors;
        public bool GradeEmSurvivors { get; private set; }
        public bool FilaEmSurvivors { get; private set; }
        private string dicaEscolhido; // a dica do XAML do KillerEscolhidoTextBlock (3h-11 etapa 3 parte 4)
        public string MarcadoSurvivor => cartoesSurvivors.Where(b => b.BorderBrush == MarcaBrush).Select(b => (string)b.Tag).FirstOrDefault();
        public int CartoesSurvivorsMarcados => cartoesSurvivors.Count(b => b.BorderBrush == MarcaBrush);
        public int CartoesSurvivorsVisiveis => cartoesSurvivors.Count(b => b.Visibility == Visibility.Visible);

        private void GradeModo_Click(object sender, RoutedEventArgs e) => MostrarSurvivorsNaGrade(sender == GradeModoSurvivors);
        private void FilaModo_Click(object sender, RoutedEventArgs e) => MostrarSurvivorsNaFila(sender == FilaModoSurvivors);

        public void MostrarSurvivorsNaGrade(bool sim)
        {
            GradeEmSurvivors = sim;
            GradePanel.Visibility = sim ? Visibility.Collapsed : Visibility.Visible;
            GradeSurvivorsPanel.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
            BuscaDicaTextBlock.Text = sim ? "Buscar survivor" : "Buscar killer";
            GradeTituloTextBlock.Text = sim ? "Survivor" : "Killer"; // 3h-11 etapa 3 parte 4
            MarcarModo(GradeModoKillers, GradeModoSurvivors, sim);
            Buscar(); MarcarGrade();
        }

        public void MostrarSurvivorsNaFila(bool sim)
        {
            FilaEmSurvivors = sim;
            FilaKillersPanel.Visibility = sim ? Visibility.Collapsed : Visibility.Visible;
            FilaSurvivorsPanel.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
            FilaBuscaDicaTextBlock.Text = sim ? "Buscar survivor pra fila" : "Buscar killer pra fila";
            MarcarModo(FilaModoKillers, FilaModoSurvivors, sim);
            BuscarNaFila(false); MarcarFila();
        }

        private static void MarcarModo(Button killers, Button survivors, bool emSurvivors)
        {
            foreach (var (b, ativo) in new[] { (killers, !emSurvivors), (survivors, emSurvivors) })
            {
                b.BorderBrush = ativo ? MarcaBrush : SemMarcaBrush;
                b.Background = PaletaBR.Pincel(ativo ? PaletaBR.PainelCima : PaletaBR.PainelBaixo);
                if (b.Content is TextBlock t) t.Foreground = PaletaBR.Pincel(ativo ? PaletaBR.Osso : PaletaBR.Rotulo);
            }
        }

        // 3h-10c: o "Nome do streak" e o "Tamanho da fila de pedidos" vinham soltos no topo da aba, com o visual da v1.1.
        // Os controles sao os mesmos (mesmos eventos e chaves, de EscalaOverlay); so mudam de lugar e de estilo.
        private void ColocarControlesSimples()
        {
            var nome = (StackPanel)Core.Utils.EscalaOverlay.ControleNomeStreak();
            var caixa = nome.Children.OfType<TextBox>().First(); nome.Children.Clear();
            caixa.SetResourceReference(FrameworkElement.StyleProperty, "TextBoxInputStyle"); /* tema */ caixa.Height = 30; caixa.Width = 160; caixa.VerticalContentAlignment = VerticalAlignment.Center;
            var cartaoStreak = LinhaDoCartao(AbertoToggleButton, out var iStreak);
            cartaoStreak.Children.Insert(iStreak + 3, LinhaCfg("Nome do streak", "ex.: 4K; vazio = some", caixa)); // depois de "Mostrar o streak"

            var fila = (StackPanel)Core.Utils.EscalaOverlay.Controle(Core.Utils.EscalaOverlay.Fila, "Tamanho da fila de pedidos");
            var sl = fila.Children.OfType<Slider>().First(); var valor = fila.Children.OfType<TextBlock>().Last(); fila.Children.Clear();
            sl.SetResourceReference(FrameworkElement.StyleProperty, "Horizontal_Slider"); sl.Width = 170;
            valor.TextAlignment = TextAlignment.Right; valor.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTextoBrush");
            var cartaoFila = LinhaDoCartao(FilaBarraToggleButton, out var iFila);
            var linha = LinhaCfg("Tamanho da barra da fila", "100% = como sempre foi", sl, valor);
            linha.Tag = fila.Tag; // "escala:fila", como antes
            cartaoFila.Children.Insert(iFila, linha); // logo antes de "Barra da fila"
        }

        // O painel do cartao e a posicao da linha (Border) onde o controle mora
        private StackPanel LinhaDoCartao(FrameworkElement controle, out int indice)
        {
            DependencyObject filho = controle, pai = LogicalTreeHelper.GetParent(controle);
            while (!(pai is StackPanel sp && sp.Parent is Border b && b.Parent == StreakSecoes))
            { filho = pai; pai = LogicalTreeHelper.GetParent(pai); }
            var painel = (StackPanel)pai; indice = painel.Children.IndexOf((UIElement)filho);
            return painel;
        }

        // Linha no estilo dos cartoes: titulo e descricao a esquerda, os controles a direita
        private Border LinhaCfg(string titulo, string descricao, params FrameworkElement[] controles)
        {
            var direita = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(direita, Dock.Right);
            foreach (var c in controles) { c.VerticalAlignment = VerticalAlignment.Center; direita.Children.Add(c); }
            var esquerda = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            esquerda.Children.Add(new TextBlock { Text = titulo }.Ref(FrameworkElement.StyleProperty, "CfgRotuloStyle"));
            esquerda.Children.Add(new TextBlock { Text = descricao }.Ref(FrameworkElement.StyleProperty, "CfgDescricaoStyle"));
            var dp = new DockPanel(); dp.Children.Add(direita); dp.Children.Add(esquerda);
            return new Border { Child = dp }.Ref(FrameworkElement.StyleProperty, "CfgLinhaStyle");
        }

        // 3h-10d: a mesma grade de retratos do cartao Killer (CriarCartao), na mesma ordem e sem o "Sem killer";
        // o clique escolhe so o killer da fila (FilaEscolhido), nunca o do streak
        private void MontarListaFila()
        {
            FilaKillersPanel.Children.Clear(); filaKillers.Clear();
            var pasta = StreakController.Instance.PastaRetratos;
            foreach (var k in Killers.Todos)
            {
                var b = CriarCartao(k.Slug, k.NomeExibido, Killers.ProcurarRetrato(pasta, k), Killers.NomesEmIngles ? k.NomePt : k.NomeEn,
                                    (o, e) => EscolherNaFila((string)((Button)o).Tag));
                b.Name = "FilaKiller";
                filaKillers.Add(b); FilaKillersPanel.Children.Add(b);
            }
            FilaSurvivorsPanel.Children.Clear(); filaSurvivors.Clear();
            foreach (var s in Survivors.Todos)
            {
                var b = CriarCartao(s.Slug, s.NomeExibido, Survivors.ProcurarRetrato(pasta, s), s.NomeEn, (o, e) => EscolherNaFila((string)((Button)o).Tag));
                b.Name = "FilaSurvivor"; b.ToolTip = s.NomeEn;
                filaSurvivors.Add(b); FilaSurvivorsPanel.Children.Add(b);
            }
            MarcarModo(FilaModoKillers, FilaModoSurvivors, FilaEmSurvivors);
            BuscarNaFila(false);
            MarcarFila();
        }

        public void EscolherNaFila(string slug)
        {
            FilaEscolhido = Survivors.PersonagemPorSlug(slug) == null ? string.Empty : slug; // 3h-11 etapa 3: survivor tambem
            FilaController.EscolhidoNaFila = FilaEscolhido; // 3h-11 (item 1): o atalho da fila usa quando o killer do streak nao esta nela
            MarcarFila();
        }

        private void MarcarFila()
        {
            Button marcado = null;
            foreach (var b in filaKillers.Concat(filaSurvivors))
            {
                bool sim = (string)b.Tag == FilaEscolhido;
                b.BorderBrush = sim ? MarcaBrush : SemMarcaBrush;
                if (sim) marcado = b;
            }
            RolarAte(FilaKillersScroll, FilaEmSurvivors ? FilaSurvivorsPanel : FilaKillersPanel, marcado);
            var k = Survivors.PersonagemPorSlug(FilaEscolhido);
            FilaEscolhidoTextBlock.Text = k == null ? "Killer da fila: nenhum (escolha na lista)"
                : Survivors.Eh(k) ? $"Survivor da fila: {k.NomeExibido}" : $"Killer da fila: {k.NomeExibido}";
        }

        // Filtra pelo nome (PT ou EN, sem acento); sobrou um so, ele ja fica escolhido (quem digita "nurse" nao precisa clicar)
        private void BuscarNaFila(bool escolherSeUm)
        {
            var texto = FilaBuscaTextBox.Text;
            var vistos = new List<Button>();
            foreach (var b in filaKillers.Concat(filaSurvivors))
            {
                bool ve = Combina(texto, Survivors.PersonagemPorSlug((string)b.Tag));
                b.Visibility = ve ? Visibility.Visible : Visibility.Collapsed;
                if (ve && filaSurvivors.Contains(b) == FilaEmSurvivors) vistos.Add(b); // 3h-11 etapa 3: so conta o lado que aparece
            }
            FilaBuscaDicaTextBlock.Visibility = texto.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (escolherSeUm && vistos.Count == 1) EscolherNaFila((string)vistos[0].Tag);
        }

        private void FilaBusca_TextChanged(object sender, TextChangedEventArgs e) { if (FilaKillersPanel != null) BuscarNaFila(true); }
        private void FilaBusca_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) FilaAdicionar_Click(sender, e); }

        // Placar da aba, killer escolhido (o atalho pode ter trocado) e onde o retrato e procurado
        private void Atualizar()
        {
            var c = StreakController.Instance;
            AgoraTextBlock.Text = $"Streak {c.Streak.Atual}   ·   Recorde {c.Streak.Recorde}";
            var antes = carregando;
            carregando = true;
            KillerComboBox.SelectedIndex = Killers.Indice(Settings.Default.RetratoKiller) + 1;
            carregando = antes;
            ArquivoTextBlock.Text = TextoArquivo(c.Killer, c.PastaRetratos, c.ArquivoRetrato);
            if (c.PastaRetratos != pastaDaGrade) { MontarGrade(); MontarListaFila(); } // 3h-10d: a grade da fila le a mesma pasta
            MarcarGrade();
            if (!WRTextBox.IsKeyboardFocused) WRTextBox.Text = c.WRDe(c.Killer)?.ToString() ?? string.Empty;
            WRTextBox.IsEnabled = c.Killer != null;
        }

        // ---------- 3h-4b: grade de retratos ----------
        // Cartao marcado: moldura aco (PaletaBR.Destaque); os outros: moldura da linha, mesma espessura (o cartao nao pula)
        public static readonly SolidColorBrush MarcaBrush = PaletaBR.Pincel(PaletaBR.Destaque);
        public static readonly SolidColorBrush SemMarcaBrush = PaletaBR.Pincel(PaletaBR.Linha);
        private const int RetratoPx = 64;
        private string pastaDaGrade;
        private readonly List<Button> cartoes = new List<Button>();
        public IReadOnlyList<Button> Cartoes => cartoes;
        // slug do cartao com a moldura de marca (lido da tela, nao da configuracao), ou null se nenhum
        public string Marcado => cartoes.Where(b => b.BorderBrush == MarcaBrush).Select(b => (string)b.Tag).FirstOrDefault();
        public int CartoesMarcados => cartoes.Count(b => b.BorderBrush == MarcaBrush);
        public int CartoesVisiveis => cartoes.Count(b => b.Visibility == Visibility.Visible);

        // Um cartao "Sem killer" e um por killer, na ordem da lista. Retrato lido da pasta; sem arquivo, cartao com o nome
        private void MontarGrade()
        {
            var pasta = StreakController.Instance.PastaRetratos;
            pastaDaGrade = pasta;
            GradePanel.Children.Clear();
            cartoes.Clear();
            Adicionar(string.Empty, "Sem killer", null, "Sem killer");
            foreach (var k in Killers.Todos) Adicionar(k.Slug, k.NomeExibido, Killers.ProcurarRetrato(pasta, k), Killers.NomesEmIngles ? k.NomePt : k.NomeEn);
            // 3h-11 etapa 3: a grade dos survivors (o clique so troca a foto do cartao)
            GradeSurvivorsPanel.Children.Clear(); cartoesSurvivors.Clear();
            void Surv(string slug, string nome, string arquivo)
            {
                var b = CriarCartao(slug, nome, arquivo, nome, (o, e) => StreakController.Instance.EscolherSurvivor((string)((Button)o).Tag));
                b.ToolTip = slug.Length == 0 ? "Sem survivor: a foto volta a ser a do killer" : nome + " (só a foto; o streak e o BEST são os do killer)";
                cartoesSurvivors.Add(b); GradeSurvivorsPanel.Children.Add(b);
            }
            Surv(string.Empty, "Sem survivor", null);
            foreach (var s in Survivors.Todos) Surv(s.Slug, s.NomeExibido, Survivors.ProcurarRetrato(pasta, s));
            if (StreakController.Instance.Survivor != null && !GradeEmSurvivors) { GradeEmSurvivors = true; GradePanel.Visibility = Visibility.Collapsed; GradeSurvivorsPanel.Visibility = Visibility.Visible; BuscaDicaTextBlock.Text = "Buscar survivor"; GradeTituloTextBlock.Text = "Survivor"; }
            MarcarModo(GradeModoKillers, GradeModoSurvivors, GradeEmSurvivors);
            Buscar();
            MarcarGrade();
        }

        private void Adicionar(string slug, string nome, string arquivo, string nomeCartao)
        {
            var b = CriarCartao(slug, nome, arquivo, nomeCartao, Cartao_Click);
            cartoes.Add(b);
            GradePanel.Children.Add(b);
        }

        // 3h-10d: o cartao (retrato + nome embaixo; sem arquivo, o nome no lugar da foto) e o mesmo nas duas grades, a do streak e a da fila
        private Button CriarCartao(string slug, string nome, string arquivo, string nomeCartao, RoutedEventHandler clique)
        {
            var miolo = new Grid { Width = RetratoPx, Height = RetratoPx };
            miolo.Background = new RadialGradientBrush(PaletaBR.RetratoCentro, PaletaBR.RetratoBorda);
            var img = arquivo == null ? null : Carregar(arquivo);
            if (img != null) miolo.Children.Add(new Image { Source = img, Stretch = Stretch.Uniform });
            else miolo.Children.Add(new TextBlock
            {
                Text = nomeCartao, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 11, FontWeight = FontWeights.Bold,
                Foreground = PaletaBR.Pincel(PaletaBR.Osso), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 3, 0),
            });
            var pilha = new StackPanel();
            pilha.Children.Add(miolo);
            pilha.Children.Add(new TextBlock
            {
                Text = nome, FontSize = 10, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Width = RetratoPx, Margin = new Thickness(0, 3, 0, 0), Foreground = PaletaBR.Pincel(PaletaBR.Rotulo),
            });
            var b = new Button
            {
                Template = (ControlTemplate)FindResource("CartaoKillerTemplate"), Content = pilha, Tag = slug, Margin = new Thickness(3),
                Background = PaletaBR.Pincel(PaletaBR.PainelBaixo), BorderBrush = SemMarcaBrush, BorderThickness = new Thickness(2),
                Cursor = System.Windows.Input.Cursors.Hand, ToolTip = slug.Length == 0 ? "Sem killer: o overlay mostra só o streak" : nome + " (" + nomeCartao + ")",
                Focusable = false,
            };
            b.Click += clique;
            return b;
        }

        private static BitmapImage Carregar(string arquivo)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(arquivo);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.DecodePixelWidth = RetratoPx * 2;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch (Exception) { return null; } // arquivo estragado: fica o cartao com o nome
        }

        // A marca segue a configuracao (clique, atalho de proximo/anterior ou o que for); o marcado aparece na grade
        private void MarcarGrade()
        {
            var slug = Settings.Default.RetratoKiller ?? string.Empty;
            if (Killers.PorSlug(slug) == null) slug = string.Empty;
            Button marcado = null;
            foreach (var b in cartoes)
            {
                bool sim = (string)b.Tag == slug;
                b.BorderBrush = sim ? MarcaBrush : SemMarcaBrush;
                if (sim) marcado = b;
            }
            var k = Killers.PorSlug(slug);
            KillerEscolhidoTextBlock.Text = k == null ? "Sem killer escolhido" : $"Escolhido: {k.NaLista}";
            // 3h-11 etapa 3: a marca dos survivors segue a foto; com survivor, o texto diz de quem e a foto e de quem e o streak
            var sv = StreakController.Instance.Survivor; var slugSv = sv?.Slug ?? string.Empty; Button marcadoSv = null;
            foreach (var b in cartoesSurvivors)
            {
                bool sim = (string)b.Tag == slugSv;
                b.BorderBrush = sim ? MarcaBrush : SemMarcaBrush;
                if (sim) marcadoSv = b;
            }
            if (sv != null) KillerEscolhidoTextBlock.Text = $"Foto: {sv.NomeEn} · streak de {(k == null ? "nenhum killer" : k.NomeExibido)}";
            // 3h-11 etapa 3 parte 4: a linha so tem a largura entre os botoes e a busca; o texto inteiro fica na dica (o corte com "..." so quando nao cabe)
            if (dicaEscolhido == null) dicaEscolhido = KillerEscolhidoTextBlock.ToolTip as string ?? string.Empty;
            KillerEscolhidoTextBlock.ToolTip = KillerEscolhidoTextBlock.Text + "\n" + dicaEscolhido;
            if (GradeEmSurvivors) { RolarAte(GradeScroll, GradeSurvivorsPanel, marcadoSv); return; }
            RolarAte(GradeScroll, GradePanel, marcado);
        }

        // rola so a grade (BringIntoView rolaria a aba inteira junto); 3h-10d: usado pelas duas grades
        private static void RolarAte(ScrollViewer sv, System.Windows.Controls.Panel grade, Button marcado)
        {
            if (marcado != null && marcado.IsVisible && sv.IsLoaded)
            {
                var y = marcado.TransformToAncestor(grade).Transform(new System.Windows.Point(0, 0)).Y;
                if (y < sv.VerticalOffset || y + marcado.ActualHeight > sv.VerticalOffset + sv.ViewportHeight)
                    sv.ScrollToVerticalOffset(Math.Max(0, y - 4));
            }
        }

        private void Cartao_Click(object sender, RoutedEventArgs e) => StreakController.Instance.EscolherKiller((string)((Button)sender).Tag);

        // Busca sem acento e sem maiuscula, no nome em portugues e em ingles ("enferm", "nurse", "the nurse")
        public static bool Combina(string busca, Killer k)
        {
            var q = Killers.Slug(busca);
            if (q.Length == 0) return true;
            return k != null && (Killers.Slug(k.NomePt).Contains(q) || Killers.Slug(k.NomeEn).Contains(q));
        }

        private void Buscar()
        {
            var texto = BuscaTextBox.Text;
            foreach (var b in cartoes)
            {
                var slug = (string)b.Tag;
                bool ve = slug.Length == 0 ? Killers.Slug(texto).Length == 0 : Combina(texto, Killers.PorSlug(slug));
                b.Visibility = ve ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var b in cartoesSurvivors) // 3h-11 etapa 3
            {
                var slug = (string)b.Tag;
                bool ve = slug.Length == 0 ? Killers.Slug(texto).Length == 0 : Combina(texto, Survivors.PorSlug(slug));
                b.Visibility = ve ? Visibility.Visible : Visibility.Collapsed;
            }
            BuscaDicaTextBlock.Visibility = texto.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            BuscaVaziaTextBlock.Text = GradeEmSurvivors ? "Nenhum survivor com esse nome" : "Nenhum killer com esse nome"; // 3h-11 etapa 4
            BuscaVaziaTextBlock.Visibility = (GradeEmSurvivors ? CartoesSurvivorsVisiveis : CartoesVisiveis) == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Busca_TextChanged(object sender, TextChangedEventArgs e) { if (GradePanel != null) Buscar(); }

        public static string TextoArquivo(Killer k, string pasta, string achado)
        {
            if (k == null) return $"Pasta: {pasta}";
            if (achado != null) return $"Retrato encontrado: {achado}";
            return $"Retrato não encontrado. O app procura {Path.Combine(pasta, k.ArquivoEsperado)} (ou .jpg, ou {k.ArquivoWiki})";
        }

        private void Gravar(Action mudar)
        {
            if (carregando) return;
            mudar();
            Settings.Default.Save();
            StreakController.Instance.Avisar();
        }

        private void Toggle_Mudou(object sender, RoutedEventArgs e)
        {
            if (sender == AbertoToggleButton)
            {
                bool sim = AbertoToggleButton.IsChecked == true;
                Gravar(() =>
                {
                    Settings.Default.StreakOverlayAberto = sim;
                    if (sim) { StreakController.Overlay.Show(); StreakController.Overlay.Visibility = Visibility.Visible; }
                    else { MoverToggleButton.IsChecked = false; if (StreakController.OverlayCriado) StreakController.Overlay.Hide(); }
                });
            }
            else if (sender == ContadorToggleButton) Gravar(() => Settings.Default.StreakMostrarContador = ContadorToggleButton.IsChecked == true);
            else if (sender == RetratoToggleButton) Gravar(() => Settings.Default.StreakMostrarRetrato = RetratoToggleButton.IsChecked == true);
            else if (sender == RankingToggleButton) Gravar(() => Settings.Default.RankingRodizio = RankingToggleButton.IsChecked == true);
        }

        // 3h-3a: Classico | Lateral; a janela do overlay vai pro tamanho do layout novo
        private void Layout_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (carregando || !(LayoutComboBox.SelectedItem is string nome)) return;
            Settings.Default.LayoutCartao = layouts[nome];
            Settings.Default.Save();
            if (StreakController.OverlayCriado) StreakController.Overlay.TrocarArranjo();
        }

        // 3h-4a: tamanho do Compacto em %; a janela do overlay vai pro tamanho novo
        private void Tamanho_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TamanhoTextBlock != null) TamanhoTextBlock.Text = $"{TamanhoSlider.Value:0}%";
            if (carregando) return;
            Core.Utils.EscalaOverlay.Definir(Core.Utils.EscalaOverlay.Streak, (int)Math.Round(TamanhoSlider.Value)); // 3h-7b: todos os layouts do streak
        }

        // 3h-9b (itens 3 e 7): tamanho do texto e da foto do cartao, separados do tamanho do cartao; a janela vai pro tamanho novo
        private void Texto_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TextoTextBlock != null) TextoTextBlock.Text = $"{TextoSlider.Value:0}%";
            if (carregando) return;
            DefinirParte(true, (int)Math.Round(TextoSlider.Value));
        }

        private void Foto_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (FotoTextBlock != null) FotoTextBlock.Text = $"{FotoSlider.Value:0}%";
            if (carregando) return;
            DefinirParte(false, (int)Math.Round(FotoSlider.Value));
        }

        public static void DefinirParte(bool texto, int porcento)
        {
            var s = Settings.Default;
            var p = PartesCartao.Limitar(porcento);
            if ((texto ? s.StreakTextoTamanho : s.StreakFotoTamanho) == p) return;
            if (texto) s.StreakTextoTamanho = p; else s.StreakFotoTamanho = p;
            s.Save();
            if (StreakController.OverlayCriado) StreakController.Overlay.TrocarArranjo();
        }

        // 3h-9b (item 8): cor do P. BEST: 8 prontas, #RRGGBB livre e "Padrao" (a cor de sempre do layout)
        private void MontarCoresPB()
        {
            CorPBPainel.Children.Clear();
            for (int i = 0; i < PartesCartao.Cores.Length; i++)
            {
                var hex = PartesCartao.Cores[i];
                var b = new Button { Width = 22, Height = 22, Margin = new Thickness(0, 0, 4, 0), Tag = hex, ToolTip = PartesCartao.Nomes[i] + " " + hex, Cursor = System.Windows.Input.Cursors.Hand,
                    Background = new SolidColorBrush(PartesCartao.LerCor(hex).Value), BorderThickness = new Thickness(1), BorderBrush = Brushes.Black };
                b.Template = CorTemplate();
                b.Click += (o, e) => DefinirCorPB(hex);
                CorPBPainel.Children.Add(b);
            }
            CorPBTextBox.Text = PartesCartao.LerCor(Settings.Default.StreakCorPBest) is Color c ? PartesCartao.Hex(c) : "";
        }

        private static ControlTemplate CorTemplate()
        {
            var t = new ControlTemplate(typeof(Button));
            var f = new FrameworkElementFactory(typeof(Border));
            f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            f.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            f.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            f.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            t.VisualTree = f;
            return t;
        }

        // texto vazio ou "Padrao" = a cor do layout; cor invalida nao muda nada (a caixa volta pra cor salva)
        public void DefinirCorPB(string texto)
        {
            var c = PartesCartao.LerCor(texto);
            if (c == null && !string.IsNullOrWhiteSpace(texto)) { CorPBTextBox.Text = PartesCartao.LerCor(Settings.Default.StreakCorPBest) is Color v ? PartesCartao.Hex(v) : ""; return; }
            Settings.Default.StreakCorPBest = c.HasValue ? PartesCartao.Hex(c.Value) : "";
            Settings.Default.Save();
            CorPBTextBox.Text = c.HasValue ? PartesCartao.Hex(c.Value) : "";
            if (StreakController.OverlayCriado) StreakController.Overlay.PintarAgora();
        }

        private void CorPBPadrao_Click(object sender, RoutedEventArgs e) => DefinirCorPB("");
        private void CorPB_Gravar(object sender, RoutedEventArgs e) => DefinirCorPB(CorPBTextBox.Text);
        private void CorPB_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) DefinirCorPB(CorPBTextBox.Text); }

        // 3h-11 etapa 2 (item 3): texto da caixa do BEST (vazio = BEST) e o tamanho dele; a janela vai pro tamanho novo
        public static void DefinirTextoBest(string texto)
        {
            var t = (texto ?? "").Trim();
            var v = t.Length == 0 ? "" : PartesCartao.TextoBest(t);
            if (Settings.Default.StreakTextoBest == v) return;
            Settings.Default.StreakTextoBest = v;
            Settings.Default.Save();
            if (StreakController.OverlayCriado) StreakController.Overlay.TrocarArranjo();
        }

        public static void DefinirTamanhoBest(int porcento)
        {
            var p = PartesCartao.Limitar(porcento);
            if (Settings.Default.StreakBestTamanho == p) return;
            Settings.Default.StreakBestTamanho = p;
            Settings.Default.Save();
            if (StreakController.OverlayCriado) StreakController.Overlay.TrocarArranjo();
        }

        private void GravarBest(string texto) { DefinirTextoBest(texto); BestTextBox.Text = PartesCartao.TextoBest(Settings.Default.StreakTextoBest); }
        private void BestPadrao_Click(object sender, RoutedEventArgs e) => GravarBest("");
        // 3h-11 etapa 2 (N1): a caixa para em 12 LETRAS (o MaxLength conta unidades UTF-16: 6 emojis ja enchiam 12)
        private void Best_TextChanged(object sender, TextChangedEventArgs e)
        {
            var els = PartesCartao.Elementos(BestTextBox.Text);
            if (els.Count <= PartesCartao.MaxTextoBest) return;
            BestTextBox.Text = string.Concat(els.Take(PartesCartao.MaxTextoBest)); BestTextBox.CaretIndex = BestTextBox.Text.Length;
        }
        private void Best_Gravar(object sender, RoutedEventArgs e) => GravarBest(BestTextBox.Text);
        private void Best_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) GravarBest(BestTextBox.Text); }
        private void BestTamanho_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (BestTamanhoTextBlock != null) BestTamanhoTextBlock.Text = $"{BestSlider.Value:0}%";
            if (carregando) return;
            DefinirTamanhoBest((int)Math.Round(BestSlider.Value));
        }

        // 3h-4a: WR do killer escolhido; so digitos. Vazio apaga (a etiqueta WR some do Compacto)
        private void WR_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);

        private void WR_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { WR_Gravar(sender, e); Keyboard.ClearFocus(); }
        }

        private void WR_Gravar(object sender, RoutedEventArgs e)
        {
            if (carregando) return;
            var c = StreakController.Instance;
            if (c.Killer == null || !c.DefinirWR(c.Killer.Slug, WRTextBox.Text)) WRTextBox.Text = c.WRDe(c.Killer)?.ToString() ?? string.Empty;
        }

        private void EscolherPasta_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = "Escolher a pasta dos retratos",
                ShowNewFolderButton = true,
                SelectedPath = StreakController.Instance.PastaRetratos
            })
            {
                if (dialog.ShowDialog() == DialogResult.OK) Gravar(() => Settings.Default.RetratosPasta = dialog.SelectedPath);
            }
        }

        private void PastaPadrao_Click(object sender, RoutedEventArgs e) => Gravar(() => Settings.Default.RetratosPasta = string.Empty);

        private void Modificador_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = (ComboBox)sender;
            var mod = modificadores.FirstOrDefault(x => x.Value.Equals(combo.SelectedItem?.ToString())).Key;
            Gravar(() => Settings.Default[(string)combo.Tag + "Modificador"] = (uint)mod);
        }

        // A tecla nova vale na proxima vez que o jogo vier pra frente (os atalhos so ficam registrados com o jogo ativo).
        // Delete/Backspace = sem atalho. F10 chega como Key.System no WPF.
        private void Tecla_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            var tecla = k == Key.Delete || k == Key.Back ? Keys.None : (Keys)KeyInterop.VirtualKeyFromKey(k);
            e.Handled = true;
            var tb = (TextBox)sender;
            tb.Text = DueloTabView.NomeDaTecla(tecla);
            Gravar(() => Settings.Default[(string)tb.Tag + "Tecla"] = (uint)tecla);
            Logger.Info($"{tb.Tag} key is now '{tecla}'");
        }

        private void Mover_Checked(object sender, RoutedEventArgs e)
        {
            if (!Settings.Default.StreakOverlayAberto) { MoverToggleButton.IsChecked = false; return; }
            var o = StreakController.Overlay;
            o.MostrarMoldura(true);
            StreakController.Instance.CanBeMoved = true;
            WindowsServices.Instance.RevertWindowExTransparent(o, o.DefaultStyle);
            o.MoverRanking(true); // 3h-9b: o ranking aparece e se arrasta separado
        }

        private void Mover_Unchecked(object sender, RoutedEventArgs e)
        {
            if (!StreakController.Instance.CanBeMoved) return;
            var o = StreakController.Overlay;
            o.MostrarMoldura(false);
            o.DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(o);
            StreakController.Instance.CanBeMoved = false;
            o.MoverRanking(false); // 3h-9b
        }

        private void Restaurar_Click(object sender, RoutedEventArgs e) => StreakController.Overlay.ResetBounds();

        private void Venci_Click(object sender, RoutedEventArgs e) => StreakController.Instance.Venci();

        private void Perdi_Click(object sender, RoutedEventArgs e) => StreakController.Instance.Perdi();

        private void Mais_Click(object sender, RoutedEventArgs e) => StreakController.Instance.Ajustar(1);

        private void Menos_Click(object sender, RoutedEventArgs e) => StreakController.Instance.Ajustar(-1);

        // 3h-4b: botao e atalho usam a mesma caixinha (na frente, com foco; Esc cancela)
        private void ZerarRecorde_Click(object sender, RoutedEventArgs e) => StreakController.Instance.ZerarRecorde(HotKeysController.ConfirmarZerarRecorde);

        private void Reset_Click(object sender, RoutedEventArgs e) => StreakController.Instance.Resetar();

        private void Set_Click(object sender, RoutedEventArgs e) => HotKeysController.AbrirSet();

        // ---------- 3h-5: fila de pedidos (manual e offline) ----------
        // Uma linha por pedido (Tag = slug): retrato, nome, feitos / total (editaveis), marca de concluido e remover
        private readonly List<Grid> filaLinhas = new List<Grid>();
        public IReadOnlyList<Grid> FilaLinhas => filaLinhas;

        // 3h-10c (L2#3): com os mesmos killers na mesma ordem (e a mesma pasta de retratos), as linhas sao atualizadas no lugar.
        // Refazer a lista a cada edicao tirava da tela o campo que acabava de ganhar o foco (Tab), o x / + / - clicado logo
        // depois de digitar (o 1o clique se perdia) e o numero digitado sem Enter quando chegava um atalho.
        // forcarCampos: os campos voltam pro valor gravado mesmo com texto digitado (a edicao recusada volta pro que estava)
        private string pastaDasLinhas;
        private readonly Dictionary<TextBox, int> valorMostrado = new Dictionary<TextBox, int>();

        public void AtualizarFila() => AtualizarFila(false);

        public void AtualizarFila(bool forcarCampos)
        {
            var c = FilaController.Instance;
            var pasta = StreakController.Instance.PastaRetratos;
            if (pasta == pastaDasLinhas && filaLinhas.Select(x => (string)x.Tag).SequenceEqual(c.Fila.Itens.Select(x => x.Slug)))
            {
                for (int i = 0; i < filaLinhas.Count; i++) PreencherLinha(filaLinhas[i], c.Fila.Itens[i], forcarCampos);
            }
            else
            {
                FilaLista.Children.Clear();
                filaLinhas.Clear(); valorMostrado.Clear(); pastaDasLinhas = pasta;
                foreach (var p in c.Fila.Itens)
                {
                    var g = new Grid { Height = 36, Tag = p.Slug };
                    // 3h-10a (item 6): colunas - feitos + / total
                    foreach (var w in new[] { 34, 150, 28, 58, 28, 14, 58, 84, 36 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
                    var arquivo = Survivors.ProcurarRetratoDe(pasta, p.Killer); // 3h-11 etapa 3
                    var img = arquivo == null ? null : StreakOverlayWindow.Carregar(arquivo);
                    if (img != null) Coluna(g, 0, new Image { Source = img, Width = 28, Height = 28, Stretch = Stretch.Uniform });
                    Coluna(g, 1, new TextBlock { FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = p.Killer.NaLista }.Ref(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTextoBrush"));
                    var feitos = CampoFila(p.Slug, "feitos");
                    var total = CampoFila(p.Slug, "total");
                    feitos.Tag = total; total.Tag = feitos;
                    Coluna(g, 2, BotaoFila("−", p.Slug, "Tirar 1 dos jogos feitos", s => FilaController.Instance.Menos(s)));
                    Coluna(g, 3, feitos);
                    Coluna(g, 4, BotaoFila("+", p.Slug, "Somar 1 nos jogos feitos", s => FilaController.Instance.Mais(s)));
                    Coluna(g, 5, new TextBlock { Text = "/", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }.Ref(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTexto2Brush"));
                    Coluna(g, 6, total);
                    Coluna(g, 7, new TextBlock { FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                    var remover = new Button { Content = "×", Tag = p.Slug, Width = 30, Height = 28, FontSize = 14, ToolTip = "Tirar da fila" }.Ref(FrameworkElement.StyleProperty, "ButtonStyle").Ref(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTintaBotaoBrush");
                    remover.Click += (o, e) => FilaController.Instance.Remover((string)((Button)o).Tag);
                    Coluna(g, 8, remover);
                    FilaLista.Children.Add(g);
                    filaLinhas.Add(g);
                    PreencherLinha(g, p, false);
                }
            }
            FilaVaziaTextBlock.Visibility = c.Fila.Itens.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            FilaResumoTextBlock.Text = Resumo(c.Fila.NaFila, c.Fila.Itens.Count(x => !Survivors.Eh(Survivors.PorSlug(x.Slug))), c.Fila.Itens.Count(x => Survivors.Eh(Survivors.PorSlug(x.Slug))), c.Fila.Itens.Count(x => x.Concluido));
        }

        // 3h-11 etapa 4: survivor nao conta como killer. Sem survivor o texto e o de antes; o killer some so quando ha survivor e nenhum killer
        public static string Resumo(int naFila, int killers, int survivors, int concluidos) =>
            $"{naFila} na fila · " + (killers > 0 || survivors == 0 ? $"{killers} killer(s) · " : "") + (survivors > 0 ? $"{survivors} survivor(s) · " : "") + $"{concluidos} concluído(s)";

        // 3h-10c (L2#3): o que muda com o pedido (nome no idioma, numeros, + e - apagados no limite, faltam / concluido).
        // Campo com texto digitado e ainda nao gravado fica como esta (grava quando perde o foco ou no Enter)
        private void PreencherLinha(Grid g, PedidoFila p, bool forcarCampos)
        {
            TextBlock Col(int n) => g.Children.OfType<TextBlock>().First(x => Grid.GetColumn(x) == n);
            Col(1).Text = p.Killer.NomeExibido;
            var st = Col(7);
            st.Text = p.Concluido ? "✓ concluído" : $"faltam {p.Faltam}";
            if (p.Concluido) st.Foreground = MarcaBrush; else st.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTexto2Brush");
            foreach (var b in g.Children.OfType<Button>())
                if (b.Name == "Fila_menos") b.IsEnabled = p.Feitos > 0; else if (b.Name == "Fila_mais") b.IsEnabled = p.Feitos < p.Total;
            foreach (var tb in g.Children.OfType<TextBox>())
            {
                int v = tb.Name == "Fila_total" ? p.Total : p.Feitos;
                bool temMostrado = valorMostrado.TryGetValue(tb, out int antes);
                if (tb.Text == v.ToString()) valorMostrado[tb] = v;
                else if (forcarCampos || !temMostrado || tb.Text == antes.ToString()) { tb.Text = v.ToString(); valorMostrado[tb] = v; }
            }
        }

        private static void Coluna(Grid g, int col, FrameworkElement e) { Grid.SetColumn(e, col); g.Children.Add(e); }

        // 3h-10a (item 6): + e - nos jogos feitos (o primeiro numero); no limite (0 ou o total) o botao fica apagado
        private Button BotaoFila(string texto, string slug, string dica, Func<string, bool> acao)
        {
            var b = new Button { Content = texto, Tag = slug, Name = texto == "+" ? "Fila_mais" : "Fila_menos", Width = 26, Height = 28, FontSize = 14,
                ToolTip = dica }.Ref(FrameworkElement.StyleProperty, "ButtonStyle").Ref(System.Windows.Documents.TextElement.ForegroundProperty, "CfgTintaBotaoBrush");
            b.Click += (o, e) => acao((string)((Button)o).Tag);
            return b;
        }

        private TextBox CampoFila(string slug, string nome)
        {
            var tb = new TextBox { Name = "Fila_" + nome, Width = 54, Height = 28, FontSize = 14, TextAlignment = TextAlignment.Center,
                MaxLength = 5, VerticalAlignment = VerticalAlignment.Center }.Ref(FrameworkElement.StyleProperty, "TextBoxInputStyle");
            tb.PreviewTextInput += Digitos_PreviewTextInput;
            tb.KeyDown += (o, e) => { if (e.Key == Key.Enter) GravarLinha(slug, (TextBox)o); };
            tb.LostFocus += (o, e) => GravarLinha(slug, (TextBox)o);
            return tb;
        }

        // Editar total e feitos: grava os dois juntos; invalido mostra o aviso e volta pro que estava
        public string GravarLinha(string slug, TextBox campo)
        {
            var outro = (TextBox)campo.Tag;
            bool ehTotal = campo.Name == "Fila_total";
            var p = FilaController.Instance.Fila.De(slug);
            if (p == null) return null;
            string total = ehTotal ? campo.Text : outro.Text, feitos = ehTotal ? outro.Text : campo.Text;
            if (total.Trim() == p.Total.ToString() && feitos.Trim() == p.Feitos.ToString()) return null;
            var erro = FilaController.Instance.Definir(slug, total, feitos);
            FilaAvisoTextBlock.Text = erro ?? string.Empty;
            if (erro != null) AtualizarFila(true);
            return erro;
        }

        private void Digitos_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);

        private void FilaQuantidade_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) FilaAdicionar_Click(sender, e); }

        // Adicionar o killer escolhido na lista da fila (3h-10b: nao e mais o do streak), com a quantidade; se ja esta, soma no total
        public void FilaAdicionar_Click(object sender, RoutedEventArgs e)
        {
            var slug = FilaEscolhido;
            string aviso = null;
            if (Survivors.PersonagemPorSlug(slug) == null) aviso = "Escolha um killer na lista acima.";
            else if (!FilaPedidos.Numero(FilaQuantidadeTextBox.Text, out int q) || q < 1 || q > FilaPedidos.Maximo) aviso = "Quantidade: use um número inteiro de 1 a 99999.";
            else if (!FilaController.Instance.Adicionar(slug, q)) aviso = "Não deu: a fila passaria de 99999.";
            FilaAvisoTextBlock.Text = aviso ?? string.Empty;
        }

        private void FilaLimparConcluidos_Click(object sender, RoutedEventArgs e) => FilaController.Instance.LimparConcluidos();

        public void FilaLimparTudo_Click(object sender, RoutedEventArgs e) => FilaController.Instance.Limpar(FilaController.ConfirmarLimpar);

        private void FilaBarra_Mudou(object sender, RoutedEventArgs e)
        {
            if (carregando) return;
            bool sim = FilaBarraToggleButton.IsChecked == true;
            Settings.Default.FilaBarraAberta = sim;
            if (!FilaController.SemGravar) Settings.Default.Save();
            if (sim) { FilaController.Overlay.Show(); FilaController.Overlay.Visibility = Visibility.Visible; }
            else { FilaMoverToggleButton.IsChecked = false; if (FilaController.OverlayCriado) FilaController.Overlay.Hide(); }
        }

        private void FilaMover_Checked(object sender, RoutedEventArgs e)
        {
            if (!Settings.Default.FilaBarraAberta) { FilaMoverToggleButton.IsChecked = false; return; }
            var o = FilaController.Overlay;
            o.MostrarMoldura(true);
            FilaController.Instance.CanBeMoved = true;
            WindowsServices.Instance.RevertWindowExTransparent(o, o.DefaultStyle);
        }

        private void FilaMover_Unchecked(object sender, RoutedEventArgs e)
        {
            if (!FilaController.Instance.CanBeMoved) return;
            var o = FilaController.Overlay;
            o.MostrarMoldura(false);
            o.DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(o);
            FilaController.Instance.CanBeMoved = false;
        }

        private void FilaRestaurar_Click(object sender, RoutedEventArgs e) => FilaController.Overlay.ResetBounds();

        // ---------- 3h-6: cena do OBS ----------
        // Grava a colecao de cenas com a posicao de agora e mostra onde ficou e o passo a passo. Devolve o caminho (o teste le).
        public string ObsGerar()
        {
            var ex = Core.Obs.ExportadorObs.Instance;
            ex.Passo(); // PNGs e retangulos de agora, antes de escrever a cena
            var caminho = Core.Obs.CenaObs.Gravar(ex.Pasta, Core.Obs.CenaObs.ItensDoExportador(ex));
            ObsCaminhoTextBox.Text = "Gravei em: " + caminho;
            ObsCaminhoTextBox.Visibility = Visibility.Visible;
            ObsPassosTextBlock.Text = Core.Obs.CenaObs.PassoAPasso(caminho);
            return caminho;
        }

        private void ObsGerar_Click(object sender, RoutedEventArgs e)
        {
            try { ObsGerar(); }
            catch (Exception ex)
            {
                ObsCaminhoTextBox.Visibility = Visibility.Collapsed;
                ObsPassosTextBlock.Text = "Não consegui gravar a cena: " + ex.Message;
            }
        }
    }
}
