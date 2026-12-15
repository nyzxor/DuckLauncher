# Duck Launcher 2.4.2 — VODKA e suporte ao LarpCity local

As novas instalações e atualizações do **LarpCity** estão temporariamente suspensas porque o repositório oficial está indisponível. O instalador inclui o **VODKA v0.7.5 Win64** e o **Duck Trainer**.

## Qual perfil usar?

- **Já tem o LarpCity?** O launcher verifica as pastas configuradas e a pasta padrão de instalações. Você pode continuar usando **Jogar**, seus saves, mods e configurações. O launcher informa a pausa sem consultar o repositório do LarpCity.
- **Instalou o LarpCity em outra pasta?** Com o jogo fechado, clique em **Localizar LarpCity** e selecione a pasta que contém `bin\larp.exe`.
- **Não tem o LarpCity?** A aba aparece como **Indisponível** e o launcher abre no **VODKA**. Clique em **Preparar** com acesso à internet e, após a verificação dos componentes, em **Jogar**.

## Instalação

1. Feche o jogo e o launcher e execute `DuckLauncher-2.4.2-Setup.exe`. Para atualizar, use a mesma pasta do launcher.
2. Selecione o `game_scarlett_master.exe` da sua cópia. O jogo não está incluído.
3. Confira o perfil inicial e conclua a instalação. Para trocar de perfil, feche o jogo.

Os perfis mantêm saves, backups, opções, mods e cache separados. Para copiar o progresso, use **Saves → Importar** e depois **Restaurar** no perfil de destino. O Duck Trainer abre com `F4` ou `LB` + `RB`.

As atualizações do VODKA continuam disponíveis com confirmação, backup dos saves e verificação do SHA-256. Ao mudar de versão, adicione os plugins compatíveis em **Mods**. Os originais ficam na pasta anterior.

**Verificação do download:** compare `Get-FileHash .\DuckLauncher-2.4.2-Setup.exe -Algorithm SHA256` com o arquivo `.sha256` da versão. O certificado do projeto é autoassinado.

**Suporte:** [Discord do Duck Launcher](https://discord.gg/kBSg7JMFTP). Informe o port, a versão e a placa de vídeo.
