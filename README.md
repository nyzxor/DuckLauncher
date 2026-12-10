# Duck Launcher

**Launcher para Windows que abre o jogo pelo [LarpCity](https://github.com/larpcity/larp), cuida dos seus saves e carrega o Duck Trainer sozinho.**

<p align="center">
  <a href="https://discord.gg/kBSg7JMFTP"><img src="https://img.shields.io/badge/Discord-Entrar%20no%20servidor-5865F2?style=for-the-badge&logo=discord&logoColor=white" alt="Entrar no Discord do Duck Launcher"></a>
</p>

<p align="center">
  <img src="docs/instalador-inicio.png" alt="Instalador do Duck Launcher" width="48%">
  <img src="docs/instalador-jogo.png" alt="Página de seleção do jogo" width="48%">
</p>

> [!IMPORTANT]
> O jogo **não** vem junto. Você precisa ter a sua própria cópia: o instalador pede o arquivo `game_scarlett_master.exe`.

## Download

**[Baixar o DuckLauncher-2.2.0-Setup.exe](../../releases/latest)**

**Deu erro?** Abra um ticket no nosso [Discord](https://discord.gg/kBSg7JMFTP), dizendo a sua placa de vídeo e o que apareceu na tela.

Se o Windows avisar que o editor é desconhecido, clique em **Mais informações** e em **Executar assim mesmo**.

## O que vem

- **Duck Launcher:** botão JOGAR, opções gráficas em português com presets (Estável, Fluido, RTX 5090 · Máximo) e backup dos saves. Uma instalação nova começa no Estável.
- **LarpCity v1.3.0:** pacote oficial para placas **NVIDIA** ou **AMD Radeon**. O instalador lê a sua placa, escolhe o pacote certo e diz como o jogo deve rodar no seu PC.
- **Duck Trainer:** menu do `F4` (ou `LB` + `RB` no controle), com o gerador de veículos liberado.
- **Comunidade:** quantas pessoas estão com o launcher aberto agora (anônimo, dá para desligar) e o botão do Discord.
- **Atualização do Larp:** quando sai versão oficial nova, aparece o botão **Atualizar**: um clique baixa, confere e instala, levando os seus saves.
- **Mods:** em breve.

## Desempenho medido

Números de dois PCs reais, com o LarpCity v1.3.0. "Base" é o que o jogo roda de fato; a geração de quadros multiplica isso na tela.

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

1. Abra o instalador e aponte o `game_scarlett_master.exe` da sua cópia.
2. Conclua e clique em **JOGAR**.

Na primeira abertura o Larp compila os shaders, o que pode levar até uma hora. Depois disso o jogo abre rápido.

Já tem uma versão anterior? Instale por cima: opções, backups e saves continuam, e o launcher oferece levar os seus saves para o LarpCity novo.

## Comunidade

Novidades, ajuda e sugestões: **[Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP)**.

**Encontrou um erro?** Abra um ticket no Discord. Ajuda muito dizer a placa de vídeo, o processador e mandar o log da sessão (página **Registro** do launcher).

## Compilar

Precisa do [Inno Setup 7](https://jrsoftware.org/isinfo.php).

```powershell
powershell -ExecutionPolicy Bypass -File launcher2\build.ps1   # o launcher
powershell -ExecutionPolicy Bypass -File installer\build.ps1   # o instalador (baixa o Larp sozinho)
```

## Créditos e licenças

| Projeto | Licença | Autor |
| --- | --- | --- |
| [LarpCity (larp)](https://github.com/larpcity/larp) | GPL-3.0 | LarpCity |
| ScriptHook VI | — | runtime de scripts usado pelo trainer |
| MinHook | BSD-2-Clause | Tsuda Kageyu |
| gta6-mod-sdk | MIT | KillianG |
| GTA-VI-RPC | MIT | c4k3ss |
| Fonte Pricedown | — | Typodermic Fonts |
| Logo do Discord | CC0 ([Simple Icons](https://simpleicons.org)) | marca da Discord Inc. |

O LarpCity vai no instalador como binário oficial, sem alterações; o código-fonte dele está no [repositório do projeto](https://github.com/larpcity/larp). Os textos das licenças ficam na pasta `licencas`.

## Aviso

Projeto de fãs, sem ligação com a Rockstar Games nem com a Take-Two Interactive. Grand Theft Auto é marca dos seus respectivos donos. Nenhum arquivo do jogo é distribuído aqui.

**Feito por Slyvok & Yoshi**
