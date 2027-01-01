using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Obs
{
    // Etapa 3h-6: cada overlay ligado vira um PNG com transparencia, pro OBS mostrar na live (a Captura de jogo do OBS
    // nao pega as janelas do app por cima do jogo). Offline: so escreve arquivo na pasta local, nada de rede.
    // - Cada PNG tem o tamanho da tela da live (1920x1080), transparente, com o overlay desenhado na posicao dele
    //   (posicao e tamanho da janela convertidos pra 1080p, fator 1080 / altura da tela em DIPs). A cena do OBS poe
    //   cada imagem em 0,0 cobrindo a tela: arrastar o overlay no app muda so o PNG, a cena nao precisa ser gerada de novo.
    // - Desenha o conteudo da janela do overlay (RenderTargetBitmap), entao funciona com o app minimizado e com a janela
    //   do overlay escondida: o desenho nao depende da janela estar na tela.
    // - So regrava quando o desenho ou a posicao mudam. Escrita atomica: grava <nome>.png.tmp e renomeia por cima
    //   (MoveFileEx), pra o OBS nunca ler PNG pela metade. Rename falhou (o OBS estava lendo): tenta no proximo passo.
    // - Overlay desligado: PNG 1920x1080 todo transparente, pra a fonte do OBS continuar existindo.
    public sealed class ExportadorObs
    {
        public const int IntervaloMs = 500; // timers do overlay mudam a cada 1 s; meio segundo garante atraso < 1 s
        public const double Alvo = 1080.0;
        public const int Largura = 1920, Altura = 1080; // tamanho de cada PNG (tela da live)

        public sealed class Fonte
        {
            public string Nome;          // nome do arquivo (sem .png)
            public string NomeObs;       // nome da fonte na cena do OBS
            public Func<Window> Janela;  // null = overlay desligado
            public Func<Window> JanelaMesmoDesligada; // pra posicao quando desligado (null se nunca criada)

            // estado (o teste le)
            public byte[] Ultimo;        // pixels do overlay na ultima gravacao (null = gravou desligado)
            public Int32Rect UltimoRet;
            public int Escritas, RenameFalhou;
            public bool Pendente;
            public Int32Rect Retangulo1080; // x, y, largura, altura do overlay em 1080p (canto de cima a esquerda)
            public double MsGravarSoma, MsGravarMax; // montar o quadro 1080p + codificar + gravar, por escrita
            public long Bytes;           // tamanho do ultimo PNG gravado
            public string Arquivo => Path.Combine(Instance.Pasta, Nome + ".png");
        }

        private static ExportadorObs instance;
        public static ExportadorObs Instance => instance ?? (instance = new ExportadorObs());

        // %LOCALAPPDATA%\OverlayPrimo\obs: fixa, fora da pasta do programa (que pode mudar de lugar ou ser so leitura)
        public static string PastaPadrao => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OverlayPrimo", "obs");

        public string Pasta { get; set; } = PastaPadrao;
        public List<Fonte> Fontes { get; }
        public int Passos { get; private set; }
        public double MsPassoSoma { get; private set; }
        public double MsPassoMax { get; private set; }
        public bool Rodando => timer != null && timer.IsEnabled;
        // 3h-8c parte 4, so teste: os modos de teste que fotografam os PNGs (3h-3b, 3h-6, 3h-7b) leem os arquivos depois
        // que o app fecha; neles o fechar nao limpa. O app normal nunca desliga isto (o conferir_3h8c3 mede o fechar limpando).
        public bool LimparAoFechar { get; set; } = true;

        private DispatcherTimer timer;

        private ExportadorObs()
        {
            Fontes = new List<Fonte>
            {
                new Fonte { Nome = "streak", NomeObs = "Overlay Primo - streak",
                    Janela = () => Settings.Default.StreakOverlayAberto && StreakController.OverlayCriado ? StreakController.Overlay : null,
                    JanelaMesmoDesligada = () => StreakController.OverlayCriado ? StreakController.Overlay : null },
                new Fonte { Nome = "fila", NomeObs = "Overlay Primo - fila",
                    Janela = () => Settings.Default.FilaBarraAberta && FilaController.OverlayCriado ? FilaController.Overlay : null,
                    JanelaMesmoDesligada = () => FilaController.OverlayCriado ? FilaController.Overlay : null },
                new Fonte { Nome = "ganchos", NomeObs = "Overlay Primo - ganchos e timers",
                    Janela = () => Core.Utils.FuncoesAntigas.GanchosEX1 && (Settings.Default.IsHookMode || Settings.Default.IsPostUnhookTimerMode) && KillerOverlayController.OverlayCriado ? KillerOverlayController.Overlay : null,
                    JanelaMesmoDesligada = () => Core.Utils.FuncoesAntigas.GanchosEX1 && KillerOverlayController.OverlayCriado ? KillerOverlayController.Overlay : null }, // 3h-11: escondido, nao exporta
                new Fonte { Nome = "x1", NomeObs = "Overlay Primo - X1",
                    Janela = () => Core.Utils.FuncoesAntigas.GanchosEX1 && Settings.Default.DueloOverlayAberto && DueloController.OverlayCriado ? DueloController.Overlay : null,
                    JanelaMesmoDesligada = () => Core.Utils.FuncoesAntigas.GanchosEX1 && DueloController.OverlayCriado ? DueloController.Overlay : null }, // 3h-11
            };
            // 3h-11 (item 9): com Ganchos e X1 escondidos, nem ganchos.png nem x1.png (o PNG vazio ia pra pasta do OBS e a cena
            // nova ganhava duas fontes sem uso). O arquivo de uma versao antiga que ja esteja la fica como esta (vazio ao fechar)
            if (!Core.Utils.FuncoesAntigas.GanchosEX1) Fontes.RemoveAll(f => f.Nome == "ganchos" || f.Nome == "x1");
        }

        public void Iniciar()
        {
            if (Rodando) return;
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(IntervaloMs) };
            timer.Tick += (s, e) => Passo();
            timer.Start();
            Passo();
        }

        public void Parar() => timer?.Stop();

        // 3h-8c parte 3 (achado 8): ao fechar o app, os PNGs viram transparentes (mesmo 1920x1080), senao o OBS fica com o
        // ultimo desenho congelado na live. Codifica o PNG vazio uma vez e grava em cada arquivo do jeito atomico de sempre.
        // Teto de tempo: passou de 'msMax', para e avisa no log (o fechamento nao espera mais que isso).
        public void Limpar(int msMax = 500)
        {
            var sw = Stopwatch.StartNew();
            Parar();
            if (!LimparAoFechar) { Utils.Logger.Info("OBS: modo de teste que fotografa os PNGs: fechar nao limpa"); return; }
            byte[] png;
            using (var ms = new MemoryStream())
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(Quadro1080(null, Int32Rect.Empty)));
                enc.Save(ms);
                png = ms.ToArray();
            }
            Directory.CreateDirectory(Pasta);
            int feitos = 0;
            foreach (var f in Fontes)
            {
                if (sw.ElapsedMilliseconds > msMax)
                {
                    Utils.Logger.Warn("OBS: fechar passou de " + msMax + " ms; " + (Fontes.Count - feitos) + " PNG(s) ficaram com o ultimo desenho");
                    return;
                }
                try
                {
                    if (GravarBytesAtomico(png, f.Arquivo)) { feitos++; f.Ultimo = null; continue; }
                    Utils.Logger.Warn("OBS: nao consegui limpar " + f.Nome + ".png ao fechar (o arquivo estava preso)");
                }
                catch (Exception ex) { Utils.Logger.Warn("OBS: nao consegui limpar " + f.Nome + ".png ao fechar: " + ex.Message); }
            }
            Utils.Logger.Info("OBS: " + feitos + " PNG(s) transparentes ao fechar, em " + sw.ElapsedMilliseconds + " ms");
        }

        // Mesma escrita atomica do GravarAtomico, com o PNG ja codificado
        public static bool GravarBytesAtomico(byte[] png, string final)
        {
            var tmp = final + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(png, 0, png.Length);
                fs.Flush(true);
            }
            DataDepoisDaAnterior(tmp, final); // 3h-10a (L2#1)
            for (int i = 0; i < 3; i++)
            {
                if (MoveFileEx(tmp, final, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return true;
                Thread.Sleep(15);
            }
            return false;
        }

        public static double Fator => Alvo / Math.Max(1, Utils.EscalaOverlay.AlturaTela); // 3h-7b: o teste pode fingir outra escala do Windows

        // Um passo: desenha cada fonte e grava as que mudaram. Erro numa fonte nao derruba as outras nem o app.
        public void Passo()
        {
            var sw = Stopwatch.StartNew();
            Passos++;
            // 3h-10c (L2#4): a falha de gravar vai pro log (so o log; as repetidas, pela regra do WarnLimitado). Antes ficava calada
            try { Directory.CreateDirectory(Pasta); }
            catch (Exception ex) { Utils.Erros.WarnLimitado("obs-pasta:" + ex.GetType().Name, "OBS: a pasta dos PNGs nao pode ser criada (" + Pasta + "): " + ex.GetType().Name + ": " + ex.Message + "; tenta de novo no proximo passo"); return; }
            foreach (var f in Fontes)
            {
                try { PassoFonte(f); }
                catch (Exception ex) { f.Pendente = true; Utils.Erros.WarnLimitado("obs-gravar:" + Path.GetFileName(f.Arquivo) + ":" + ex.GetType().Name, "OBS: o PNG " + Path.GetFileName(f.Arquivo) + " nao foi gravado (" + ex.GetType().Name + ": " + ex.Message + "); tenta de novo no proximo passo"); }
            }
            var ms = sw.Elapsed.TotalMilliseconds;
            MsPassoSoma += ms; if (ms > MsPassoMax) MsPassoMax = ms;
        }

        // So o overlay, no tamanho dele em 1080p (null = desligado). Atualiza o Retangulo1080 da fonte.
        public BitmapSource DesenharOverlay(Fonte f)
        {
            var k = Fator;
            var janela = f.Janela();
            var ref_ = janela ?? f.JanelaMesmoDesligada();
            double w = ref_ != null ? Math.Max(1, ref_.Width) : 1, h = ref_ != null ? Math.Max(1, ref_.Height) : 1;
            double x = ref_ != null ? ref_.Left : 0, y = ref_ != null ? ref_.Top : 0;
            int pw = Math.Max(1, (int)Math.Round(w * k)), ph = Math.Max(1, (int)Math.Round(h * k));
            f.Retangulo1080 = new Int32Rect((int)Math.Round(x * k), (int)Math.Round(y * k), pw, ph);
            if (janela != null && janela.Content is FrameworkElement raiz) return Desenhar(raiz, w, h, k, pw, ph);
            return null;
        }

        private void PassoFonte(Fonte f)
        {
            var img = DesenharOverlay(f);
            var ret = f.Retangulo1080;
            byte[] px = null;
            if (img != null)
            {
                px = new byte[ret.Width * ret.Height * 4];
                img.CopyPixels(px, ret.Width * 4, 0);
            }
            // igual = mesmo desenho na mesma posicao (desligado: transparente, a posicao nao importa)
            bool igual = !f.Pendente && f.Escritas > 0 && File.Exists(f.Arquivo) &&
                (px == null ? f.Ultimo == null : f.Ultimo != null && f.UltimoRet.Equals(ret) && Iguais(px, f.Ultimo));
            if (igual) return;
            var sw = Stopwatch.StartNew();
            var tela = Quadro1080(px, ret);
            if (GravarAtomico(tela, f.Arquivo))
            {
                f.Ultimo = px; f.UltimoRet = ret; f.Pendente = false; f.Escritas++;
                var ms = sw.Elapsed.TotalMilliseconds;
                f.MsGravarSoma += ms; if (ms > f.MsGravarMax) f.MsGravarMax = ms;
                try { f.Bytes = new FileInfo(f.Arquivo).Length; } catch (Exception) { }
            }
            else
            {
                f.Pendente = true; f.RenameFalhou++;
                Utils.Erros.WarnLimitado("obs-troca:" + Path.GetFileName(f.Arquivo), "OBS: a troca do PNG " + Path.GetFileName(f.Arquivo) + " pelo novo nao deu certo (o arquivo pode estar preso); tenta de novo no proximo passo");
            }
        }

        // Quadro 1920x1080 transparente com os pixels do overlay copiados na posicao dele (o que passa da tela e cortado)
        public static BitmapSource Quadro1080(byte[] px, Int32Rect r)
        {
            var tela = new byte[Largura * Altura * 4];
            if (px != null)
            {
                int x0 = Math.Max(0, r.X), x1 = Math.Min(Largura, r.X + r.Width);
                int y0 = Math.Max(0, r.Y), y1 = Math.Min(Altura, r.Y + r.Height);
                if (x1 > x0)
                    for (int y = y0; y < y1; y++)
                        Buffer.BlockCopy(px, ((y - r.Y) * r.Width + (x0 - r.X)) * 4, tela, (y * Largura + x0) * 4, (x1 - x0) * 4);
            }
            var b = BitmapSource.Create(Largura, Altura, 96, 96, PixelFormats.Pbgra32, null, tela, Largura * 4);
            b.Freeze();
            return b;
        }

        // Desenha a raiz da janela no tamanho dela (DIPs) escalado pra 1080p. Mede e arruma antes: a janela escondida
        // pode nao ter feito o layout da ultima mudanca.
        public static BitmapSource Desenhar(FrameworkElement raiz, double w, double h, double k, int pw, int ph)
        {
            raiz.Measure(new Size(w, h));
            raiz.Arrange(new Rect(0, 0, w, h));
            raiz.UpdateLayout();
            var rtb = new RenderTargetBitmap(pw, ph, 96 * k, 96 * k, PixelFormats.Pbgra32);
            var off = VisualTreeHelper.GetOffset(raiz);
            AjustarEscala?.Invoke(raiz, k); // 3h-8b parte 3: a sombra copiada anda em pixel inteiro do PNG, como o DropShadowEffect
            try
            {
                if (off.X == 0 && off.Y == 0) rtb.Render(raiz);
                else
                {
                    // raiz com deslocamento (margem): o RenderTargetBitmap levaria o deslocamento junto; desenha pelo pincel
                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen()) dc.DrawRectangle(new VisualBrush(raiz), null, new Rect(0, 0, w, h));
                    rtb.Render(dv);
                }
            }
            finally { AjustarEscala?.Invoke(raiz, 0); } // volta pra escala da tela
            rtb.Freeze();
            return rtb;
        }

        // 3h-8b parte 3: (raiz, pixels por DIP do alvo) antes de desenhar e (raiz, 0) depois. Quem liga e o PecasBR (CartaoBR.cs).
        public static Action<Visual, double> AjustarEscala;

        private static bool Iguais(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool MoveFileEx(string de, string para, int flags);
        private const int MOVEFILE_REPLACE_EXISTING = 0x1, MOVEFILE_WRITE_THROUGH = 0x8;

        // 3h-10a (L2#1): a fonte "Imagem" do OBS recarrega o PNG quando a data de modificacao (em SEGUNDOS inteiros) muda;
        // duas gravacoes no mesmo segundo deixavam a live com a imagem velha. O .tmp ganha a data de agora ou, se cair no
        // mesmo segundo (ou antes) da gravacao anterior, o segundo seguinte. Gravando ate 1 vez por segundo, a data e a de agora.
        public static void DataDepoisDaAnterior(string tmp, string final)
        {
            var data = DateTime.UtcNow;
            try
            {
                if (File.Exists(final))
                {
                    var antes = File.GetLastWriteTimeUtc(final);
                    var proximo = new DateTime(antes.Ticks - antes.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc).AddSeconds(1);
                    if (data < proximo) data = proximo;
                }
                File.SetLastWriteTimeUtc(tmp, data);
            }
            catch (Exception) { } // sem data nova o PNG ainda vale; o pior e o caso de antes
        }

        // Grava inteiro no .tmp, fecha, e troca pelo final num rename so (atomico no mesmo volume).
        // O leitor (OBS) segurando o arquivo final faz o rename falhar: 3 tentativas curtas, senao fica pro proximo passo.
        public static bool GravarAtomico(BitmapSource img, string final)
        {
            var tmp = final + ".tmp";
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img));
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                enc.Save(fs);
                fs.Flush(true);
            }
            DataDepoisDaAnterior(tmp, final); // 3h-10a (L2#1)
            for (int i = 0; i < 3; i++)
            {
                if (MoveFileEx(tmp, final, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return true;
                Thread.Sleep(15);
            }
            return false;
        }
    }
}
