# Instalação do Central TI — servidor Windows e PCs

> Para quem vai instalar e manter o Central TI na rede interna. Etapa 13 do MVP (26/10/2026).
> Tempo estimado da primeira instalação: 1 a 2 horas, com o certificado e o nome de rede já providenciados.

## 1. O que será instalado

| Onde | O quê | Como |
|---|---|---|
| Servidor Windows | **PostgreSQL 18** (o banco) | instalador oficial |
| Servidor Windows | **Serviço "Central TI"** (painel web, API e alertas, em HTTPS) | `instalar-servidor.ps1` |
| Servidor Windows | **Backup diário** do banco | tarefa agendada, criada pelo mesmo script |
| PCs dos técnicos | **App Central TI** (alertas com som, na bandeja) | `instalar-app.ps1`, por usuário |
| PCs da recepção | nada | o painel abre no navegador: `https://<nome do servidor>` |

O serviço já leva tudo de que precisa: o servidor **não** precisa do .NET instalado. O app dos PCs também é um executável só, sem pré-requisitos.

## 2. Antes de começar

Providencie com a TI:

- [ ] **Servidor** Windows Server 2019 ou mais novo (64 bits), na rede interna, com acesso de administrador.
- [ ] **Nome de rede** para o servidor, que todos os PCs resolvam (registro no DNS interno). Exemplo usado neste guia: `centralti.empresa.local`.
- [ ] **Certificado** da empresa para esse nome (arquivo `.pfx` com a chave privada e a senha dele), emitido pela autoridade certificadora interna.
- [ ] Os PCs precisam **confiar** nessa autoridade. Num domínio, isso costuma já vir pela política de grupo; senão, veja o item 8.3.
- [ ] **Porta 443** livre no servidor. Se o IIS ou outro programa já usa a 443, escolha outra (ex.: 8443) e use `-Porta 8443` em todos os passos.
- [ ] Uma **pasta para os backups**, de preferência num disco diferente do banco (ex.: `D:\Backups\CentralTI`), copiada para fora do servidor pela rotina de backup da empresa.

## 3. Gerar os pacotes (na máquina de desenvolvimento)

Na raiz do repositório, com a API parada:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File deploy\publicar.ps1 -Servidor https://centralti.empresa.local
```

O script compila o painel, roda os testes dele e gera, em `artefatos\`:

- `CentralTI-servidor.zip`: o servidor, as migrações do banco e os scripts do servidor;
- `CentralTI-app.zip`: o app dos PCs (já com o endereço informado) e os scripts dos PCs.

Antes de gerar uma versão para uso, rode a suíte completa: `dotnet test --solution CentralTI.slnx` (verde).

## 4. PostgreSQL no servidor

1. Baixe o instalador do **PostgreSQL 18** (EnterpriseDB, Windows x86-64) do site oficial e confira a assinatura digital do arquivo (Propriedades > Assinaturas Digitais).
2. Instale com as opções padrão (porta 5432, serviço automático). **Não** é preciso o Stack Builder nem o pgAdmin.
3. Guarde a senha do usuário `postgres` no cofre de senhas da TI. Ela só é pedida na instalação e na restauração de backup.
4. **Feche o banco para a rede** (o Central TI roda na mesma máquina):
   - em `C:\Program Files\PostgreSQL\18\data\postgresql.conf`, deixe:
     ```
     listen_addresses = 'localhost'
     ```
   - em `C:\Program Files\PostgreSQL\18\data\pg_hba.conf`, deixe só estas linhas ativas (comente as outras com `#`):
     ```
     # TYPE  DATABASE   USER            ADDRESS        METHOD
     host    centralti  centralti_app   127.0.0.1/32   scram-sha-256
     host    centralti  centralti_app   ::1/128        scram-sha-256
     host    all        postgres        127.0.0.1/32   scram-sha-256
     host    all        postgres        ::1/128        scram-sha-256
     ```
   - reinicie o serviço `postgresql-x64-18` (Serviços do Windows).

