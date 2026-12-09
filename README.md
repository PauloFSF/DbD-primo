# Overlay Primo

[![Baixar o Overlay Primo](https://img.shields.io/badge/BAIXAR-Overlay%20Primo%20%28Windows%29-9F1425?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PauloFSF/DbD-primo/releases/latest/download/OverlayPrimo.zip)

Overlay em portugues pro Dead by Daylight: mostra o mapa da partida na tela, conta o streak de vitorias de killer com o recorde, tem placar de duelo X1 e fila de pedidos, e exporta tudo como imagem pro OBS.

## Como usar

1. Clique no botao **BAIXAR** acima.
2. Descompacte o zip em qualquer pasta.
3. Abra `OverlayPrimo.exe` (Windows 10 ou 11; o .NET Framework 4.8 ja vem no Windows).
4. No jogo, use o modo de tela **Tela cheia em janela** (Windowed Fullscreen), pra o overlay ficar por cima.

## E seguro?

Sim. O codigo inteiro esta aqui, aberto, e qualquer pessoa pode ler e compilar.

- **Nao usa a internet.** O programa nao envia nem baixa nada. Nao tem atualizador automatico, conta, login nem coleta de dados.
- **Nao mexe no jogo.** Nao le a memoria do jogo nem injeta nada nele. So tira print de um pedaco da tela e le o texto (OCR, com o Tesseract) pra reconhecer o mapa e os ganchos da partida. Quando voce le o mapa pelo atalho, o ultimo print do nome do mapa fica guardado na pasta `Images` do proprio programa, pra conferencia. Nada sai do seu PC.
- **Nao grava o que voce digita.** Os atalhos de teclado sao registrados no Windows do jeito padrao (RegisterHotKey): o programa so fica sabendo quando voce aperta os atalhos dele.
- **Nao precisa de administrador** e nao instala nada: apagar a pasta remove o programa. As configuracoes ficam na sua pasta de usuario do Windows.
- **ReShade e opcional.** So se voce apontar a pasta de filtros do ReShade, o programa troca o arquivo de filtro (`.ini`) conforme o mapa, dentro dessa pasta. Sem isso, ele nao toca no ReShade.
- **O aviso azul do Windows** ("O Windows protegeu o computador") aparece porque o programa nao tem assinatura digital, um certificado pago. E comum em projeto gratuito e pequeno. Pra abrir, clique em "Mais informacoes" e depois em "Executar assim mesmo".
- O unico link que o programa abre e o do projeto original, na aba Sobre, e so quando voce clica.

## Licenca e creditos

Projeto de fa, **nao oficial**, sem afiliacao, autorizacao ou patrocinio da Behaviour Interactive. Gratuito: sem venda e sem pedido de doacao. Baseado no [dbd-overlay](https://github.com/H4RDC0RN/dbd-overlay) de H4RDC0RN.

A Apache-2.0 (`LICENSE`, `NOTICE`) cobre **so o codigo**. Os retratos dos killers em `DBDOverlay/Retratos/` nao sao deste projeto: ©2026 and BEHAVIOUR and other related trademarks and logos belong to Behaviour Interactive Inc. All rights reserved. Os personagens licenciados pertencem aos respectivos donos. Origem e hash de cada imagem em `DBDOverlay/Retratos/CREDITOS_RETRATOS.md`.

---

## Texto do projeto original (em ingles)

### DBD Overlay
**DBD Overlay** is an application to automatically recognize current map in Dead by Daylight and put corresponding map overlay on top of your screen. Some new features also will be added in near feature.
## Features
- **Auto mode** (set map overlay automatically)
- **Manual mode** through TAB menu (more precise)
- **ReShade** integration to apply filters according to recognized map
- Works with most in game **languages** of Dead by Daylight
- Configure **position**, **size** and **opacity** of map overlay
- Switching between **map variations** (like Ormond, Yamaoka etc.)
- Configurable **hotkeys**
## How to install
- Download zip archive (OverlayPrimo.zip) from [Latest Release](https://github.com/PauloFSF/DbD-primo/releases/latest)
- Unpack to any folder
- Launch OverlayPrimo.exe
### First launch
When app first time opened on you PC, you have to accept MIcrosoft Defender SmartScreen window.

To do this:

- Click 'More info'
- Click 'Run anyway'
## How to use
### Important

First of all you have to set DBD to **Windowed Fullscreen** mode. This will allow overlay be on top of it. 

How to do this:
- Open 'Options' in DBD
- Open 'Graphics' tab
- Set 'Full screen mode' option to 'Windowed Fullscreen'

### User Guide
If you are new user, check out the [User Guide](https://github.com/H4RDC0RN/dbd-overlay/wiki/How-to-use)
## How it works
**DBD Overlay** just take screenshots and recognize text from it. It doesn't interact with any game processes so can't be considered as exploits. It's completely legal.
