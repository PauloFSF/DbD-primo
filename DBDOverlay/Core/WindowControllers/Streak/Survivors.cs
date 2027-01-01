using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DBDOverlay.Core.WindowControllers.Streak
{
    // 3h-11 etapa 3: os survivors. So trocam a FOTO do cartao (o contador, o recorde e o BEST continuam os do killer do
    // streak) e entram na fila de pedidos como um killer. Lista gerada de RetratosSurvivors\CREDITOS_SURVIVORS.csv por
    // script (fora do repositorio). Os retratos vem na pasta RetratosSurvivors ao lado do exe (origem e direitos em
    // RetratosSurvivors\CREDITOS_SURVIVORS.md). O nome e o mesmo em PT e EN (nome proprio).
    public static class Survivors
    {
        public const string PastaPadrao = "RetratosSurvivors";
        public const string SubpastaNaEscolhida = "Survivors";

        public static readonly IReadOnlyList<Killer> Todos = new List<Killer>
        {
            new Killer(1, "Dwight Fairfield", "Dwight Fairfield", "S01_DwightFairfield_Portrait.png"),
            new Killer(2, "Meg Thomas", "Meg Thomas", "S02_MegThomas_Portrait.png"),
            new Killer(3, "Claudette Morel", "Claudette Morel", "S03_ClaudetteMorel_Portrait.png"),
            new Killer(4, "Jake Park", "Jake Park", "S04_JakePark_Portrait.png"),
            new Killer(5, "Nea Karlsson", "Nea Karlsson", "S05_NeaKarlsson_Portrait.png"),
            new Killer(6, "Laurie Strode", "Laurie Strode", "S06_LaurieStrode_Portrait.png"),
            new Killer(7, "Ace Visconti", "Ace Visconti", "S07_AceVisconti_Portrait.png"),
            new Killer(8, "William \"Bill\" Overbeck", "William \"Bill\" Overbeck", "S08_BillOverbeck_Portrait.png"),
            new Killer(9, "Feng Min", "Feng Min", "S09_FengMin_Portrait.png"),
            new Killer(10, "David King", "David King", "S10_DavidKing_Portrait.png"),
            new Killer(11, "Quentin Smith", "Quentin Smith", "S11_QuentinSmith_Portrait.png"),
            new Killer(12, "Detective David Tapp", "Detective David Tapp", "S12_DavidTapp_Portrait.png"),
            new Killer(13, "Kate Denson", "Kate Denson", "S13_KateDenson_Portrait.png"),
            new Killer(14, "Adam Francis", "Adam Francis", "S14_AdamFrancis_Portrait.png"),
            new Killer(15, "Jeffrey \"Jeff\" Johansen", "Jeffrey \"Jeff\" Johansen", "S15_JeffJohansen_Portrait.png"),
            new Killer(16, "Jane Romero", "Jane Romero", "S16_JaneRomero_Portrait.png"),
            new Killer(17, "Ashley J. Williams", "Ashley J. Williams", "S17_AshWilliams_Portrait.png"),
            new Killer(18, "Nancy Wheeler", "Nancy Wheeler", "S18_NancyWheeler_Portrait.png"),
            new Killer(19, "Steve Harrington", "Steve Harrington", "S19_SteveHarrington_Portrait.png"),
            new Killer(20, "Yui Kimura", "Yui Kimura", "S20_YuiKimura_Portrait.png"),
            new Killer(21, "Zarina Kassir", "Zarina Kassir", "S21_ZarinaKassir_Portrait.png"),
            new Killer(22, "Cheryl Mason", "Cheryl Mason", "S22_CherylMason_Portrait.png"),
            new Killer(23, "Felix Richter", "Felix Richter", "S23_FelixRichter_Portrait.png"),
            new Killer(24, "Élodie Rakoto", "Élodie Rakoto", "S24_ElodieRakoto_Portrait.png"),
            new Killer(25, "Lee Yun-jin", "Lee Yun-jin", "S25_LeeYun-jin_Portrait.png"),
            new Killer(26, "Jill Valentine", "Jill Valentine", "S26_JillValentine_Portrait.png"),
            new Killer(27, "Leon Scott Kennedy", "Leon Scott Kennedy", "S27_LeonScottKennedy_Portrait.png"),
            new Killer(28, "Mikaela Reid", "Mikaela Reid", "S28_MikaelaReid_Portrait.png"),
            new Killer(29, "Jonah Vasquez", "Jonah Vasquez", "S29_JonahVasquez_Portrait.png"),
            new Killer(30, "Yoichi Asakawa", "Yoichi Asakawa", "S30_YoichiAsakawa_Portrait.png"),
            new Killer(31, "Haddie Kaur", "Haddie Kaur", "S31_HaddieKaur_Portrait.png"),
            new Killer(32, "Ada Wong", "Ada Wong", "S32_AdaWong_Portrait.png"),
            new Killer(33, "Rebecca Chambers", "Rebecca Chambers", "S33_RebeccaChambers_Portrait.png"),
            new Killer(34, "Vittorio Toscano", "Vittorio Toscano", "S34_VittorioToscano_Portrait.png"),
            new Killer(35, "Thalita Lyra", "Thalita Lyra", "S35_ThalitaLyra_Portrait.png"),
            new Killer(36, "Renato Lyra", "Renato Lyra", "S36_RenatoLyra_Portrait.png"),
            new Killer(37, "Gabriel Soma", "Gabriel Soma", "S37_GabrielSoma_Portrait.png"),
            new Killer(38, "Nicolas Cage", "Nicolas Cage", "S38_NicolasCage_Portrait.png"),
            new Killer(39, "Ellen Ripley", "Ellen Ripley", "S39_EllenRipley_Portrait.png"),
            new Killer(40, "Alan Wake", "Alan Wake", "S40_AlanWake_Portrait.png"),
            new Killer(41, "Sable Ward", "Sable Ward", "S41_SableWard_Portrait.png"),
            new Killer(42, "Aestri Yazar & Baermar Uraz", "Aestri Yazar & Baermar Uraz", "S42_TheTroupe_Portrait.png"),
            new Killer(43, "Lara Croft", "Lara Croft", "S43_LaraCroft_Portrait.png"),
            new Killer(44, "Trevor Belmont", "Trevor Belmont", "S44_TrevorBelmont_Portrait.png"),
            new Killer(45, "Taurie Cain", "Taurie Cain", "S45_TaurieCain_Portrait.png"),
            new Killer(46, "Orela Rose", "Orela Rose", "S46_OrelaRose_Portrait.png"),
            new Killer(47, "Rick Grimes", "Rick Grimes", "S47_RickGrimes_Portrait.png"),
            new Killer(48, "Michonne Grimes", "Michonne Grimes", "S48_MichonneGrimes_Portrait.png"),
            new Killer(49, "Vee Boonyasak", "Vee Boonyasak", "S49_VeeBoonyasak_Portrait.png"),
            new Killer(50, "Dustin Henderson", "Dustin Henderson", "S50_DustinHenderson_Portrait.png"),
            new Killer(51, "Eleven", "Eleven", "S51_Eleven_Portrait.png"),
            new Killer(52, "Kwon Tae-young", "Kwon Tae-young", "S52_KwonTae-young_Portrait.png"),
            new Killer(53, "Shane Wiigwaas", "Shane Wiigwaas", "S53_ShaneWiigwaas_Portrait.png"),
            new Killer(54, "Aurora Stardotter", "Aurora Stardotter", "S54_AuroraStardotter_Portrait.png"),
            new Killer(55, "Sienna Shaw", "Sienna Shaw", "S55_SiennaShaw_Portrait.png"),
        };

        public static Killer PorSlug(string slug) => Todos.FirstOrDefault(k => k.Slug == slug);
        public static bool Eh(Killer k) => k != null && Todos.Contains(k);
        // A fila aceita killer e survivor: o killer primeiro (os slugs nao se repetem; o teste confere)
        public static Killer PersonagemPorSlug(string slug) => Killers.PorSlug(slug) ?? PorSlug(slug);

        public static string Pasta => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PastaPadrao);

        // Pasta de retratos escolhida pelo usuario: procura antes em <pasta>\Survivors; depois na RetratosSurvivors ao lado do exe
        public static string ProcurarRetrato(string pastaKillers, Killer s)
        {
            if (!Eh(s)) return null;
            if (!string.IsNullOrEmpty(pastaKillers))
            {
                var a = Killers.ProcurarRetrato(Path.Combine(pastaKillers, SubpastaNaEscolhida), s);
                if (a != null) return a;
            }
            return Killers.ProcurarRetrato(Pasta, s);
        }

        // Retrato de killer ou de survivor (fila, pilula e lista da fila)
        public static string ProcurarRetratoDe(string pastaKillers, Killer k) => Eh(k) ? ProcurarRetrato(pastaKillers, k) : Killers.ProcurarRetrato(pastaKillers, k);
    }
}
