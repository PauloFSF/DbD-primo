# Overlay Primo

[![Baixar o Overlay Primo](https://img.shields.io/badge/BAIXAR-Overlay%20Primo%20%28Windows%29-9F1425?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PauloFSF/DbD-primo/releases/latest/download/OverlayPrimo.zip)

Overlay em português pro Dead by Daylight: mostra o mapa da partida na tela, conta o streak de vitórias de killer com o recorde, tem fila de pedidos e exporta tudo como imagem pro OBS.

## Como usar

1. Clique no botão **BAIXAR** acima.
2. Descompacte o zip em qualquer pasta.
3. Abra `OverlayPrimo.exe` (Windows 10 ou 11; o .NET Framework 4.8 já vem no Windows).
4. No jogo, use o modo de tela **Tela cheia em janela** (Windowed Fullscreen), pra o overlay ficar por cima.

### Opções que ajudam

- **Esconder os overlays fora do jogo** (vem desligado): ligado, os overlays somem da sua tela quando o jogo não está na frente e a live continua mostrando. Voltam na hora quando o jogo ou o programa fica na frente. Pra ligar: *Configurações*, *Esconder os overlays quando o jogo não estiver em foco*. Quem vem de uma versão anterior recebe essa opção desligada uma vez; se ligar de novo, ela fica ligada.
- **Streak e retrato:**
  - *Esconder da minha tela*: some da sua tela e a live continua mostrando. O mapa continua na sua tela. (É a mesma opção *Só no OBS* das Configurações.)
  - *Tamanho do texto* e *Tamanho da foto* (50% a 200%) e *Cor do BEST* (8 cores prontas ou uma cor sua; a letra se ajusta pra continuar legível).
- **Fila de pedidos:** clique na foto do killer pra escolher o killer da fila, ou digite parte do nome pra achar mais rápido (não muda o killer do streak). Use **-** e **+** pra contar os jogos feitos.
- **Mover o overlay:** dá pra encostar na borda e até sair um pouco da tela; sempre sobra um pedaço pra pegar de volta. O ranking tem lugar próprio, separado do cartão.
- **Atalhos funcionam fora do jogo (Alt+Tab)** (Configurações): vem desligado.
- **Tema da janela:** 4 temas pro visual do programa (Clássico, Flyrie, Flyrie Grafite e Flyrie Sangue). Pra trocar: *Configurações*, *Aparência do programa*, *Tema do programa*. Muda só a janela do programa; os overlays e as imagens do OBS continuam iguais.
- **O X manda pra bandeja:** fechar a janela no X não fecha o programa. Ele vai pra bandeja do Windows, perto do relógio, e os overlays continuam funcionando. Clique no ícone pra abrir de novo; pra fechar de vez, clique com o botão direito no ícone e em *Sair*.
- **Versão nova:** baixe e descompacte em qualquer pasta. Na primeira vez, ela traz o streak, os recordes, os atalhos e as posições da versão que você já usava.

## É seguro?

Sim. O código inteiro está aqui, aberto, e qualquer pessoa pode ler e compilar.

- **Não usa a internet.** O programa não envia nem baixa nada. Não tem atualizador automático, conta, login nem coleta de dados.
- **Não mexe no jogo.** Não lê a memória do jogo nem injeta nada nele. Só tira print de um pedaço da tela e lê o texto (OCR, com o Tesseract) pra reconhecer o mapa da partida. Quando você lê o mapa pelo atalho, o último print do nome do mapa fica guardado na pasta `Images` do próprio programa, pra conferência. Nada sai do seu PC.
- **Não grava o que você digita.** Os atalhos de teclado são registrados no Windows do jeito padrão (RegisterHotKey): o programa só fica sabendo quando você aperta os atalhos dele.
- **Não precisa de administrador** e não instala nada: apagar a pasta remove o programa. As configurações ficam na sua pasta de usuário do Windows.
- **O aviso azul do Windows** ("O Windows protegeu o computador") aparece porque o programa não tem assinatura digital, um certificado pago. É comum em projeto gratuito e pequeno. Pra abrir, clique em "Mais informações" e depois em "Executar assim mesmo".
- O único link que o programa abre é o do projeto original, na aba Sobre, e só quando você clica.

## Como desinstalar

O programa não instala nada. Pra tirar ele do PC:

1. Abra o programa, vá na aba **Configurações** e clique em **Desinstalar** (no fim da página). Ele pergunta antes; se você cancelar, nada muda.
2. Confirmando, ele apaga só os dados que ele mesmo criou: as configurações (`%LOCALAPPDATA%\Overlay_Primo`) e as imagens que ele grava pro OBS (`%LOCALAPPDATA%\OverlayPrimo\obs`). Depois ele fecha e abre a pasta onde ele está.
3. Apague essa pasta. O programa não se apaga sozinho.

O seu OBS não é mexido. Se você importou a cena do Overlay Primo no OBS, tire as fontes dela no próprio OBS.

## Licença e créditos

Projeto de fã, **não oficial**, sem afiliação, autorização ou patrocínio da Behaviour Interactive. Gratuito: sem venda e sem pedido de doação. Baseado no [dbd-overlay](https://github.com/H4RDC0RN/dbd-overlay) de H4RDC0RN.

A Apache-2.0 (`LICENSE`, `NOTICE`) cobre **só o código**. Os retratos dos killers em `DBDOverlay/Retratos/` não são deste projeto: ©2026 and BEHAVIOUR and other related trademarks and logos belong to Behaviour Interactive Inc. All rights reserved. Os personagens licenciados pertencem aos respectivos donos. Origem e hash de cada imagem em `DBDOverlay/Retratos/CREDITOS_RETRATOS.md`. Os retratos dos survivors em `DBDOverlay/RetratosSurvivors/` seguem a mesma regra (origem em `CREDITOS_SURVIVORS.md`).

---

## Texto do projeto original (em inglês)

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
