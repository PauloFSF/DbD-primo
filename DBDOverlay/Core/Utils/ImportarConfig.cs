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
    // 3h-11 etapa 2 (N8): o exe de teste GRAVA a configuracao dele na mesma raiz da pessoa, e a pasta mais recente era quase
    // sempre de teste. Agora todo exe aberto em modo de teste deixa o arquivo teste.marca na pasta <exe>_Url_<hash> dele, e a
    // importacao pula pasta com a marca. As pastas de teste de antes ganham a marca por fora (script de teste).
    public static class ImportarConfig
    {
        public const string ArgRaizDeTeste = "--diag-importar-de";
        public const string MarcaTeste = "teste.marca";
        public static bool ModoTeste(string[] linhaDeComando) =>
            (linhaDeComando ?? new string[0]).Skip(1).Any(a => a != null && a.StartsWith("--", StringComparison.Ordinal));

        // Chamado no inicio do app, antes de qualquer gravacao da configuracao. Sem modo de teste nao faz nada; nunca derruba o app
        public static void MarcarSeTeste(string configPath, string[] linhaDeComando)
        {
            try
            {
                if (!ModoTeste(linhaDeComando)) return;
                var pasta = Path.GetDirectoryName(Path.GetDirectoryName(configPath));
                if (string.IsNullOrEmpty(pasta)) return;
                var f = Path.Combine(pasta, MarcaTeste);
                if (File.Exists(f)) return;
                Directory.CreateDirectory(pasta);
                File.WriteAllText(f, "Configuracao de um exe de teste do Overlay Primo. A importacao de configuracao ignora esta pasta.\r\n");
            }
            catch (Exception ex) { Logger.Warn("Nao deu pra marcar a pasta de configuracao de teste (" + ex.GetType().Name + ")"); }
        }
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
                                && !string.Equals(Path.GetFileName(d), minha, StringComparison.OrdinalIgnoreCase)
                                && !File.Exists(Path.Combine(d, MarcaTeste))) // 3h-11 etapa 2 (N8): pasta de exe de teste fica de fora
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
