using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DBDOverlay.Core.WindowControllers.Streak
{
    // Lista dos killers pro retrato (etapa 3f). Gerada de pesquisas\dbd-retratos-killers\killers.csv
    // pelo tmp\scripts_3f\gerar_killers_cs.py. Os 45 retratos vem na pasta Retratos (copiada ao lado do exe no build, creditos em
    // Retratos\CREDITOS_RETRATOS.md); o retrato e lido dessa pasta
    // (ao lado do exe, ou a que o usuario escolher). Os nomes em PORTUGUES ainda precisam de conferencia na tela do jogo.
    public sealed class Killer
    {
        public int Numero { get; }
        public string NomeEn { get; }
        public string NomePt { get; }
        public string ArquivoWiki { get; }
        public string Slug { get; }

        public Killer(int numero, string en, string pt, string arquivoWiki)
        {
            Numero = numero; NomeEn = en; NomePt = pt; ArquivoWiki = arquivoWiki;
            Slug = Killers.Slug(en);
        }

        // Nome de arquivo que o app procura primeiro: slug do nome em ingles + .png (ex.: the-trapper.png)
        public string ArquivoEsperado => Slug + ".png";
        public string NaLista => $"{NomePt} ({NomeEn})";
        // 3h-3b: o nome que os overlays mostram, pela chave "Nome do killer" (Configuracoes); e o mesmo sem artigo
        public string NomeExibido => Killers.NomesEmIngles ? NomeEn : NomePt;
        public string NomeSemArtigo
        {
            get
            {
                var n = NomeExibido;
                foreach (var a in new[] { "The ", "O ", "A " }) if (n.StartsWith(a)) return n.Substring(a.Length);
                return n;
            }
        }
        public override string ToString() => NaLista;
    }

    public static class Killers
    {
        public const string PastaPadrao = "Retratos";

        // 3h-3b: idioma do nome do killer em TODOS os overlays (cartao Classico, Lateral, Compacto, fila, PNG do OBS) e na grade da aba
        public const string IdiomaPt = "PT", IdiomaEn = "EN";
        public static bool NomesEmIngles => DBDOverlay.Properties.Settings.Default.NomeKillerIdioma != IdiomaPt; // padrao: ingles (escolha do usuario)
        public static event EventHandler IdiomaDosNomesMudou;
        public static void AplicarIdiomaDosNomes(string idioma)
        {
            DBDOverlay.Properties.Settings.Default.NomeKillerIdioma = idioma == IdiomaPt ? IdiomaPt : IdiomaEn;
            IdiomaDosNomesMudou?.Invoke(null, EventArgs.Empty);
        }
        private static readonly string[] extensoes = { ".png", ".jpg", ".jpeg" };

        public static readonly IReadOnlyList<Killer> Todos = new List<Killer>
        {
            new Killer(1, "The Trapper", "O Caçador", "K01_TheTrapper_Portrait.png"),
            new Killer(2, "The Wraith", "O Espectro", "K02_TheWraith_Portrait.png"),
            new Killer(3, "The Hillbilly", "O Caipira", "K03_TheHillbilly_Portrait.png"),
            new Killer(4, "The Nurse", "A Enfermeira", "K04_TheNurse_Portrait.png"),
            new Killer(5, "The Shape", "O Vulto", "K05_TheShape_Portrait.png"),
            new Killer(6, "The Hag", "A Bruxa", "K06_TheHag_Portrait.png"),
            new Killer(7, "The Doctor", "O Médico", "K07_TheDoctor_Portrait.png"),
            new Killer(8, "The Huntress", "A Caçadora", "K08_TheHuntress_Portrait.png"),
            new Killer(9, "The Cannibal", "O Canibal", "K09_TheCannibal_Portrait.png"),
            new Killer(10, "The Nightmare", "O Pesadelo", "K10_TheNightmare_Portrait.png"),
            new Killer(11, "The Pig", "A Porca", "K11_ThePig_Portrait.png"),
            new Killer(12, "The Clown", "O Palhaço", "K12_TheClown_Portrait.png"),
            new Killer(13, "The Spirit", "O Espírito", "K13_TheSpirit_Portrait.png"),
            new Killer(14, "The Legion", "A Legião", "K14_TheLegion_Portrait.png"),
            new Killer(15, "The Plague", "A Praga", "K15_ThePlague_Portrait.png"),
            new Killer(16, "The Ghost Face", "O Ghost Face", "K16_TheGhostFace_Portrait.png"),
            new Killer(17, "The Demogorgon", "O Demogorgon", "K17_TheDemogorgon_Portrait.png"),
            new Killer(18, "The Oni", "O Oni", "K18_TheOni_Portrait.png"),
            new Killer(19, "The Deathslinger", "O Mercenário", "K19_TheDeathslinger_Portrait.png"),
            new Killer(20, "The Executioner", "O Carrasco", "K20_TheExecutioner_Portrait.png"),
            new Killer(21, "The Blight", "O Flagelo", "K21_TheBlight_Portrait.png"),
            new Killer(22, "The Twins", "Os Gêmeos", "K22_TheTwins_Portrait.png"),
            new Killer(23, "The Trickster", "O Trapaça", "K23_TheTrickster_Portrait.png"),
            new Killer(24, "The Nemesis", "O Nemesis", "K24_TheNemesis_Portrait.png"),
            new Killer(25, "The Cenobite", "O Cenobita", "K25_TheCenobite_Portrait.png"),
            new Killer(26, "The Artist", "A Artista", "K26_TheArtist_Portrait.png"),
            new Killer(27, "The Onryō", "A Onryō", "K27_TheOnryo_Portrait.png"),
            new Killer(28, "The Dredge", "A Draga", "K28_TheDredge_Portrait.png"),
            new Killer(29, "The Mastermind", "O Vilão", "K29_TheMastermind_Portrait.png"),
            new Killer(30, "The Knight", "O Cavaleiro", "K30_TheKnight_Portrait.png"),
            new Killer(31, "The Skull Merchant", "Negociante de Crânios", "K31_TheSkullMerchant_Portrait.png"),
            new Killer(32, "The Singularity", "A Singularidade", "K32_TheSingularity_Portrait.png"),
            new Killer(33, "The Xenomorph", "O Xenomorfo", "K33_TheXenomorph_Portrait.png"),
            new Killer(34, "The Good Guy", "O Cara Legal", "K34_TheGoodGuy_Portrait.png"),
            new Killer(35, "The Unknown", "Desconhecido", "K35_TheUnknown_Portrait.png"),
            new Killer(36, "The Lich", "O Lich", "K36_TheLich_Portrait.png"),
            new Killer(37, "The Dark Lord", "O Senhor das Trevas", "K37_TheDarkLord_Portrait.png"),
            new Killer(38, "The Houndmaster", "A Mestra da Matilha", "K38_TheHoundmaster_Portrait.png"),
            new Killer(39, "The Ghoul", "Ghoul", "K39_TheGhoul_Portrait.png"),
            new Killer(40, "The Animatronic", "O Animatrônico", "K40_TheAnimatronic_Portrait.png"),
            new Killer(41, "The Krasue", "A Krasue", "K41_TheKrasue_Portrait.png"),
            new Killer(42, "The First", "Número Um", "K42_TheFirst_Portrait.png"),
            new Killer(43, "The Slasher", "O Matador", "K43_TheSlasher_Portrait.png"),
            new Killer(44, "The Judgment", "O Julgamento", "K44_TheJudgment_Portrait.png"),
            new Killer(45, "The Terrifier", "O Terrifier", "K45_TheTerrifier_Portrait.png"),
        };

        // "The Onryō" -> "the-onryo": minusculas, sem acento, o que nao e letra ou numero vira '-'
        public static string Slug(string nome)
        {
            var sb = new StringBuilder();
            foreach (var c in (nome ?? string.Empty).Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        public static Killer PorSlug(string slug) => Todos.FirstOrDefault(k => k.Slug == slug);

        public static int Indice(string slug)
        {
            for (int i = 0; i < Todos.Count; i++) if (Todos[i].Slug == slug) return i;
            return -1;
        }

        // Proximo/anterior na lista, dando a volta. Sem killer escolhido: o primeiro (ou o ultimo, voltando).
        public static Killer Vizinho(string slug, int passo)
        {
            int i = Indice(slug), n = Todos.Count;
            if (i < 0) return passo >= 0 ? Todos[0] : Todos[n - 1];
            return Todos[((i + passo) % n + n) % n];
        }

        // Pasta vazia = pasta Retratos ao lado do exe
        public static string Pasta(string escolhida) =>
            string.IsNullOrWhiteSpace(escolhida) ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PastaPadrao) : escolhida;

        // Ordem: slug.png, slug.jpg, slug.jpeg, e o nome do arquivo da wiki (K01_TheTrapper_Portrait.png). Nada achado: null.
        public static string ProcurarRetrato(string pasta, Killer k)
        {
            if (k == null || string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta)) return null;
            foreach (var ext in extensoes)
            {
                var p = Path.Combine(pasta, k.Slug + ext);
                if (File.Exists(p)) return p;
            }
            var w = Path.Combine(pasta, k.ArquivoWiki);
            return File.Exists(w) ? w : null;
        }
    }
}
