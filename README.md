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

**[Baixar o DuckLauncher-2.1.4-Setup.exe](../../releases/latest)**

Se o Windows avisar que o editor é desconhecido, clique em **Mais informações** e em **Executar assim mesmo**.

## O que vem

- **Duck Launcher:** botão JOGAR, opções gráficas em português com presets (Estável, Fluido, RTX 5090 · Máximo) e backup dos saves. Uma instalação nova começa no Estável.
- **LarpCity v1.3.0:** pacote oficial para Windows e NVIDIA.
- **Duck Trainer:** menu do `F4` (ou `LB` + `RB` no controle), com o gerador de veículos liberado.
- **Comunidade:** quantas pessoas estão com o launcher aberto agora (anônimo, dá para desligar) e o botão do Discord.
- **Atualização do Larp:** quando sai versão oficial nova, aparece o botão **Atualizar**: um clique baixa, confere e instala, levando os seus saves.
- **Mods:** em breve.

## Requisitos

Windows 10 ou 11 de 64 bits, placa NVIDIA e de 27 a 48 GB somando RAM e arquivo de paginação.

## Como instalar

1. Abra o instalador e aponte o `game_scarlett_master.exe` da sua cópia.
2. Conclua e clique em **JOGAR**.

Na primeira abertura o Larp compila os shaders, o que pode levar até uma hora. Depois disso o jogo abre rápido.

Já tem uma versão anterior? Instale por cima: opções, backups e saves continuam, e o launcher oferece levar os seus saves para o LarpCity novo.

## Comunidade

Novidades, ajuda e sugestões: **[Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP)**.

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
