# Retratos dos survivors: origem e direitos

Esta pasta traz os 55 retratos dos survivors de Dead by Daylight (PNG, 512x512), um por arquivo, com o nome que o Overlay Primo procura: o nome do survivor em inglês em minúsculas, sem acento, com `-` no lugar do espaço (`dwight-fairfield.png`, `elodie-rakoto.png`). No app, o survivor só troca a foto do cartão; a fila de pedidos aceita survivor como aceita killer.

## De quem são

As imagens NÃO são do Overlay Primo e NÃO estão sob a licença Apache-2.0 do projeto. A Apache-2.0 cobre só o código.

©2026 and BEHAVIOUR and other related trademarks and logos belong to Behaviour Interactive Inc. All rights reserved.

20 dos 55 survivors são personagens licenciados de outras obras (coluna `licenciado` = `sim` no `CREDITOS_SURVIVORS.csv`, tirada da categoria Licensed Characters da wiki). Esses personagens e as suas marcas pertencem aos respectivos donos e licenciadores.

O Overlay Primo é um projeto de fã, não oficial, sem afiliação, autorização ou patrocínio da Behaviour Interactive nem dos licenciadores. É gratuito: não se vende e não pede doação. Se a Behaviour ou um licenciador pedir, as imagens saem do projeto.

## De onde vieram

Da wiki da comunidade de Dead by Daylight no wiki.gg (`https://deadbydaylight.wiki.gg`), baixadas em 29/12/2026, uma vez, pela API MediaWiki do site. A wiki diz que o conteúdo do jogo é propriedade dos respectivos donos; a licença Creative Commons da wiki vale só para o que ela pode licenciar, não para a arte do jogo.

O `CREDITOS_SURVIVORS.csv` (separado por `;`) traz, para cada retrato:

|Coluna|O que é|
|-|-|
|`arquivo`|o nome do arquivo nesta pasta|
|`nome_en`, `num_wiki`, `licenciado`|o survivor, o número dele na wiki e se é personagem licenciado|
|`arquivo_wiki_gg`, `pagina_do_arquivo`, `url_baixada`|o nome do arquivo na wiki, a página dele e o endereço exato que foi baixado|
|`largura`, `altura`, `bytes`, `sha256`|o que está gravado aqui; o `sha256` confere que o arquivo não mudou|
|`bytes_original_wiki`, `sha1_original_wiki`, `igual_ao_original_wiki`|o tamanho e o sha1 do original segundo a API da wiki|

Por que o sha1 não bate com o da wiki: a CDN do site (Cloudflare Polish, cabeçalho `cf-polished: ok, orig_size=...`) recomprime o PNG na entrega, então o arquivo recebido é menor que o original e tem outro hash. A imagem continua sendo 512x512 RGBA; não foi editada aqui. Nenhuma marca d'água ou crédito foi tirado.
