# Duck Launcher

**O Duck Launcher para Windows inclui o [VODKA](https://github.com/skuza-oss/vodka) e o Duck Trainer. Quem já tem o LarpCity instalado pode continuar jogando com a versão local.**

> [!NOTE]
> **LarpCity:** novas instalações e atualizações estão temporariamente suspensas. O launcher procura uma cópia local antes de marcar a aba como **Indisponível**. Se você usa outra pasta, clique em **Localizar LarpCity** e selecione a pasta que contém `bin\larp.exe`. Sem uma cópia local, o launcher abre no **VODKA**.

<p align="center">
  <a href="https://discord.gg/kBSg7JMFTP"><img src="https://img.shields.io/badge/Discord-Entrar%20no%20servidor-5865F2?style=for-the-badge&logo=discord&logoColor=white" alt="Entrar no Discord do Duck Launcher"></a>
</p>

> [!IMPORTANT]
> O jogo **não** vem junto. Você precisa ter a sua própria cópia: o instalador pede o arquivo `game_scarlett_master.exe`.

## Download

**[Baixar o instalador para Windows x64](../../releases/latest)** · [Novidades da versão 2.4.2](docs/release-2.4.2.md)

![Duck Launcher 2.4.2 com o VODKA selecionado, a aba LarpCity indisponível e o botão Localizar LarpCity](docs/launcher-2.4.2.png)

Na página da versão, baixe o arquivo `DuckLauncher-2.4.2-Setup.exe`. Para conferir o download no PowerShell, compare o resultado deste comando com o arquivo `.sha256` da mesma versão:

```powershell
Get-FileHash .\DuckLauncher-2.4.2-Setup.exe -Algorithm SHA256
```

**Deu erro?** Abra um ticket no nosso [Discord](https://discord.gg/kBSg7JMFTP), dizendo a sua placa de vídeo e o que apareceu na tela.

O certificado de assinatura do projeto é autoassinado. O Windows pode mostrar o editor como desconhecido.

## O que vem

- **Duck Launcher:** botão JOGAR, opções gráficas em português e backup dos saves. O perfil inicial usa o preset Estável. Também há o Fluido e, nas placas NVIDIA, os presets RTX 5070 Ti · 1080p / 60 e RTX 5090 · Máximo.
- **VODKA v0.7.5:** pacote oficial **Win64** da skuza. No primeiro uso, clique em **Preparar** para baixar e verificar os componentes gráficos e de controle.
- **Duck Trainer:** disponível nos dois ports. Abra com `F4` ou `LB` + `RB` no controle.
- **Mods:** a aba fica disponível nos dois perfis. O Duck Trainer é o único plugin incluído no instalador.
- **Comunidade:** quantas pessoas estão com o launcher aberto agora (anônimo, dá para desligar) e o botão do Discord.
- **Atualizações do VODKA:** o launcher consulta as versões estáveis oficiais ao abrir, ao selecionar o perfil e a cada hora. Ao confirmar, ele faz backup dos saves, verifica o SHA-256 do pacote e prepara a nova versão em outra pasta.

## Como usar seus mods

1. Com o jogo fechado, escolha **LarpCity** ou **VODKA** e abra **Mods**.
2. Clique em **Adicionar mod...** para copiar arquivos `.dll` ou `.asi`. Para mods com pastas de dados, use **Abrir pasta** e siga as instruções do autor. Clique em **Atualizar lista** após copiar os arquivos.
3. Ligue ou desligue cada plugin na lista. **Carregar os mods** controla todos os plugins do perfil na próxima partida. Para desligar também o **Duck Trainer**, use o interruptor no **Início**.

O VODKA lê os plugins diretamente em `mods` ao lado de `vodka.exe`. Ao atualizar o port, os plugins ficam na versão anterior. Adicione os compatíveis à nova versão. O LarpCity também lê `bin\mods` e `%LOCALAPPDATA%\larp\mods`.

## Desempenho medido

Medições anteriores com o **LarpCity v1.3.0**. "Base" é o que o jogo roda de fato; a geração de quadros multiplica isso na tela.

| PC | Configuração | Resultado |
| --- | --- | --- |
| **RTX 5090** + Ryzen 9 9950X3D | Preset **RTX 5090 · Máximo**: 4K com DLAA, base 60, geração de quadros 4x | **237 fps** numa cena do jogo, placa em 58% de uso, 18,5 GB de memória de vídeo |
| **RTX 5070 Ti** + Ryzen 7 7800X3D | 1440p com DLSS, limite de 60, geração de quadros 3x | Base de **30 a 36 fps** no mundo aberto (não chega aos 60), 10 a 11 GB de memória de vídeo |
| **RX 9060 XT** + Ryzen 7 5800X3D | 1080p, geração de quadros da AMD (com boost) | **31 a 40 fps**, quase 80% da memória em uso |
| **RX 9060 XT** + Core i5-14400F | 1080p, geração de quadros da AMD (com boost) | **28 a 30 fps**, quase 80% da memória em uso |

**Quer o seu PC nesta tabela?** Mande a sua medição no nosso [Discord](https://discord.gg/kBSg7JMFTP): placa, processador, as opções que usou e os fps.

O que tirar disso:

- **RTX 5090:** o preset RTX 5090 · Máximo funciona e ainda sobra placa. **Não use geração de quadros 6x:** nessa placa o jogo quebrou e não abriu mais. O 4x é o maior valor confirmado.
- **RTX 5070 Ti:** fique na base de 30 (presets **Estável** ou **Fluido**) e na resolução do seu monitor.
- **Em qualquer placa:** renderizar acima da resolução do monitor só gasta placa, e quadros além da taxa do monitor (60 Hz, 144 Hz...) não aparecem.

Os números da 5090 são do MSI Afterburner de quem testou; os da 5070 Ti, dos logs do Larp (duas sessões em 1440p, uma delas de quase duas horas); os das RX 9060 XT foram relatados por quem testou.

## Requisitos

Windows 10 ou 11 de 64 bits, placa NVIDIA ou AMD Radeon e de 27 a 48 GB somando RAM e arquivo de paginação.

## Como instalar

1. Feche o jogo e o launcher. Abra o instalador e confira a placa em **Seu PC**.
2. Indique o `game_scarlett_master.exe` da sua cópia e escolha a pasta do launcher.
3. Em **Perfil inicial**, use o **VODKA**. Se o instalador encontrar o LarpCity, você também poderá escolher a instalação local.
4. No VODKA, clique em **Preparar** se os componentes ainda não estiverem instalados. Essa etapa requer internet. Quando terminar, clique em **Jogar**.

Cada port compila seus próprios shaders na primeira abertura. Deixe a compilação terminar. Para trocar de perfil, feche o jogo e selecione a outra aba.

**Atualizando uma instalação anterior?** Escolha a mesma pasta do launcher. Ele verifica os caminhos configurados e procura instalações em `%LOCALAPPDATA%\HZDuck\ports`. Cada perfil mantém seus próprios saves, configurações, cache, histórico e preferências do Duck Trainer.

**Quer jogar com o mesmo progresso no outro port?** Selecione a aba de destino, entre em **Saves** e clique em **Importar do LarpCity** ou **Importar do VODKA**. Isso cria uma cópia na lista de backups. Clique em **Restaurar** para usá-la. Os saves seguem independentes depois da cópia.

## Comunidade

Novidades, ajuda e sugestões: **[Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP)**.

**Encontrou um erro?** Abra um ticket no Discord. Ajuda muito dizer a placa de vídeo, o processador e mandar o log da sessão (página **Registro** do launcher).

## Compilar

No Windows x64, use o Windows PowerShell 5.1 e o [Inno Setup 7](https://jrsoftware.org/isinfo.php). Execute na raiz do repositório:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer\build.ps1
powershell -NoProfile -STA -ExecutionPolicy Bypass -File installer\test-setup.ps1
```

O build baixa o ZIP oficial do VODKA Win64, verifica os hashes do pacote e do executável, compila o launcher e assina o instalador. Na primeira execução, `installer\sign.ps1` cria um certificado local se necessário. O instalador e seu `.sha256` ficam em `installer\output`. Para compilar apenas o launcher, use `launcher2\build.ps1`.

O teste compila uma variante isolada do instalador, sem atalhos ou registro de desinstalação. Ele usa pastas temporárias e um arquivo de jogo fictício. Acrescente `-Download` a `test-setup.ps1` para verificar também o download real dos componentes do VODKA e a mudança do botão **Preparar** para **Jogar**.

## Créditos e licenças

| Projeto | Licença | Autor |
| --- | --- | --- |
| LarpCity (somente instalações locais) | GPL-3.0 | LarpCity |
| [VODKA](https://github.com/skuza-oss/vodka) | GPL-3.0 | skuza e colaboradores |
| ScriptHook VI | — | runtime de scripts usado pelo trainer |
| MinHook | BSD-2-Clause | Tsuda Kageyu |
| gta6-mod-sdk | MIT | KillianG |
| GTA-VI-RPC | MIT | c4k3ss |
| Fonte Pricedown | — | Typodermic Fonts |
| Logo do Discord | CC0 ([Simple Icons](https://simpleicons.org)) | marca da Discord Inc. |

Código-fonte do port incluído: [VODKA Win64](https://github.com/skuza-oss/vodka/tree/v0.7.5). Os textos das licenças ficam em `licencas` e na pasta do VODKA.

## Aviso

Projeto de fãs, sem ligação com a Rockstar Games nem com a Take-Two Interactive. Grand Theft Auto é marca dos seus respectivos donos. Nenhum arquivo do jogo é distribuído aqui.

**Feito por Slyvok & Yoshi**