> Se o banco ficar **em outro servidor**, use nele o endereço do servidor do Central TI no lugar de `127.0.0.1/32`, ajuste o `listen_addresses` para o endereço daquela máquina e passe `-ServidorDoBanco <nome>` na instalação.

## 5. Certificado no servidor

1. Dê dois cliques no `.pfx` > **Máquina Local** > informe a senha > **Colocar todos os certificados no repositório a seguir: Pessoal**.
2. Confira em `certlm.msc` > Pessoal > Certificados: o certificado aparece com o nome `centralti.empresa.local` e com a chave (ícone de chave).

## 6. Instalar o servidor

1. Copie o `CentralTI-servidor.zip` para o servidor e extraia (ex.: `C:\Instalacao\CentralTI-servidor`).
2. Abra o **PowerShell como Administrador** nessa pasta e libere os scripts baixados:
   ```powershell
   Get-ChildItem -Recurse | Unblock-File
   Set-ExecutionPolicy -Scope Process Bypass
   ```
3. Instale (primeira vez):
   ```powershell
   .\instalar-servidor.ps1 -NomeDoServidor centralti.empresa.local -PrepararBanco -PastaDeBackup D:\Backups\CentralTI
   ```
   O script pede a senha do `postgres` e faz, em ordem:
   1. confere o certificado;
   2. cria o usuário `centralti_app` (sem permissão de criar bancos) com uma senha gerada na hora, e o banco `centralti`. A senha fica **só** na configuração do serviço (registro do Windows, legível só por administradores), nunca na tela nem em arquivo;
   3. cria as tabelas (migrações);
   4. copia o servidor para `C:\CentralTI\servidor` e grava a configuração de produção (HTTPS com o certificado, pasta das chaves);
   5. cria o serviço **Central TI** (início automático, conta própria `NT SERVICE\CentralTI`, reinício automático em caso de falha);
   6. fecha a pasta `C:\CentralTI` para os outros usuários do servidor (só o sistema e os administradores alteram; o serviço só lê e executa: sem isso, quem entrasse no servidor poderia trocar o executável do serviço ou o `backup.ps1`, que roda como SYSTEM) e dá ao serviço acesso à chave do certificado e à pasta das chaves das sessões (`C:\CentralTI\chaves`);
   7. libera a porta no Firewall do Windows **só para a sub-rede local** (para as redes internas inteiras, use, por exemplo, `-RedesPermitidas 10.0.0.0/8,192.168.0.0/16`);
   8. agenda o backup diário às 23:00 (`-HorarioDoBackup`), guardando 30 dias (`-DiasDeBackup`);
   9. inicia o serviço e confere `https://centralti.empresa.local/saude`.

   Outras opções: `-CopiarBackupPara` (cópia de cada backup fora do servidor; ver item 9), `-Porta`, `-Pasta` (padrão `C:\CentralTI`), `-PastaDoPostgres` (padrão `C:\Program Files\PostgreSQL\18\bin`).
4. Crie o **primeiro administrador** (pergunta nome, login e senha):
   ```powershell
   & C:\CentralTI\ferramentas\criar-administrador.ps1
   ```

## 7. Primeiro acesso

1. Num PC da rede, abra `https://centralti.empresa.local` e entre com o administrador.
2. Em **Usuários**, cadastre a recepção e os técnicos (um perfil por pessoa). Se o administrador também atende, ligue "Atende demandas" nele.
3. Em **Configuração**, confira o intervalo de repetição dos alertas (padrão: 5 minutos).

## 8. App nos PCs dos técnicos

### 8.1 Instalar

Em cada PC, **com o usuário do técnico** (não precisa ser administrador):

1. Copie e extraia o `CentralTI-app.zip` (ex.: na Área de Trabalho).
2. Na pasta extraída, clique com o botão direito em `instalar-app.ps1` > **Executar com o PowerShell**, ou:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\instalar-app.ps1
   ```
   Para outro endereço que não o do pacote: `-Servidor https://centralti.empresa.local`.

