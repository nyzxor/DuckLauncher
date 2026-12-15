# Duck Launcher 2.4.1 — LarpCity, VODKA e seus mods

Escolha entre **LarpCity v1.3.1** e **VODKA v0.7.4** no mesmo launcher. O instalador inclui os dois ports e o **Duck Trainer**. Você escolhe quais outros plugins instalar.

## Novidades

- Abas com o nome e a versão de cada port. Troque com o jogo fechado.
- Saves, backups, opções gráficas, cache e histórico separados. Em **Saves**, importe o progresso do outro port e use **Restaurar** quando quiser aplicar a cópia.
- Duck Trainer nos dois perfis, com preferências independentes. Abra com `F4` ou `LB` + `RB`.
- Aba **Mods** liberada nos dois perfis. Com o jogo fechado, adicione, ative, desative ou remova arquivos `.dll` e `.asi`. O controle do Duck Trainer fica separado, no **Início**.
- Atualizações oficiais por perfil, com confirmação, verificação de SHA-256 e backup dos saves antes da migração.

## Instalação e atualização

1. Baixe `DuckLauncher-2.4.1-Setup.exe` e feche o jogo e o launcher. Se já usa o Duck Launcher, instale na mesma pasta.
2. Confira a placa de vídeo e selecione o `game_scarlett_master.exe` da sua cópia. O jogo não está incluído.
3. Escolha o perfil inicial. A opção NVIDIA ou AMD Radeon seleciona o pacote do **LarpCity**. O **VODKA** usa o pacote Win64 oficial da skuza.
4. No primeiro uso do VODKA, clique em **Preparar** com acesso à internet. Após a verificação dos componentes, clique em **Jogar**.

Uma instalação anterior continua usando as pastas dos perfis já configurados. Confirme **Atualizar** no launcher para levar o progresso à nova versão do port. Cada port pode levar alguns minutos para compilar seus shaders na primeira abertura.

Ao atualizar o VODKA, seus plugins ficam na pasta da versão anterior. Use **Mods → Abrir pasta** na nova versão para adicionar os arquivos compatíveis.

**Verificação do download:** compare `Get-FileHash .\DuckLauncher-2.4.1-Setup.exe -Algorithm SHA256` com o arquivo `.sha256` desta versão. O certificado do projeto é autoassinado.

**Suporte:** [Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP). Informe o port, a versão e a placa de vídeo.
