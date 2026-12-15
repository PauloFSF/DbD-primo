using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace DBDOverlay.Core.Utils
{
    // 3h-10b (L1#3): o .NET guarda a configuracao numa pasta com o hash do CAMINHO do exe
    // (%LOCALAPPDATA%\Overlay_Primo\<exe>_Url_<hash>\<versao>\user.config). Extrair a versao nova em outra pasta abria tudo
    // zerado (streak, recordes, WR, atalhos, posicoes). Sem user.config proprio, o app copia o user.config mais recente das
    // outras pastas do mesmo exe. A origem so e lida (File.Copy), nunca alterada nem apagada.
    // Modo de teste (qualquer argumento "--"): NAO importa, pra um exe de teste nunca trazer a configuracao de quem usa o PC.
    // So o teste da importacao liga, apontando uma raiz plantada por ele: --diag-importar-de <raiz>.
    public static class ImportarConfig
    {
        public const string ArgRaizDeTeste = "--diag-importar-de";
        public static string Resultado { get; private set; } = "nao tentou"; // o teste le

        public static bool Tentar(string configPath, string[] linhaDeComando)
        {
            try
            {
                var args = (linhaDeComando ?? new string[0]).Skip(1).ToArray(); // [0] e o exe
                string raiz;
                int i = Array.IndexOf(args, ArgRaizDeTeste);
                if (i >= 0 && i + 1 < args.Length) raiz = args[i + 1];
                else if (args.Any(a => a.StartsWith("--", StringComparison.Ordinal))) { Resultado = "desligada (modo de teste)"; return false; }
                else raiz = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(configPath)));

                var minha = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(configPath))) ?? string.Empty;
                int u = minha.IndexOf("_Url_", StringComparison.OrdinalIgnoreCase);
                if (u <= 0 || raiz == null || !Directory.Exists(raiz)) { Resultado = "sem pasta de origem"; return false; }
                var prefixo = minha.Substring(0, u + 5);

                var origem = Directory.GetDirectories(raiz)
                    .Where(d => Path.GetFileName(d).StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)
                                && !string.Equals(Path.GetFileName(d), minha, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(d => Directory.GetFiles(d, "user.config", SearchOption.AllDirectories))
                    .Where(Valido)
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                    .FirstOrDefault();
                if (origem == null) { Resultado = "nada pra importar"; return false; }

                Directory.CreateDirectory(Path.GetDirectoryName(configPath));
                File.Copy(origem, configPath, false);
                Resultado = "importado de " + origem;
                Logger.Info("Configuracao trazida da pasta anterior: " + origem);
                return true;
            }
            catch (Exception ex)
            {
                Resultado = "erro " + ex.GetType().Name;
                Logger.Warn("Nao deu pra trazer a configuracao anterior (" + ex.GetType().Name + ": " + ex.Message + "); abre com a de fabrica");
                return false;
            }
        }

        // XML que abre e tem a secao das configuracoes do usuario; estragado fica de fora (nao copia problema pra pasta nova)
        private static bool Valido(string arquivo)
        {
            try
            {
                var x = XDocument.Load(arquivo);
                return x.Root?.Name.LocalName == "configuration" && x.Root.Element("userSettings")?.Elements().Any() == true;
            }
            catch (Exception) { return false; }
        }
    }
}