O script instala em `%LOCALAPPDATA%\Programs\CentralTI`, cria o atalho **Central TI** no menu Iniciar, liga o **iniciar com o Windows** e abre o app. O técnico entra com o login dele **uma vez**, marcando **"Lembrar a senha neste computador"**: a partir daí, a cada vez que ele entrar no Windows, o app abre sozinho, já conectado, e fica na bandeja. "Abrir o painel" (e o clique num pop-up) abre o navegador já com o mesmo login. O "Iniciar com o Windows" pode ser desligado e religado no menu do ícone da bandeja. O app abre na entrada no Windows, não antes: se o PC fica numa tela de login, alguém precisa entrar nele.

Para a TI distribuir em vários PCs: o mesmo comando num script de logon (política de grupo), apontando para o pacote numa pasta compartilhada de leitura.

### 8.2 Atualizar e remover

- **Atualizar:** rode o `instalar-app.ps1` do pacote novo (fecha o app, troca o executável e abre de novo).
- **Remover:** `desinstalar-app.ps1` (apaga o programa, o atalho, o início com o Windows e a senha lembrada).

### 8.3 Se o app disser que não conecta

- O PC não confia no certificado: importe o certificado da **autoridade certificadora** da empresa (não o do servidor) em `certlm.msc` > Autoridades de Certificação Raiz Confiáveis (precisa de administrador), ou distribua por política de grupo. Teste abrindo `https://centralti.empresa.local` no navegador: não pode aparecer aviso de segurança.
- O nome não resolve: `ping centralti.empresa.local` no PC.
- A porta está fechada para aquela rede: veja `-RedesPermitidas` no item 6.

## 9. Backup e restauração

- **Diário e automático** (tarefa "Central TI - backup do banco"), em `D:\Backups\CentralTI\centralti-AAAAMMDD-HHMMSS.dump`. Cada execução é conferida e registrada em `backup.log` na mesma pasta (`OK` ou `FALHA`; um arquivo que falhou na conferência é apagado, para não ser confundido com um backup bom). **Guarde uma cópia fora do servidor:** instale com `-CopiarBackupPara \\nas\backups\centralti` (ou outro disco), e cada backup conferido é copiado para lá, com a mesma regra de dias. Numa pasta de rede, a tarefa roda como SYSTEM e entra com a **conta do computador** (`DOMINIO\NOMEDOSERVIDOR$`): dê a ela permissão de escrita no compartilhamento. Uma falha na cópia aparece como `FALHA` no `backup.log`, e o backup local é mantido.
- **Backup na hora** (ex.: antes de atualizar), como Administrador:
  ```powershell
  & C:\CentralTI\ferramentas\backup.ps1 -Destino D:\Backups\CentralTI
  ```
- **Restaurar** (apaga o banco atual e põe o do arquivo; antes, guarda um backup do atual em `antes-da-restauracao`):
  ```powershell
  & C:\CentralTI\ferramentas\restaurar-backup.ps1 -Arquivo D:\Backups\CentralTI\centralti-20261026-230000.dump -EnderecoDoServidor https://centralti.empresa.local
  ```
  O script para o serviço, restaura e o inicia de novo. Teste uma restauração a cada poucos meses (de preferência numa máquina de teste).

## 10. Atualizar o servidor

1. Gere os pacotes novos (item 3) e faça um backup na hora (item 9).
2. No servidor, extraia o `CentralTI-servidor.zip` novo e rode, como Administrador:
   ```powershell
   .\instalar-servidor.ps1 -NomeDoServidor centralti.empresa.local
   ```
   Sem `-PrepararBanco`: o banco, a senha dele e as chaves das sessões continuam. As migrações novas são aplicadas, o serviço é parado, atualizado e iniciado. Quem estava conectado continua conectado; o app reconecta sozinho e mostra o resumo.
3. Se o certificado for renovado: importe o novo (item 5) e rode o mesmo comando (ele libera a chave nova para o serviço).

## 11. Conferência depois da instalação

