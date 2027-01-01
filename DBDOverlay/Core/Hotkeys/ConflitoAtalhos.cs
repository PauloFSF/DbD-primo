using DBDOverlay.Core.Utils;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Input;

namespace DBDOverlay.Core.Hotkeys
{
    // 3h-8c parte 3 (achado 7): atalho repetido dentro do app, ou ja tomado por outro programa, falhava calado (o Windows
    // recusa o RegisterHotKey e nada avisava). Confere os 17 atalhos e diz na aba qual nao vai funcionar e por que, sem caixa
    // de dialogo (nao atrapalha partida). Confere ao abrir, quando um atalho muda na configuracao e quando o jogo vem pra
    // frente (e la que o registro de verdade acontece). Warn no log so quando a lista de problemas muda.
    public static class ConflitoAtalhos
    {
        private sealed class Atalho
        {
            public HotKeyType Id; public string Nome, Mod, Tecla;
            public Atalho(HotKeyType id, string nome, string mod, string tecla) { Id = id; Nome = nome; Mod = mod; Tecla = tecla; }
        }

        private static readonly Atalho[] todos =
        {
            new Atalho(HotKeyType.Read, "ler o mapa", "ReadModifier", "ReadKey"),
            new Atalho(HotKeyType.NextMap, "próxima variação do mapa", "NextMapModifier", "NextMapKey"),
            new Atalho(HotKeyType.PreviousMap, "variação anterior do mapa", "PreviousMapModifier", "PreviousMapKey"),
            new Atalho(HotKeyType.CreateScreenshots, "salvar capturas", "CreateScreenshotsModifier", "CreateScreenshotsKey"),
            new Atalho(HotKeyType.DueloAvancar, "X1: avançar", "DueloAvancarModificador", "DueloAvancarTecla"),
            new Atalho(HotKeyType.DueloZerar, "X1: zerar rodada", "DueloZerarModificador", "DueloZerarTecla"),
            new Atalho(HotKeyType.StreakVenci, "venci", "StreakVenciModificador", "StreakVenciTecla"),
            new Atalho(HotKeyType.StreakPerdi, "perdi", "StreakPerdiModificador", "StreakPerdiTecla"),
            new Atalho(HotKeyType.RetratoProximo, "próximo killer", "RetratoProximoModificador", "RetratoProximoTecla"),
            new Atalho(HotKeyType.RetratoAnterior, "killer anterior", "RetratoAnteriorModificador", "RetratoAnteriorTecla"),
            new Atalho(HotKeyType.StreakMais, "+1", "StreakMaisModificador", "StreakMaisTecla"),
            new Atalho(HotKeyType.StreakMenos, "−1", "StreakMenosModificador", "StreakMenosTecla"),
            new Atalho(HotKeyType.StreakReset, "reset", "StreakResetModificador", "StreakResetTecla"),
            new Atalho(HotKeyType.StreakSet, "set", "StreakSetModificador", "StreakSetTecla"),
            new Atalho(HotKeyType.StreakZerarRecorde, "zerar recorde", "StreakZerarRecordeModificador", "StreakZerarRecordeTecla"),
            new Atalho(HotKeyType.FilaMais, "fila +1", "FilaMaisModificador", "FilaMaisTecla"),
            new Atalho(HotKeyType.FilaMenos, "fila −1", "FilaMenosModificador", "FilaMenosTecla"),
        };

        private static readonly HashSet<string> chaves = new HashSet<string>(todos.SelectMany(a => new[] { a.Mod, a.Tecla }));

        // O texto do aviso (vazio = tudo certo). As abas mostram; muda junto com o evento.
        public static string Texto { get; private set; } = string.Empty;
        public static event EventHandler Mudou;
        private static bool ligado;

        // Chamado uma vez, na thread da tela, com a janela principal pronta
        public static void Ligar()
        {
            if (ligado) return;
            ligado = true;
            Settings.Default.PropertyChanged += (s, e) => { if (chaves.Contains(e.PropertyName)) Conferir(); };
            Conferir();
            if (Texto.Length == 0) Logger.Info("Atalhos: todos os atalhos estao livres");
        }

        public static void Conferir()
        {
            if (!ligado) return;
            List<string> problemas;
            try { problemas = Problemas(); }
            catch (Exception ex) { Logger.Warn("Atalhos: nao deu pra conferir os atalhos: " + ex.Message); return; }
            var texto = problemas.Count == 0 ? string.Empty
                : (problemas.Count == 1 ? "Atalho que não vai funcionar: " : "Atalhos que não vão funcionar: ") + string.Join("; ", problemas) + ".";
            if (texto == Texto) return;
            Texto = texto;
            if (texto.Length > 0) Logger.Warn("Atalhos: " + string.Join(" | ", problemas));
            else Logger.Info("Atalhos: todos os atalhos estao livres");
            Mudou?.Invoke(null, EventArgs.Empty);
        }

        private static List<string> Problemas()
        {
            var s = Settings.Default;
            var vistos = new Dictionary<long, Atalho>();
            var saida = new List<string>();
            foreach (var a in todos)
            {
                uint mod = Convert.ToUInt32(s[a.Mod]), tecla = Convert.ToUInt32(s[a.Tecla]);
                if (tecla == 0) continue; // sem atalho
                if (!FuncoesAntigas.GanchosEX1 && (a.Id == HotKeyType.DueloAvancar || a.Id == HotKeyType.DueloZerar || a.Id == HotKeyType.CreateScreenshots)) continue; // 3h-11: X1 e "salvar capturas" escondidos
                var combo = ((long)mod << 32) | tecla;
                var nome = "\"" + a.Nome + "\" (" + Combinacao(mod, tecla) + ")";
                if (vistos.TryGetValue(combo, out var primeiro))
                {
                    saida.Add(nome + " repete o atalho de \"" + primeiro.Nome + "\" no app");
                    continue;
                }
                vistos[combo] = a;
                // registrado agora (jogo na frente): vale o que o Windows respondeu; senao, pergunta se a combinacao esta livre
                var aceito = KeyboardHook.Instance.Aceito((int)a.Id);
                bool livre = aceito ?? KeyboardHook.Instance.Livre((ModifierKeys)mod, (Keys)tecla);
                if (!livre) saida.Add(nome + " já é usado por outro programa");
            }
            return saida;
        }

        public static string Combinacao(uint mod, uint tecla)
        {
            var partes = new List<string>();
            if ((mod & 2) != 0) partes.Add("Ctrl");
            if ((mod & 1) != 0) partes.Add("Alt");
            if ((mod & 4) != 0) partes.Add("Shift");
            if ((mod & 8) != 0) partes.Add("Win");
            partes.Add(UI.Tabs.DueloTabView.NomeDaTecla((Keys)tecla));
            return string.Join("+", partes);
        }
    }
}
