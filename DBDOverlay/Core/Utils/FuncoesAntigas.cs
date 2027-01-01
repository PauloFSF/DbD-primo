namespace DBDOverlay.Core.Utils
{
    // 3h-11 (item 9): "Ganchos e timer" e "X1" sairam do menu. O codigo fica; pra voltar, trocar pra true: as abas, os
    // atalhos do X1 (9005/9006), a janela dos ganchos, o painel lateral e os PNG ganchos/x1 do OBS voltam. A migracao de uma
    // vez (MigrouSemGanchosX1) so desligou as chaves de quem usava; voltar nao religa nada sozinho.
    // static readonly (e nao const) pra o compilador nao avisar de codigo inalcancavel.
    public static class FuncoesAntigas
    {
        public static readonly bool GanchosEX1 = false;
    }
}
