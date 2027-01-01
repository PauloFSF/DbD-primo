using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DBDOverlay.Core.Windows
{
    // 3h-11 etapa 2 (item 8): o icone da bandeja (perto do relogio) enquanto o menu esta escondido pelo X, como a Steam.
    // Clique = abre o menu; botao direito = "Abrir" e "Sair". O icone so existe com o menu escondido; Remover tira o
    // icone do Windows na hora (sem icone fantasma) e o Encerrar chama Remover em todo caminho que fecha o app.
    // Textos provisorios, a revisar.
    public static class Bandeja
    {
        public const string TextoAviso = "O Overlay Primo continua aberto aqui, perto do relógio";
        public const string TextoDica = "Overlay Primo";

        private static NotifyIcon icone;
        public static bool Visivel => icone != null && icone.Visible;
        public static int AvisosMostrados { get; private set; }  // o teste le
        public static bool SemBalao { get; set; }                 // so teste: conta o aviso sem mostrar o balao
        public static ToolStripMenuItem ItemAbrir { get; private set; }
        public static ToolStripMenuItem ItemSair { get; private set; }

        public static void Mostrar(Action abrir, Action sair, bool aviso)
        {
            if (icone == null)
            {
                var menu = new ContextMenuStrip();
                ItemAbrir = new ToolStripMenuItem("Abrir", null, (s, e) => abrir());
                ItemSair = new ToolStripMenuItem("Sair", null, (s, e) => sair());
                ItemAbrir.Font = new Font(ItemAbrir.Font, System.Drawing.FontStyle.Bold); // o padrao, como o clique
                menu.Items.Add(ItemAbrir);
                menu.Items.Add(ItemSair);
                icone = new NotifyIcon { Icon = IconePequeno(), Text = TextoDica, ContextMenuStrip = menu };
                icone.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) abrir(); };
            }
            icone.Visible = true;
            if (aviso)
            {
                AvisosMostrados++;
                if (!SemBalao) icone.ShowBalloonTip(6000, TextoDica, TextoAviso, ToolTipIcon.None);
            }
        }

        public static void Remover()
        {
            if (icone == null) return;
            var i = icone; icone = null;
            i.Visible = false; // NIM_DELETE: o icone sai da bandeja agora
            i.ContextMenuStrip?.Dispose();
            i.Dispose();
            ItemAbrir = ItemSair = null;
            Utils.Logger.Info("Bandeja: icone removido"); // o teste confere que o Sair e o Encerrar tiraram o icone
        }

        // So teste: a janela e o id que o Windows usa pra este icone (Shell_NotifyIconGetRect do lado do teste)
        public static (IntPtr janela, int id) Identificador()
        {
            if (icone == null) return (IntPtr.Zero, 0);
            var t = typeof(NotifyIcon);
            var w = t.GetField("window", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(icone) as NativeWindow;
            var id = t.GetField("id", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(icone);
            return (w?.Handle ?? IntPtr.Zero, id is int n ? n : 0);
        }

        // O icone pequeno (16 px na escala 100%) do proprio exe; sem ele, o icone grande que o Windows reduz
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconEx(string arquivo, int indice, IntPtr[] grandes, IntPtr[] pequenos, uint n);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
        private static Icon IconePequeno()
        {
            var exe = System.Reflection.Assembly.GetEntryAssembly()?.Location ?? Application.ExecutablePath;
            try
            {
                var p = new IntPtr[1];
                if (ExtractIconEx(exe, 0, null, p, 1) > 0 && p[0] != IntPtr.Zero)
                {
                    var ic = (Icon)Icon.FromHandle(p[0]).Clone();
                    DestroyIcon(p[0]);
                    return ic;
                }
            }
            catch (Exception ex) { Utils.Logger.Warn("Bandeja: icone pequeno nao carregou (" + ex.GetType().Name + ")"); }
            return Icon.ExtractAssociatedIcon(exe) ?? SystemIcons.Application;
        }
    }
}
