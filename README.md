# Duck Launcher

**Launcher para Windows que abre o jogo pelo [LarpCity](https://github.com/larpcity/larp), cuida dos seus saves e carrega o Duck Trainer sozinho.**

Por **Slyvok & Yoshi**  ·  **[Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP)**

<p align="center">
  <a href="https://discord.gg/kBSg7JMFTP"><img src="https://img.shields.io/badge/Discord-Entrar%20no%20servidor-5865F2?style=for-the-badge&logo=discord&logoColor=white" alt="Entrar no Discord do Duck Launcher"></a>
</p>

<p align="center">
  <img src="docs/instalador-inicio.png" alt="Instalador do Duck Launcher" width="48%">
  <img src="docs/instalador-jogo.png" alt="Página de seleção do jogo" width="48%">
</p>

> [!IMPORTANT]
> O jogo **não** vem junto e não é distribuído aqui. Você precisa ter a sua própria cópia; o launcher só pergunta onde está o arquivo `game_scarlett_master.exe`.

## Download

**[Baixar o DuckLauncher-2.1.1-Setup.exe](../../releases/latest)** (instalador, ~75 MB)

Todas as versões ficam na página de [Releases](../../releases).

## Comunidade

Novidades, ajuda e sugestões ficam no **[Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP)**. No launcher, o botão **Entrar no Discord** fica na barra lateral, embaixo do número de pessoas online.

## O que é

O LarpCity é o programa que roda o jogo no PC. Ele funciona por linha de comando e arquivos de configuração. O Duck Launcher coloca uma interface em cima disso:

- um botão **JOGAR** que abre o jogo com as opções certas;
- as opções gráficas do Larp em português, sem editar arquivo na mão;
- backup e restauração de saves;
- o **Duck Trainer** (menu de trapaças do F4) carregado automaticamente;
- quantas pessoas estão com o launcher aberto agora, ao vivo, e o botão para entrar no Discord.

O instalador leva três coisas: o Duck Launcher 2.1, o LarpCity v1.2.4 (pacote oficial Windows / NVIDIA, sem alterações) e o Duck Trainer.

## Requisitos

- Windows 10 ou 11 de 64 bits
- Placa de vídeo NVIDIA com driver recente
- Bastante memória: o jogo usa de 27 a 48 GB somando RAM e arquivo de paginação
- Uma cópia do jogo (a pasta que contém `game_scarlett_master.exe`)

## Como instalar

1. Baixe o `DuckLauncher-2.1.1-Setup.exe` na página de [Releases](../../releases/latest) e abra.
2. Leia a tela de informações e clique em **Avançar**.
3. Na página **Onde está o jogo**, clique em **Procurar** e escolha o `game_scarlett_master.exe` dentro da pasta do jogo. Sem esse arquivo a instalação não continua.
4. Escolha a pasta de destino (o padrão serve) e clique em **Instalar**.
5. Abra o Duck Launcher e clique em **JOGAR**.

Não precisa de administrador. O launcher vai para `%LOCALAPPDATA%\Programs\Duck Launcher` e o Larp para `%LOCALAPPDATA%\HZDuck\ports\larp-v1.2.4`.

> [!NOTE]
> **Primeira abertura:** o Larp monta o cache de shaders inteiro. Pode levar de minutos a uma hora, e o launcher mostra o progresso. Deixe terminar uma vez; as próximas aberturas são rápidas.

> [!NOTE]
> **Aviso do Windows:** o instalador é assinado como "Slyvok & Yoshi DuckLauncher", mas com um certificado próprio (autoassinado). O SmartScreen pode avisar que o editor é desconhecido. Clique em **Mais informações** e depois em **Executar assim mesmo**.

## Como funciona

O launcher tem seis páginas.

### Início
O botão **JOGAR**, o estado do jogo e seis cartões: save, Duck Trainer, driver NVIDIA, última sessão, versão do Larp e pastas. Enquanto o jogo carrega, a barra mostra quantos shaders (pipelines) ainda faltam compilar.

### Gráficos
As principais opções do menu F10 do Larp, em português, e três presets:

| Preset | O que faz |
| --- | --- |
| **Estável** | 30 fps, sem geração de quadros |
| **Fluido** | 30 fps de base com geração de quadros 2x (DLSS) |
| **Padrão do Larp** | Devolve as opções da página ao padrão |

O launcher grava nos mesmos arquivos que o Larp usa (`settings.ini` e `menu_style.ini`). O que você muda no launcher aparece no F10 do jogo, e o contrário também.

### Avançado
Threads de compilação, HDR, diagnóstico de GPU, variáveis de ambiente extras, a chave do contador de online e a lista completa das opções do Larp, com busca.

### Saves
- **Backup manual** com um nome que você escolhe.
- **Backup automático** ao fechar o jogo, quando a sessão gravou um save novo. Por padrão fica só o mais recente; dá para guardar 3, 5, 10 ou 20.
- **Restaurar** um backup. Antes de trocar, o save em uso é guardado como backup de segurança.
- **Importar** o save de outra pasta do Larp.
- **Excluir** manda o backup para a Lixeira.

Backups manuais e importados nunca são apagados pelo launcher. Restaurar só funciona com o jogo fechado.

### Duck Trainer
Liga e desliga o carregamento automático e edita as opções do trainer: idioma, lado do menu, controle, sons, linha de posição e presença no Discord.

### Registro
O log do jogo ao vivo, o log do launcher e o log guardado de cada sessão, inclusive das que terminam em queda.

### Barra lateral: comunidade
Em todas as páginas, embaixo do menu:

- **Pessoas online:** quantas pessoas estão com o Duck Launcher aberto agora, no mundo todo. O número muda na hora em que alguém abre ou fecha o launcher.
- **Entrar no Discord:** abre o convite do servidor do Duck Launcher.

## Privacidade do contador de online

O contador é anônimo:

- Com o launcher aberto, ele mantém **uma conexão** (WebSocket) com o contador e só manda a palavra `ping` a cada 45 segundos. Não manda nome, usuário, IP guardado, hardware, pastas nem código fixo.
- O contador só **conta quantas conexões estão abertas** e devolve esse número. Não guarda nada, e o registro de requisições está desligado.
- Como em qualquer site, o Cloudflare (onde o contador roda) vê o IP da conexão; o código do contador não lê nem guarda esse IP.
- Para desligar: **Avançado → Comunidade → Aparecer no contador de online**. Desligado, o launcher não fala com o contador e o número some da barra lateral.

O contador roda em `ducklauncher.nyzxor.cc`, e o código dele está em [`online/`](online/).

## Duck Trainer

O launcher carrega o trainer dentro do Larp quando o jogo chega ao menu.

| Ação | Teclado | Controle |
| --- | --- | --- |
| Abrir e fechar o menu | `F4` | Segurar `LB` + `RB` |
| Mover | Setas | D-pad |
| Escolher | `Enter` | `A` |
| Voltar | `Backspace` | `B` |

No jogo, `F10` abre o menu de opções do próprio Larp.

## Onde ficam os arquivos

| O quê | Onde |
| --- | --- |
| Opções do launcher | `duck-launcher2.ini`, ao lado do `DuckLauncher.exe` |
| Log do launcher | `duck-launcher2.log`, na mesma pasta |
| Backups de save | pasta `save-backups`, na mesma pasta |
| Save em uso, opções e cache do Larp | `%LOCALAPPDATA%\HZDuck\ports\larp-v1.2.4` (`data` e `cache`) |
| Arquivos do trainer | `%LOCALAPPDATA%\larp\duck-shvi\shvi` |

Desinstalar remove o launcher e o Larp, mas **mantém** os saves, as opções, o cache de shaders e os backups.

## Linha de comando

```
DuckLauncher.exe --page saves    abre direto numa página (home, graphics, advanced, saves, trainer, logs)
DuckLauncher.exe --play          abre e já inicia o jogo
```

O instalador aceita, para instalação silenciosa:

```
DuckLauncher-2.1.1-Setup.exe /SILENT /GAME="D:\Jogo\game_scarlett_master.exe"
```

## Compilar

O launcher é C# com WPF (.NET Framework 4.x) e usa o compilador que já vem no Windows. Não precisa instalar nada.

```powershell
# o launcher: gera DuckLauncher.exe
powershell -ExecutionPolicy Bypass -File launcher2\build.ps1

# testes das partes que mexem em arquivos (opções do Larp e saves)
powershell -ExecutionPolicy Bypass -File launcher2\tools\tests.ps1

# testes do lado do launcher do contador de online (contra o contador publicado)
powershell -ExecutionPolicy Bypass -File launcher2\tools\test-online.ps1 -Url https://ducklauncher.nyzxor.cc/online

# o instalador: gera installer\output\DuckLauncher-2.1.1-Setup.exe
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Para o instalador você precisa do [Inno Setup 7](https://jrsoftware.org/isinfo.php). O script faz o resto sozinho: compila o launcher se faltar, baixa o pacote oficial `larp-v1.2.4-windows-FULL.zip` da [página de versões do LarpCity](https://github.com/larpcity/larp/releases/tag/v1.2.4) para `installer\vendor\` (cerca de 128 MB, com o SHA-256 conferido), junta o Duck Trainer de `profile\shvi\` e assina o resultado com um certificado autoassinado do seu usuário.

| Pasta | Conteúdo |
| --- | --- |
| `launcher2\` | Código do launcher, tema e a tabela das opções do Larp |
| `online\` | Contador de online (Cloudflare Worker com Durable Object, plano grátis) |
| `installer\` | Script do Inno Setup (`DuckLauncher.iss`), arte e scripts de build e assinatura |
| `profile\shvi\` | Duck Trainer já compilado (ScriptHook VI, o plugin e os catálogos) |
| `launcher-src\` | Logo e ícone |
| `licencas\` | Textos das licenças de terceiros |

Não estão no repositório: o pacote do Larp (o build baixa) e a fonte Pricedown (`launcher-src\pricedown.ttf`, usada só por `installer\art.ps1` para redesenhar a arte; as imagens prontas estão em `installer\art\`).

### Contador de online

Precisa de [Node.js](https://nodejs.org) e de uma conta grátis no Cloudflare.

```powershell
cd online
npm install
npx wrangler dev                                  # contador local em http://127.0.0.1:8787/online
powershell -ExecutionPolicy Bypass -File test.ps1 # testes contra o contador local
npx wrangler login                                # uma vez
npx wrangler deploy                               # publica
```

O endereço que o launcher usa fica em `OnlineCounter.DefaultUrl` (`launcher2\Online.cs`). Para testar outro contador sem recompilar, ponha `online_url=wss://.../online` no `duck-launcher2.ini`.

## Problemas comuns

- **O jogo demora muito na primeira vez.** É a compilação do cache de shaders. Acompanhe o número de pipelines na página Início.
- **Queda com erro `0x887A0005`.** O cartão **Driver NVIDIA** da página Início avisa quando o limite de cache de shaders do driver está baixo e oferece a correção.
- **O trainer não abriu.** Veja o estado na página Duck Trainer e use **Reinstalar arquivos**. O log do trainer abre por lá.
- **O instalador pede para fechar o launcher.** Feche o Duck Launcher e o jogo antes de instalar ou atualizar.

## Créditos e licenças

| Projeto | Licença | Autor |
| --- | --- | --- |
| [LarpCity (larp)](https://github.com/larpcity/larp) | GPL-3.0 | LarpCity |
| ScriptHook VI | — | runtime de scripts nativos usado pelo trainer |
| MinHook | BSD-2-Clause | Tsuda Kageyu |
| gta6-mod-sdk | MIT | KillianG |
| GTA-VI-RPC | MIT | c4k3ss |
| Fonte Pricedown | — | Typodermic Fonts |
| Logo do Discord | marca da Discord Inc. | desenho do [Simple Icons](https://simpleicons.org) (CC0), usado só no botão que leva ao servidor |

O LarpCity vai no instalador como binário oficial sem alterações (commit `00af3db58c7dd218888584cac1f94c7232286f49`); o código-fonte dele está no repositório do projeto. Os textos das licenças ficam na pasta `licencas` da instalação.

## Aviso

Este é um projeto de fãs, sem ligação com a Rockstar Games nem com a Take-Two Interactive. Grand Theft Auto é marca dos seus respectivos donos. Nenhum arquivo do jogo é distribuído por este projeto.

**Feito por Slyvok & Yoshi**
