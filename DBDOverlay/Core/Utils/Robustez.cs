using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

namespace DBDOverlay.Core.Utils
{
    // 3h-8c parte 1: o que impede o app de cair, de nao abrir ou de sumir com um overlay por um erro que nao e dele.

    // Achado 1: Alt+F4 (ou WM_CLOSE, SC_CLOSE) num overlay fechava a janela, mas o controller guardava a janela fechada;
    // o proximo Show() ou Visibility = Visible soltava InvalidOperationException e o app caia. O overlay so fecha no
    // Encerrar do app; fora dele o pedido de fechar e ignorado e o overlay fica como estava (ligado e na tela), entao a
    // aba continua dizendo a verdade. Desligar continua sendo pela aba.
    public static class GuardaFechar
    {
        public static Func<bool> AppEncerrando = () => false;

        public static T Ligar<T>(T janela) where T : Window
        {
            janela.Closing += (s, e) =>
            {
                if (e.Cancel || AppEncerrando()) return;
                e.Cancel = true;
                Logger.Info("Overlay: pedido de fechar \"" + janela.Title + "\" ignorado (o overlay desliga pela aba; fecha junto com o app)");
            };
            return janela;
        }
    }

    // Achados 2c e 9: posicao salva com formato errado, ou fora de toda tela ligada (monitor desligado, resolucao menor),
    // nao vale: o overlay abre na posicao padrao, com aviso no log.
    // 3h-10a (item 4): o arrasto do Windows (DragMove) deixa encostar na borda e sair da tela; o WM_MOVING segura o retangulo
    // pra sobrar pelo menos PosicaoSalva.Visivel (DIP) dentro de uma tela, pra dar pra pegar o overlay de volta
    public static class ArrastoLimitado
    {
        public const int WM_MOVING = 0x0216;
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public static void Ligar(Window w) =>
            w.SourceInitialized += (s, e) => (PresentationSource.FromVisual(w) as System.Windows.Interop.HwndSource)?.AddHook(Gancho);

        public static IntPtr Gancho(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_MOVING || lParam == IntPtr.Zero) return IntPtr.Zero;
            var r = System.Runtime.InteropServices.Marshal.PtrToStructure<RECT>(lParam);
            var n = LimitarPx(new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
            int x = (int)Math.Round(n.X), y = (int)Math.Round(n.Y);
            if (x == r.Left && y == r.Top) return IntPtr.Zero;
            var w = r.Right - r.Left; var h = r.Bottom - r.Top;
            r.Left = x; r.Top = y; r.Right = x + w; r.Bottom = y + h;
            System.Runtime.InteropServices.Marshal.StructureToPtr(r, lParam, false);
            handled = true;
            return new IntPtr(1);
        }

        // Em px de tela (o mesmo espaco do WM_MOVING e do Screen.Bounds); os 40 DIP viram px pela escala da tela principal
        public static Rect LimitarPx(Rect r)
        {
            var prim = System.Windows.Forms.Screen.PrimaryScreen;
            double k = prim != null && prim.Bounds.Width > 0 ? SystemParameters.PrimaryScreenWidth / prim.Bounds.Width : 1;
            var telas = System.Windows.Forms.Screen.AllScreens.Select(t => new Rect(t.Bounds.X, t.Bounds.Y, t.Bounds.Width, t.Bounds.Height)).ToList();
            return PosicaoSalva.PeloMenosVisivel(r, telas, PosicaoSalva.Visivel / k);
        }
    }

    public static class PosicaoSalva
    {
        // Pedaco minimo do overlay que tem que cair dentro de uma tela pra posicao valer (DIP)
        public const int Visivel = 40;

        public static bool Ler(string texto, string qual, out Rectangle r)
        {
            r = Rectangle.Empty;
            if (string.IsNullOrEmpty(texto)) return false;
            var p = texto.Split(',');
            int x, y, w, h;
            if (p.Length != 4 || !int.TryParse(p[0].Trim(), out x) || !int.TryParse(p[1].Trim(), out y)
                || !int.TryParse(p[2].Trim(), out w) || !int.TryParse(p[3].Trim(), out h) || w <= 0 || h <= 0)
            {
                Logger.Warn("Posicao: a posicao salva do " + qual + " esta em formato errado (\"" + texto + "\"); volta pra posicao padrao");
                return false;
            }
            r = new Rectangle(x, y, w, h);
            if (!CabeNaTela(r))
            {
                Logger.Warn("Posicao: a posicao salva do " + qual + " (" + texto + ") nao cai em nenhuma tela ligada; volta pra posicao padrao");
                return false;
            }
            return true;
        }

        // Telas ligadas em DIP. Processo com DPI do sistema: DIP = px x (largura da principal em DIP / em px).
        public static List<Rect> Telas()
        {
            var telas = System.Windows.Forms.Screen.AllScreens;
            var prim = System.Windows.Forms.Screen.PrimaryScreen;
            double k = prim != null && prim.Bounds.Width > 0 ? SystemParameters.PrimaryScreenWidth / prim.Bounds.Width : 1;
            return telas.Select(t => new Rect(t.Bounds.X * k, t.Bounds.Y * k, t.Bounds.Width * k, t.Bounds.Height * k)).ToList();
        }

