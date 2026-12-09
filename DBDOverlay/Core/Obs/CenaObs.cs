using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DBDOverlay.Core.Obs
{
    // Etapa 3h-6: grava uma colecao de cenas do OBS Studio (formato do OBS 32, o mesmo .json que ele guarda em
    // basic\scenes) pra o streamer importar em Colecao de cenas > Importar. Uma cena "Overlay Primo": Captura de jogo
    // do DBD embaixo, ajustada a tela; por cima, uma fonte Imagem por PNG do ExportadorObs. Cada PNG ja e a tela inteira
    // (1920x1080, transparente, com o overlay na posicao dele), entao toda imagem vai em 0,0 do tamanho da tela: arrastar
    // o overlay no app muda o PNG e a cena continua valendo. So escreve o arquivo; nao abre nem mexe no OBS.
    public static class CenaObs
    {
        public const string NomeColecao = "Overlay Primo";
        public const string NomeCena = "Overlay Primo";
        public const string NomeCaptura = "Captura do DBD";
        public const string NomeArquivo = "Overlay Primo - cena do OBS.json";
        // janela do jogo no formato do OBS (titulo:classe:exe); prioridade 2 = acha pelo exe, o titulo nao precisa bater
        public const string JanelaDBD = "DeadByDaylight  :UnrealWindow:DeadByDaylight-Win64-Shipping.exe";
        // tela do OBS "principal" (uuid fixo do libobs, igual em toda colecao do OBS 31/32)
        public const string CanvasPrincipal = "6c69626f-6273-4c00-9d88-c5136d61696e";

        // Alinhamento do item no OBS: esquerda 1, direita 2, cima 4
        public const int CimaEsquerda = 5;

        public sealed class Item
        {
            public string Nome, Arquivo;
        }

        public static List<Item> ItensDoExportador(ExportadorObs e) =>
            e.Fontes.Select(f => new Item
            {
                Nome = f.NomeObs, Arquivo = f.Arquivo,
            }).ToList();

        // Grava em <pasta>\NomeArquivo e devolve o caminho
        public static string Gravar(string pasta, IList<Item> itens)
        {
            Directory.CreateDirectory(pasta);
            var caminho = Path.Combine(pasta, NomeArquivo);
            var tmp = caminho + ".tmp";
            File.WriteAllText(tmp, Montar(itens), new UTF8Encoding(false));
            if (File.Exists(caminho)) File.Delete(caminho);
            File.Move(tmp, caminho);
            return caminho;
        }

        public static string Montar(IList<Item> itens)
        {
            var fontes = new List<string>();
            var itensCena = new List<string>();
            int id = 1;

            var uCaptura = Guid.NewGuid().ToString();
            fontes.Add(Fonte(NomeCaptura, uCaptura, "game_capture",
                "{\"capture_mode\":\"window\",\"window\":" + Str(JanelaDBD) + ",\"priority\":2,\"capture_cursor\":false}", null));
            // bounds_type 2 = ajustar dentro de 1920x1080 (jogo em outra resolucao continua ocupando a tela)
            itensCena.Add(ItemCena(NomeCaptura, uCaptura, id++, 0, 0, CimaEsquerda, 2, 1920, 1080));

            foreach (var it in itens)
            {
                var u = Guid.NewGuid().ToString();
                var arq = it.Arquivo.Replace('\\', '/'); // o OBS grava caminho com barra normal
                fontes.Add(Fonte(it.Nome, u, "image_source", "{\"file\":" + Str(arq) + ",\"unload\":false}", null));
                // a imagem e a tela inteira: 0,0 e ajustada a 1920x1080 como a captura (o PNG ja tem esse tamanho, escala 1)
                itensCena.Add(ItemCena(it.Nome, u, id++, 0, 0, CimaEsquerda, 2, ExportadorObs.Largura, ExportadorObs.Altura));
            }

            var uCena = Guid.NewGuid().ToString();
            var hk = "{\"OBSBasic.SelectScene\":[]}";
            fontes.Add(Fonte(NomeCena, uCena, "scene",
                "{\"id_counter\":" + id + ",\"custom_size\":false,\"items\":[" + string.Join(",", itensCena) + "]}", hk));

            var sb = new StringBuilder();
            sb.Append("{\"name\":").Append(Str(NomeColecao))
              .Append(",\"current_scene\":").Append(Str(NomeCena))
              .Append(",\"current_program_scene\":").Append(Str(NomeCena))
              .Append(",\"scene_order\":[{\"name\":").Append(Str(NomeCena)).Append("}]")
              .Append(",\"sources\":[").Append(string.Join(",", fontes)).Append(']')
              .Append(",\"groups\":[],\"transitions\":[],\"quick_transitions\":[],\"saved_projectors\":[],\"canvases\":[]")
              .Append(",\"preview_locked\":false,\"scaling_enabled\":false,\"modules\":{}")
              .Append(",\"resolution\":{\"x\":1920,\"y\":1080},\"version\":2}");
            return sb.ToString();
        }

        private static string Fonte(string nome, string uuid, string id, string settings, string hotkeys)
        {
            var sb = new StringBuilder();
            sb.Append("{\"prev_ver\":536936448,\"name\":").Append(Str(nome)).Append(",\"uuid\":").Append(Str(uuid))
              .Append(",\"id\":").Append(Str(id)).Append(",\"versioned_id\":").Append(Str(id))
              .Append(",\"settings\":").Append(settings)
              .Append(",\"mixers\":0,\"sync\":0,\"flags\":0,\"volume\":1.0,\"balance\":0.5,\"enabled\":true,\"muted\":false")
              .Append(",\"push-to-mute\":false,\"push-to-mute-delay\":0,\"push-to-talk\":false,\"push-to-talk-delay\":0")
              .Append(",\"hotkeys\":").Append(hotkeys ?? "{}")
              .Append(",\"deinterlace_mode\":0,\"deinterlace_field_order\":0,\"monitoring_type\":0");
            if (id == "scene") sb.Append(",\"canvas_uuid\":").Append(Str(CanvasPrincipal));
            sb.Append(",\"private_settings\":{}}");
            return sb.ToString();
        }

        private static string ItemCena(string nome, string uuid, int id, int x, int y, int align, int boundsType, int bw, int bh)
        {
            var sb = new StringBuilder();
            sb.Append("{\"name\":").Append(Str(nome)).Append(",\"source_uuid\":").Append(Str(uuid))
              .Append(",\"visible\":true,\"locked\":false,\"rot\":0.0,\"scale_ref\":{\"x\":1920.0,\"y\":1080.0}")
              .Append(",\"align\":").Append(align).Append(",\"bounds_type\":").Append(boundsType).Append(",\"bounds_align\":0,\"bounds_crop\":false")
              .Append(",\"crop_left\":0,\"crop_top\":0,\"crop_right\":0,\"crop_bottom\":0")
              .Append(",\"id\":").Append(id).Append(",\"group_item_backup\":false")
              .Append(",\"pos\":{\"x\":").Append(N(x)).Append(",\"y\":").Append(N(y)).Append('}')
              .Append(",\"scale\":{\"x\":1.0,\"y\":1.0}")
              .Append(",\"bounds\":{\"x\":").Append(N(bw)).Append(",\"y\":").Append(N(bh)).Append('}')
              .Append(",\"scale_filter\":\"disable\",\"blend_method\":\"default\",\"blend_type\":\"normal\"")
              .Append(",\"show_transition\":{\"duration\":0},\"hide_transition\":{\"duration\":0},\"private_settings\":{}}");
            return sb.ToString();
        }

        private static string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        public static string Str(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // O passo a passo que o app mostra (3 linhas)
        public static string PassoAPasso(string caminho) =>
            "1. No OBS: Coleção de cenas > Importar > botão \"...\" > cole o caminho acima > Abrir > Importar.\n" +
            "2. No OBS: Coleção de cenas > \"" + NomeColecao + "\".\n" +
            "3. Deixe este app aberto (pode minimizar): os overlays aparecem na live e os atalhos valem com o jogo na frente.";
    }
}
