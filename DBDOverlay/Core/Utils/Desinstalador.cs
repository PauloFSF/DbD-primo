using DBDOverlay.Core.Obs;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace DBDOverlay.Core.Utils
{
    // 3h-9c (item 9): botao "Desinstalar" da aba Configuracoes. O programa e portatil (nao instala nada), entao desinstalar
    // e: apagar os dados que ELE criou fora da pasta dele, fechar e abrir a pasta dele no Explorer pra pessoa apagar.
    // O que apaga (dentro de %LOCALAPPDATA%, so isto):
    //   OverlayPrimo\obs                        os PNGs e a cena do OBS que este programa grava (a pasta do OBS Studio nao)
    //   Overlay_Primo\<exe>.exe_Url_<codigo>    as configuracoes (user.config; o .NET cria uma pasta por lugar do exe)
    //   e as pastas OverlayPrimo e Overlay_Primo, so se ficarem vazias.
    // Cada alvo passa pela Recusa antes: tem que estar DENTRO da raiz, com o nome que o programa usa, sem "obs-studio" no
    // caminho e sem atalho de pasta (junction/link) no caminho nem dentro; senao nada daquele alvo e apagado.
    // O exe nunca se apaga sozinho (programa que se apaga parece virus): quem apaga a pasta e a pessoa.
    // Nada aqui fala com a rede.
    public static class Desinstalador
    {
        public const string PastaObsDoApp = "OverlayPrimo", PastaConfig = "Overlay_Primo";
        private static readonly Regex NomeConfig = new Regex(@"^(OverlayPrimo|DBDOverlay)\.exe_(Url|StrongName)_[a-z0-9]+$", RegexOptions.IgnoreCase);

        public sealed class Resultado
        {
            public readonly List<string> Apagados = new List<string>(), Falhou = new List<string>(), Recusados = new List<string>();
        }

        // Raiz dos dados: %LOCALAPPDATA% de verdade, ou a pasta isolada do teste (--diag-desinstalar)
        public static string Raiz => ModoTeste3h9c.RaizDesinstalar ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        // Os alvos, na ordem de apagar
        public static List<string> Alvos(string raiz)
        {
            var l = new List<string> { Path.Combine(raiz, PastaObsDoApp, "obs") };
            var cfg = Path.Combine(raiz, PastaConfig);
            if (Directory.Exists(cfg))
                l.AddRange(Directory.GetDirectories(cfg).Where(d => NomeConfig.IsMatch(Path.GetFileName(d))).OrderBy(d => d, StringComparer.OrdinalIgnoreCase));
            return l;
        }

        private static bool Atalho(string pasta) => Directory.Exists(pasta) && (File.GetAttributes(pasta) & FileAttributes.ReparsePoint) != 0;

        // null = pode apagar; senao, o motivo da recusa. 'topo' = uma das duas pastas de cima (so apagada vazia, por ApagarDados)
        public static string Recusa(string alvo, string raiz, bool topo = false)
        {
            string a, r;
            try { a = Path.GetFullPath(alvo).TrimEnd('\\', '/'); r = Path.GetFullPath(raiz).TrimEnd('\\', '/'); }
            catch (Exception ex) { return "caminho invalido (" + ex.GetType().Name + ")"; }
            if (r.Length < 4) return "raiz curta demais: " + r;
            if (!a.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)) return "fora da raiz " + r;
            var partes = a.Substring(r.Length + 1).Split('\\');
            if (partes.Any(p => p.IndexOf("obs-studio", StringComparison.OrdinalIgnoreCase) >= 0)) return "caminho do OBS Studio";
            bool doApp = topo
                ? partes.Length == 1 && (partes[0].Equals(PastaObsDoApp, StringComparison.OrdinalIgnoreCase) || partes[0].Equals(PastaConfig, StringComparison.OrdinalIgnoreCase))
                : partes.Length == 2 && ((partes[0].Equals(PastaObsDoApp, StringComparison.OrdinalIgnoreCase) && partes[1].Equals("obs", StringComparison.OrdinalIgnoreCase))
                                        || (partes[0].Equals(PastaConfig, StringComparison.OrdinalIgnoreCase) && NomeConfig.IsMatch(partes[1])));
            if (!doApp) return "nao e pasta deste programa";
            // nenhum atalho de pasta da raiz ate o alvo, nem dentro dele
            var cur = r;
            foreach (var p in partes)
            {
                cur = Path.Combine(cur, p);
                if (Atalho(cur)) return "atalho de pasta (junction/link): " + cur;
            }
            if (Directory.Exists(a))
                foreach (var d in Directory.EnumerateDirectories(a, "*", SearchOption.AllDirectories))
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) return "atalho de pasta (junction/link) dentro: " + d;
            return null;
        }

        // Apaga um alvo (arquivo por arquivo; o que estiver preso fica e vai pro Falhou). Recusado = nada apagado.
        public static void Apagar(string alvo, string raiz, Resultado res)
        {
            var motivo = Recusa(alvo, raiz);
            if (motivo != null) { res.Recusados.Add(alvo + " | " + motivo); Logger.Warn("Desinstalar: recusado " + alvo + ": " + motivo); return; }
            if (!Directory.Exists(alvo)) return;
            ApagarArvore(alvo, res);
        }

        private static void ApagarArvore(string pasta, Resultado res)
        {
            if (Atalho(pasta)) { res.Recusados.Add(pasta + " | atalho de pasta apareceu durante o apagar"); return; } // nunca segue atalho
            foreach (var f in Directory.GetFiles(pasta))
            {
                try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); res.Apagados.Add(f); }
                catch (Exception ex) { res.Falhou.Add(f + " | " + ex.GetType().Name); }
            }
            foreach (var d in Directory.GetDirectories(pasta)) ApagarArvore(d, res);
            try { Directory.Delete(pasta); res.Apagados.Add(pasta + "\\"); }
            catch (Exception ex) { res.Falhou.Add(pasta + "\\ | " + ex.GetType().Name); }
        }

        // Os dados, depois de o app parar de gravar: alvos, e as duas pastas de cima se ficaram vazias
        public static Resultado ApagarDados(string raiz)
        {
            var res = new Resultado();
            foreach (var a in Alvos(raiz)) Apagar(a, raiz, res);
            foreach (var p in new[] { PastaObsDoApp, PastaConfig })
            {
                var d = Path.Combine(raiz, p);
                if (!Directory.Exists(d) || Directory.EnumerateFileSystemEntries(d).Any()) continue; // com algo dentro, fica
                var motivo = Recusa(d, raiz, true);
                if (motivo != null) { res.Recusados.Add(d + " | " + motivo); continue; }
                try { Directory.Delete(d); res.Apagados.Add(d + "\\"); }
                catch (Exception ex) { res.Falhou.Add(d + "\\ | " + ex.GetType().Name); }
            }
            return res;
        }

        public static string PastaDoPrograma => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');

        // Texto provisorio (a revisao do texto e de quem cuida do design)
        public static string TextoConfirmar() =>
            "Desinstalar o " + NomeApp.Nome + "? Ele apaga as configurações e as imagens do OBS que ele gravou, fecha e abre a pasta onde ele está. " +
            "Depois é só apagar essa pasta. O seu OBS não é mexido: se você importou a cena, tire as fontes \"Overlay Primo\" dela.";

        private static void NaoSalvar(object s, System.ComponentModel.CancelEventArgs e) => e.Cancel = true;

        // O clique do botao. Cancelou = nada muda.
        public static void PedirEApagar()
        {
            if (!UI.Windows.CaixaStreak.ConfirmarDesinstalar()) { Logger.Info("Desinstalar: cancelado"); return; }
            Logger.Info("Desinstalar: confirmado");
            // parar de gravar ANTES de apagar, senao o PNG do OBS e o user.config voltam ao fechar
            ExportadorObs.Instance.LimparAoFechar = false;
            ExportadorObs.Instance.Parar();
            Settings.Default.SettingsSaving += NaoSalvar;
            var raiz = Raiz;
            var res = ApagarDados(raiz);
            Logger.Info("Desinstalar: " + res.Apagados.Count + " apagado(s), " + res.Falhou.Count + " preso(s), " + res.Recusados.Count + " recusado(s)");
            if (ModoTeste3h9c.RaizDesinstalar != null) ModoTeste3h9c.Registrar(res, PastaDoPrograma); // teste: grava e nao abre o Explorer
            else
            {
                try { Process.Start("explorer.exe", "\"" + PastaDoPrograma + "\""); }
                catch (Exception ex) { Logger.Warn("Desinstalar: nao abriu o Explorer: " + ex.Message); }
            }
            Application.Current.Shutdown();
        }
    }
}