        // 3h-8c (achado 3): o retangulo r empurrado pra caber INTEIRO na tela onde esta a maior parte de 'de' (o cartao);
        // maior que a tela: fica colado no canto de cima a esquerda dela. Sem tela nenhuma: r como veio
        public static Rect DentroDaTela(Rect r, Rect de)
        {
            Rect? melhor = null; double area = -1;
            foreach (var t in Telas())
            {
                var i = Rect.Intersect(de, t);
                var a = i.IsEmpty ? 0 : i.Width * i.Height;
                if (a > area) { area = a; melhor = t; }
            }
            if (melhor == null) return r;
            var m = melhor.Value;
            double x = Math.Max(m.Left, Math.Min(r.X, m.Right - r.Width)), y = Math.Max(m.Top, Math.Min(r.Y, m.Bottom - r.Height));
            return new Rect(x, y, r.Width, r.Height);
        }

        // 3h-10a (item 4): r como veio, menos o que passa de sair da tela: sobra pelo menos "visivel" (ou o lado inteiro, se
        // for menor) dentro da tela com mais area de r (sem nenhuma em comum: a mais perto). Encostar na borda nao mexe.
        public static Rect PeloMenosVisivel(Rect r, IList<Rect> telas, double visivel)
        {
            Rect? melhor = null; double area = -1, dist = double.MaxValue;
            foreach (var t in telas)
            {
                var i = Rect.Intersect(r, t);
                double a = i.IsEmpty ? 0 : i.Width * i.Height;
                double dx = Math.Max(0, Math.Max(t.Left - r.Right, r.Left - t.Right)), dy = Math.Max(0, Math.Max(t.Top - r.Bottom, r.Top - t.Bottom));
                double d = dx * dx + dy * dy;
                if (a > area || (a == area && a == 0 && d < dist)) { melhor = t; area = a; dist = d; }
            }
            if (melhor == null) return r;
            var m = melhor.Value;
            double vw = Math.Min(visivel, r.Width), vh = Math.Min(visivel, r.Height);
            double x = Math.Max(m.Left - (r.Width - vw), Math.Min(r.X, m.Right - vw)), y = Math.Max(m.Top - (r.Height - vh), Math.Min(r.Y, m.Bottom - vh));
            return new Rect(x, y, r.Width, r.Height);
        }

        public static Rect PeloMenosVisivel(Rect r) => PeloMenosVisivel(r, Telas(), Visivel);

        public static bool CabeNaTela(Rectangle r)
        {
            var ret = new Rect(r.X, r.Y, r.Width, r.Height);
            double minW = Math.Min(Visivel, r.Width), minH = Math.Min(Visivel, r.Height);
            foreach (var t in Telas())
            {
                var i = Rect.Intersect(ret, t);
                if (!i.IsEmpty && i.Width >= minW && i.Height >= minH) return true;
            }
            return false;
        }
    }

    // Achado 2b: user.config estragado (queda de energia no meio de um Save) fazia o app cair a cada abertura.
    // Roda ANTES de qualquer leitura de Settings.Default: o arquivo estragado e guardado com outro nome (nunca apagado)
    // e o app segue com o padrao. Depois que o Settings tenta ler o arquivo ruim, o .NET guarda o erro ate o fim do processo.
    public static class ConfigUsuario
    {
        public static string Caminho { get; private set; }
        public static string Guardado { get; private set; }

        public static void Conferir()
        {
            try
            {
                var cfg = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal);
                Caminho = cfg.FilePath;
                // Abrir nao le as secoes: XML bem formado com elemento errado so estoura na leitura. Le cada configuracao aqui.
                var grupo = cfg.GetSectionGroup("userSettings");
                if (grupo != null)
                    foreach (ConfigurationSection s in grupo.Sections)
                        if (s is ClientSettingsSection c)
                            foreach (SettingElement el in c.Settings) { var _ = el.Value.ValueXml; }
            }
            catch (ConfigurationErrorsException ex)
            {
                var arquivo = Arquivo(ex);
                if (arquivo == null || !string.Equals(Path.GetFileName(arquivo), "user.config", StringComparison.OrdinalIgnoreCase) || !File.Exists(arquivo))
                {
                    Logger.Error("Configuracao: erro que nao e do user.config, nao mexi em nada: " + ex.Message);
                    return;
                }
                Caminho = arquivo;
                var novo = arquivo + ".estragado-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                try
                {
                    File.Move(arquivo, novo);
                    Guardado = novo;
                    Logger.Warn("Configuracao: o user.config estava estragado (" + ex.Message.Split('\n')[0].Trim() + "); guardado como \""
                        + Path.GetFileName(novo) + "\" na mesma pasta, e o app segue com as configuracoes padrao");
                }
                catch (Exception ex2)
                {
                    Logger.Error("Configuracao: o user.config esta estragado e nao consegui guardar com outro nome: " + ex2.Message);
                }
            }
            if (Caminho != null) Logger.Info("Configuracao do usuario: " + Caminho);
        }