| Teste | Esperado |
|---|---|
| `https://centralti.empresa.local/saude` num PC | `{"status":"ok","banco":"ok"}`, sem aviso de certificado |
| Recepção cria uma demanda | Pop-up **com som** nos apps dos técnicos livres em até 2 s; aviso silencioso nos painéis dos técnicos |
| Dois técnicos clicam ASSUMIR | Só um fica responsável; o outro vê "já foi assumida por ..." |
| Fechar a janela do app | Continua na bandeja e os alertas chegam; "Sair" no menu da bandeja encerra |
| Reiniciar o serviço (`Restart-Service CentralTI`) | Ninguém precisa entrar de novo; o app mostra o resumo ao reconectar |
| Reiniciar o PC do técnico | O app abre sozinho na entrada no Windows |
| Acessar de uma rede fora da permitida | Não conecta |
| Tarefa de backup (Agendador de Tarefas > executar) | Linha `OK` em `backup.log` |

### Testes de aceite manuais (antes de liberar para todos)

Os testes automáticos cobrem as regras, a disputa pelo ASSUMIR (1.000 repetições), a reconexão e a segurança. Estes dependem de PCs e pessoas, e ficam para a TI conferir uma vez:

- **App:** o som em alerta novo, na repetição e no fim do "Lembrar em 1 hora"; "Silenciar por 1 hora"; o pop-up e o som com o **Não perturbe** do Windows ligado; o pop-up **não rouba o foco** de quem está digitando; clicar no conteúdo do pop-up abre a demanda no navegador; telas com escala de 125% e 150% e com dois monitores; suspender o PC com o app aberto e conferir o resumo ao voltar.
- **Painel:** dois navegadores abertos atualizam sozinhos quando o técnico age pelo app (até 2 s); tirar o cabo de rede do PC por 1 minuto mostra "Reconectando…" e depois o estado atual, sem recarregar a página.

## 12. Onde fica cada coisa

| Item | Local |
|---|---|
| Servidor | `C:\CentralTI\servidor` (configuração: `appsettings.Production.json`) |
| Chaves das sessões | `C:\CentralTI\chaves` (cifradas; apagá-las desconecta todo mundo) |
| Scripts de manutenção | `C:\CentralTI\ferramentas` |
| Conexão com o banco | Registro: `HKLM\SYSTEM\CurrentControlSet\Services\CentralTI`, valor `Environment` |
| Avisos e erros do servidor | Visualizador de Eventos > Logs do Windows > Aplicativo, origem **CentralTI** |
| Backups | a pasta de `-PastaDeBackup`, com o `backup.log` |
| App no PC | `%LOCALAPPDATA%\Programs\CentralTI` (endereço do servidor: `centralti.json`) |
| Erros do app no PC | `%LOCALAPPDATA%\CentralTI\Desktop\erros.log` |

## 13. Problemas comuns

| Sintoma | Causa provável | O que fazer |
|---|---|---|
| O serviço não inicia | Certificado sem chave, vencido ou com outro nome; porta ocupada | Visualizador de Eventos (origem CentralTI); `netstat -ano | findstr :443`; rode de novo o `instalar-servidor.ps1` |
| "/saude" responde 503 | O PostgreSQL está parado ou a senha mudou | Inicie o serviço `postgresql-x64-18`; se a senha do `centralti_app` foi trocada, rode a instalação com `-PrepararBanco` (gera outra) |
| Todos precisam entrar de novo a cada reinício | A pasta das chaves não está acessível ao serviço | Rode de novo o `instalar-servidor.ps1` (refaz as permissões) |
| O app não conecta | Certificado não confiável no PC, nome não resolve, firewall | Item 8.3 |
| Esqueceram a senha do único administrador | — | `criar-administrador.ps1` cria outro |

## 14. Remover do servidor

Como Administrador: `Stop-Service CentralTI; sc.exe delete CentralTI`, `Remove-NetFirewallRule -Name CentralTI-HTTPS`, `Unregister-ScheduledTask -TaskName 'Central TI - backup do banco'` e apague `C:\CentralTI`. O banco só sai se apagado no PostgreSQL (faça um backup antes): o histórico das demandas fica lá.