        private static string Arquivo(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
                if (e is ConfigurationErrorsException c && !string.IsNullOrEmpty(c.Filename)) return c.Filename;
            return null;
        }
    }

    // Achados 2 e 10: erro que escapa vai pro log no nivel certo, uma vez, e nao derruba o app calado.
    public static class Erros
    {
        public static bool AppPronto { get; set; }
        public const string TituloAviso = NomeApp.Nome + ", erro";

        private static readonly Dictionary<string, int> vistas = new Dictionary<string, int>();
        [ThreadStatic] private static bool dentro;
        private static bool avisou, fatalLogado;

        public static void Ligar(Application app)
        {
            // Toda excecao passa aqui na hora em que e lancada, tratada ou nao: so Warn, e erro repetido nao enche o log
            AppDomain.CurrentDomain.FirstChanceException += (s, e) => Vista(e.Exception);
            // Erro na thread da tela que ninguem tratou: Error no log, aviso na tela, e o app segue
            app.DispatcherUnhandledException += (s, e) => NaTela(e);
            // Erro fora da tela que ninguem tratou: o .NET fecha o processo; isso sim e FATAL
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if (fatalLogado) return;
                Logger.Fatal("Erro nao tratado fora da tela: " + e.ExceptionObject);
                Logger.Info("---Close Application with exception---");
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                Logger.Error("Erro numa tarefa de fundo: " + e.Exception);
                e.SetObserved();
            };
        }

        // Conta por tipo + mensagem; grava as 3 primeiras e depois so na 10a, 100a, 1000a...
        public static void Vista(Exception ex)
        {
            if (dentro) return;
            dentro = true;
            try
            {
                var chave = ex.GetType().Name + ": " + ex.Message;
                int n;
                lock (vistas)
                {
                    if (!vistas.ContainsKey(chave) && vistas.Count >= 500) chave = "(outras excecoes, a tabela encheu)";
                    vistas.TryGetValue(chave, out n);
                    vistas[chave] = ++n;
                }
                if (n <= 3) Logger.Warn("Excecao lancada (pode ter sido tratada): " + chave + (n == 1 ? " | " + Primeira(ex.StackTrace) : " (vez " + n + ")"));
                else if (Potencia10(n)) Logger.Warn("Excecao lancada (pode ter sido tratada): " + chave + " (repetida " + n + " vezes; as do meio nao vao pro log)");
            }
            catch (Exception) { }
            finally { dentro = false; }
        }

        // 3h-8c parte 3: Warn de um aviso que pode repetir (vigia do primeiro plano, atalho recusado): mesma regra das
        // excecoes, as 3 primeiras e depois so na 10a, 100a, 1000a... por chave
        private static readonly Dictionary<string, int> avisos = new Dictionary<string, int>();
        public static void WarnLimitado(string chave, string texto)
        {
            int n;
            lock (avisos)
            {
                if (!avisos.ContainsKey(chave) && avisos.Count >= 500) chave = "(outros avisos, a tabela encheu)";
                avisos.TryGetValue(chave, out n);
                avisos[chave] = ++n;
            }
            if (n <= 3) Logger.Warn(texto + (n == 1 ? "" : " (vez " + n + ")"));
            else if (Potencia10(n)) Logger.Warn(texto + " (repetido " + n + " vezes; os do meio nao vao pro log)");
        }

        private static bool Potencia10(int n) { while (n >= 10 && n % 10 == 0) n /= 10; return n == 1; }

        private static string Primeira(string pilha)
        {
            if (string.IsNullOrEmpty(pilha)) return "(sem pilha)";
            return pilha.Split('\n')[0].Trim();
        }

        private static void NaTela(DispatcherUnhandledExceptionEventArgs e)
        {
            Logger.Error("Erro nao tratado na tela: " + e.Exception);
            if (!AppPronto)
            {
                fatalLogado = true;
                // Caiu antes da janela principal: sem tela pra continuar. Avisa e fecha (antes fechava calado).
                Logger.Fatal("O app nao terminou de abrir: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
                Logger.Info("---Close Application with exception---");
                Avisar("O Overlay Primo nao conseguiu abrir: " + e.Exception.Message + "\n\nO detalhe esta em Logs\\overlay-primo.log.");
                return; // sem Handled: o processo fecha como antes, mas agora com aviso e log
            }
            e.Handled = true;
            if (avisou) return; // um aviso por sessao; o resto so no log
            avisou = true;
            Avisar("Deu um erro no Overlay Primo, mas ele continua aberto: " + e.Exception.Message
                + "\n\nO detalhe esta em Logs\\overlay-primo.log. Se algo parar de funcionar, feche e abra o app.");
        }

        private static void Avisar(string texto)
        {
            try { MessageBox.Show(texto, TituloAviso, MessageBoxButton.OK, MessageBoxImage.Warning); }
            catch (Exception) { }
        }
    }
}
