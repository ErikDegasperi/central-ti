# Registro de implementação — Central TI (MVP)

> Diário por etapa: o que foi feito, como foi verificado, problemas encontrados e o que falta.
> Referências: [especificacao-funcional-mvp.md](especificacao-funcional-mvp.md) v0.3 · [plano-de-testes-mvp.md](plano-de-testes-mvp.md) v0.3 · [decisoes-pendentes.md](decisoes-pendentes.md) seção 00.

## Versões de referência (validadas em 18/10/2026)

| Componente | Versão | Observação |
|---|---|---|
| .NET SDK / runtime | 10.0.402 / 10.0.13 | LTS até 14/11/2028. .NET 11 ainda é RC; .NET 8 encerra o suporte em 10/11/2026 |
| ASP.NET Core, SignalR, EF Core, Mvc.Testing, SignalR.Client | 10.0.13 | |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 | |
| PostgreSQL | 18.6 | Suporte até 14/11/2030 |
| xunit.v3 | 4.0.2 | Roda sobre a Microsoft Testing Platform (`global.json` → `"test": {"runner": "Microsoft.Testing.Platform"}`). Os pacotes do modo antigo (VSTest) não são usados |
| React / React DOM / @types | 19.3.1 / 19.3.1 / 19.3.0 | |
| React Router | 8.5.5 | Exige React ≥ 19.2.7 e Node ≥ 22.22 (entrou na Etapa 9) |
| Vite / @vitejs/plugin-react | 8.4.4 / 6.1.2 | |
| @microsoft/signalr | 10.0.11 | Entrou na Etapa 9 |
| Vitest | 5.0.3 | Testes do painel (Etapa 9). Aceita o Vite 8; as versões 5.0.4 e 5.0.5 tinham menos de uma semana |
| TypeScript | 7.0.2 | Compilador nativo; se houver incompatibilidade, volta-se à linha anterior |
| Node.js (só para compilar o painel) | 24.15 | |

## Etapa 0 — Pré-requisitos e alinhamento · concluída (19/10/2026)

**Feito**
- .NET SDK 10.0.402 instalado via winget (runtimes ASP.NET Core, .NET e Windows Desktop 10.0.13).
- PostgreSQL 18.6 instalado:
  - serviço `postgresql-x64-18`, início automático, porta 5432, UTF8;
  - sem pgAdmin e sem Stack Builder;
  - senha do superusuário gerada aleatoriamente e guardada em `%USERPROFILE%\.centralti\postgres-dev-superusuario.txt` (pasta com acesso só do usuário). Nunca foi para o repositório nem para a linha de comando.
- Repositório git criado (`main`), ainda sem commits.
- Documentos alinhados à Fase 3:
  - especificação e plano de testes em v0.3;
  - arquitetura v0.3 com a decisão de stack;
  - `decisoes-pendentes.md`, seção 00.
  - Inclui um conflito tratado: o administrador também cria demandas, porque a Fase 3 diz "tudo o que a recepção faz", o que prevalece sobre N7.

**Verificação**
- `dotnet --list-sdks` → 10.0.402.
- `psql --version` → 18.6.
- Conexão real `select version()` → "PostgreSQL 18.6 on x86_64-windows".
- `pg_hba.conf`: só conexões locais (127.0.0.1 e ::1), com scram-sha-256.

**Problemas e soluções**
1. O winget recebeu **HTTP 403** da CDN da EnterpriseDB em duas tentativas, embora o arquivo respondesse 200 a uma consulta direta. **Solução:** download direto, com conferência do **SHA-256 do manifesto do winget** (`227e2bc0…2410a58a`) e da **assinatura Authenticode** (EnterpriseDB Corporation, válida) antes de executar.
2. Um script não pôde ser lido: o Windows PowerShell 5.1 lê `.ps1` sem BOM como ANSI. **Solução:** scripts só em ASCII. **Lição para os scripts de implantação:** gravar em ASCII ou em UTF-8 com BOM.
3. O primeiro pedido de permissão de administrador (UAC) foi cancelado; a segunda tentativa foi aprovada.

**Observações**
- O PostgreSQL escuta em todas as interfaces (`listen_addresses='*'`), mas o `pg_hba` só aceita conexões locais. No servidor, ajustar os dois ao mínimo necessário (Etapa 13).
- Ficaram runtimes antigos na máquina (.NET 8.0.14 e 10.0.1); eles não afetam o projeto.

**Falta:** Etapa 1.

## Etapa 1 — Solução e estrutura dos projetos · concluída (19/10/2026)

**Feito**

```
CentralTI.slnx · global.json · Directory.Build.props · Directory.Packages.props · .editorconfig · .gitignore
src\
  CentralTI.Domain          (sem dependências)
  CentralTI.Application     → Domain
  CentralTI.Infrastructure  → Application
  CentralTI.Contracts       (sem dependências)
  CentralTI.Api             → Application, Infrastructure, Contracts   (rota /saude; https://localhost:7180)
  CentralTI.Desktop         → Contracts   (WPF, net10.0-windows; janela "Central TI")
  centralti-web             React + TypeScript + Vite; build → CentralTI.Api\wwwroot
tests\
  CentralTI.Domain.Tests · CentralTI.Application.Tests · CentralTI.IntegrationTests · CentralTI.Desktop.Tests
```

- **Configuração comum:**
  - `net10.0`, nullable e **avisos tratados como erro** em todos os projetos;
  - versões NuGet centralizadas;
  - SDK fixado em 10.0.402.
- **Testes iniciais com valor real:**
  - 3 testes de arquitetura: o domínio não referencia outras camadas, EF, ASP.NET nem WPF; a aplicação não referencia infraestrutura, API, contratos nem interface; o app Windows não referencia domínio, aplicação nem infraestrutura;
  - 1 teste de integração que sobe a API e chama `/saude`.
- **Painel:** só React, React DOM, Vite, plugin React e TypeScript, com versões **fixas**; `package-lock.json` versionado.
- **`.gitignore`:** ignora `bin`, `obj`, `node_modules` e `CentralTI.Api\wwwroot` (gerado pelo build).

**Verificação**
- `dotnet build CentralTI.slnx` → **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx` → **4 aprovados, 0 falhas**.
- `npm install` → 24 pacotes, **0 vulnerabilidades**.
- `npm run build` → checagem de tipos com **TypeScript 7.0.2 sem erros** e build do Vite 8.3.4 gerado em `wwwroot`.

**Problemas e soluções**
1. `dotnet test` recusou o modo VSTest: o xUnit v3 4.x usa a Microsoft Testing Platform, que no SDK do .NET 10 exige o modo novo. **Solução:** `"test": {"runner": "Microsoft.Testing.Platform"}` no `global.json`. Também removi `Microsoft.NET.Test.Sdk` e `xunit.runner.visualstudio`, que só serviam ao modo antigo. **Comando de teste:** `dotnet test --solution CentralTI.slnx`.

**Observações**
- O TypeScript 7 funcionou na configuração mínima; a validação continua na Etapa 9, quando entram React Router e SignalR.
- No .NET 10 a classe `Program` já fica acessível aos testes de integração; não foi preciso declará-la.
- Nenhum commit foi feito; os arquivos estão prontos para o primeiro commit quando você pedir.

**Falta:** Etapa 2 (PostgreSQL + EF Core).

## Etapa 2 — PostgreSQL e Entity Framework Core · concluída (19/10/2026)

**Feito**
- **Banco de desenvolvimento**, pelo script `deploy/dev/configurar-banco-dev.ps1` (reexecutável, só ASCII):
  - usuário da aplicação `centralti_app`, com senha aleatória nova a cada execução. Tem CREATEDB **só em desenvolvimento**, para os testes criarem bancos temporários;
  - banco `centralti`, de propriedade do `centralti_app`;
  - conexões gravadas nos **user-secrets** (`centralti-api` e `centralti-testes`), no perfil do Windows e fora do repositório. As senhas nunca passam pela linha de comando.
- **Infraestrutura:**
  - EF Core 10.0.13 + Npgsql 10.0.3;
  - `CentralTIDbContext`, ainda sem entidades, que já aplica automaticamente as configurações de mapeamento da montagem;
  - `AdicionarInfraestrutura(...)` lê a conexão no momento de criar o contexto.
- **API:**
  - a conexão vem **só da configuração**: user-secrets em desenvolvimento, variável `ConnectionStrings__CentralTI` no servidor;
  - **falha na partida** se a conexão não existir, com mensagem que orienta e não expõe valores;
  - `/saude` checa o banco: 200 se acessível, **503** se não.
- **Ferramenta de migrations:** `dotnet-ef` 10.0.13 como ferramenta local (`dotnet-tools.json` na raiz); pacote de design só no projeto da API, fora da publicação.
- **Testes de integração com PostgreSQL real** (nunca banco em memória):
  - `BancoDeTestes` cria `centralti_teste_<guid>` por execução e o apaga ao final;
  - `FabricaApi` sobe a API real no ambiente "Testes", sem os segredos de desenvolvimento.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **8 aprovados, 0 falhas**. Os 5 novos:
  - EF/Npgsql conecta;
  - o servidor é PostgreSQL 18 ou superior e o banco de teste está isolado;
  - `/saude` responde 200 com o banco acessível e 503 com o banco inacessível;
  - sem conexão configurada o servidor não sobe e a mensagem não contém "Password".
- `dotnet dotnet-ef dbcontext info`: provedor Npgsql, banco `centralti`, `localhost:5432`.
- Depois dos testes, **0 bancos `centralti_teste_*`** remanescentes.
- Conexão manual como `centralti_app` no banco `centralti`: ok.

**Problemas e soluções**
1. No Windows PowerShell 5.1, o `dotnet user-secrets set` não leu o JSON pela entrada padrão ("Could not parse the JSON file"). **Solução:** o script grava direto no `secrets.json` dos user-secrets (`%APPDATA%\Microsoft\UserSecrets\<id>\`), sem passar a senha por argumento. A primeira execução tinha alterado a senha do `centralti_app` sem gravá-la; a reexecução corrigiu isso, como previsto.
2. O `dotnet user-secrets init` desformatou o `.csproj` da API. **Solução:** arquivo reescrito, já com o `UserSecretsId` e o pacote de design do EF.

**Observações**
- No servidor, o `centralti_app` **não** terá CREATEDB, e a conexão virá da variável de ambiente (Etapa 13).
- Esclarecimento registrado em `decisoes-pendentes.md`, seção 00: a recepção é quem abre demandas no dia a dia; o administrador também pode, como privilégio.

**Falta:** Etapa 3 (entidades e migrations).

## Etapa 3 — Entidades, migrations e regras no banco · concluída (19/10/2026)

**Feito**
- **Domínio** (`src/CentralTI.Domain/Entidades`): `Usuario`, `Demanda`, `AlertaTecnico`, `HistoricoEvento`, `Configuracao`; enums `PerfilUsuario`, `StatusDemanda`, `TipoEvento`. Só dados por enquanto; as regras de transição entram nas Etapas 5 e 6. **Nenhum campo de prioridade.**
- **Mapeamento EF Core** (`Persistence/Mapeamento`): tabelas em português, colunas em snake_case, enums gravados como texto. O tipo do evento é gravado como código (`ACEITE`, `NAO_PEGAR`…).
- **Migração `20261019123654_Inicial`**, com 5 tabelas:

  | Tabela | Regras garantidas pelo banco |
  |---|---|
  | `usuarios` | Perfil ∈ {Recepcao, Tecnico, Administrador}; **só o Administrador pode ter `atende_demandas`**; nome com 2–120 caracteres; login **único sem diferenciar maiúsculas** (índice `ux_usuarios_login_minusculo` sobre `lower(login)`) |
  | `demandas` | Status ∈ 4 estados; título 3–120, solicitante 2–120, **setor/local 2–120**, descrição até 2.000; **Aguardando ⇒ sem responsável; Em atendimento/Concluída ⇒ com responsável e data de aceite**; **Concluída/Cancelada ⇒ data e autor do encerramento**, os demais estados ⇒ sem eles; chaves estrangeiras `RESTRICT` (usuário com demanda não pode ser excluído) |
  | `alertas_tecnico` | Um "Lembrar em 1 hora" por demanda × técnico (PK composta) |
  | `historico_eventos` | **Somente acréscimo:** triggers recusam UPDATE, DELETE e TRUNCATE; tipo ∈ lista de códigos; dados JSON precisam ser objeto; **chave de idempotência única** (várias nulas permitidas) |
  | `configuracoes` | Valor inicial `IntervaloRepeticaoMinutos = 5` |

  O índice de login e as triggers foram acrescentados à mão na migração (o EF não os modela). A reversão (`Down`) remove a função da trigger depois das tabelas.
- **Banco de desenvolvimento `centralti` migrado** (`dotnet dotnet-ef database update`). Tabelas de propriedade do `centralti_app`.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **37 aprovados, 0 falhas**, em cerca de 14–34 s.
  - **28 testes de restrição** tentam violar cada regra num PostgreSQL real e exigem o **SQLSTATE e o nome exato da restrição** que barrou (ex.: `ck_demandas_responsavel`). Também cobrem um ciclo válido completo, com devolução à fila, e a alteração do histórico tentada pelo próprio EF Core.
  - O modelo do EF **não tem mudanças pendentes** de migration.
  - A migração pode ser **revertida por completo e reaplicada**.
- 0 bancos `centralti_teste_*` remanescentes após a suíte.
- Banco de desenvolvimento conferido: 5 tabelas, 2 triggers, índice de login, configuração inicial.

**Problemas e soluções**
1. Na primeira rodada, **34 falhas**:
   - **32** vieram da limpeza: cada teste criava o próprio banco migrado (cerca de 30 bancos), e um `DROP DATABASE` passou dos 30 s (no Windows ele espera um checkpoint). O xUnit atribuiu a falha da limpeza a cada teste e sobraram 56 bancos. **Solução:** um **banco migrado compartilhado** por execução (dados isolados por sufixo único) e tempo-limite de 300 s no `DROP`. Os 56 bancos foram removidos.
   - **1** era expectativa errada do teste: com `ON DELETE RESTRICT`, o PostgreSQL responde **23001** (`restrict_violation`), não 23503. O banco estava correto.
   - **1** era um SQL de teste com `'{}'`: o EF interpretou as chaves como marcador de parâmetro. **Solução:** SQL bruto dos testes passa direto pelo Npgsql.
2. A limpeza manual dos bancos falhou na primeira tentativa: a saída do `psql` no Windows termina em `\r`. **Solução:** remover o `\r` (`tr -d '\r'`).
3. O analisador do EF (EF1002) barrou `SqlQueryRaw` com interpolação. **Solução:** `SqlQuery` com `FormattableString`, que é parametrizado.

**Observações**
- Tanto o `RESTRICT` quanto as triggers do histórico usam o código 23001. Os testes os distinguem pelo nome da restrição ou pela mensagem ("somente acrescimo").
- Padrão para as próximas etapas: usar o banco compartilhado com dados isolados. `CriarBancoMigradoAsync()` fica só para testes que precisam de um banco intocado.

**Falta:** Etapa 4 (autenticação e autorização).

## Etapa 4 — Autenticação e autorização · concluída (19/10/2026)

Sem mudança no esquema do banco: os eventos `LOGIN_SUCESSO`, `LOGIN_FALHA` e `USUARIO_CRIADO` já existiam desde a Etapa 3.

**Feito**
- **Domínio** (`Regras/Permissoes`): a matriz da especificação §2 como regras puras.
  - Atendente = técnico, ou administrador com "Atende demandas"; a recepção nunca.
  - Criar demanda; devolver ou cancelar; administrar.
  - Concluir: o responsável, a recepção ou o administrador.
  - Os limites do cadastro (nome, login, senha) viraram constantes em `Usuario`.
- **Aplicação:**
  - portas: `IHashDeSenha`, `IRepositorioDeUsuarios`, `IRepositorioDeHistorico`, `IUnidadeDeTrabalho`;
  - `ServicoDeAutenticacao.EntrarAsync`:
    - valida os campos e confere a senha;
    - registra `LOGIN_SUCESSO` ou `LOGIN_FALHA`, com o motivo (`senha_incorreta`, `usuario_inativo` ou `login_inexistente`) e o IP de origem;
  - `ServicoDeAutenticacao.ValidarSessaoAsync`: confere a sessão a cada requisição;
  - `ServicoDeUsuarios.CriarAsync`:
    - valida o cadastro conforme a §3.2;
    - grava o usuário e o evento `USUARIO_CRIADO` na mesma gravação;
    - nesta etapa, só o comando do primeiro administrador o usa; a Etapa 5 o expõe na API.
- **Infraestrutura:**
  - `HashDeSenhaPbkdf2`, só com a biblioteca do .NET:
    - PBKDF2-HMAC-SHA256 com 600.000 iterações (recomendação da OWASP);
    - sal aleatório de 16 bytes e comparação em tempo constante;
    - formato `pbkdf2-sha256$iteracoes$sal$hash`: o custo pode subir no futuro sem invalidar as senhas gravadas;
  - repositórios sobre o EF Core;
  - `TimeProvider` como relógio do servidor (substituível nos testes).
- **API** (`src/CentralTI.Api/Autenticacao`):

  | Rota | Acesso | Resposta |
  |---|---|---|
  | `GET /api/autenticacao/csrf` | aberta | token anti-CSRF (e o cookie correspondente) |
  | `POST /api/autenticacao/entrar` | aberta, com token | 200 com o usuário e as permissões · 401 "Login ou senha inválidos." (igual para login inexistente, senha errada e usuário inativo) · 400 com erro por campo |
  | `POST /api/autenticacao/sair` | com sessão e token | 204 |
  | `GET /api/autenticacao/sessao` | com sessão | quem está na sessão e o que pode fazer, exatamente como a autorização vê nesta requisição |

  - **Sessão por cookie** `centralti.sessao`:
    - `HttpOnly`, `Secure` e `SameSite=Strict`;
    - expira depois de 12 h sem uso, e cada uso renova o prazo;
    - no navegador, o cookie também acaba ao fechar o navegador.
  - **Revalidação a cada requisição** (uma consulta ao banco):
    - usuário desativado ou com a senha trocada perde a sessão na hora;
    - mudança de perfil ou de "Atende demandas" vale já na requisição seguinte;
    - a troca de senha é detectada por um "carimbo" derivado do hash da senha; o próprio hash nunca vai para o cookie.
  - **Toda rota exige login** por padrão. Abertas só `/saude`, `/api/autenticacao/csrf` e `/api/autenticacao/entrar`: um teste falha se surgir outra rota aberta.
  - **Políticas por perfil:** `CriarDemanda`, `Atender`, `DevolverOuCancelar` e `Administrar`. Todas usam as regras do domínio. Concluir depende da demanda e será conferido no caso de uso (Etapa 6).
  - **Anti-CSRF:**
    - todo POST, PUT, PATCH e DELETE em `/api` exige o cabeçalho `X-CSRF-TOKEN`, inclusive o login;
    - o token fica ligado ao usuário da sessão: depois de entrar ou sair, o cliente pede outro;
    - o cookie do token também é `HttpOnly`, `Secure` e `SameSite=Strict`.
  - **Erros em JSON (ProblemDetails):**
    - 401 e 403 sem redirecionar para uma página de login;
    - JSON malformado responde 400;
    - erro inesperado responde 500, sem detalhes internos.
  - Requisições HTTP são redirecionadas para HTTPS.
  - O log de comandos SQL do EF passou para o nível Warning.
- **Contratos** (para o app Windows): `RotasDeAutenticacao` (rotas e nome do cabeçalho), `PedidoDeLogin`, `TokenCsrfDto`, `SessaoDto`, `PermissoesDto`.
- **Primeiro acesso:** comando `criar-administrador` na linha de comando do servidor.
  - Uso: `dotnet run --project src/CentralTI.Api -- criar-administrador` (no servidor, `CentralTI.Api.exe criar-administrador`).
  - Pede nome, login e senha; a senha é digitada sem eco.
  - Com a entrada redirecionada, lê uma linha por campo, para a senha nunca precisar ir na linha de comando.
  - Registra `USUARIO_CRIADO` com o autor "Sistema".
- **Administrador de desenvolvimento** criado no banco `centralti` com esse comando:
  - login `admin`;
  - senha aleatória em `%USERPROFILE%\.centralti\admin-dev-senha.txt`, na mesma pasta protegida da senha do PostgreSQL.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **101 aprovados, 0 falhas**, em cerca de 12–22 s. Os 64 novos:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Permissões (domínio) | 18 | Toda a matriz da §2, perfil por perfil, com o administrador com e sem "Atende demandas" |
  | Hash de senha | 13 | Confere a senha certa e nenhuma variação; sal diferente a cada hash; formato; hash adulterado; 8 formatos malformados devolvem falso sem exceção |
  | Login | 13 | Sucesso com cookie seguro; maiúsculas e espaços; evento com nome, perfil e horário do servidor; senha errada, usuário inativo (SEG-06) e login inexistente com a mesma recusa e o evento certo; o texto digitado não vai para o histórico; erro por campo; JSON malformado → 400 (inclusive com o comportamento de Desenvolvimento); 401 em JSON; sair |
  | Sessão | 3 | Desativação, mudança de perfil e de "Atende demandas", troca de senha |
  | Anti-CSRF | 5 | Cookie seguro; login sem token; token falso; sair sem token não encerra a sessão; token obtido antes do login não vale depois dele |
  | Políticas e rotas | 6 | Políticas avaliadas pelo serviço de autorização real; usuário anônimo; lista exata das rotas abertas |
  | Comando `criar-administrador` | 6 | Cria o administrador com hash e evento, e ele consegue entrar; descarta o BOM; recusa login repetido (sem diferenciar maiúsculas), nome curto, senha curta e confirmação diferente, sem gravar nada |

- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente e rodei os testes correspondentes:
  - sem o anti-CSRF, 4 dos 5 testes falharam (o 5º confere só os atributos do cookie);
  - sem a revalidação da sessão, 3 de 3;
  - sem a correção do erro 400, 2 de 4 (os casos com o comportamento de Desenvolvimento).

  O código foi restaurado depois de cada teste.
- 0 bancos `centralti_teste_*` remanescentes.
- **Verificação manual** contra a API real (`https://localhost:7180`, Desenvolvimento):
  - sem sessão: 401;
  - senha errada: 401 com a mensagem genérica;
  - login sem token: 400; JSON malformado: 400;
  - login certo (digitado `ADMIN`): 200, com os cookies `Secure` e `HttpOnly`;
  - `/sessao`: 200;
  - sair sem token: 400, e a sessão continua; sair com token: 204; depois disso, `/sessao`: 401;
  - `/saude`: 200;
  - no banco: os eventos de login gravaram motivo e IP (`::1`) e nunca a senha digitada.

**Problemas e soluções**
1. O analisador ASP0016 barrou o endpoint de sair: com só `HttpContext` de parâmetro, o método vira um `RequestDelegate` e o resultado seria descartado. **Solução:** o endpoint define o 204 direto na resposta.
2. A prova acima mostrou que o teste de mudança de perfil **passava mesmo sem a revalidação**: `/sessao` lia o usuário do banco, mas as políticas de autorização usam a identidade da sessão. **Solução:** `/sessao` passou a mostrar a identidade que a autorização vê (`UsuarioDaSessao`), e o teste passou a cobrir a revalidação.
3. Na verificação manual, JSON malformado respondia **500 em Desenvolvimento**. Lá, o ASP.NET lança a `BadHttpRequestException` (nos outros ambientes, só responde 400), e o tratador de erros a transformava em 500. **Solução:** o tratador mantém o código da exceção (400). Teste com e sem o comportamento de Desenvolvimento.
4. O nome do administrador de desenvolvimento ficou com um **BOM invisível** (U+FEFF) no início: o PowerShell 5.1 o manda no texto canalizado, e nem o .NET nem o `Trim()` o removem.
   - **Solução:** o comando descarta o BOM (com teste).
   - O nome foi corrigido direto no banco de desenvolvimento.
   - Os eventos já gravados continuam com o nome original: o histórico só aceita acréscimos.
5. O PowerShell 5.1 como cliente HTTP, só na verificação manual:
   - não confia no certificado de desenvolvimento do .NET, e um callback de validação escrito em script falha porque roda em outra thread. **Solução:** callback compilado (`Add-Type`), que aceita só `CN=localhost` e vale só no processo do teste. O certificado **não** foi instalado como confiável no Windows;
   - a string lida pelo `Get-Content` traz propriedades extras, e o `ConvertTo-Json` a grava como objeto. **Solução:** `[IO.File]::ReadAllText`;
   - o `-WebSession` guarda os cabeçalhos da chamada anterior: um pedido "sem token" saía com o token. **Solução:** limpar `$sessao.Headers` antes de cada chamada.
6. O build falhou com MSB3027 enquanto a API de desenvolvimento rodava (o `.exe` fica travado). **Solução:** parar a API antes de compilar.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- PBKDF2 em vez de Argon2: dispensa pacote de terceiros e segue a recomendação da OWASP.
- Sessão de 12 h deslizantes, conferida no banco a cada requisição.
- Uma única mensagem de recusa no login, para não revelar quais logins existem. Login inexistente custa o mesmo tempo de resposta (o servidor confere um hash fictício) e **não** grava o texto digitado: o histórico é permanente, e é comum alguém digitar a senha no campo do login.
- Nos eventos de login, `usuario_id` é a conta da tentativa, inclusive nas falhas. Login inexistente fica com o autor "Anônimo".
- Primeiro administrador pela linha de comando, e não por configuração: assim a senha não fica guardada numa variável de ambiente.

**Observações**
- **Bloqueio por tentativas** (parte da Q23) nunca foi decidido. Nada foi implementado além do custo do hash. Opções: sem bloqueio · atraso progressivo · bloqueio temporário após N falhas.
- **Chaves da proteção de dados** (cifram o cookie de sessão): no servidor, elas precisam sobreviver aos reinícios, senão todos perdem a sessão a cada reinício do serviço (REC-05). Tratar na Etapa 13: pasta de chaves protegida pela DPAPI da conta do serviço.
- **SignalR (Etapa 8):**
  - a conexão confere o cookie só ao conectar; é preciso derrubar as conexões de um usuário desativado;
  - conferir a origem (`Origin`) das conexões.
- **App Windows (Etapa 10):**
  - usa o mesmo fluxo: cookie, token CSRF e as rotas de `CentralTI.Contracts`;
  - decidir se o app guarda a sessão entre reinícios.
- **403 por HTTP:** testado a partir da Etapa 5, quando surgirem as primeiras rotas com política. Nesta etapa, as políticas foram testadas pelo serviço de autorização real da API.
- **Logins iguais em corrida:** se dois cadastros com o mesmo login chegarem juntos, o banco recusa o segundo (índice único). A mensagem amigável para esse caso fica para a Etapa 5, junto com a rota de cadastro.

**Falta:** Etapa 5 (usuários e demandas).

## Etapa 5 — Usuários e demandas · concluída (19/10/2026)

**Escopo desta etapa.** Os documentos não dividem o trabalho entre as etapas; adotei o corte mais simples:
- **nesta etapa:** gestão de usuários pelo administrador; abertura de demanda (T1) e consulta de uma demanda;
- **Etapa 6:** fila, Assumir atômico e as demais transições (concluir, devolver, cancelar), porque todas usam a mesma gravação condicional (RN-11), mais a chave de idempotência (RN-14);
- **Etapa 7:** linha do tempo do histórico;
- **Etapa 8:** alertas, repetição e as respostas ao alerta.

Sem mudança no esquema do banco.

**Feito**
- **Aplicação:**
  - `Resultado<T>`: sucesso, inválido (erro por campo), não encontrado ou conflito. Os casos de uso não usam exceção para recusas esperadas.
  - `IUnidadeDeTrabalho.ExecutarEmTransacaoAsync`: quando o evento precisa do identificador gerado pela primeira gravação (o número da demanda, o id do usuário), as duas gravações vão numa transação (RN-12).
  - `ConflitoDeUnicidadeException`: a infraestrutura traduz a recusa do índice único de login, e o caso de uso a transforma em erro no campo.
  - `ServicoDeUsuarios`: listar, obter, criar, alterar (nome, login, perfil, "Atende demandas"), redefinir senha, desativar e reativar.
    - Cada mudança grava o evento `USUARIO_CRIADO`, `USUARIO_ALTERADO` (com o valor anterior e o novo de cada campo alterado) ou `USUARIO_DESATIVADO`, nunca com a senha.
    - Uma alteração sem mudança não grava nada.
    - O administrador não muda o próprio perfil nem se desativa. Assim sempre resta ao menos um administrador ativo: quem fez a última mudança.
  - `ServicoDeDemandas`:
    - cria a demanda em Aguardando atendimento, com o evento `CRIACAO` (estado novo, autor, nome e perfil do momento, horário do servidor);
    - valida conforme a §3.1: título 3–120, solicitante 2–120, setor/local 2–120 e descrição até 2.000 caracteres; espaços nas pontas são removidos; descrição vazia fica nula;
    - consulta uma demanda com os nomes de quem criou, do responsável e de quem encerrou.
- **Infraestrutura:** repositório de demandas, consulta de demandas (uma consulta só, sem rastreamento), lista de usuários, transação e tradução da unicidade.
- **API:**

  | Rota | Quem | Resposta |
  |---|---|---|
  | `GET /api/usuarios` · `GET /api/usuarios/{id}` | administrador | lista (ativos e inativos, sem senha) · um usuário · 404 |
  | `POST /api/usuarios` | administrador | 201 · 400 por campo (inclusive login repetido) |
  | `PUT /api/usuarios/{id}` | administrador | 200 · 400 · 404 |
  | `PUT /api/usuarios/{id}/senha` | administrador | 204 · 400 · 404 |
  | `POST /api/usuarios/{id}/desativar` · `.../reativar` | administrador | 200 · 404 · 409 (desativar a si mesmo) |
  | `POST /api/demandas` | recepção e administrador | 201 com `Location` · 400 por campo |
  | `GET /api/demandas/{numero}` | todos os perfis | 200 · 404 |

  - Perfil recusado pela política → 403 "Sem permissão para esta ação.", sem alterar nada.
  - O perfil só é aceito pelo nome exato (`Recepcao`, `Tecnico`, `Administrador`); minúsculas, números e listas são recusados.
  - `UsuarioDaSessao` virou parâmetro dos endpoints (`BindAsync`) e fornece o autor dos eventos.
  - Quem redefine a própria senha continua na sessão; as sessões dos outros usuários afetados se encerram.
- **Contratos:** `RotasDeUsuarios`, `UsuarioDto` e pedidos; `RotasDeDemandas`, `DemandaDto` (com `Numero`, sem nenhum campo de prioridade), `UsuarioResumoDto` e `PedidoDeNovaDemanda`.
- O comando `criar-administrador` passou a usar o mesmo cadastro. O evento `USUARIO_CRIADO` agora também guarda o `usuarioId`.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **154 aprovados, 0 falhas**, em cerca de 18–28 s. Os 53 novos:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Demandas | 24 | Recepção cria (estado, autor, horário, `Location`, evento `CRIACAO`); administrador com e sem "Atende demandas" cria; **técnico recebe 403 e nada é gravado (CA-02, SEG-02)**; sem sessão, 401; **9 casos de campo inválido com erro só naquele campo e nada gravado (CA-04, SEG-03)**; sem nenhum campo, os 3 erros juntos; limites e espaços; **HTML e `<script>` devolvidos literalmente (SEG-04, lado do servidor)**; todos os perfis consultam; 404; **nenhum campo de prioridade na API nem no banco (CA-21)**; **se o evento falha, a demanda também não é gravada (RN-12)** |
  | Usuários | 25 | Lista sem senha; cria cada perfil, o usuário criado entra, e o evento registra o administrador; todos os erros de uma vez; perfil só pelo nome exato; "Atende demandas" só para o administrador; login repetido; **10 cadastros simultâneos com o mesmo login criam 1, e os outros 9 recebem erro no campo (nunca 500)**; alteração com antes e depois no evento, valendo na sessão aberta do usuário; alteração sem mudança não grava evento; login de outro usuário; **segundo perfil recusado (CA-01, SEG-05)**; o administrador não muda o próprio perfil, mas muda o próprio "Atende demandas"; redefinir senha; a própria senha mantém a sessão; desativar e reativar; não desativar a si mesmo; 404 em todas as operações |
  | Matriz de permissões | 4 | **SEG-01 para as rotas existentes:** cada perfil contra as 9 rotas; o proibido recebe 403, e o banco é conferido para garantir que nada mudou |

- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente; o código foi restaurado depois de cada prova.
  - sem a transação, o teste de atomicidade falhou;
  - sem a tradução da unicidade, a corrida de cadastros falhou. Isso também confirma que a corrida chega de fato à recusa do banco;
  - sem a política `CriarDemanda`, falharam o teste do técnico e a linha "Técnico" da matriz.
- 0 bancos `centralti_teste_*` remanescentes.
- **Verificação manual** contra a API real (`https://localhost:7180`, Desenvolvimento, como `admin`):
  - listar usuários: 200, sem senha;
  - usuário inválido: 400 com todos os erros por campo;
  - mudar o próprio perfil: 400; desativar a si mesmo: 409;
  - demanda inválida: 400; demanda válida: 201;
  - consulta: 200, com HTML e acentos devolvidos literalmente; demanda inexistente: 404; depois de sair, 401;
  - no banco: a demanda e o evento `CRIACAO`, e nenhum evento das tentativas inválidas;
  - log da API sem erros.

**Problemas e soluções**
1. O EF não traduz um filtro aplicado **depois** de projetar para um `record` com construtor: ele não sabe que `Numero` corresponde ao `Id`. **Solução:** filtrar antes da projeção. A consulta recebe as demandas já filtradas.
2. A montagem automática das mensagens de validação perdia o artigo ("Título deve…"), e o `:N0` dependia da cultura do servidor ("2,000" ou "2.000"). **Solução:** mensagens explícitas e número formatado sempre em pt-BR.
3. Um teste contava os eventos do administrador e encontrava 1 em vez de 0: era o `LOGIN_SUCESSO` dele. **Solução:** o teste conta só os eventos de cadastro (`USUARIO_*`).

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- Senha e situação têm rotas próprias, e não fazem parte do `PUT` de dados cadastrais. Assim, um campo `ativo` esquecido no formulário não desativa ninguém, e cada rota corresponde a um tipo de evento.
- Reativar grava `USUARIO_ALTERADO`, porque não existe um tipo de evento de reativação. Os dados do evento trazem `ativo` de falso para verdadeiro.
- O login pode ser alterado, sempre único. Mudar só as maiúsculas do próprio login é aceito.
- O evento `CRIACAO` tem dados vazios (`{}`): a demanda não é editada, então os campos dela já são o registro.
- `Resultado.Conflito` responde 409. A Etapa 6 usa o mesmo caminho para "já foi assumida por {nome}".

**Observações**
- O banco de desenvolvimento ganhou a demanda #1 ("Verificação manual da Etapa 5"), em Aguardando atendimento.
- O campo `proximo_alerta_em` fica nulo na criação. A Etapa 8 (agendador) passa a preenchê-lo, assim como os alertas da criação (T1).
- Chave de idempotência (RN-14) na criação e nas ações: Etapa 6, junto com o mecanismo do Assumir.
- Um técnico desativado que tem demandas em atendimento continua como responsável por elas até a recepção ou o administrador devolvê-las à fila (Q32; devolver entra na Etapa 6).

**Falta:** Etapa 6 (fila e Assumir atômico, com as demais transições).

## Etapa 6 — Fila, Assumir atômico e transições · concluída (19/10/2026)

**Decisão do usuário registrada:** sem bloqueio por tentativas de login, por enquanto (`decisoes-pendentes.md`, seção 00).

**Escopo:** fila (RN-38), T2 Assumir, T3 Concluir, T4 Devolver à fila, T5 Cancelar e a chave de idempotência (RN-14) nas ações e na criação. Os alertas que essas transições disparam (realertar na devolução, fechar pop-ups etc.) entram na Etapa 8.

**Feito**
- **Banco — migração `VersaoDaDemanda`:** coluna `versao` (≥ 1; demandas existentes começam em 1).
  - Ela é o campo "Versão — controle de concorrência" da especificação §3.1, que faltava no esquema da Etapa 3.
  - Toda transição sobe a versão.
  - É ela que garante o CA-14: quem cancela uma demanda que viu "aguardando" nunca cancela a que acabou de ser assumida.
- **Gravação condicional** (`RepositorioDeDemandas`):
  - cada transição é um único `UPDATE ... WHERE estado esperado`; concluir, devolver e cancelar também exigem a versão que o usuário viu;
  - duas transições simultâneas se enfileiram no bloqueio da linha do PostgreSQL, e a segunda não encontra mais o estado esperado;
  - o evento do histórico é gravado na mesma transação (RN-12);
  - a devolução também apaga os "Lembrar em 1 hora" da demanda (S13).
- **Caso de uso** (`ServicoDeDemandas`), o mesmo caminho para toda transição:
  1. validar a entrada;
  2. reconhecer uma ação repetida pela chave de idempotência;
  3. ler a demanda e conferir estado e versão; só então, quando for o caso, a permissão;
  4. fazer a gravação condicional e o evento numa transação;
  5. se não for aplicada, explicar a recusa pelo estado atual.
- **Mensagens de recusa** (409):

  | Situação | Mensagem |
  |---|---|
  | Assumir uma demanda já assumida por outro | "Esta demanda já foi assumida por {nome}." (RN-22) |
  | Assumir a que já é sua | "Esta demanda já está com você." (CONC-06) |
  | Assumir uma encerrada | "Esta demanda não está mais disponível." (RN-26) |
  | Qualquer ação numa encerrada | "Esta demanda já foi concluída." / "Esta demanda já foi cancelada." (RN-10) |
  | Concluir ou devolver uma aguardando | "Só é possível concluir / devolver à fila uma demanda em atendimento." |
  | Versão desatualizada | "Esta demanda mudou desde a última atualização. Atualize e tente de novo." |
  | Técnico que não é o responsável tenta concluir (403) | "Sem permissão para esta ação: só o responsável, a recepção ou o administrador concluem a demanda." |

- **Idempotência (RN-14):**
  - toda ação e a criação aceitam `chaveIdempotencia` (até 100 caracteres);
  - a mesma chave reenviada, mesmo ao mesmo tempo, aplica a ação uma vez e devolve a mesma resposta (a demanda como está agora);
  - a mesma chave usada em outra ação, outra demanda ou por outro usuário recebe 409;
  - recusas não gravam evento, então reenviar repete a mesma recusa.
- **API:**

  | Rota | Quem |
  |---|---|
  | `GET /api/demandas/fila` | todos os perfis (duas listas por ordem de chegada; o responsável aparece) |
  | `POST /api/demandas/{n}/assumir` (corpo opcional) | atendentes (técnico; administrador com "Atende demandas") |
  | `POST /api/demandas/{n}/concluir` `{versao}` | responsável, recepção, administrador (conferido no caso de uso) |
  | `POST /api/demandas/{n}/devolver` `{versao, motivo?}` | recepção e administrador |
  | `POST /api/demandas/{n}/cancelar` `{versao, motivo?}` | recepção e administrador |

  - O motivo é opcional, com até 500 caracteres; espaços nas pontas são removidos.
  - O `Resultado` ganhou o caso `Proibido` (403), usado quando a recusa depende da demanda.
- **Eventos:**
  - `ACEITE`;
  - `CONCLUSAO` (dados: o responsável);
  - `DEVOLUCAO` (dados: técnico anterior e motivo);
  - `CANCELAMENTO` (dados: motivo e o responsável, se havia);
  - todos com o estado anterior e o novo.
- **Contratos:** `DemandaDto.Versao`, `FilaDto`, `PedidoDeAssumir`, `PedidoDeConclusao`, `PedidoDeDevolucao`, `PedidoDeCancelamento`, a chave na `PedidoDeNovaDemanda` e as rotas novas.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **205 aprovados, 0 falhas**, em cerca de 25 s, **em 4 rodadas seguidas**. Os 51 novos:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Concorrência | 5 | **CONC-02:** 10 atendentes × 5 cliques simultâneos → 1 responsável e 49 recusas com a mensagem certa. **CONC-03: 1.000 disputas simultâneas entre dois técnicos → 0 com dois responsáveis**; em todas, o responsável no banco é quem recebeu o 200, com exatamente um `ACEITE` dele. **CONC-04:** assumir × cancelar, 50 vezes → só uma das duas aplicada (Em atendimento com `ACEITE`, ou Cancelada sem responsável com `CANCELAMENTO`). **CONC-05:** devolver × concluir, 50 vezes → uma aplicada e a outra recusada. **CONC-08:** a mesma chave enviada 5 vezes ao mesmo tempo, no Assumir e na criação → aplicada uma vez, e todas as respostas iguais |
  | Assumir | 11 | Técnico e administrador que atende; recepção e administrador sem "Atende demandas" → 403 (CA-03); quem chega depois vê o nome de quem assumiu; "já está com você"; mesma chave (CA-15); chave usada em outra ação ou por outro usuário; demanda encerrada (RN-26); 404 |
  | Transições | 22 | FIM-01 a FIM-08, FIL-01 a FIL-07, CA-16 a CA-20; versão desatualizada e ausente; motivo longo; os "Lembrar em 1 hora" descartados na devolução; o técnico que conclui uma demanda que acabou de ser devolvida recebe 409, e não 403; **ciclo criar → assumir → devolver → assumir → concluir com um evento por passo, com autor, estados e horário (SEG-07/CA-32, sem as ações da Etapa 8)**; não existe rota para transferir, atribuir, editar, reabrir nem excluir |
  | Fila | 6 | Aguardando e Em atendimento por ordem de chegada, encerradas fora, o responsável aparece; todos os perfis veem; sem sessão, 401 |
  | Matriz de permissões | +4 | SEG-01 nas rotas novas: cada perfil × assumir, concluir a demanda de outro, devolver, cancelar e ver a fila |
  | Banco | +2 | `ck_demandas_versao` recusa versão 0 e −1 |
  | Demandas | +1 | Criação reenviada com a mesma chave cria uma demanda só |

- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente; o código foi restaurado depois de cada prova.
  - sem a condição "ainda aguardando" no Assumir, falharam CONC-02 e CONC-03;
  - sem a versão no cancelamento, falhou CONC-04;
  - sem a busca da chave de idempotência, falharam a versão sequencial e a simultânea, no Assumir e na criação. O índice único sozinho não basta;
  - sem a regra de quem conclui, falhou FIM-04.
- 0 bancos `centralti_teste_*` remanescentes.
- **Banco de desenvolvimento migrado:** a demanda #1 ficou na versão 1.
- **Verificação manual** contra a API real (Desenvolvimento, como `admin`, que não atende):
  - criação reenviada com a mesma chave: a mesma demanda #2, um só `CRIACAO`;
  - fila: 200;
  - assumir: 403;
  - concluir ou devolver uma demanda aguardando: 409 com o motivo;
  - cancelar sem versão: 400; com versão errada: 409; cancelar: 200; cancelar de novo: 409 "já foi cancelada";
  - a demanda cancelada continua consultável;
  - log sem erros.

**Problemas e soluções**
1. **Teste instável no CONC-05.** Uma rodada da suíte teve 1 falha, que não se repetiu em 9 rodadas seguintes.
   - **Causa:** quando a devolução gravava *antes* de o concluir ler a demanda, o técnico já não era o responsável e recebia **403 "sem permissão"** em vez de **409**. O defeito era real: a permissão era conferida antes do estado.
   - **Solução:** conferir estado e versão antes da permissão. Um teste determinístico reproduz esse lado da disputa: falhou antes da correção (403) e passa depois (409). Em seguida, o CONC-05 passou em 15 repetições e a suíte em 4 rodadas.
2. A migração gerada dava `versao = 0` às demandas existentes, e a nova restrição (`versao >= 1`) recusaria isso: a migração quebraria no banco de dev. **Solução:** valor inicial 1 na migração.
3. Na prova da idempotência, a primeira versão da mudança não compilou (aviso de nulo tratado como erro), e os testes rodaram com os binários anteriores. **Solução:** refeita com uma mudança que compila. **Lição:** conferir "0 Erro(s)" antes de considerar o resultado de uma prova.
4. O padrão de rota de `MapGroup` + `MapPost("")` é `"/api/demandas/"`, com barra no fim. **Solução:** o teste de rotas normaliza a barra (a rota atende com e sem ela).
5. Na verificação manual, assumir sem corpo respondeu 415: o PowerShell 5.1 manda `Content-Type: application/x-www-form-urlencoded` num POST sem corpo, e o roteamento do ASP.NET recusa um tipo que não é JSON (antes da autorização). O servidor está certo; os clientes enviam o POST sem corpo ou com JSON. Com `{}`, a resposta foi 403, como esperado.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- **Versão obrigatória** em concluir, devolver e cancelar. O Assumir não usa versão: vale enquanto a demanda estiver aguardando (RN-21), inclusive num pop-up antigo de uma demanda que voltou à fila.
- Assumir duas vezes sem chave responde 409 "já está com você", em vez de repetir o sucesso. Com chave, repete o sucesso.
- A resposta repetida pela chave é a demanda **como está agora**: igual à original se nada mudou nesse meio-tempo, que é o caso do duplo clique e do reenvio após queda.
- Cancelar uma demanda em atendimento **mantém o responsável** (a restrição do banco permite). Ele fica registrado para a consulta de encerradas.
- A fila é ordenada pela data de criação. Uma demanda devolvida volta à posição original (é a que espera há mais tempo).

**Observações**
- **Etapa 8:**
  - realertar todos na devolução;
  - fechar os pop-ups ao assumir ou cancelar;
  - preencher e limpar `proximo_alerta_em` nas transições.
- **Etapas 9 e 10:**
  - os clientes mandam uma `chaveIdempotencia` nova a cada clique e reenviam a mesma após uma queda (RN-48, CA-29);
  - concluir, devolver e cancelar levam a `versao` da tela;
  - um 409 leva o cliente a atualizar a demanda.
- O banco de dev ganhou a demanda #2 (cancelada) nesta verificação; a #1 segue aguardando.

**Falta:** Etapa 7 (histórico: linha do tempo da demanda).

## Etapa 7 — Histórico: linha do tempo da demanda · concluída (19/10/2026)

**Escopo:** a linha do tempo no detalhe da demanda (RN-42; WEB-04 do lado do servidor), para todos os perfis (S18), com os eventos que as Etapas 5 e 6 já gravam.
- **Fica para a Etapa 8:** os eventos Não pegar, Lembrar em 1 hora e Não consigo pegar, que completam o ciclo do CA-32.
- **Fica para a Etapa 9:** a tela.
- **Fora do escopo:** uma tela para os eventos administrativos (login, usuários, configuração). A especificação só exige registrá-los (RN-53).

Sem mudança no esquema do banco.

**Feito**
- **Rota `GET /api/demandas/{n}/historico`**, aberta a todos os perfis logados:
  - 200 com a lista de eventos;
  - 404 "Demanda não encontrada.";
  - lista vazia se a demanda existe e não tem eventos (só acontece com dados gravados fora da aplicação).
- **Cada evento** (`EventoDaDemandaDto`):
  - `id` e `tipo`, pelo código da especificação (`CRIACAO`, `ACEITE`, `DEVOLUCAO`, `CONCLUSAO`, `CANCELAMENTO`…);
  - `ocorridoEm`, o horário do servidor, em UTC;
  - `autor`: id, nome e perfil **do momento** da ação, como foram gravados;
  - `statusAnterior` e `statusNovo`;
  - os dados da ação em campos próprios: `motivo` (devolução e cancelamento), `tecnicoAnterior` (devolução) e `responsavel` (conclusão e cancelamento). Os nomes citados também são os do momento.
- **Ordem:** a de gravação (id), e não a do horário.
  - As transições de uma demanda se enfileiram no bloqueio da linha (Etapa 6), então o id segue a ordem real dos fatos.
  - Assim, um acerto do relógio do servidor para trás não embaralha a linha do tempo.
- **Nenhuma rota altera ou apaga eventos** (SEG-08, lado da API):
  - POST, PUT, PATCH e DELETE na rota do histórico respondem 405;
  - qualquer rota abaixo dela responde 404.
- **Camadas:**
  - Domínio: `CodigosDeEvento`. Os códigos dos tipos saíram da Infraestrutura (`SqlRestricoes`), porque agora a API também os usa. Os valores gravados no banco não mudaram.
  - Aplicação:
    - `EventoDaDemanda`;
    - `Eventos.ParaLinhaDoTempo`, que lê os dados com as mesmas opções de JSON da gravação;
    - `ServicoDeDemandas.ObterHistoricoAsync`.
  - Infraestrutura: `ConsultasDeDemandas.HistoricoAsync`, sem rastreamento.
  - Contratos: `RotasDeDemandas.Historico`, `EventoDaDemandaDto` e `AutorDoEventoDto`.
- **Testes:** `FabricaApi` aceita um `RelogioDeTeste`, que controla o relógio do servidor. A Etapa 8 vai usá-lo no agendador.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **213 aprovados, 0 falhas**, em cerca de 30 s. Os 8 novos:

  | Teste | O que cobre |
  |---|---|
  | Ciclo completo na linha do tempo | **SEG-07 / CA-32** (sem as ações da Etapa 8): criar → assumir → devolver com motivo → assumir (administrador que atende) → concluir pela recepção. Confere a lista exata, cada evento com tipo, autor, perfil, horário do servidor, estados e dados (técnico anterior, motivo, responsável). Os ids são exatamente os eventos daquela demanda no banco. Quem consulta é um técnico que não criou a demanda (S18) |
  | Cancelamento | Quem cancelou, o responsável que havia e o motivo com `<script>`, HTML e `&` devolvido literalmente (SEG-04, lado do servidor) |
  | Nome e perfil do momento | **RN-54:** o técnico assume e depois o administrador muda o nome e o perfil dele. O aceite continua com o nome e o perfil antigos, a demanda mostra o nome atual e a devolução registra o nome do momento dela. A alteração do cadastro não entra na linha do tempo |
  | Horário do servidor | **SEG-09:** com o cabeçalho `Date` do cliente em 2001, os eventos e a demanda ficam com o horário do servidor |
  | Ordem dos fatos | Relógio do servidor acertado para trás entre a criação e o aceite, e dois eventos com o mesmo horário: a linha do tempo segue a ordem das ações |
  | 404, lista vazia e 401 | Demanda inexistente, demanda sem eventos, sem sessão |
  | Nada altera nem apaga eventos | **SEG-08** pela API: POST, PUT, PATCH e DELETE → 405 na lista e 404 num evento, e a linha do tempo fica igual. O lado do banco já era coberto desde a Etapa 3 (`RestricoesDoBancoTests`: UPDATE, DELETE e TRUNCATE recusados com o usuário da aplicação) |
  | Códigos dos eventos (domínio) | Todo tipo de evento tem um código, e não há códigos repetidos |

  Também mudaram:
  - a matriz SEG-01 ganhou a rota nova (os 4 perfis recebem 200);
  - a lista de rotas de demandas (FIL-07) ganhou a rota nova, só com GET.
- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente, sempre com "0 Erro(s)" no build, e restaurei o código depois de cada prova.

  | Mutação | Testes que falharam |
  |---|---|
  | Sem o filtro por demanda | 5 dos 7 do histórico |
  | Ordem pelo horário em vez da ordem de gravação | "Ordem dos fatos" |
  | Dados lidos sem as opções de JSON da gravação | 3: ciclo, cancelamento e nome do momento (os campos voltavam nulos) |
  | Sem a conferência de que a demanda existe | "404, lista vazia e 401" (a resposta virava 200 com lista vazia) |
  | Rota restrita aos atendentes | 6: as linhas Recepção e Administrador sem "Atende demandas" da matriz, e 4 testes do histórico que consultam como recepção |
- 0 bancos `centralti_teste_*` remanescentes.
- **Verificação manual** contra a API real (Desenvolvimento, como `admin`):
  - sem sessão: 401; demanda inexistente: 404;
  - #1 → `CRIACAO`; #2 → `CRIACAO` e `CANCELAMENTO` com o motivo;
  - a nova demanda #3, criada e cancelada com o motivo `Teste <b>literal</b> & acentuação`, voltou idêntica ao enviado;
  - POST, PUT, PATCH e DELETE: 405 na lista e 404 num evento; a linha do tempo ficou igual;
  - depois de sair: 401;
  - no banco: os mesmos ids, tipos, autores, perfis, estados, dados e horários (o `psql` mostra em -03 e a API em UTC);
  - log sem erros.

**Problemas e soluções**
1. **Binário mutado usado depois da restauração.** O script da prova restaurava o arquivo com `mv` do backup, e o arquivo voltava com uma data **anterior** à da compilação mutada. O MSBuild considerou o binário atualizado, e um teste rodado logo depois ainda usava o código mutado. **Solução:** `touch` no arquivo restaurado, e conferir a suíte inteira com build completo no fim. Nenhum resultado registrado acima vem de binário velho.
2. A primeira versão de uma mutação (`if (false)`) não compilou: código inalcançável é aviso, tratado como erro. Refeita com uma mudança que compila, como manda a lição da Etapa 6.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- **Rota própria**, e não a linha do tempo dentro do `DemandaDto`: a fila e as respostas das ações continuam enxutas. A tela de detalhe faz duas leituras.
- **Ordem de gravação (id)**, pelos motivos acima.
- **Tipo pelo código da especificação** (`ACEITE`), o mesmo do banco. Os estados e os perfis seguem com os nomes da API (`EmAtendimento`, `Tecnico`), como no `DemandaDto`.
- **Dados da ação em campos tipados**, e não o JSON bruto: os clientes não dependem do formato interno, e um campo novo não quebra quem já usa.
- Sem paginação: uma demanda tem poucos eventos.

**Observações**
- **Etapa 8:**
  - os eventos `NAO_PEGAR`, `LEMBRAR_1H` e `NAO_CONSIGO_PEGAR` entram na mesma linha do tempo sem mudar a rota;
  - se o "Lembrar em 1 hora" gravar o horário do novo alerta nos dados, é preciso acrescentar esse campo ao `EventoDaDemandaDto`;
  - o teste do ciclo ganha esses passos e fecha o CA-32.
- **JSON literal:** a API devolve o texto do usuário literalmente no JSON (`<b>` sem escape, que é o padrão do ASP.NET para `application/json`). Isso é correto: quem exibe o texto como texto puro são os clientes (pendência das Etapas 9 e 10). A API também não envia `X-Content-Type-Options: nosniff`. Vale avaliar os cabeçalhos de segurança quando a API passar a servir o painel (Etapa 9). Fica como sugestão; não foi decidido.
- O banco de dev ganhou a demanda #3 (cancelada) nesta verificação.

**Falta:** Etapa 8 (SignalR e agendador).

## Etapa 8 — SignalR e agendador · concluída (19/10/2026)

**Escopo** (só o servidor):
- conexão em tempo real;
- alertas na entrada na fila (T1 e T4) e fechamento dos pop-ups (T2 e T5);
- repetição e "Lembrar em 1 hora" (agendador);
- as 3 respostas ao alerta;
- o intervalo de repetição, configurado pelo administrador. Entrou aqui, e não na etapa do painel, porque o agendador depende dele e o ALR-10 o testa;
- derrubar a conexão de quem é desativado ou tem a senha trocada, e conferir a origem do hub.

Fica para depois:
- os clientes (Etapas 9 e 10);
- o resumo da reconexão (Etapa 11);
- a latência com carga (NF-01, Etapa 13).

**Feito**
- **Conexão em tempo real** (`/tempo-real`, SignalR):
  - ela **só avisa**: o hub não tem métodos, e toda ação passa pela API, com sessão, anti-CSRF e as regras do servidor;
  - exige sessão, para todos os perfis;
  - fica fora de `/api`, e por isso o anti-CSRF não se aplica a ela.

  | Mensagem | Para quem | Quando |
  |---|---|---|
  | `Alerta` (`AlertaDto`) | os atendentes destinatários | criação, devolução, repetição, fim do "Lembrar" |
  | `DemandaAlterada` (número, versão, estado) | todos os conectados | criação e cada transição; fora de "Aguardando", fecha os pop-ups (RN-23) |
  | `AlertaRespondido` (número) | as conexões de quem respondeu | Não pegar, Não consigo pegar, Lembrar (fecha o pop-up nos outros PCs, RN-50) |

  - O alerta traz o que o pop-up mostra (RN-32): título, solicitante, setor/local, horário de criação e até 140 caracteres da descrição, terminando em "…" quando cortada. Traz também:
    - um `Id` por apresentação (RN-47);
    - a `Origem`: `Criacao`, `Devolucao`, `Repeticao` ou `FimDoLembrar`. O painel mostra o pop-up silencioso só nas duas primeiras (RN-41);
    - a `Versao` da demanda.
  - As regras do cliente estão no próprio `AlertaDto`, em `CentralTI.Contracts/TempoReal`.
- **Destinatários** (RN-15), conferidos no banco a cada alerta:
  - técnicos e administradores que atendem, ativos, ocupados ou não;
  - menos quem tem "Lembrar em 1 hora" valendo naquela demanda;
  - a recepção nunca.
- **Na hora** (`ServicoDeAlertas`), logo depois de a ação ser gravada:
  - T1 e T4 alertam todos os destinatários, inclusive o técnico anterior na devolução (S13), e avisam os painéis;
  - T2, T3 e T5 avisam os painéis;
  - uma ação repetida pela chave de idempotência não avisa de novo.
- **Repetição prevista no banco** (`demandas.proximo_alerta_em`):
  - criação → criação + intervalo;
  - devolução → devolução + intervalo;
  - assumir e cancelar → apagada;
  - **restrição nova `ck_demandas_proximo_alerta`:** aguardando ⇔ tem repetição prevista. Nenhuma demanda na fila fica sem alerta, e nenhuma fora dela é alertada;
  - **migração `ProximoAlerta`:** as demandas que já aguardavam recebem `now()` e são alertadas na primeira verificação.
- **Agendador:**
  - `AgendadorDeAlertas` é o laço na API, a cada 5 s (`Agendador:Intervalo`). Um erro numa verificação é registrado, e a seguinte acontece normalmente;
  - `ServicoDeAlertas.ProcessarVencidosAsync` é o trabalho de cada verificação:
    1. **fim dos "Lembrar"** vencidos: apaga o registro e, se a demanda ainda aguarda e o técnico ainda é atendente ativo, alerta só ele (RN-20). Se a repetição da mesma demanda vence até a próxima verificação, não sai alerta próprio: a repetição já inclui o técnico, e ele recebe **uma apresentação só** (DUP-03);
    2. **repetições** vencidas: marca a repetição como feita no banco, com a seguinte prevista (`ReagendarAsync`), e só então envia;
  - a repetição conta da entrada na fila (+N, +2N…). Depois de uma parada longa do servidor, sai um alerta só, e o compasso continua.
- **Respostas ao alerta** (`POST /api/demandas/{n}/nao-pegar`, `.../nao-consigo-pegar`, `.../lembrar-em-1-hora`):
  - só para atendentes;
  - corpo opcional, com `chaveIdempotencia`;
  - eventos `NAO_PEGAR`, `NAO_CONSIGO_PEGAR` e `LEMBRAR_1H`, com o estado "Aguardando → Aguardando": a resposta não muda o estado nem a versão;
  - o `LEMBRAR_1H` guarda `lembrarAte`, que aparece na linha do tempo (`EventoDaDemandaDto.LembrarAte`);
  - o "Lembrar" grava ou substitui o registro em `alertas_tecnico` (60 minutos);
  - **trava** (`SELECT ... FOR SHARE`): a resposta trava a demanda até o fim da transação. Um aceite simultâneo espera, ou a resposta já vê a demanda fora da fila e é recusada com "Esta demanda não está mais disponível." (RN-26), sem registrar nada. Várias respostas não se esperam entre si.
- **Intervalo de repetição** (`GET` e `PUT /api/configuracao`, só o administrador):
  - de 1 a 60 minutos, com erro no campo;
  - grava `CONFIGURACAO_ALTERADA` (de, para) e quem alterou;
  - sem mudança, nada é gravado;
  - vale também para as demandas que já aguardam: a repetição prevista para depois de "agora + novo intervalo" é antecipada. Aumentar o intervalo não adia a que já estava prevista;
  - um valor estragado direto no banco faz a repetição usar o padrão (5).
- **Conexões e sessão:**
  - `RegistroDeConexoes` guarda de quem é cada conexão;
  - desativar ou trocar a senha derruba as conexões do usuário (`IAvisosEmTempoReal.EncerrarConexoes`). Ao tentar reconectar, a sessão é recusada (401);
  - o hub confere a sessão **de novo depois de registrar** a conexão. Assim, uma desativação gravada durante a abertura, ou é vista ali, ou já encontra a conexão registrada e a derruba.
- **Origem** (`VerificacaoDeOrigem`):
  - conexão de outra origem (cabeçalho `Origin` diferente do endereço do servidor) → 403;
  - sem `Origin`, como o app Windows, é aceita;
  - motivo: o cookie `SameSite=Strict` também é enviado a outra porta do mesmo servidor.
- **Log técnico** (RN-55): cada alerta enviado (id, demanda, origem, versão, destinatários) vai para o log, não para o histórico.
- **Camadas:**
  - Domínio: `RegrasDeAlerta` (limites do intervalo, 60 minutos do "Lembrar", próxima repetição, início da descrição).
  - Aplicação:
    - `ServicoDeAlertas`, `ServicoDeConfiguracao`;
    - `ServicoDeDemandas.ResponderAoAlertaAsync`;
    - portas `IRepositorioDeAlertas`, `IRepositorioDeConfiguracao`, `IAvisosEmTempoReal`.
  - Infraestrutura: os dois repositórios e a trava `TravarAguardandoAsync`.
  - API (`Realtime`): o hub, os avisos, o registro de conexões, a origem e o laço do agendador.
  - Contratos: `TempoReal` (rota, nomes das mensagens, DTOs), `Configuracao` e as rotas das respostas.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **267 aprovados, 0 falhas**, em cerca de 35 s, **em 5 rodadas seguidas**. Os 54 novos:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Regras de alerta (domínio) | 12 | Próxima repetição (no horário, com atraso, depois de várias perdidas, nunca para trás); limites; início da descrição (140 caracteres, "…", sem partir um emoji, sem espaço antes das reticências) |
  | Alertas na hora e conexão | 19 | **CA-06 / ALR-01:** 3 técnicos e o administrador que atende recebem 1 alerta com o conteúdo do pop-up e o mesmo `Id`; o administrador que não atende, a recepção e um técnico inativo, nada; todos recebem a mudança; **ALR-08** (com 3 demandas em atendimento). **RN-23:** assumir, concluir e cancelar avisam todos, sem novos alertas e sem repetição prevista. **CA-16 / FIL-01:** devolução alerta o técnico anterior e quem tinha pedido "Lembrar", e recomeça a repetição. **Respostas** (3 casos): evento com o estado "Aguardando → Aguardando", a demanda igual, pop-up fechado nos 2 PCs do técnico (**DUP-05**) e não no de outro, "Lembrar" por 60 minutos. **ALR-11** (3 estados): recusa e nada registrado; 404. **RN-14** nas respostas. **Resposta × aceite simultâneos**, 20 disputas com 4 técnicos: as respostas aceitas vêm sempre antes do aceite. **Conexão:** sem sessão, 401; o hub não aceita chamadas; origem (5 casos); desativar e trocar a senha derrubam a conexão, e ela não volta (**ALR-12**) |
  | Agendador | 15 | **CA-07 / ALR-02 / ALR-06:** repete aos 5, 10 e 15 minutos, com `Id` próprio, e para ao assumir. **CA-08 / CA-09:** Não pegar e Não consigo pegar não impedem a repetição. **CA-10 / ADI-01 a ADI-03:** quem pediu "Lembrar" não recebe nada até 60:59, recebe aos 61:00 e volta à repetição. **ADI-08:** "Lembrar" de novo. **DUP-03:** fim do "Lembrar" junto com a repetição, na mesma verificação e em verificações seguidas. **CA-11 / ADI-04 a ADI-06:** aceite ou cancelamento durante a hora (3 casos). **ADI-10:** devolução durante o "Lembrar". **CA-12 / ADI-07 / DUP-06:** servidor reiniciado no meio da hora, um alerta só e sem repetição em dobro. Parada longa: um alerta e segue o compasso. **Duas verificações ao mesmo tempo** (ex.: duas execuções do servidor no mesmo banco): cada repetição sai uma vez. **CONC-09** (20 disputas): repetição que cruza com o aceite sempre com a versão antiga. Desativado ou que deixou de atender: nada mais. O **laço real** do agendador entrega a repetição sozinho |
  | Intervalo de repetição | 6 | **ALR-10:** consulta, altera com evento e quem alterou, antecipa a demanda que aguarda (de 5:00 para 3:00) e repete a cada 2 minutos; sem mudança não grava; aumentar não adia. Fora de 1 a 60 e vazio (4 casos): erro no campo. Valor estragado → padrão |
  | Banco | +2 | `ck_demandas_proximo_alerta`, nos dois sentidos |

  Também mudaram:
  - **CA-32 / SEG-07 completo:** a linha do tempo do ciclo criar → Não pegar → Lembrar → assumir → devolver → assumir → concluir, evento por evento, com `lembrarAte`;
  - a matriz SEG-01 ganhou as 3 respostas (só os atendentes) e a configuração (só o administrador);
  - a lista de rotas de demandas (FIL-07) ganhou as 3 respostas.
- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente, sempre com "0 Erro(s)" no build; o código foi restaurado depois de cada prova.

  | Mutação | Testes que falharam |
  |---|---|
  | Destinatários sem excluir quem tem "Lembrar" valendo | 4 do agendador |
  | Destinatários sem excluir os inativos | criação (CA-06) e "deixou de ser atendente" |
  | Marcar a repetição sem conferir que ainda é a prevista | "duas verificações ao mesmo tempo", em 2 rodadas de 2 |
  | Fim do "Lembrar" sem a regra da apresentação única | DUP-03 |
  | "Lembrar" vencido nunca apagado | reinício (CA-12) e os 3 casos de aceite ou cancelamento durante a hora |
  | Resposta sem travar a demanda (sem `FOR SHARE`) | "resposta × aceite", em 2 rodadas de 2 |
  | Sem a verificação de origem | os 3 casos de outra origem |
  | Desativar sem derrubar as conexões; trocar a senha sem derrubar | o caso correspondente, cada um |
  | Mudar o intervalo sem antecipar | ALR-10 |

- 0 bancos `centralti_teste_*` remanescentes.
- **Banco de desenvolvimento migrado** (`ProximoAlerta`): a #1, aguardando, ganhou a repetição prevista.
- **Verificação manual** contra a API real (Desenvolvimento, como `admin`):
  - Como montei:
    - o PowerShell 5.1 não tem cliente SignalR: o script fala o protocolo direto por WebSocket (negotiate, handshake e mensagens JSON);
    - o `admin` passou a atender e o intervalo foi para 1 minuto durante a verificação; os dois voltaram ao original no fim, cada mudança com seu evento.
  - Conexão:
    - negotiate sem sessão: 401;
    - de outra origem: 403; da própria origem: 200.
  - Intervalo 0: 400.
  - Criação:
    - o alerta chegou pelo WebSocket com 140 caracteres de descrição (HTML literal);
    - depois chegou a mudança da demanda.
  - Não pegar: o aviso de alerta respondido chegou.
  - **Agendador real:** a repetição chegou **61 s** depois da criação (intervalo de 1 minuto, verificação a cada 5 s), com `Id` diferente do da criação.
  - Lembrar em 1 hora: **nenhuma repetição em 75 s**. O log mostra a repetição enviada a 0 atendentes.
  - Cancelar:
    - a mudança chegou ("Cancelada");
    - responder depois: 409.
  - Linha do tempo: `CRIACAO, NAO_PEGAR, LEMBRAR_1H, CANCELAMENTO`.
  - No banco: os eventos, o `lembrarAte` (1 h depois do evento) e as configurações restauradas.
  - Log: os alertas aparecem nele (e não no histórico); 0 erros.

**Problemas e soluções**
1. **Dois defeitos de roteiro nos testes, achados por falhas que não se repetiam.**
   - **a) A conexão de teste não estava pronta.** O `StartAsync` do cliente SignalR termina na resposta do handshake, antes de o servidor terminar o `OnConnectedAsync` do hub. Um teste que desativava o usuário direto no banco logo depois de conectar caía, às vezes, na reconferência da sessão do hub. Era o comportamento desejado do produto, mas não o que o teste queria medir.
     - **Solução:** a abertura de teste espera a resposta de uma chamada. O servidor só lê as mensagens do cliente depois do `OnConnectedAsync`.
     - Em 6 rodadas, falhava em todas; depois da correção, 8 rodadas sem falha.
   - **b) Alerta antigo contado na verificação.** O alerta da criação podia ainda estar a caminho quando o teste contava o que chegou na primeira verificação. **Solução:** sincronizar antes do roteiro.
   - **Barreira:** para provar que algo **não** chegou, os testes usam uma barreira. O servidor a envia por último, e as mensagens de uma conexão chegam em ordem. Quando a barreira não chega, a falha diz qual conexão faltou e em que estado ela estava.
2. **Uma prova por mutação não pegou nada:** tirar da marcação da repetição as condições de estado e de versão.
   - **Causa:** elas eram redundantes. Sair da fila apaga a repetição prevista, e voltar a ela grava outra; a condição "ainda é a mesma repetição prevista" já basta, e a restrição nova do banco barra repetição fora da fila.
   - **Solução:** a marcação ficou só com a condição necessária, com o motivo no comentário. Ganhou um teste para o caso que ela protege: duas verificações ao mesmo tempo no mesmo banco, por exemplo o serviço e uma execução esquecida. A mutação dessa condição foi pega.
   - A primeira versão desse teste falhava **sem** mutação: ela contava também as repetições, legítimas, das demandas das rodadas anteriores. Corrigida para conferir cada rodada.
3. **Precisão do horário:** o fim do "Lembrar" no evento (JSON, 100 ns) diferia em 0,9 µs do gravado na tabela (microssegundos). **Solução:** o horário é arredondado para microssegundos antes de gravar, e os dois mostram o mesmo valor.
4. Duas mutações não compilaram na primeira tentativa, e as rodadas foram descartadas:
   - parâmetro sem uso é aviso, tratado como erro;
   - `if (false)` é código inalcançável.

   Refeitas com mudanças que compilam.
5. A reconferência da sessão no hub (item "Conexões e sessão") protege uma janela de milissegundos e não tem teste determinístico. O problema 1a mostrou que ela funciona.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- **Alertas imediatos logo depois da gravação, e não pelo agendador.** Se o servidor cair entre gravar e avisar, a repetição seguinte cobre.
- **A `versao` no alerta resolve o cruzamento com o aceite (CONC-09).** Não se segura bloqueio do banco durante o envio: o cliente descarta o alerta mais antigo que a última mudança.
- **No máximo uma vez para alertas agendados:** marca no banco, depois envia. Nunca sai em dobro; se o servidor cair entre as duas coisas, aquele alerta se perde e a repetição cobre.
- **Repetição contada da entrada na fila.**
- **Mudar o intervalo antecipa as demandas que aguardam.**
- **Fim do "Lembrar" absorvido pela repetição** que vence até a próxima verificação (5 s).
- **Respostas não mudam a versão:** não invalidam a tela de quem vai concluir, devolver ou cancelar.
- **Derrubar conexões só ao desativar e ao trocar a senha.** Mudar perfil ou "Atende demandas" vale já no próximo alerta, porque os destinatários são conferidos no banco a cada alerta.
- **O laço do agendador fica na API**, junto do SignalR. Assim a infraestrutura não precisa de um pacote novo de hospedagem; as consultas dele estão na infraestrutura.
- **Testes:**
  - do agendador e do intervalo: num banco próprio do grupo, um de cada vez. A verificação processa todas as demandas do banco, e o intervalo é global;
  - os demais: o agendador fica desligado, e o teste chama a verificação quando quer, com o relógio do teste.

**Observações**
- **Para os clientes (Etapas 9 e 10)**, as regras estão no `AlertaDto`:
  - apresentar cada `Id` uma vez;
  - um pop-up por demanda;
  - descartar o alerta com versão menor que a da última `DemandaAlterada`;
  - `DemandaAlterada` fora de "Aguardando" e `AlertaRespondido` fecham o pop-up;
  - no painel, pop-up silencioso só para `Criacao` e `Devolucao`.
- **Etapa 9:** o servidor de desenvolvimento do Vite (outra porta) envia `Origin` diferente, e o hub o recusa. Será preciso fazer o proxy do Vite reescrever a origem, ou testar com o painel servido pela API.
- **Etapa 10/11:** uma conexão aberta não renova o cookie de sessão (12 h sem uso). Se o app só escutar por mais de 12 h, a reconexão pede login. As chamadas à API ao reconectar renovam o prazo.
- O banco de dev ganhou a demanda #4 (cancelada). Sobrou um registro de "Lembrar" dela em `alertas_tecnico` até 18:24 de 19/10; o agendador o apaga quando vence, com a API no ar. O `admin` voltou a não atender, e o intervalo voltou a 5.

**Falta:** Etapa 9 (painel React).

## Etapa 9 — Painel web (React) · concluída (19/10/2026)

**Escopo:** o painel web inteiro, menos a consulta de encerradas (Etapa 12). A API passou a servi-lo.
- **Telas:**
  - Entrar;
  - console (menu lateral, barra superior com o estado da conexão);
  - Fila;
  - detalhe da demanda (dados, linha do tempo e as ações de cada perfil);
  - Nova demanda;
  - Usuários e Configuração (administrador).
- **Tempo real:**
  - as listas e o detalhe se atualizam;
  - pop-up silencioso para atendentes;
  - "Reconectando…" (RN-51).
- O resumo de reconexão do app e os testes REC ficam na Etapa 11.

**Referência visual.** Usei o que o REA levantou na Fase 1: as 4 capturas de login (`docs/capturas`) e o catálogo de telas. Delas, só a **organização**:
- menu lateral escuro, barra superior branca, conteúdo em fundo neutro;
- cartões brancos, selos de estado, linha do tempo com conector, modais;
- login em duas colunas.

Paleta, textos, nome, símbolo e ícones são **próprios** (regra 6: nada de roxo, degradê, ilustração ou logotipo do TomTicket):

| Papel | Cor |
|---|---|
| Menu | azul-ardósia escuro `#172231` |
| Principal | azul `#1F5FBF` |
| Concluir | verde `#1D7A46` |
| Cancelar e alerta | vermelho `#B42318` |
| Aguardando | âmbar `#9A5B05` |
| Devolução | verde-azulado `#0F766E` |
| Cancelada | cinza |

A fonte é a do sistema (Segoe UI no Windows): a rede é interna, e o painel não depende de nada de fora. Não existe cor de prioridade. As capturas do resultado estão em `docs/capturas/painel/`.

**Feito**
- **Painel** (`src/centralti-web/src`):
  - `api/contratos.ts`: espelho dos DTOs e das rotas;
  - `api/cliente.ts`:
    - mesma origem;
    - **token anti-CSRF novo antes de cada ação**;
    - erros em `ErroDaApi` (mensagem e erros por campo) ou `ErroDeRede` (sem resposta);
    - 401 fora do login leva ao login com "Sua sessão terminou";
    - `chaveIdempotencia` nova por clique.
  - `regras/acoes.ts`: os botões de cada perfil e estado (WEB-03), só para mostrar; o servidor confere tudo.
  - `regras/textos.ts`: rótulos e horários. São **absolutos**, do servidor, no fuso do navegador; nunca "há X min", que dependeria do relógio do PC.
  - `regras/navegacao.ts`: a volta depois do login (RN-35: o link do pop-up do app abre a demanda; sem sessão, passa pelo login e volta para ela). Só caminhos internos.
  - `sessao/Sessao.tsx`: sessão (entrar, sair, recarregar, perder).
  - `tempoReal/`:
    - a conexão SignalR, que tenta reconectar sem fim até a sessão acabar (401 → login);
    - ao (re)conectar, as telas consultam a API de novo;
    - `regrasDosAvisos.ts`, as regras dos pop-ups, todas do `AlertaDto`:
      - um por identificador (RN-47);
      - um por demanda (RN-24);
      - descarta o alerta mais antigo que a última mudança (CONC-09);
      - só criação e devolução (RN-41);
      - fecha quando a demanda sai da fila ou quando o usuário responde (RN-23, RN-50);
      - não aparece para a demanda que a pessoa já tem aberta.
  - Telas (`telas/`):
    - **Fila**: duas listas por ordem de chegada (RN-38), "Assumir" direto na linha, "com você" e "Só as minhas";
    - **Detalhe**: os botões do perfil, com `versao` e chave; 409 mostra o motivo do servidor e atualiza; sem resposta, atualiza e avisa para conferir antes de tentar de novo (RN-48). Devolver e cancelar pedem o motivo opcional num diálogo;
    - **Nova demanda**: diálogo com erro por campo vindo do servidor e contadores. A mesma chave vale para o formulário inteiro: reenviar depois de uma queda não duplica;
    - **Usuários**: listar, criar, editar, trocar a senha, desativar e reativar. Depois de mudar o próprio cadastro, a sessão é recarregada;
    - **Configuração**: o intervalo de repetição.
  - Texto da API sempre como texto (o React escapa; nenhum HTML é interpretado: RN-06).
- **API:**
  - `Painel/ConfiguracaoDoPainel`:
    - serve o build (`wwwroot`), com cache longo para `/assets` (nome com código) e `no-cache` para a página;
    - as rotas do painel (`/`, `/entrar`, `/demandas/{n}`, `/usuarios`, `/configuracao`) entregam `index.html` sem login, porque a página não tem dados;
    - é uma **lista explícita**, e não um "pega-tudo": rota de API inexistente continua 404;
    - sem o build, a página responde 404 dizendo o que falta.
  - `CabecalhosDeSeguranca`, em toda resposta, inclusive as de erro:
    - `X-Content-Type-Options: nosniff`;
    - `X-Frame-Options: DENY`;
    - `Referrer-Policy: no-referrer`;
    - CSP "só a própria origem" (scripts, estilos, conexões, inclusive o WebSocket).

    O build do Vite não tem script embutido no HTML, então a CSP não atrapalha.
- **Desenvolvimento:**
  - `npm run dev` (Vite) usa o proxy para a API;
  - para `/tempo-real`, o proxy se apresenta como a própria API (Host por `changeOrigin` e `Origin` por `headers`), senão a verificação de origem do hub recusa. Só em desenvolvimento.
- `npm run build` = tipos + testes + build. `npm test` roda o Vitest.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **281 aprovados, 0 falhas**. Os 14 novos (`PainelTests`):
  - as 5 rotas do painel sem login e sem cache, inclusive `/demandas/42`;
  - arquivos de `/assets` com cache longo;
  - 4 caminhos fora do painel, inclusive `/api/demandas/1/historico/2`, continuam 404;
  - cabeçalhos de segurança na página, na API e numa recusa (401);
  - sem build, a mensagem do que falta.

  A lista exata de rotas abertas (`PoliticasTests`) ganhou as 5 do painel.
- **Painel: 34 testes (Vitest)**:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Botões por perfil (`acoes`) | 11 | **WEB-03:** aguardando (4 perfis), em atendimento (a sua, a de outro, recepção e administrador), encerradas sem nenhuma ação (**RN-10**) |
  | Pop-ups (`regrasDosAvisos`) | 9 | **RN-41**, **RN-47 / CA-30**, **RN-24**, **RN-23 / RN-50**, **CONC-09**; mudança antiga não volta a versão; no máximo 4 abertos |
  | Cliente HTTP | 5 | CSRF novo antes de cada ação, nunca na leitura; POST sem corpo vai como `{}`; erro por campo e 409 com a mensagem; sem resposta → `ErroDeRede`; 401 → sessão perdida, exceto no login |
  | Textos | 2 | Horário absoluto no fuso local; **CA-09** ("não consegue pegar", distinto da recusa) |
  | Volta do login | 7 | **RN-35**; nunca para outro site (`//`, `/\`, `https:`, `javascript:`) |

- **Prova de que os testes pegam falhas:** desliguei cada proteção temporariamente; o código foi restaurado depois de cada prova.
  - **Painel**, cada mutação derrubou o teste certo:
    - sem o "uma vez por identificador";
    - sem o descarte por versão;
    - pop-up também nas repetições;
    - qualquer técnico conclui;
    - token CSRF guardado em vez de novo;
    - volta aceitando `//`.
  - **API:**
    - "pega-tudo" no lugar da lista: os 4 testes de "fora do painel";
    - sem cabecalhos de segurança: os 3 testes de cabeçalhos.
- 0 bancos `centralti_teste_*` remanescentes.
- **Verificação manual, no navegador real:**
  - **Como montei:**
    - banco descartável `centralti_visual`, apagado no fim, para não sujar o de desenvolvimento;
    - dados semeados pela própria API (5 usuários e 9 demandas em todos os estados);
    - Edge sem janela, com perfil temporário e aceitando o certificado de dev só nessa instância;
    - o REA conectado a ele, rodando roteiros de cliques e capturas;
    - **o caminho de produção**: painel servido pela API, com a CSP ativa.
  - **Resultado:**
    - login com recado de erro; volta para `/usuarios` depois do login;
    - a fila do técnico (só "Fila" no menu, "com você", "Assumir");
    - o detalhe com a linha do tempo completa e o HTML da descrição como texto;
    - Nova demanda com os erros por campo do servidor;
    - a administradora vê Concluir, Devolver e Cancelar, e devolve com motivo;
    - **pop-up silencioso e lista atualizada sozinhos**, quando outra pessoa criou uma demanda (WEB-01, WEB-02);
    - os quadros do WebSocket mostram as repetições do agendador chegando, ignoradas pelo painel (RN-41);
    - Usuários; Configuração com erro no campo; tela estreita.
  - **Console:** só os 401 e 400 esperados, **nenhum bloqueio da CSP**.
  - **Pelo proxy do Vite** (`curl`): a negociação e o WebSocket com a origem do Vite chegam à API (401 sem sessão), e a API direto continua recusando outra origem (403).

**Problemas e soluções**
1. **Proxy do Vite e a origem do hub.** A primeira versão trocava a origem no evento `proxyReq`. No Vite 8 (`http-proxy-3`), esse evento só dispara quando o socket é atribuído, e num POST sem corpo os cabeçalhos já saíram: continuava 403. Trocar só o `Origin` (opção `headers`) também não bastou: o hub compara com o **Host** do pedido, que o proxy repassava como `localhost:5173`. **Solução:** `changeOrigin` com `headers: { origin }`, conferido com `curl`.
2. **Volta depois do login.** A primeira versão aceitava `/\exemplo.com`, que alguns navegadores tratam como `//exemplo.com`, isto é, outro site. Achado ao escrever o teste da regra; corrigido.
3. **Capturas no modo conectado do REA.** O tamanho emulado não muda o layout, só recorta a captura (e o Edge sem janela não desce de cerca de 500 px de largura). **Solução:** janela do Edge do tamanho certo (1392 × 1034 dá uma área de 1366 × 860). O modo em que o REA abre o próprio navegador travou e não respondeu em 30 minutos; o processo preso foi encerrado pelo número.
4. **Engano meu na limpeza:** um `taskkill /IM msedge.exe /F` encerrou **todos** os Edge da máquina, não só o da verificação; o usuário foi avisado. Depois disso, o navegador é aberto guardando o número do processo e encerrado só por ele.
5. O Edge reaberto com o mesmo perfil restaurou a sessão (o cookie de sessão "volta" junto com as guias). Não é defeito do painel, mas confunde os roteiros: cada verificação nova usa um perfil novo.
6. **Defeitos visuais achados nas capturas:**
   - o fundo do menu terminava antes do fim da tela (dependia de `100vh`): agora o fundo é da grade;
   - um pop-up aparecia para a demanda que a pessoa acabara de devolver, na própria tela dela: agora não aparece para a demanda aberta.
7. **A suíte ficou mais lenta nesta sessão** (cerca de 60 s, contra 35 s na Etapa 8). Medi com tudo o que a Etapa 9 acrescentou à API desligado: 54 s. A maior parte da diferença é da máquina naquele momento (outros programas usando CPU), não do código da etapa.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- Sem biblioteca de componentes nem de estado: React, CSS próprio com variáveis, React Router (modo declarativo) e `@microsoft/signalr`.
- Token CSRF buscado antes de cada ação: um pedido a mais por clique, mas sempre válido e sem cache para invalidar ao entrar e sair.
- **Cabeçalhos de segurança: incluídos** (era a sugestão pendente da Etapa 7). CSP sem `unsafe-inline`.
- "Concluir" é um clique só, sem confirmação (S19). Devolver e cancelar abrem um diálogo, porque pedem o motivo.
- O painel ignora as repetições: elas são para o app Windows (RN-41).
- Reconexão do painel nesta etapa (RN-51): sem ela, o painel ficaria parado depois de uma queda.

**Observações**
- **Etapa 10 (app Windows):** o clique no pop-up abre `https://<servidor>/demandas/{n}` no navegador. Sem sessão, passa pelo login e volta para a demanda.
- **Etapa 11:** o painel já reconecta e consulta tudo de novo. Ficam o resumo de reconexão do app (RN-45) e os testes REC.
- **Etapa 12:** a consulta de encerradas precisa de rota nova nos dois lados (`App.tsx` e `ConfiguracaoDoPainel.Rotas`).
- O banco de desenvolvimento não mudou nesta etapa (a verificação usou um banco descartável).

**Falta:** Etapa 10 (app WPF).

## Etapa 10 — App Windows (WPF) · concluída (19/10/2026)

**Escopo.** Os documentos não dividem o app entre as Etapas 10 e 11; adotei o corte mais simples:
- **nesta etapa:**
  - login, só de atendentes;
  - conexão em tempo real, com reconexão automática simples;
  - o ícone da bandeja indica a conexão (RN-37), e os botões ficam desativados com "Sem conexão" (RN-36);
  - pop-up próprio, com som, sem roubar o foco;
  - bandeja, instância única e "Iniciar com o Windows";
- **Etapa 11 (reconexão):**
  - o resumo de cada (re)conexão (RN-45);
  - fechar os pop-ups que deixaram de valer ao reconectar (RN-46);
  - consultar o resultado de uma ação interrompida (RN-48 / CA-29);
  - suspensão e retomada do PC (REC-06);
  - os testes REC.

Sem mudança no servidor nem no banco.

**Feito**
- **Projeto `CentralTI.Desktop`** (WPF; a bandeja vem do Windows Forms). Depende só dos contratos e do cliente SignalR; o teste de arquitetura continua valendo.

  | Pasta | O que tem |
  |---|---|
  | `Servidor/` | `ConfiguracaoDoApp` (endereço do servidor em `centralti.json`, só https); `ClienteDaCentral` (HTTP: token anti-CSRF novo antes de cada ação, POST sem corpo como `{}`, recusas em `ErroDaApi` com a mensagem do servidor, falta de resposta em `ErroDeRede`); `ConexaoEmTempoReal` (SignalR por WebSocket); `Transporte` (cookies só na memória, compartilhados pela API e pela conexão; certificado) |
  | `Alertas/` | As regras puras: `CentralDeAlertas`, `Silencio`, `TextosDoAlerta`, `DesfechoDaAcao` e `ChavesDasAcoes`, `PosicoesDosPopups` |
  | `Atendimento/` | `SessaoDeAtendimento`: o núcleo do app, sem interface (login, conexão, regras, silêncio, ações) |
  | `Windows/` | `InstanciaUnica`, `InicioComWindows`, `Preferencias`, `Som`, `Icones`, `Bandeja`, `JanelaSemFoco`, `Navegador`, `RegistroDeErros` |
  | `Telas/` | `JanelaPrincipal` (login e situação), `PopupDeAlerta`, `GerenciadorDePopups` |

- **Login:**
  - contas locais, pelas rotas de autenticação;
  - só **atendentes** usam o app (RN-04, RN-02): a recepção e o administrador que não atende entram e saem na hora, com "Este aplicativo é para quem atende demandas…";
  - o login fica lembrado no registro (`HKCU\Software\CentralTI\Desktop`); a senha nunca é guardada;
  - "Sair da conta" encerra a sessão no servidor.
- **Sessão:**
  - não sobrevive ao fechamento do app: o cookie fica só na memória;
  - enquanto o app está aberto, ele confere a sessão a cada 30 minutos (`GET /sessao`). Isso renova o prazo de 12 h e descobre uma sessão encerrada antes do próximo clique;
  - sessão encerrada (usuário desativado, senha trocada, 12 h sem uso, 401 numa ação): os pop-ups fecham e a janela volta ao login com "Sua sessão terminou. Entre de novo.", sem tirar o foco.
- **Conexão em tempo real:**
  - tenta de novo sem fim, logo e depois em 2, 5, 10 e a cada 15 s;
  - a recusa da conexão não diz o motivo, então a cada falha o app pergunta à API: só um 401 encerra a sessão;
  - estados Conectando, Conectado, Reconectando e Parada, mostrados na janela e no ícone da bandeja (RN-37);
  - sem conexão, os botões dos pop-ups ficam desativados com "Sem conexão", e o núcleo também não envia nada (RN-36).
- **Alertas** (`CentralDeAlertas`, as regras do `AlertaDto`):
  - cada `Id` aparece uma vez (RN-47);
  - um pop-up por demanda: a repetição traz o aberto para a frente e toca de novo (RN-24);
  - **todas as origens**, inclusive a repetição e o fim do "Lembrar";
  - o alerta mais antigo que a última `DemandaAlterada` é descartado (CONC-09);
  - a demanda que sai de "Aguardando" e a resposta dada em outro PC fecham o pop-up (RN-23, RN-50).
- **Pop-up** (RN-31, RN-32):
  - janela própria no canto inferior direito, sempre no topo, **sem roubar o foco** (`WS_EX_NOACTIVATE`), fora do Alt+Tab e da barra de tarefas;
  - "NOVA DEMANDA", número, título, solicitante, setor/local, a situação com o horário de criação ("Ainda aguardando · criada em 19/10 às 14:38") e o início da descrição;
  - os textos da demanda como texto puro (RN-06);
  - os 4 botões; o clique no conteúdo abre `https://<servidor>/demandas/{n}` no navegador padrão (RN-35);
  - vários pop-ups ficam empilhados e, quando a coluna enche, vão para outra coluna à esquerda: todos aparecem (DUP-07).
- **Depois da resposta do servidor** (RN-36):
  - Não pegar, Lembrar e Não consigo pegar aceitos: o pop-up fecha na hora (RN-18 a RN-20);
  - Assumir aceito: "Você assumiu a demanda #N." em verde por 4 s, e fecha;
  - recusa pelo estado ou pela permissão (409, 404, 403): o motivo do servidor por 4 s, e fecha (RN-22, RN-26);
  - outros erros: o pop-up fica, para tentar de novo;
  - sem resposta: o pop-up fica com "A ação pode ter sido registrada: tente de novo…", e o mesmo botão reenvia **com a mesma chave** (RN-14). Nada é reenviado sozinho (RN-48);
  - se a demanda sai da fila enquanto a ação está a caminho, o pop-up espera a resposta para mostrar o resultado.
- **Som** (RN-33): gerado pelo próprio app (dois toques, WAV na memória), tocado a cada apresentação: alerta novo, repetição e fim do "Lembrar". Não depende das notificações do Windows nem do "Não perturbe" (CA-27).
- **Bandeja** (RN-27, RN-28, RN-30, RN-34):
  - ícone próprio, desenhado pelo app: azul conectado, cinza com ponto vermelho sem conexão, cinza sem sessão;
  - menu: Abrir o Central TI · Silenciar por 1 hora (marcado, com o horário em que o som volta; clicar de novo religa) · Iniciar com o Windows · Sair;
  - fechar a janela só a esconde.
- **Instância única** (RN-29): mutex `Global\CentralTI.Desktop.{SID}`. A segunda execução do mesmo usuário avisa a primeira (evento com o mesmo nome), que mostra a janela, e encerra; outro usuário do Windows tem outro nome.
- **Iniciar com o Windows** (RN-30): o valor `CentralTI` em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`:
  - ligado por padrão (S9): gravado na primeira vez que o app abre;
  - depois vale a escolha do menu;
  - a cada abertura, o caminho do executável é atualizado.
- **Erros inesperados** vão para `%LOCALAPPDATA%\CentralTI\Desktop\erros.log`, e o app continua na bandeja.
- **Certificado:** validação normal do Windows. Só o build de depuração aceita também o certificado de desenvolvimento do ASP.NET (`CN=localhost`), e só em `https://localhost`.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **351 aprovados, 0 falhas**, em cerca de 45–90 s (eram 281). Os 70 novos:

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Regras dos alertas (`Desktop.Tests`) | 15 | **RN-47 / CA-30 / DUP-01** (uma vez por `Id`, mesmo depois de fechado); **RN-24 / ALR-03**; as 4 origens aparecem; **DUP-07**; **RN-23** (3 estados); "Aguardando" não fecha; **RN-50**; **CONC-09**; mudança antiga não volta a versão; **CA-08** (depois de fechado, a repetição abre de novo) |
  | Textos e desfechos | 14 | Situação de cada origem com horário absoluto no fuso do PC; textos literais (**CA-05**); desfechos de sucesso, recusa (409, 404, 403, 400, 500), 401 e sem resposta; chaves de idempotência (nova a cada clique, a mesma ao repetir depois da queda) |
  | Silêncio e posições | 4 | **CA-26 / APP-09** (sem som até 59:59, volta à 1:00:00); religar; pilha e colunas de pop-ups |
  | Windows | 7 | **CA-24 / APP-04** (liga na primeira vez, respeita o desligado nas aberturas seguintes, acompanha o executável); último login; **CA-23 / APP-03** (segunda instância recusada e a primeira avisada; outro nome abre; depois de encerrada, abre de novo); nome com o SID; som WAV válido, audível e curto. O registro usa uma chave de teste em HKCU, apagada no fim |
  | Cliente HTTP e configuração | 13 | Token anti-CSRF novo antes de cada ação e nunca na leitura; rotas das respostas; POST sem corpo como `{}`; mensagem e erros por campo do servidor; rede caída e tempo esgotado viram `ErroDeRede`; só um 401 encerra a sessão; configuração (só https, sem caminho, mensagens do que corrigir) |
  | **App contra a API real** (`IntegrationTests/Desktop`) | 17 | O núcleo do app (`SessaoDeAtendimento`, com o mesmo cliente HTTP e a mesma conexão), com cookies e WebSocket, PostgreSQL real. **CA-06 / CA-25**: o alerta com o conteúdo do pop-up e som; assumir pelo pop-up fecha. **CA-13 / CONC-01**: dois apps disputam, um assume e o outro vê "já foi assumida por {nome}". **CONC-08 / CA-15**: repetir com a mesma chave aplica uma vez. **RN-18 a RN-20 / RN-50 / DUP-05**: as 3 respostas fecham o pop-up nos 2 PCs do técnico. **RN-26 / ALR-11**. **RN-04 / RN-02**: recepção e administrador que não atende não usam o app; o administrador que atende usa. Login recusado. **ALR-12**: desativado, o app volta ao login. Ação com sessão encerrada (401). Sair da conta. **REC-05**: conexão derrubada pelo servidor volta sozinha e os alertas continuam. **RN-36**: sem conexão, nada é enviado. **Com o agendador** (grupo do banco exclusivo): a repetição vem no mesmo pop-up com som, o silêncio corta só o som e acaba depois de 1 hora, e depois de "Não pegar" a repetição abre de novo (**RN-24, RN-33, RN-34, CA-08**) |

- **Prova de que os testes pegam falhas:** desliguei cada proteção, sempre com "0 Erro(s)" no build, e restaurei o código depois de cada prova. As 14 foram pegas:

  | Mutação | Testes que falharam |
  |---|---|
  | Sem "uma vez por identificador" | RN-47 |
  | Sem o descarte por versão | CONC-09 e "mudança antiga" |
  | Pop-up novo a cada alerta | RN-24 (unitário) e a repetição com o agendador |
  | Som ignora o silêncio | A repetição com o agendador |
  | Token CSRF guardado em vez de novo | O teste do cliente e 10 dos 16 contra a API |
  | Chave nova também ao repetir depois da queda | O teste das chaves e CONC-08 contra a API |
  | App aceita quem não atende | Os 2 casos (recepção e administrador) |
  | Reconexão sem perguntar à API se a sessão acabou | ALR-12 (o app ficava tentando para sempre) |
  | Não reconecta depois de uma queda | REC-05 e ALR-12 |
  | Ação enviada sem conexão | RN-36 |
  | Recusa 409 mantém o pop-up aberto | O desfecho (unitário), CA-13 e RN-26 contra a API |
  | "Iniciar com o Windows" desligado por padrão | Os 2 testes de início (ver o problema 1) |
  | Abrir o app religa o "Iniciar com o Windows" | CA-24 |
  | Segunda instância permitida | CA-23 |

- 0 bancos `centralti_teste_*` e 0 chaves de teste no registro remanescentes.
- **Verificação manual**, com o app real e a API real (Desenvolvimento, banco `centralti`). O `admin` passou a atender durante a verificação e voltou a não atender no fim. Tudo pela automação de interface do Windows (UI Automation), com capturas de tela; os cliques nos botões foram **cliques reais do mouse**. Capturas em `docs/capturas/app/`.
  - Login com o certificado de desenvolvimento: "Olá, Administrador (dev)", "Conectado". O "Iniciar com o Windows" foi gravado (padrão ligado), e o login foi lembrado.
  - Fechar a janela: o processo continua, sem janela (**CA-22**).
  - Segunda execução: encerrou sozinha (código 0) e a janela da primeira reapareceu (**CA-23**).
  - Ícone na bandeja (na área de ícones ocultos do Windows 11): azul, "Central TI: conectado".
  - **Demanda criada pela API:**
    - o pop-up apareceu no canto, com o conteúdo do RN-32, HTML como texto e a descrição cortada em 140 caracteres;
    - estilos `NOACTIVATE`, `TOOLWINDOW` e `TOPMOST`;
    - **a janela em foco não mudou** (**CA-25 / APP-06**).
  - **Clique real em ASSUMIR:**
    - o foco não mudou;
    - "Você assumiu a demanda #5.", e o pop-up fechou sozinho depois de 4 s;
    - no banco, Em atendimento com o `admin`.
  - **Repetição da #1** (o agendador real): o pop-up "Ainda aguardando · criada em 19/10 às 14:38". **Clique real em NÃO PEGAR**: o pop-up fechou na hora, e o histórico ganhou `NAO_PEGAR`.
  - **API parada:**
    - janela "Sem conexão com o servidor. Tentando reconectar…" com o ponto vermelho;
    - ícone "Central TI: sem conexão (tentando reconectar)";
    - pop-up aberto com os botões desativados e "Sem conexão" (**RN-36**).
  - **API de volta:** o app reconectou sozinho, e os botões voltaram.
  - Cancelar a demanda pela API fechou o pop-up aberto (**RN-23**).
  - **Menu da bandeja** (clique direito real): Abrir o Central TI · Silenciar por 1 hora · Iniciar com o Windows (marcado) · Sair. "Sair" encerrou o app (**APP-02**).
  - Logs da API: 0 erros. App: nenhum `erros.log`.
  - No fim:
    - o valor `CentralTI` do `Run` e `HKCU\Software\CentralTI` foram **apagados**: o build de depuração não fica iniciando com o Windows;
    - o banco de dev ficou com as demandas #5 e #6 canceladas e com o `NAO_PEGAR` na #1.
  - **Não verificado por mim** (fica para o roteiro manual do usuário): o **som** tocando (não tenho como ouvir), o "Não perturbe" do Windows (CA-27), a entrada no Windows de fato (CA-24) e as escalas de tela e os dois monitores (APP-12). A escala de 125% desta máquina funcionou.

**Problemas e soluções**
1. **Uma prova por mutação não pegou nada:** trocar o padrão do "Iniciar com o Windows" para desligado. O padrão estava em dois lugares (`Ligado => ... ?? true` e `Aplicar` com `??= true`), e o segundo encobria o primeiro (a lição da Etapa 8). **Solução:** o padrão fica num lugar só (`Ligado`), e `Aplicar` grava a escolha efetiva. A mutação passou a ser pega.
2. **O teste do registro deixava a chave-mãe vazia** `HKCU\Software\CentralTI.Testes` no perfil do usuário. **Solução:** o teste a apaga quando fica vazia; a chave que tinha sobrado foi removida.
3. **Pipe quebrado interrompeu a suíte:** um `dotnet test ... | grep | sed` com erro no `sed` matou o `dotnet test` no meio e deixou 3 bancos `centralti_teste_*` (criados naquele minuto). **Solução:** bancos apagados e suíte refeita com a saída num arquivo. **Lição:** rodar a suíte com a saída num arquivo e filtrar depois.
4. Na verificação, a confirmação "Você assumiu…" saía na cor do texto comum. **Solução:** verde (sucesso) e em negrito; as recusas e "Sem conexão", em vermelho.
5. Os ícones de apps novos ficam na área de **ícones ocultos** do Windows 11. A verificação a abriu pela automação; o técnico pode fixar o ícone na barra.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- **A sessão não é guardada entre reinícios:** o app pede o login ao abrir e lembra só o login. Guardar o cookie só ajudaria em reinícios dentro de 12 h, e guardar senha está fora de questão.
- **Conferência da sessão a cada 30 min** enquanto o app está aberto. Ela renova o prazo deslizante de 12 h. Sem ela, um técnico 12 h sem clicar (ex.: o PC ligado de um dia para o outro) cairia no login no primeiro ASSUMIR, e perderia a disputa digitando a senha.
- **Endereço do servidor em `centralti.json`**, ao lado do executável: o instalador grava o de produção (Etapa 13).
- **Certificado de desenvolvimento só no build de depuração** (`#if DEBUG`) e só em `localhost`: o Release não tem como aceitá-lo.
- **Reconexão já nesta etapa** (só o laço de tentativas): sem ela, o app ficaria mudo depois da primeira queda, e o ícone de conexão não faria sentido. O resumo e os testes REC ficam na Etapa 11.
- **Desfechos:** Assumir e as recusas mostram a mensagem por 4 s; as outras respostas fecham na hora. O CA-13 ("pop-ups fecham em até 2 s") vale para quem não clicou; quem clicou precisa ler o motivo.
- **O pop-up não tem botão de fechar:** ele sai quando o técnico responde ou quando a demanda sai da fila (os 4 botões do RN-32).
- **Os testes do app contra a API ficam em `IntegrationTests`**, que passou a mirar `net10.0-windows` para referenciar o app. Assim eles reaproveitam o banco, a `FabricaApi` e os ajudantes, e o `Desktop.Tests` continua sem banco.
- **Som e ícones gerados pelo app**, sem arquivos de terceiros (regra 6).
- **"Global\" no nome da instância única:** uma por usuário em todas as sessões do Windows (inclusive área de trabalho remota).

**Observações**
- **Etapa 11:**
  - o resumo (RN-45) entra na (re)conexão: o laço já existe (`ConexaoEmTempoReal`, estado Conectado);
  - fechar os pop-ups vencidos (RN-46);
  - o resultado de uma ação sem resposta (RN-48): hoje o pop-up pede para tentar de novo com a mesma chave;
  - suspensão e retomada (REC-06);
  - os testes REC.
- **Etapa 13:**
  - publicar o app em **Release** (sem o certificado de desenvolvimento);
  - o instalador grava o `centralti.json` com o endereço de produção;
  - decidir se o instalador já cria o valor `Run` (hoje é o app, na primeira vez que abre: CA-24 pede que o app inicie já na primeira entrada no Windows depois da instalação);
  - o certificado da empresa precisa ser confiável nos PCs;
  - ícone do executável (hoje o padrão do .NET; as janelas e a bandeja têm o ícone próprio).
- **Roteiro manual para o usuário:** o som em alerta novo, repetição e fim do "Lembrar"; "Silenciar por 1 hora" sem som e a volta depois de 1 hora; o "Não perturbe" ligado; a entrada no Windows com a opção ligada e desligada; as escalas de 125% e 150% e dois monitores.
- **Banco de dev:** ganhou as demandas #5 e #6 (canceladas) e um `NAO_PEGAR` na #1. O `admin` voltou a não atender.

**Falta:** Etapa 11 (reconexão).

## Ajuste visual — "vidro" (liquid glass) no painel e no app · concluído (20/10/2026)

**Pedido do usuário**, entre as Etapas 10 e 11, a partir de uma imagem de referência: seguir a estética *liquid glass*. Decidido com ele:
- **onde:** painel e app;
- **paleta:** o azul atual do Central TI, com vidro (a referência era pêssego e laranja);
- **quando:** agora, antes da Etapa 11.

Só a estética foi seguida: degradê no fundo, painéis translúcidos com desfoque, cantos bem arredondados, sombras suaves. Não foram copiados logotipo, textos nem layout. Os selos de prioridade da referência não entram (RN-25). Sem mudança de comportamento, de servidor ou de banco.

**Feito**
- **Painel** (só `estilos.css`; nenhuma tela mudou):
  - **fundo:** quatro manchas de luz azul (degradês radiais) sobre um degradê claro, fixas na janela;
  - **vidro:** menu, barra superior, cartões, avisos, modal e o formulário de entrada com fundo branco translúcido (52%), borda clara, sombra azulada e `backdrop-filter: blur(22px) saturate(150%)`;
  - **layout:** o menu lateral escuro virou um painel de vidro claro **flutuando** (margem de 16 px, 22 px de raio, altura da janela), e a barra superior virou uma "pílula" de vidro. O item ativo do menu fica em vidro mais opaco, com o texto azul;
  - cantos: 10 px nos botões e campos, 18 px nos cartões, 20 px no modal, 24 px no formulário de entrada;
  - botão principal e símbolo "TI" com degradê azul e brilho interno;
  - modal com o fundo da página desfocado; o aviso silencioso ganhou a etiqueta âmbar "NOVA DEMANDA" em pílula (a borda lateral curvava mal com o canto arredondado);
  - **acessibilidade:** sem suporte a desfoque, as superfícies ficam quase opacas; com "reduzir transparência" ligado no sistema (`prefers-reduced-transparency`), ficam opacas e sem desfoque;
  - a CSP continua igual: nada embutido, tudo no `estilos.css`.
- **App:**
  - `App.xaml`: os mesmos tons (degradê de fundo, vidro 52%/74%, borda clara), botões e campos com 10 px de raio, botão principal em degradê; o pincel "Menu" (escuro) saiu;
  - **janela principal:** degradê com duas manchas de luz azul desfocadas atrás de dois cartões de vidro (marca e conteúdo); o estado da conexão numa pílula;
  - **pop-up:** fundo **sólido** no tom do vidro, para ficar legível sobre qualquer janela (decidido com o usuário). Etiqueta âmbar "NOVA DEMANDA", número à direita, cantos arredondados pelo Windows 11 (`DwmSetWindowAttribute`, preferência de cantos; nas versões sem isso, o pedido é ignorado). Continua sem roubar o foco.

**Verificação**
- Build: **0 avisos, 0 erros**. Painel: **34 testes (Vitest)**. `dotnet test --solution`: **351 aprovados, 0 falhas**; 0 bancos `centralti_teste_*`.
- **No navegador real**, com o procedimento de sempre (banco descartável `centralti_visual`, dados semeados pela API, Edge sem janela com perfil temporário, encerrado pelo número do processo; banco apagado no fim). **O REA não conectou nesta sessão**, então o Edge foi comandado por um script Node pelo protocolo de depuração (CDP), com um contexto de cookies por usuário. As 9 capturas foram refeitas em `docs/capturas/painel/`:
  - entrar; fila da recepção; detalhe com a linha do tempo; nova demanda com erros; devolver à fila; fila do técnico com o aviso silencioso de uma demanda criada por outra pessoa; usuários; configuração; tela estreita (600 px).
- **App real** contra o mesmo banco, pela UI Automation: login, janela conectada e o pop-up de uma demanda nova, empilhado com o de uma repetição. Capturas em `docs/capturas/app/`.
- Logs: 0 erros na API; nenhum `erros.log` no app.

**Problemas e soluções**
1. **Fundo claro demais na primeira versão:** o vidro quase não aparecia, porque não havia cor atrás dele. **Solução:** manchas de luz mais intensas (até 58% de opacidade) e um quarto degradê.
2. **Pílulas deformadas no WPF:** `CornerRadius="999"` não funciona como no CSS (a forma se deforma). **Solução:** raio do tamanho da etiqueta (10 e 14).
3. **Roteiro de UI Automation:** no PowerShell, o parâmetro `$Login` e a variável `$login` são a mesma (não diferencia maiúsculas). O login saía com o valor errado. **Solução:** nomes diferentes (`$campoLogin`, `$segredo`).
4. **Um app já aberto:** havia um app aberto desde 00:15, provavelmente do teste do usuário. A "segunda instância" da verificação só reabriu a janela dele (instância única, como deve ser), e a verificação o encerrou para recompilar. O valor "Iniciar com o Windows" que ele criou foi mantido; só o "último login" da verificação (`tiago`, do banco descartável) foi apagado.

**Decisões técnicas** (reversíveis)
- O vidro é desenhado sobre o **próprio degradê** (painel e app), e não sobre a área de trabalho do Windows: o efeito real do Windows (Mica/Acrylic) exige janela transparente no WPF, é frágil e não teria equivalente no painel.
- Pop-up sólido (pedido do usuário) e o menu do painel claro.

**Falta:** Etapa 11 (reconexão).

## Etapa 11 — Reconexão · concluída (26/10/2026)

**Escopo.** O corte definido na Etapa 10:
- **no app:**
  - o resumo de cada (re)conexão (RN-45);
  - fechar os pop-ups que deixaram de valer (RN-46);
  - o resultado de uma ação que ficou sem resposta (RN-48 / CA-29);
  - suspensão e retomada do PC (REC-06);
  - os testes REC;
- **no painel:** nada novo. Ele já reconecta e consulta tudo de novo desde a Etapa 9 (RN-51); aqui só foi verificado (REC-08).

**Uma rota de leitura nova no servidor**, o mínimo para o RN-48. "Não pegar", "Lembrar" e "Não consigo pegar" não mudam o estado da demanda, então só a chave de idempotência diz se foram registrados. Sem mudança no banco.

**Feito**
- **Servidor:** `GET /api/demandas/{n}/acoes/{chave}` (`RotasDeDemandas.Acao`, `ServicoDeDemandas.ConsultarAcaoAsync`, pelo histórico):
  - 200 com `AcaoRegistradaDto` (`tipo`, `ocorridoEm`) se a ação **do próprio usuário** com essa chave está registrada nessa demanda;
  - 404 "Nenhuma ação sua foi registrada nesta demanda com esta chave." se a chave não foi usada, é de outro usuário ou é de outra demanda. Não revela a ação dos outros;
  - todos os perfis com sessão (só leitura). Entrou na matriz SEG-01 e na lista das rotas de demandas (FIL-07).
- **Resumo** (RN-45, CA-28):
  - a cada conexão aberta (a primeira depois do login e cada reconexão), o núcleo consulta a fila e mostra **um** resumo;
  - texto: "N aguardando atendimento · M com você" ("com você" = em atendimento com o técnico), com "Situação às HH:mm";
  - título "Conectado" na abertura e "Conexão restabelecida" na volta;
  - janela própria (`Telas/JanelaDeResumo`):
    - no canto superior direito, longe da pilha de pop-ups;
    - sem som e sem tirar o foco;
    - fica até o OK (ou "Abrir o painel");
    - o resumo seguinte substitui o anterior, e a janela principal mostra o último;
  - sem resposta à consulta, a próxima conexão tenta de novo; um 401 encerra a sessão;
  - nada do que aconteceu na queda vira pop-up (o servidor só avisa quem está conectado), e as repetições seguintes chegam normalmente.
- **Pop-ups vencidos** (RN-46):
  - na mesma consulta, fecham os pop-ups das demandas que não estão mais aguardando;
  - só os que já estavam abertos quando a consulta começou (`CentralDeAlertas.MarcarConsulta` / `FecharForaDaFila`). Um alerta que chega durante a consulta é mais novo que a fila lida (ex.: demanda criada ou devolvida nesse meio-tempo) e fica.
- **Ação sem resposta** (RN-48, CA-29): `SessaoDeAtendimento.ExecutarAsync(numero, acao, aoFicarSemResposta)`.
  - A chave é gerada no núcleo, nova a cada clique (`ChavesDasAcoes` saiu: o app não repete mais a ação).
  - Sem resposta, o pop-up mostra "Sem resposta do servidor. Conferindo o resultado, sem enviar de novo…", com os botões desativados.
  - O núcleo espera a conexão voltar e pergunta pela chave:
    - **registrada:** o desfecho normal ("Você assumiu a demanda #N.", ou o pop-up fecha);
    - **não registrada, e a demanda ainda aguardando:** "A ação não chegou a ser registrada. Tente de novo.", com o pop-up aberto e os botões de volta;
    - **não registrada, e outro assumiu:** "Esta demanda já foi assumida por {nome}.";
    - **não registrada, e a demanda saiu da fila de outro jeito:** "Esta demanda não está mais disponível.".
  - Enquanto o servidor não responde, tenta de novo a cada 3 s; se a sessão acabar, "Sua sessão terminou. Entre de novo.".
  - **Nada é reenviado.**
- **Suspensão** (REC-06): ao voltar da suspensão (`SystemEvents.PowerModeChanged`, `Resume`), a conexão é refeita na hora (`ConexaoEmTempoReal.ForcarReconexao`). A antiga pode estar morta sem o app saber, e o resumo vem com a nova.
- **Apoio aos testes:**
  - `RedeDeTeste`, a rede de um "PC" de teste: cair e voltar; perder o próximo pedido (não chega ao servidor) ou a resposta dele (o servidor aplica, a resposta não volta, e a rede pode cair junto); registrar todos os pedidos;
  - `AppDeTeste` ganhou `Resumos`, `Rede`, `CairRede` e `VoltarRedeAsync`.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution CentralTI.slnx`: **376 aprovados, 0 falhas** (eram 351). Painel: **34 (Vitest)**, sem mudança.
- 0 bancos `centralti_teste_*` remanescentes (os 2 que sobraram da prova interrompida na sessão anterior foram apagados; ver o problema 1).

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | Servidor (`Demandas/ConsultaDeAcaoTests`) | 6 | A ação registrada aparece para quem a fez (as 4 ações, com o código do tipo). Sem ação com a chave: 404, inclusive para a chave de outro usuário e a de outra demanda. Sem sessão: 401. SEG-01 e FIL-07 atualizados |
  | Regras do app (`Desktop.Tests`) | +6 (60 no total) | **RN-46**: só fecham as que saíram da fila, e o alerta que chegou depois da consulta fica. **RN-45 / CA-28**: a contagem, o "com você" e o título do resumo. **RN-48**: o desfecho da ação não registrada (aguardando, assumida, encerrada). A parada da conexão no meio de uma tentativa (problema 2). Saíram os testes das chaves repetidas |
  | App contra a API real (`Desktop/ReconexaoTests` e REC-09) | +13 (30 no total) | Resumo na abertura. **REC-01 / CA-28** (3 criadas, 1 assumida) e **REC-02**: um resumo só, nenhum pop-up da queda, e os alertas seguintes chegam. **REC-03**. **DUP-02**. **REC-06**. **REC-04 / CA-29 / CONC-08**: o servidor aplicou, a resposta se perdeu e a rede caiu; ao voltar, "Você assumiu", com 1 pedido e 1 aceite. As 3 respostas conferidas pela chave. Ação que não chegou ao servidor: pode tentar de novo. Perdida enquanto outro assumia: "já foi assumida por {nome}". **REC-07**. **REC-09** (em `AppWindowsRepeticaoTests`): o "Lembrar" vence com o app desconectado; só o resumo, e as repetições seguem. Saiu o teste "repetir com a mesma chave" do app (14 novos, 1 a menos) |

- **Prova de que os testes pegam falhas:** desliguei cada proteção, sempre com "0 Erro(s)" no build, e restaurei o código depois de cada prova. As 11 foram pegas:

  | Mutação | Testes que falharam |
  |---|---|
  | Fecha também o pop-up do alerta que chegou depois da consulta | RN-46 (unitário: o alerta mais novo) |
  | A reconexão não fecha os pop-ups vencidos | REC-03 |
  | Sem resumo na reconexão | 6: REC-01, REC-02, REC-03, DUP-02, REC-06 e REC-04 |
  | A abertura marcada como reconexão | O resumo da abertura |
  | "Com você" conta as demandas dos outros | O resumo (unitário), REC-01, REC-02 e a abertura |
  | Sem resposta: reenvia com a mesma chave em vez de consultar | REC-04, a ação que não chegou e as 3 respostas |
  | Sem resposta: presume sucesso sem consultar | REC-04, a ação que não chegou e "outro assumiu" |
  | Não registrada e ainda aguardando: fecha em vez de deixar tentar | O desfecho (unitário) e a ação que não chegou |
  | A suspensão não refaz a conexão | REC-06 |
  | Servidor revela a ação de outro usuário | O 404 da chave dos outros |
  | Servidor aceita a chave de outra demanda | O mesmo teste |

- **Verificação manual**, com o app real e a API real (Desenvolvimento), num **banco descartável** `centralti_rec` (conexão dos user-secrets trocando só o banco; apagado no fim). Dados semeados pela API: técnicos Tiago e Bruna, recepção Renata, repetição a cada 2 min. Automação de interface (UI Automation), cliques reais do mouse e capturas. A "queda" do app foi simulada **suspendendo o processo do app**: o servidor derruba a conexão depois de 30 s sem sinal, como numa rede caída. O "servidor sem resposta", **suspendendo o processo da API**.
  - **Abertura** (RN-45): "CONECTADO · 2 aguardando atendimento · 1 com você", no canto superior direito; a janela principal mostra a mesma situação.
  - **Queda** (REC-01 / CA-28, REC-03). Com os pop-ups da #4 e da #5 abertos, app suspenso por 61 s. Nesse tempo, a Bruna assumiu a #4, e a recepção criou a #6, a #7 e a #8. Ao voltar:
    - **um** resumo "CONEXÃO RESTABELECIDA · 6 aguardando atendimento · 1 com você";
    - o pop-up da #4 fechou, e o da #5 ficou;
    - nenhum pop-up da #6, da #7 e da #8;
    - a repetição da #2 e da #3, que venceu durante a suspensão, também não apareceu;
    - as repetições seguintes chegaram normalmente: 6 pop-ups "Ainda aguardando".
  - **Ação sem resposta** (REC-04 / CA-29). API suspensa e clique real em ASSUMIR na #5:
    - "Enviando…" com os botões desativados;
    - depois de 15 s, "Sem resposta do servidor. Conferindo o resultado, sem enviar de novo…";
    - com a API de volta, em 2 s: "A ação não chegou a ser registrada. Tente de novo.", com o ASSUMIR habilitado. O pedido nem tinha saído: o token anti-CSRF vem antes;
    - novo clique real: "Você assumiu a demanda #5.", e o pop-up fechou sozinho;
    - no banco, a #5 com o Tiago e **um único ACEITE**.
  - **Foco** (CA-25): com uma janela de outro processo em foco, o clique real no pop-up **não mudou o foco** (ver o problema 3).
  - **Servidor reiniciado** (REC-05, RN-36, DUP-06):
    - API parada: "Sem conexão com o servidor. Tentando reconectar…", e os 5 pop-ups abertos com os botões desativados e "Sem conexão";
    - API de volta: **um** resumo "CONEXÃO RESTABELECIDA · 5 aguardando atendimento · 2 com você", e os botões voltaram;
    - depois do reinício, cada demanda recebeu exatamente uma repetição por intervalo: a vencida durante a parada, logo ao religar, e a seguinte no horário.
  - **Painel** (REC-08), no Edge sem janela (perfil temporário, encerrado pelo número do processo), como a recepção, enquanto a API parava e voltava: "Conectado" → "Reconectando…" com a faixa "Sem conexão em tempo real. Tentando reconectar; as listas podem estar desatualizadas." → "Conectado", **sem recarregar a página**.
  - Logs da API: 0 erros. App: nenhum `erros.log`.
  - Capturas novas: `docs/capturas/app/04` a `07` (resumo da abertura, resumo da reconexão, janela com o resumo, pop-up sem conexão) e `docs/capturas/painel/10-reconectando.png`.
  - **Não verificado por mim** (fica para o roteiro manual do usuário):
    - a suspensão real do PC (REC-06): não dá para suspender esta máquina daqui; o teste de integração cobre o caminho;
    - o REC-04 completo, com o servidor aplicando e a resposta se perdendo: não há como provocá-lo à mão com precisão; o teste de integração cobre.

**Problemas e soluções**
1. **A prova por mutação da sessão anterior foi interrompida.** As mutações a partir da quarta não compilaram, e o script não mostrava o erro. A causa provável é o app de dev aberto, que trava o build. Dois bancos `centralti_teste_*` ficaram para trás. **Solução:** app fechado, bancos apagados e prova refeita do zero; agora o script imprime o fim do build quando ele falha.
2. **Uma falha que não se repetia revelou um defeito do app.** `Sem_rede_nada_e_enviado` falhou uma vez numa mutação que não mexia nele. Repeti a classe 12 vezes sem mutação (156 execuções) e 3 vezes com aquela mutação: nenhuma falha dele.
   - **Causa:** é o único teste que termina com a rede caída, então o app é encerrado enquanto o laço de reconexão tenta conectar a cada 200 ms. Se a parada chega durante uma tentativa, a tentativa pode falhar com o erro de rede em vez do cancelamento. O laço só aceitava `OperationCanceledException`: terminava com erro, e `PararAsync` o relançava. No app, "Sair da conta" ou "Sair" sem rede, no instante de uma tentativa, lançaria esse erro.
   - **O primeiro teste não provava nada:** sair da conta no instante em que a rede recusa a negociação passou sem a correção. Nesse ponto, o `HttpClient` vê o cancelamento e converte a recusa em `OperationCanceledException`; quem não converte é o SignalR.
   - **Solução:** um teste de unidade (`ConexaoEmTempoRealTests`) com uma fábrica de WebSocket falsa, sem negociação, que pede a parada e logo em seguida recusa a tentativa. Ele falhou antes da correção e passou 20 vezes depois. A correção: depois de pedida a parada, o laço aceita qualquer erro e termina.
3. **Na verificação, o primeiro clique real passou o foco para o pop-up.** A janela em foco era a principal do próprio app (eu a tinha trazido à frente para a captura), e o Windows passa o foco entre janelas do mesmo app. **Solução da verificação:** uma janela de outro processo posta em foco por um clique real; com ela, o clique no pop-up não mudou o foco.
4. **Um clique da verificação caiu no navegador do usuário:** a janela de teste abriu atrás do Chrome. Não teve efeito: nenhum evento novo em nenhum banco. **Solução:** janela de teste sempre no topo, e antes de clicar o roteiro confere qual janela está sob o cursor (`WindowFromPoint`).
5. **O usuário estava no computador durante a verificação.** Às 13:43, ele clicou em ASSUMIR nos 5 pop-ups do app da verificação: 5 ACEITE do Tiago no banco descartável. A miniatura da barra de tarefas também cobriu uma captura. As evidências acima são de antes disso, e a captura coberta não foi usada.
6. Comentários ainda falavam em "repetir com a mesma chave" (`ClienteDaCentral`, `Transporte`): corrigidos.

**Decisões técnicas desta etapa** (a alternativa mais simples compatível com o MVP; todas reversíveis)
- **Rota de leitura nova** para o RN-48, com 404 também para a chave de outro usuário ou de outra demanda: não revela nada.
- **Resumo também na abertura do app** (o RN-45 diz "abrir o app"), com o título "Conectado".
- **"Aguardando" conta a fila inteira**, inclusive as demandas em que o técnico marcou "Não pegar" ou "Lembrar" (elas continuam aguardando atendimento); **"com você"** = em atendimento com ele.
- **Resumo numa janela própria**, até o OK: sem som (não é alerta) e sem tirar o foco; um só, que o seguinte substitui.
- **Ação sem resposta:** a conferência espera a conexão sem limite de tempo, com os botões desativados. Um botão para tentar de novo durante a conferência seria reenvio às cegas.
- **Suspensão:** a retomada força a reconexão. A reconexão normal também acabaria acontecendo, mas só depois do tempo limite do SignalR (30 s).

**Observações**
- **Limitação conhecida** (não corrigida): se o servidor levar mais que o tempo limite do app (15 s) para gravar uma ação, e a conferência chegar antes da gravação, o app diz "não chegou a ser registrada". Quando a gravação termina, o pop-up fecha pela mudança da demanda (RN-23) ou pela resposta registrada (RN-50). O estado fica certo (um aceite só); só a mensagem fica imprecisa.
- **Roteiro manual para o usuário:** suspender o PC por alguns minutos com o app aberto e conferir o resumo ao voltar (REC-06).
- **Banco de dev:** não foi usado nesta etapa. Ele tem agora usuários e demandas criados pelo usuário: o técnico `ERIK`, a `recepcao` e as demandas #7 a #9.
- **App do usuário:** um app de dev aberto pelo "Iniciar com o Windows" (o valor `Run` é do usuário, mantido desde o ajuste visual) foi fechado para compilar. O registro dele (`UltimoLogin`, "Iniciar com o Windows") foi preservado.

**Falta:** Etapa 12 (consulta de encerradas).

## Etapa 12 — Consulta de encerradas · concluída (26/10/2026)

**Escopo.** RN-43 / CA-33 / WEB-05: a consulta de encerradas no painel.
- Filtros por período, status, responsável e solicitante; busca por texto; total encontrado.
- Sem BI nem relatórios (C4).
- Sem mudança no banco.

**Feito**
- **Servidor:** `GET /api/demandas/encerradas` (`RotasDeDemandas.Encerradas`, `ServicoDeDemandas.ConsultarEncerradasAsync`, `IConsultasDeDemandas.EncerradasAsync`).
  - Parâmetros, todos opcionais:
    - `de` e `ate`: horários ISO 8601 com fuso. O período é o do **encerramento**: inclui o início e exclui o fim;
    - `status`: `Concluida` ou `Cancelada`, pelo nome exato;
    - `responsavel`: id;
    - `solicitante` e `busca`: trechos, sem diferenciar maiúsculas e sem os espaços das pontas. A busca olha título, descrição, solicitante e setor/local. `%` e `_` contam como texto, não como curingas do LIKE;
    - `pagina`: a partir de 1.
  - A resposta (`PaginaDeEncerradasDto`) traz o total encontrado e uma página de 50, das mais recentes para as mais antigas.
  - Recusas por campo (400): fim do período igual ou anterior ao início; status que não é de encerrada; página menor que 1; texto com mais de 120 caracteres.
  - A página é cortada no banco, e só depois os nomes são juntados. Como as junções não garantem a ordem, ela é refeita pela posição de cada número.
- **Servidor:** `GET /api/demandas/encerradas/responsaveis`: quem já foi responsável por alguma demanda encerrada, por nome (o filtro da tela).
- **Quem consulta:** as duas rotas valem para **todos os perfis** (só leitura). Entraram na matriz SEG-01 e na lista de rotas do FIL-07.
- **Painel:** tela **Encerradas** (`/encerradas`), no menu de todos os perfis, com a rota em `App.tsx` e em `ConfiguracaoDoPainel.Rotas`.
  - Filtros: "Encerradas de … até", status, responsável, solicitante e busca, com os botões Filtrar e Limpar.
    - Datas em dias inteiros no fuso do navegador: "até" vira o início do dia seguinte;
    - o período ao contrário é avisado no campo, sem consultar.
  - Resultado:
    - o total ("1.234 demandas encontradas");
    - a tabela: demanda com link, solicitante · setor/local, status, responsável e encerrada em;
    - a paginação ("Página 2 de 3");
    - em tela estreita, a tabela rola dentro do cartão.
  - **Os filtros ficam no endereço**: abrir uma demanda e voltar mantém a consulta.
  - A lista se atualiza sozinha quando uma demanda muda.
  - As regras puras ficam em `regras/encerradas.ts`, com testes: ler e montar o endereço, montar o pedido, descartar datas inválidas, totais.

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution`: **406 aprovados, 0 falhas** (eram 376). Painel: **42 (Vitest)** (eram 34). 0 bancos de teste remanescentes.

  | Grupo | Testes | O que cobrem |
  |---|---|---|
  | `Demandas/EncerradasTests` (banco próprio do grupo, semeado uma vez, só leitura) | 29 | Sem filtro: só as encerradas, das mais recentes para as mais antigas, com o total. Páginas 1, 2 e além do fim. **Período no fuso de quem consulta** (a encerrada às 02:30 UTC do dia 21 ainda é dia 20 em Brasília); início entra e fim não. Cada filtro e os filtros somados (**CA-33**): status, responsável, solicitante sem diferenciar maiúsculas e sem os espaços, busca no título, na descrição, no setor/local e no solicitante, `%` e `_` como texto. Responsável, quem encerrou e quando. Todos os perfis consultam; sem sessão, 401. Os 5 filtros inválidos e o texto longo demais: 400 no campo. Responsáveis do filtro: só os das encerradas, por nome |
  | SEG-01, FIL-07, rotas abertas e rotas do painel | 1 novo | As 2 rotas para todos os perfis; `/encerradas` entrega a página do painel |
  | Painel (`regras/encerradas.test.ts`) | 8 | Sem filtros; o "até" vai até o fim do dia; fim do mês; só o que foi preenchido; o endereço guarda e devolve os filtros; o que não vale vira "sem filtro"; período invertido; total e páginas |

- **Prova de que os testes pegam falhas:** desliguei cada proteção, sempre com "0 Erro(s)" no build, e restaurei o código depois de cada prova. As 15 foram pegas:

  | Mutação | Testes que falharam |
  |---|---|
  | Demandas em aberto entram na consulta | 11 (sem filtro, páginas, filtros, responsáveis, perfis…) |
  | O fim do período entra | Início entra e fim não |
  | O início do período não entra | O mesmo |
  | `%` e `_` da busca viram curingas | Os dois casos de curinga |
  | Das mais antigas para as mais recentes | 6 (sem filtro, páginas, período, filtros) |
  | A página não avança | A segunda página |
  | A ordem da página não é refeita | 6 |
  | O total conta só a página | Sem filtro e páginas |
  | Responsáveis de demandas em aberto entram no filtro | Os responsáveis do filtro |
  | A busca não olha o setor/local | O caso do setor/local |
  | O solicitante diferencia maiúsculas | Os 2 casos do solicitante |
  | Período com fim igual ao início aceito | O filtro inválido |
  | Status em aberto aceito no filtro | O filtro inválido |
  | Painel: "até" sem o dia inteiro | 2 (dia inteiro e fim do mês) |
  | Painel: data impossível aceita | "O que não vale vira sem filtro" |

- **No navegador real**, pelo **Playwright** (1.61) com o Edge instalado (`channel: 'msedge'`, sem janela, um contexto por usuário, perfil temporário que se apaga ao fechar). Banco descartável `centralti_e12`, semeado pela API (8 demandas: 4 concluídas, 2 canceladas, 1 aguardando, 1 em atendimento), com 55 canceladas antigas acrescentadas direto no banco; apagado no fim.
  - Recepção, sem filtro: "61 demandas encontradas" e 50 linhas.
  - Só concluídas, do Tiago: 3. Abrir uma e voltar manteve o status e o responsável no formulário.
  - Busca "juliana": 2.
  - Período invertido: "O fim do período deve ser depois do início.", sem consultar.
  - Página 2: 11 linhas, "Página 2 de 2".
  - 1º/09 a 1º/09: 11 (as encerradas daquele dia no fuso de Brasília).
  - O técnico consulta as canceladas: 57.
  - Tela estreita (600 px): a página não rola de lado, e a tabela rola dentro do cartão.
  - Logs da API: 0 erros. Console do navegador: só o aviso do tempo real cortado quando o roteiro navegou logo depois do login (efeito do roteiro, não da tela).
  - Capturas: `docs/capturas/painel/11-encerradas.png`, `12-encerradas-filtradas.png` e `13-encerradas-tela-estreita.png`.

**Problemas e soluções**
1. **Na tela estreita, a tabela espremia as colunas** (o título quebrava palavra por palavra). **Solução:** largura mínima de 760 px; ela rola dentro do cartão.
2. Um caso do teste (status cancelada) esperava só a B, mas o lote de setembro também é de canceladas. Era erro do teste; o caso passou a filtrar outubro.

**Decisões técnicas desta etapa** (reversíveis)
- **Todos os perfis consultam** (a §2 deixa todos verem o histórico; é só leitura).
- **Páginas de 50**, com o total; ordem pelo encerramento, da mais recente para a mais antiga.
- **O período vai com o fuso de quem consulta:** o painel manda os instantes de início e fim; o servidor não precisa de fuso.
- **O filtro de responsável** lista só quem já foi responsável por alguma encerrada (rota própria, pequena).
- **A busca diferencia acentos** ("antonio" não acha "Antônio"). Tirar essa diferença exigiria a extensão `unaccent` no banco.

**Falta:** os ajustes pedidos pelo usuário em 26/10/2026 (seção seguinte).

## Ajustes pedidos pelo usuário depois da Etapa 12 · concluídos (26/10/2026)

**Pedido** (oito itens, autorizados explicitamente; registrados em `decisoes-pendentes.md` §00.1, que prevalece). Antes de codar, quatro perguntas, respondidas pelo usuário:
- **arrastar e soltar:** quadro de cartões no painel, e a lixeira **cancela** (o histórico fica; não há exclusão);
- **ocupado:** volta a receber alertas **na próxima repetição** depois de concluir;
- **valor:** em reais, e os dois campos **opcionais**;
- **senha:** salvar no app e manter conectado na web.

**Feito**
1. **Empresa no lugar de "setor/local"** (item 7): o campo continua obrigatório e em texto livre.
   - Renomeado de ponta a ponta: coluna `empresa` (migração `EmpresaNoLugarDoSetorLocal`, com `RenameColumn`: nada se perde), entidade, contratos (`empresa` no JSON), validação ("Informe a empresa."), painel, pop-up do app ("Empresa: …") e testes.
   - As migrações antigas ficaram como estavam.
2. **"Não consigo pegar" saiu** (item 2):
   - saíram a rota, o valor da Aplicação, o botão do pop-up (que fica com ASSUMIR em cima e NÃO PEGAR e LEMBRAR EM 1H embaixo) e o botão do painel;
   - o tipo de evento `NAO_CONSIGO_PEGAR` continua, para a linha do tempo dos eventos antigos (o histórico só cresce).
3. **Valor e como foi resolvido ao concluir** (item 6):
   - colunas `valor numeric(12,2)` e `solucao` (migração `ValorESolucaoNaConclusao`), com três restrições:
     - `ck_demandas_valor`: de 0 a 9.999.999,99;
     - `ck_demandas_solucao`: não em branco, até 2.000;
     - `ck_demandas_conclusao`: só a concluída tem valor ou solução;
   - `PedidoDeConclusao` ganhou `valor` e `solucao`, os dois opcionais. Validação: não negativo, até o máximo, até 2 casas; solução aparada, e só espaços vira "sem solução";
   - os dois ficam na demanda **e no evento CONCLUSAO** (a linha do tempo mostra o que foi informado);
   - no painel:
     - o diálogo de concluir pede "Valor do chamado (R$)" (aceita "1.234,56", "150", "R$ 80,00") e "Como foi resolvido";
     - o detalhe e a linha do tempo mostram os dois;
     - a consulta de encerradas ganhou a coluna Valor, a **soma do filtro** (de todas as encontradas, não só da página) e a busca também na solução;
   - os diálogos de concluir, devolver e cancelar saíram do detalhe para `comum/AcoesDaDemanda.tsx`, usado pelo detalhe e pelo quadro.
4. **Ocupado não recebe alertas; ao assumir, os outros pop-ups fecham** (item 5):
   - **servidor:**
     - o `DestinatariosAsync` deixa de fora quem tem demanda em atendimento. Isso vale para a criação, a devolução, a repetição e o fim do "Lembrar";
     - depois de um aceite, a mensagem nova `AtendenteOcupado` vai para os PCs de quem assumiu (no app, no painel ou em outro PC);
   - **app:**
     - com essa mensagem, todos os pop-ups fecham;
     - na reconexão, se há demanda "com você", também (ex.: assumiu no navegador enquanto o app estava sem rede);
   - **painel:** os pop-ups silenciosos somem.
   - Volta a receber na próxima repetição. Se todos estiverem ocupados, ninguém é alertado, e a demanda espera na fila do painel.
5. **Fileira no canto e "Não pegar todos"** (item 5):
   - os pop-ups ficam **numa fileira só** no canto inferior direito, o mais antigo embaixo. Os que não cabem **esperam a vez**, na ordem de chegada, e aparecem à medida que os de baixo saem (antes, abria uma coluna nova à esquerda);
   - acima da fileira, com 2 ou mais alertas, a **barra** "N alertas abertos · M esperando espaço" e **NÃO PEGAR TODOS**;
   - o "Não pegar todos" responde a cada alerta aberto, inclusive os que esperam, um de cada vez e cada um com a sua chave (`SessaoDeAtendimento.NaoPegarTodosAsync`); cada pop-up mostra o seu desfecho. Sem conexão, nada é enviado.
6. **Lembrar a senha e manter conectado** (item 8):
   - **app:**
     - caixa "Lembrar a senha neste computador";
     - a senha fica no registro **cifrada pela DPAPI do Windows** para a conta do Windows (`Windows/SenhaLembrada`, chamada direta à `CryptProtectData`, sem pacote novo);
     - o app entra sozinho ao abrir e quando a sessão acaba; sem resposta do servidor (ex.: o PC acabou de ligar), tenta de novo a cada 15 s;
     - a senha que deixou de valer (trocada, usuário desativado) é esquecida, e "Sair da conta" também a esquece;
   - **painel:**
     - caixa "Manter conectado neste computador": cookie persistente por **30 dias sem uso** (deslizantes), conferido no banco a cada requisição como antes;
     - sem a caixa, nada muda (cookie de sessão do navegador, 12 h);
     - os campos ganharam `name`, para o gerenciador de senhas do navegador reconhecer o login.
7. **Quadro com arrastar e soltar** (item 1): a fila do painel virou um quadro com as colunas Aguardando · Em atendimento · Concluídas hoje.
   - Arrastar um cartão:
     - para Em atendimento: **assume**;
     - de volta para Aguardando: **devolve** (diálogo do motivo);
     - para Concluídas: **conclui** (diálogo do valor e da solução);
     - para a **lixeira**, que aparece só durante o arraste e só para quem pode cancelar: **cancela** (diálogo do motivo).
   - Onde dá para soltar fica destacado; o resto apaga. Só se arrasta o que o perfil pode mover (o técnico, só as suas para concluir).
   - O botão Assumir continua nos cartões (teclado e tela de toque).
   - A regra pura está em `regras/quadro.ts`, sobre as mesmas permissões dos botões; o servidor confere tudo de novo.
8. **Revisão com o Playwright** (itens 3 e 4): ver "Verificação".

**Verificação**
- Build: **0 avisos, 0 erros**.
- `dotnet test --solution`: **439 aprovados, 0 falhas** (eram 406 no fim da Etapa 12; saíram 5 casos de "Não consigo pegar"). Painel: **64 (Vitest)** (eram 42).
- 0 bancos `centralti_teste_*` e 0 chaves de teste no registro remanescentes.

  | Grupo | O que cobrem |
  |---|---|
  | `Demandas/ValorESolucaoTests` | Concluir com valor e solução grava na demanda e no evento (e a linha do tempo os devolve); os dois opcionais, só espaços vira "sem solução", zero é valor; negativo, acima do máximo, 3 casas e solução longa demais respondem 400 no campo, e nada muda; a mesma chave com outro valor devolve a primeira conclusão |
  | `RestricoesDoBancoTests` | `ck_demandas_conclusao` (valor ou solução fora da concluída), `ck_demandas_valor` (negativo, alto demais) e `ck_demandas_solucao` (em branco) |
  | `Demandas/EncerradasTests` | A soma do valor é de todas as encontradas (inclusive na página 2, onde não aparece nenhuma com valor); a busca acha a solução |
  | `Alertas/AlertasTests` | Ocupado não recebe o alerta da criação (era o ALR-08, invertido) nem o da devolução de outra demanda; quem assume é avisado em todos os PCs, e só ele |
  | `Alertas/RepeticaoTests` | Ocupado não recebe a repetição e volta a receber na seguinte depois de concluir (com o agendador real) |
  | `Desktop/OcupadoENaoPegarTodosTests` | Assumir pelo pop-up fecha os outros; assumir pelo painel fecha os do app, e a demanda nova não alerta; "Não pegar todos" responde a cada aberto e só a eles; sem conexão, nada é enviado |
  | `Desktop/ReconexaoTests` | Reconexão com demanda em atendimento (assumida no navegador durante a queda) fecha os pop-ups |
  | `Autenticacao/LoginTests` | "Manter conectado" grava o cookie por 30 dias; sem ele, o cookie não tem `Expires`; o mantido abre a sessão |
  | `Desktop.Tests` | Senha lembrada cifrada no registro (nunca o texto) e de volta igual; "esquecer" mantém o login; dado que não abre é esquecido; a fileira (posições, quantos cabem com a barra, inclusive na fronteira); os textos da barra |
  | Painel (Vitest) | O quadro (o que cada perfil arrasta para onde; o técnico não mexe na demanda de outro; encerradas não se arrastam); o valor em reais (16 casos); o ocupado limpa os avisos |

- **Prova de que os testes pegam falhas:** desliguei cada proteção, sempre com "0 Erro(s)" no build, e restaurei o código depois de cada prova. As 17 foram pegas (uma só depois de reforçar o teste: problema 1):

  | Mutação | Testes que falharam |
  |---|---|
  | Ocupado continua recebendo alertas | Criação, devolução e repetição |
  | Assumir não avisa quem assumiu | O aviso nos 2 PCs e os 2 testes do app |
  | O app ignora o aviso de ocupado | Os 2 testes do app |
  | Reconexão com demanda em atendimento mantém os pop-ups | O teste da reconexão |
  | "Não pegar todos" responde só ao primeiro | O "Não pegar todos" |
  | Valor negativo aceito · valor com 3 casas aceito | O 400 no campo |
  | Solução só com espaços gravada | 2 (o banco recusa: 500) |
  | O evento da conclusão não guarda valor e solução | Gravar na demanda e no evento |
  | Soma só da página | A soma (caso da página 2) |
  | Busca não olha a solução | O caso da solução |
  | "Manter conectado" não persiste o cookie | O teste do cookie |
  | Senha guardada sem cifrar | O teste da senha lembrada |
  | A fileira não reserva o espaço da barra | Quantos cabem (caso de 620 px) |
  | Painel: técnico arrasta a demanda de outro | O caso do técnico |
  | Painel: valor com 3 casas aceito | "1,234" não é um valor |
  | Painel: ocupado não limpa os avisos | Os pop-ups silenciosos somem |

- **Revisão profunda com o Playwright** (itens 3 e 4): Edge sem janela, banco descartável `centralti_rev` (4 usuários, 8 demandas em todos os estados, textos longos de propósito), **22 telas**:
  - entrar e entrar recusado;
  - o quadro de cada perfil, inclusive o **arrastar de verdade** (para a lixeira e para Em atendimento);
  - nova demanda com erros e os diálogos de cancelar e concluir (com valor inválido);
  - o detalhe em cada estado, encerradas, usuários e configuração;
  - 600 px e 1920 px.

  Em cada tela, o roteiro procurou estouro horizontal, texto cortado, erro de console e pedido recusado, e recolheu todo o texto visível para a revisão de ortografia. A ortografia estava correta. Achados e correções:
  1. diálogo de concluir: o texto de introdução colado no rótulo do valor (a margem só valia para filhos diretos do corpo);
  2. entrada: a ajuda do "Manter conectado" misturada ao rótulo → linha própria;
  3. quadro: "#4: Você assumiu esta demanda." → frases completas com o número ("Você assumiu a demanda #4.", "Demanda #4 concluída.");
  4. linha do tempo: a solução sem rótulo → "Como foi resolvido:";
  5. usuários: "Criado em" quebrando a linha → sem quebra;
  6. encerradas: selos de status abaixo da linha do texto → alinhados;
  7. o nome do produto: "da Central TI" no painel e "o Central TI" no app → masculino nos dois;
  8. textos desatualizados com a regra nova: "o alerta se repete para os atendentes" (configuração), "Os técnicos foram alertados" (criação) e o texto do app → "os atendentes livres" e "Enquanto houver uma demanda com você, os alertas esperam você concluir";
  9. **visual:** no quadro, cada demanda virou um **cartão de vidro próprio** (borda clara, sombra suave, leve elevação ao passar o mouse), em vez de linhas com divisórias; o destaque de onde soltar e a lixeira em vidro;
  10. app: a barra cortava "2 esperando esp…" → duas linhas.

  Depois das correções, a revisão foi refeita: nenhum estouro, nenhum texto cortado. Os únicos 401/400 foram os provocados de propósito (entrar recusado, criar sem os campos) e o 401 do `/sessao` antes do login. Captura nova: `docs/capturas/app/08-fileira-com-barra.png`.
- **App real** contra a API real (o mesmo banco descartável), com UI Automation e cliques reais, conferindo antes de cada clique qual janela estava sob o cursor:
  - entrar com "Lembrar a senha": a senha ficou no registro cifrada (246 bytes, sem o texto);
  - 4 demandas novas: **dois pop-ups numa fileira só** e a barra "4 alertas abertos · 2 esperando espaço na tela";
  - clique em **NÃO PEGAR TODOS**: as 4 responderam, inclusive as 2 que esperavam (4 NAO_PEGAR no banco), e tudo fechou;
  - 2 demandas novas e clique em ASSUMIR na primeira: **o pop-up da outra fechou na hora**;
  - ocupada, uma demanda nova não abriu pop-up (log da API: "enviado a 0 atendente(s)");
  - app fechado e aberto de novo: **entrou sozinho**, com o resumo;
  - "Sair da conta": a senha guardada foi apagada;
  - no fim: banco apagado, e o registro do usuário devolvido (`UltimoLogin = erik`, sem senha guardada, o `Run` intacto). Logs da API: 0 erros; nenhum `erros.log` no app.
- **Banco de dev:** as duas migrações novas foram aplicadas (o setor/local antigo das 9 demandas virou a empresa).

**Problemas e soluções**
1. **Uma mutação não foi pega:** a fileira sem o espaço da barra passava, porque nenhum caso do teste estava na fronteira em que a barra decide se cabe mais um pop-up. **Solução:** o caso de 620 px (sem a barra caberiam 2; com ela, 1). A mutação passou a ser pega.
2. Testes que provavam as regras antigas foram atualizados: o ALR-08 ("quem tem 3 demandas em atendimento também recebe") virou o contrário; os casos de "Não consigo pegar" saíram; a lista de campos do DTO ganhou `empresa`, `solucao` e `valor`.
3. A barra dos alertas cortava o texto ao lado do botão. **Solução:** duas linhas.

**Decisões técnicas** (reversíveis)
- **Empresa renomeada de ponta a ponta**, inclusive a coluna (com `RenameColumn`), para o código não falar uma língua e a tela outra.
- **Valor:** `numeric(12,2)`, de 0 a 9.999.999,99; o painel entende "1.234,56", "150" e "R$ 80,00". Valor e solução **também no evento**, como os outros dados das ações.
- **Ocupado:** o filtro fica no servidor (`DestinatariosAsync`), então vale para todo tipo de alerta. O fechamento dos outros pop-ups vem por uma **mensagem do servidor** (`AtendenteOcupado`), e não só do app que assumiu, para cobrir quem assumiu no painel ou em outro PC.
- **Fileira:** os mais antigos ficam visíveis e os novos esperam a vez (a fila é por ordem de chegada); a barra só aparece com 2 alertas ou mais.
- **Senha lembrada pela DPAPI**, chamada direto (sem pacote novo); sem resposta, tenta de novo a cada 15 s (o caso do PC que acabou de ligar).
- **Manter conectado:** 30 dias deslizantes, com a mesma conferência no banco a cada requisição.
- **Quadro em HTML5 (arrastar e soltar nativo)**, sem biblioteca; "Concluídas hoje" vem da consulta de encerradas.

**Observações (limitações conhecidas)**
- Um alerta calculado no instante em que o técnico assume pode chegar depois do aviso de "ocupado" e abrir um pop-up; a repetição seguinte já não o inclui.
- O arrastar e soltar do HTML5 não funciona em tela de toque; os botões continuam (Assumir no cartão; as outras ações no detalhe).
- O pop-up tem altura fixa (o espaço da descrição fica vazio quando ela não existe), para a fileira ter posições estáveis.
- Quem troca a própria senha no painel continua conectado, mas o cookie volta a ser o comum (sem os 30 dias).
- **Roteiro manual para o usuário:** "Lembrar a senha" com o "Iniciar com o Windows" (entrar sozinho logo depois de ligar o PC); "Manter conectado" num navegador de verdade, fechando e abrindo de novo, e a oferta do navegador para salvar a senha (o Edge sem janela não mostra isso).

**Falta:** Etapa 13 (testes completos e implantação).

## Últimos ajustes antes do uso · concluídos (26/10/2026, noite)

**Pedido** (cinco itens, do usuário, antes de entrar em uso): (1) na nova demanda, o clique em outro campo "não ia" e era preciso clicar várias vezes; (2) uma linha do tempo mais intuitiva e menos poluída, para a recepção e para os atendentes; (3) mais cor, principalmente nos botões de ação; (4) melhorar a barra de notificação do app; (5) os textos de informação (ex.: o resumo da fila e a dica do quadro) mais legíveis, no painel e no app. Corte escolhido: só visual e foco; nenhuma regra de negócio, rota ou dado mudou.

**Feito**
1. **Foco nos formulários** (`comum/Componentes.tsx`):
   - o `showModal` do diálogo põe o foco no primeiro botão (o "×"), e o `autoFocus` do React acontecia antes, com a janela ainda fechada: ao abrir a nova demanda, o que se digitava se perdia. Agora o `Modal` foca o campo marcado (`data-autofocus`) logo depois de abrir. Vale para a nova demanda e para os diálogos de concluir, devolver e cancelar;
   - o `Campo` sai com `autocomplete="off"` por padrão (o login continua pedindo `username`/`current-password`): a lista de sugestões do Edge abria por cima do campo de baixo e "comia" o clique nele.
2. **Linha do tempo** (`telas/DetalheDaDemanda.tsx`, regras em `regras/linhaDoTempo.ts`):
   - cada item começa pelo que aconteceu, com as palavras dos selos ("Demanda aberta", "Assumida", "Devolvida à fila", "Concluída", "Cancelada", "Não vai pegar", "Lembrar em 1 hora (até 15:00)"), um ícone redondo com a cor do estado e o horário à direita; embaixo, "por Nome · Perfil";
   - saíram a faixa "Aguardando → Em atendimento" (repetia o título) e o "Responsável" da conclusão quando é o próprio autor; "Técnico anterior" virou "Estava com …"; na conclusão feita por outra pessoa, "Atendida por …";
   - valor em etiqueta verde; motivo e solução em caixa com rótulo;
   - as respostas ao alerta ficam menores; os **"Não pegar" da mesma pessoa entre duas mudanças da demanda viram um item só** ("3 vezes, a última às 22:43"), na posição do primeiro. Os eventos continuam todos no servidor;
   - `descreverEvento` (as frases antigas) saiu; o caso do "Não consigo pegar" antigo ("Indisponível no momento", distinto de "Não vai pegar") foi para o teste novo.
3. **Cores** — a cor do botão é a do estado para onde a demanda vai (`DescricaoDasAcoes.estilo`): Assumir azul (Em atendimento), Concluir verde (Concluída), Devolver âmbar (Aguardando), Cancelar vermelho; as respostas ao alerta, que não mudam a demanda, em tons claros: Não pegar cinza, Lembrar em 1 hora violeta. No quadro, cada coluna tem a faixa da sua cor no alto e na lateral de cada cartão; os pop-ups silenciosos do painel, uma faixa âmbar (azul na devolução). No app, os mesmos tons nos botões do pop-up.
4. **App, barra e pop-ups** (`Telas/BarraDosAlertas.xaml`, `Telas/PopupDeAlerta.xaml`, `App.xaml`):
   - barra no azul do Central TI, com sino, contador em destaque e "NÃO PEGAR TODOS" em branco;
   - pop-up com faixa âmbar à esquerda, número em destaque, descrição numa caixa clara e, sem descrição, o lembrete "Clique aqui para abrir a demanda no navegador" (RN-35) no lugar do espaço vazio; ASSUMIR maior; altura de 290 para 300 (cabem título de duas linhas e descrição de duas linhas).
5. **Textos de informação:** `--cor-texto-suave` (painel) e `TextoSuave` (app) de #536074 para #3F4B5E; os tamanhos pequenos subiram (selos, contadores, ajuda dos campos, horários, detalhes dos cartões e do aviso; no app, 11→12 e 12→13). O resumo da fila virou etiquetas com a cor de cada estado ("3 aguardando atendimento", "1 em atendimento", "1 com você") e a dica do quadro ganhou um ícone.

**Verificação**
- `dotnet build`: 0 avisos, 0 erros. `dotnet test --solution`: **439 de 439**; 0 bancos `centralti_teste_*` restantes. Painel: tipos, **66 testes** (Vitest) e build.
- **Prova por mutação** (Vitest): sem separar as rodadas a cada mudança da demanda, o teste das rodadas falha; juntando o tipo errado ("Lembrar" no lugar de "Não pegar"), dois testes falham. Arquivo restaurado e conferido idêntico.
- **Navegador real** (Edge sem janela, Playwright) contra a API num banco descartável `centralti_vis` (4 usuários, 11 demandas em todos os estados, "Não pegar" repetidos e intercalados), 15 telas:
  - ao abrir a nova demanda, o foco está no Título e o que se digita entra nele; os cliques reais do mouse em Solicitante, Empresa, Descrição, Título e Empresa levaram o foco a cada campo; os quatro campos com `autocomplete="off"`; no devolver, o foco no Motivo;
  - nenhum estouro, nenhum texto cortado, nenhum erro de console ou pedido recusado, inclusive a 600 px.
- **App real** contra a mesma API (UI Automation): login, resumo, três demandas novas → barra "3 alertas abertos · 1 esperando espaço na tela" e dois pop-ups (com e sem descrição; título de duas linhas sem corte); pop-ups continuam sem foco (NOACTIVATE, TOOLWINDOW, TOPMOST).
- Ambiente: o app de dev do usuário (aberto) e a API foram fechados para compilar; a chave `HKCU\Software\CentralTI` (com a senha lembrada do `erik`) foi exportada antes, a senha tirada durante a verificação (senão o app tentaria entrar sozinho no banco descartável e a esqueceria) e a chave devolvida igual (`UltimoLogin = erik`, senha de 230 bytes, `Run` intacto). Banco descartável apagado; log da API sem erros.
- Capturas novas: `docs/capturas/painel/02`, `03`, `14-acoes-coloridas`, `15-linha-do-tempo-respostas-agrupadas` e `docs/capturas/app/08-fileira-com-barra`.

**Problemas e soluções**
1. **O foco ia para o "×"** ao abrir qualquer diálogo (descrito no item 1). O teste antigo do formulário preenchia os campos pela automação e não pegava isso; a verificação nova digita logo ao abrir.
2. O "clique que não vai" **não se reproduz no Edge sem janela** (sem histórico de formulário, a lista de sugestões não aparece). A correção (`autocomplete="off"`) segue a causa mais provável; fica no roteiro manual do usuário.

**Decisões técnicas** (reversíveis)
- Cor por **estado de destino**, a mesma regra no painel e no app (o técnico aprende uma vez).
- Agrupar só o "Não pegar" (o que se repete a cada alerta); o "Lembrar" tem horário próprio e fica um por um.
- Sem dependência nova; ícones desenhados em SVG no painel e o sino da fonte de ícones do Windows (Segoe MDL2 Assets) no app.

**Falta:** Etapa 13 (testes completos e implantação). Roteiro manual do usuário: criar algumas demandas seguidas no navegador do dia a dia e conferir que o clique troca de campo de primeira.

## Etapa 13 — Pronto para instalar (testes completos e implantação) · concluída (27/10/2026)

**Pedido:** primeiro, trocar o visual das faixas coloridas do quadro (o usuário não gostou da linha horizontal no alto das colunas e da vertical nos cartões); depois, a Etapa 13. O usuário **não** vai instalar agora: deixar o MVP pronto para uso e explicar como instalar no servidor Windows. Corte escolhido: tudo o que dá para preparar e provar sem o servidor de produção (código, scripts, pacotes, guia e testes); a instalação real e os testes que dependem de PCs e pessoas ficam com o usuário, num roteiro.

**Feito — visual**
- Saíram as faixas: no alto das colunas, na lateral dos cartões, no aviso do painel e no pop-up do app. No lugar, cada coluna tem, ao lado do título, um **símbolo do estado** num quadrado de cor suave (relógio em âmbar, pessoa em azul, visto em verde) e o **contador sólido** na cor do estado; os cartões ficam limpos. O aviso "Voltou à fila" do painel tem o rótulo azul.

**Feito — servidor**
1. **Serviço do Windows** (`Microsoft.Extensions.Hosting.WindowsServices`): `AddWindowsService` (nome `CentralTI`); como serviço, a pasta de conteúdo é a do executável. Avisos e erros no Visualizador de Eventos, origem `CentralTI` (`Logging:EventLog` no `appsettings.json`). Fora de um serviço, nada muda.
2. **Chaves das sessões persistentes** (`Api/Autenticacao/ProtecaoDeDados`, REC-05): com `ProtecaoDeDados:Pasta`, as chaves ficam nessa pasta, cifradas pela DPAPI da conta do serviço, com o nome de aplicação `CentralTI`. **Em produção, sem a pasta, o servidor não sobe** (falha rápida com o que configurar).
3. **HTTPS com o certificado da empresa** por configuração (Kestrel, `Certificate: Subject/Store/Location`), que o instalador grava em `appsettings.Production.json`. Nenhum segredo em arquivo: a conexão fica nas variáveis de ambiente **do próprio serviço** (registro do serviço, legível só por administradores e pelo sistema).

**Feito — app**
- Ícone do executável (`Recursos/centralti.ico`, o mesmo desenho da bandeja; gerador em `deploy/ferramentas/gerar-icone.ps1`).
- **Certificado recusado** ganhou mensagem própria: "O certificado do servidor não é confiável neste computador. Avise a TI: …", em vez de "Sem resposta do servidor. Confira a rede." (`ErroDeRede.CertificadoRecusado`, pelo `HttpRequestError.SecureConnectionError`). É o problema mais provável de um PC na instalação.

**Feito — implantação** (`deploy/`, scripts só em ASCII)
- `publicar.ps1 -Servidor https://…`: painel (`npm ci`, tipos, testes, build), servidor **autocontido** (o servidor não precisa do .NET), **migrações num executável** (`dotnet-ef migrations bundle`), app **autocontido num executável só**, scripts, guia e dois `.zip` em `artefatos/` (ignorada pelo git).
- `servidor/instalar-servidor.ps1` (Administrador; instala e atualiza): confere o certificado; com `-PrepararBanco`, cria o usuário do banco **sem CREATEDB** (nem superusuário, nem criar papéis) com senha gerada que nunca aparece, e o banco dono dele, sem conexão para o público; aplica as migrações; copia; grava a configuração de produção; cria o serviço (início automático, conta virtual `NT SERVICE\CentralTI`, reinício em falha); fecha a pasta das chaves; dá leitura da chave do certificado ao serviço; origem do Visualizador de Eventos; regra do firewall **só para a sub-rede local** (ou as redes informadas); backup diário agendado (SYSTEM); inicia e confere o `/saude`.
- `servidor/backup.ps1` (pg_dump, conferido com `pg_restore --list`, retenção, `backup.log`), `servidor/restaurar-backup.ps1` (guarda o banco atual antes, para o serviço, restaura, inicia), `servidor/criar-administrador.ps1`, `servidor/comum.ps1` (funções comuns).
- `app/instalar-app.ps1` (por usuário, sem Administrador: `%LOCALAPPDATA%\Programs\CentralTI`, `centralti.json`, atalho no menu Iniciar, **"Iniciar com o Windows" já na instalação** — CA-24 —, respeitando quem desligou) e `app/desinstalar-app.ps1`.
- **Guia:** `docs/instalacao-servidor-windows.md` (para quem instala): pré-requisitos, PostgreSQL (com `listen_addresses = 'localhost'` e o `pg_hba` mínimo), certificado, servidor, primeiro administrador, PCs, backup e restauração, atualização, conferência pós-instalação, testes de aceite manuais, onde fica cada coisa, problemas comuns, remoção.

**Feito — testes**
- `Autenticacao/ProtecaoDeDadosTests` (REC-05): a sessão continua válida depois de "reiniciar" o servidor com a mesma pasta; com outra pasta, não vale (prova de que a pasta é usada); as chaves ficam cifradas (sem a chave em texto); produção sem a pasta não sobe.
- `Alertas/LatenciaTests` (**NF-01**): 50 atendentes conectados; 95% dos alertas em até 2 s. Medido: mediana 598 ms, 95% em 604 ms (do envio do pedido de criação até a chegada em cada conexão). O volume real (Q30) não foi informado; 50 é a premissa.
- Desktop: certificado recusado vira o erro que diz isso.
- CONC-03 (1.000 disputas) já existia e segue na suíte.

**Verificação**
- `dotnet build`: 0 avisos, 0 erros. `dotnet test --solution`: **447 de 447**; 0 bancos `centralti_teste_*` restantes. Painel: tipos, 66 testes e build.
- **Prova por mutação:** sem o repositório na pasta, os testes "outra pasta" e "cifradas" falham; sem a cifra DPAPI, o "cifradas" falha.
- **Pacotes de verdade** (`publicar.ps1`): servidor 103 MB, app 66 MB (zip).
- **O pacote do servidor, sem o serviço do Windows** (esta sessão não é de administrador; ver "Problemas"), num banco e usuário descartáveis (`centralti_impl`):
  - preparação pelas funções do instalador: papel com `login=true createdb=false superuser=false createrole=false`, dono do banco, público sem `CONNECT`;
  - migrações pelo executável: aplicadas; na segunda vez, nada a aplicar;
  - servidor publicado em **Produção**, HTTPS pela configuração no formato que o instalador grava: `/saude` 200, painel, login, cabeçalhos de segurança; **sem a pasta das chaves, não subiu** (mensagem certa);
  - primeiro administrador pelo comando do pacote;
  - **reiniciado: o cookie de antes continuou valendo** (REC-05 de ponta a ponta); chave na pasta, cifrada pela DPAPI;
  - **NF-03:** backup pelo script (conferido); uma demanda criada depois; restauração pelo script (que fez antes o backup do atual): a demanda nova sumiu, as triggers do histórico voltaram, tudo do usuário da aplicação, as migrações sem nada a aplicar, o servidor de pé e o cookie antigo valendo; o histórico continuou recusando `UPDATE` ("somente acrescimo");
  - quadro novo capturado nesse servidor publicado (`docs/capturas/painel/02-fila-recepcao.png`).
- **App em Release** instalado pelo `instalar-app.ps1` numa pasta temporária: executável com o ícone, `centralti.json` com o endereço, atalho, `Run`; contra o servidor com o certificado de desenvolvimento (não confiável nesta máquina) ele **recusa a conexão** e, depois do ajuste, diz que é o certificado. Registro do usuário guardado antes e devolvido igual (`Run` do app de dev, `UltimoLogin = erik`); atalho e pasta apagados.
- Ao fim: banco e papel descartáveis apagados (0 restantes), pacotes de teste apagados (tinham o endereço de teste).

**Problemas e soluções**
1. **Senha exposta por um erro do script** (`restaurar-backup.ps1`): o PowerShell não diferencia maiúsculas, e `$senhaDoPostgres` (texto) era o mesmo que o parâmetro `$SenhaDoPostgres` (SecureString). A conversão falhou e **a mensagem de erro mostrou a senha do `postgres` de desenvolvimento** na saída da verificação. **Solução:** variável com outro nome; varredura dos outros scripts (nenhum outro caso). Recomendado ao usuário trocar a senha do `postgres` de dev.
2. A configuração dos testes (`WebApplicationFactory`) chega **depois** do registro dos serviços no `Program`: a pasta das chaves lida no registro não via a dos testes. **Solução:** ler a pasta quando as opções são montadas (`KeyManagementOptions`, `DataProtectionOptions`).
3. `CA1416` (EventLog só no Windows): a conferência de plataforma fora do lambda não vale para o analisador. **Solução:** a origem do log por configuração (`Logging:EventLog:SourceName`).
4. Um `\f` num texto do script de edição virou um caractere de controle no `.csproj` do app (o build parou). Corrigido.
5. Esta sessão **não é de administrador**: a criação do serviço, o firewall, as permissões da chave do certificado, a origem do log e a tarefa de backup não foram executados aqui. Ficam para a primeira instalação (o guia tem a conferência pós-instalação).

**Decisões técnicas** (reversíveis)
- **Instalação por scripts PowerShell** (sem MSI): nada a instalar na máquina de build, legível e reexecutável para atualizar. A Q22/S16 ("instalador, sem atualização automática") continua atendida.
- **Servidor e app autocontidos:** sem pré-requisito do .NET; atualizar o .NET = publicar de novo.
- **Conta virtual do serviço** (`NT SERVICE\CentralTI`), sem senha; conexão no ambiente do serviço; chaves com a DPAPI dessa conta.
- **Migrações por executável** (bundle) em vez de script SQL idempotente: as migrações têm SQL escrito à mão (triggers), que o modo idempotente embrulharia.
- **App por usuário** (`%LOCALAPPDATA%`), como o "Iniciar com o Windows" (HKCU): sem administrador nos PCs.
- **Firewall só para a sub-rede local** por padrão (NF-02); outras redes por parâmetro.
- **NF-01 com 50 atendentes** (Q30 em aberto).

**Testes P1 que dependem de PCs e pessoas** (no guia, "Testes de aceite manuais"): som, "Silenciar", "Não perturbe" (APP-10), foco (CA-25), clicar no conteúdo (APP-07), bandeja (APP-01/02), escalas e dois monitores, suspensão (REC-06), dois navegadores atualizando (WEB-01), painel sem rede 1 minuto (REC-08), acesso de fora (NF-02). O ALR-05 ("Não consigo pegar") saiu do produto em 26/10/2026.

**Falta:** a instalação real, quando o usuário decidir (guia: `docs/instalacao-servidor-windows.md`), e os testes de aceite manuais nela. O MVP não tem mais etapas de desenvolvimento.

## Ajustes de 27/10/2026 (depois da Etapa 13) · concluídos

**Pedido** (do usuário): (1) na fila, clicar em qualquer parte do cartão abre a demanda (antes, só o número e o título); (2) no app, "Abrir o painel" abre o navegador já com o login do app; (3) como fazer o app iniciar sozinho nas outras estações (resposta, sem código: o `instalar-app.ps1` já liga o "Iniciar com o Windows", e o "Lembrar a senha" faz o app entrar sozinho).

**Feito**
1. **Cartão inteiro clicável** (`telas/Fila.tsx`, `abrirAoClicar`): nas três colunas, o clique em qualquer parte do cartão abre a demanda, menos nos botões, links e caixas de dentro dele e quando o clique só termina uma seleção de texto. Arrastar não gera clique (o arrastar e soltar continua). Cursor de clique; o título continua sendo o link (teclado, nova aba).
2. **Link de entrada do app** (servidor e app):
   - `POST /api/autenticacao/link-de-entrada` (com sessão e anti-CSRF; todos os perfis; corpo `{ volta }`) devolve `{ endereco }`: `/api/autenticacao/entrar-por-link?codigo=…`. O código é aleatório (256 bits), de **uso único**, vale **1 minuto** e fica na memória do servidor só pelo hash (`Api/Autenticacao/LinksDeEntrada`, singleton);
   - `GET /api/autenticacao/entrar-por-link` (aberta: quem chega é o navegador, sem sessão) confere o código e a sessão do app **no banco** (ativo, senha não trocada: `ServicoDeAutenticacao.EntrarPorLinkAsync`), abre a sessão comum do navegador (acaba ao fechar), registra `LOGIN_SUCESSO` com `via = "link_do_app"` (RN-53) e redireciona ao destino. Código inválido ou já usado: `/entrar`; vencido ou usuário recusado: `/entrar?volta=<destino>`;
   - o destino é sempre um caminho do painel (`LinksDeEntrada.CaminhoDeVolta`, as mesmas regras do `caminhoDeVolta` do painel);
   - app: `SessaoDeAtendimento.EnderecoComEntradaAsync(destino)` (link; sem sessão ou sem resposta, o endereço comum) em "Abrir o painel" (janela principal e resumo) e no clique no conteúdo do pop-up (RN-35).

**Verificação**
- `LinkDeEntradaTests` (10): entra e vai à demanda, com o evento; uso único; vence em 1 minuto (e o login guarda o destino); usuário desativado depois de pedir não entra; destino externo vira "/"; código inventado ou ausente; sem sessão não se pede. App: `AppWindowsTests.Abrir_no_navegador_entra_com_o_login_do_app_e_sem_rede_abre_o_endereco_comum`. A rota aberta entrou na lista das rotas abertas e a nova rota na matriz SEG-01.
- **Prova por mutação:** sem o uso único, sem a conferência do usuário no banco e sem a conferência do destino, o teste certo falha em cada caso.
- `dotnet build`: 0 avisos. Suíte: ver o fim desta seção. Painel: 66 testes e build.
- **Edge real** (banco descartável): o clique na linha de baixo de um cartão e numa concluída abriu a demanda; arrastar e soltar não abriu; o link pedido pelo "app" abriu num navegador sem sessão já na demanda, com o usuário do app; o mesmo link de novo levou ao login.

**Decisões técnicas** (reversíveis)
- Códigos **na memória** do servidor (não no banco): duram 1 minuto; um reinício só invalida os pendentes, e o app pede outro no próximo clique.
- A sessão aberta pelo link é a **comum** (sem "Manter conectado").
- Se o navegador já tinha a sessão de outra pessoa, o link a troca pela do app: é o que o clique pede.

**Observação:** o PC sempre exige a entrada no Windows; o app abre nela (valor `Run`), não antes. Entrada automática no Windows é configuração da TI, fora do Central TI.

## Cobrança das concluídas · concluída (27/10/2026)

**Pedido** (do usuário): (1) a demanda concluída vai para uma seção da recepção organizada como "Fiz cobrança" e "Cobrança realizada"; (2) a cada demanda concluída pelos atendentes, aviso com som no painel web e um pop-up pequeno e minimalista, no vidro, dizendo que há uma nova cobrança. Perguntas respondidas pelo usuário: **três colunas** (A cobrar → Fiz cobrança → Cobrança realizada) e **todas as concluídas** entram, com ou sem valor.

**Feito**
1. **Servidor:**
   - etapa da cobrança na demanda (`EtapaDaCobranca`: `ACobrar`, `CobrancaFeita`, `CobrancaRealizada`; coluna `cobranca`, migração `CobrancaDaConclusao`, que põe as concluídas que já existiam em "A cobrar" antes da restrição `ck_demandas_cobranca`: toda concluída tem etapa, nenhuma outra tem);
   - concluir põe em "A cobrar" na mesma gravação condicional;
   - `POST /api/demandas/{n}/cobranca` (`PedidoDeCobranca`: `versao`, `etapa`, `chaveIdempotencia`; política nova `Cobrar` = `Permissoes.PodeCobrar`: recepção e administrador). Segue o caminho das transições: validar → chave repetida → estado e versão → gravação condicional (sobe a versão) + evento **COBRANCA** (`cobrancaAnterior`, `cobranca`) numa transação → `DemandaAlterada` para os painéis. Qualquer direção (voltar uma etapa corrige um engano); mesma etapa → 409; não concluída → 409 "Só demandas concluídas têm cobrança.";
   - consulta de encerradas ganhou o filtro `cobranca` (a tela de cobranças usa ele, uma consulta por coluna);
   - aviso em tempo real **`NovaCobranca`** (número, título, empresa, valor, quem concluiu) a cada conclusão, só para o **grupo do SignalR** das conexões de quem cobra (o hub inclui pela regra `PodeCobrar` com o perfil lido do banco ao conectar).
2. **Painel:**
   - tela **Cobranças** (`/cobrancas`, menu para recepção e administrador; `SoQuemCobra`; rota também em `ConfiguracaoDoPainel.Rotas`): três colunas com o símbolo e o contador da etapa, cartões clicáveis, valor em etiqueta, botão para a próxima etapa e "Voltar para …" para a anterior; regras em `regras/cobranca.ts`;
   - **aviso de nova cobrança** (`Console`, `AvisosDeCobranca`): pequeno, em vidro, no alto à direita, some sozinho em 12 s, o clique leva às cobranças; não aparece para quem concluiu (`deveAvisarCobranca`);
   - **som** (`tempoReal/som.ts`): duas notas geradas pelo navegador (Web Audio), sem arquivo;
   - linha do tempo: "Cobrança: Fiz cobrança" etc.; detalhe da demanda: a etapa nos dados.
3. **App Windows:** um defeito encontrado pela suíte (abaixo).

**Verificação**
- `CobrancaTests` (4): a concluída entra em "A cobrar" e só a recepção e o administrador recebem o aviso (o técnico não); as três etapas nas duas direções com a versão subindo e cada mudança no histórico; recusas (versão velha, mesma etapa, não concluída, etapa inválida ou ausente) sem gravar nada; mesma chave muda uma vez só. `RestricoesDoBancoTests`: concluída sem etapa e cancelada com etapa recusadas. `EncerradasTests`: filtro por etapa. Matriz SEG-01, lista de rotas de demanda, rotas do painel e campos do JSON atualizados. Painel: `regras/cobranca.test.ts` e o título da linha do tempo.
- `dotnet build`: 0 avisos. `dotnet test --solution`: **468 de 468**; 0 bancos `centralti_teste_*`. Painel: **68 testes** e build.
- **Prova por mutação:** todas as conexões no grupo → o técnico recebe o aviso e o teste falha; o painel sem excluir quem concluiu → o teste da regra falha; o app sem descartar a sincronização velha → o teste novo falha.
- **Edge real** (banco descartável): menu "Cobranças" só para a recepção; as duas concluídas em "A cobrar"; os botões levaram a #1 a "Fiz cobrança" e a "Cobrança realizada"; o técnico concluiu a #3 e o aviso apareceu na recepção ("NOVA COBRANÇA · #3 … · R$ 220,00 · Tiago Ramos"), com **as duas notas tocadas**, e não apareceu no técnico; o técnico em `/cobrancas` volta à fila; o clique no aviso abre as cobranças; a linha do tempo mostra as etapas; 600 px sem rolar de lado. Captura: `docs/capturas/painel/16-cobrancas-e-aviso.png`.
- **Banco de dev:** migração aplicada; as concluídas (#8, #9, #11 a #14) estão em "A cobrar".

**Problemas e soluções**
1. **CHECK com `IN` aceitava a concluída sem etapa:** `NULL IN (...)` dá "desconhecido", e o CHECK aceita "desconhecido". O teste de restrição pegou. **Solução:** `cobranca IS NOT NULL AND cobranca IN (...)`, e a migração refeita.
2. **App: resumo velho por cima do novo** (defeito antigo, achado agora): o teste de reconexão do app começou a falhar 4 vezes em 6. A sincronização da primeira conexão e a da reconexão consultam a fila ao mesmo tempo; se a primeira respondia por último, o resumo "Conectado" com a fila velha substituía o da reconexão. **Solução:** cada sincronização ganha um número (`_sincronizacoes`), e a superada é descartada. Teste determinístico novo (`Resumo_de_uma_consulta_velha_que_responde_depois_da_reconexao_e_descartado`, com `RedeDeTeste.SegurarAProximaResposta`); o teste antigo esperava os dois resumos e passou a exigir só que o último seja o da reconexão.

**Decisões técnicas** (reversíveis)
- A etapa vive na própria demanda (uma coluna), e a mudança é uma transição como as outras (versão, chave, evento): sem tabela nova.
- O aviso vai por um grupo do SignalR das conexões de quem cobra; o painel só filtra quem concluiu. Mudar o perfil de alguém vale a partir da próxima conexão dele.
- A tela mostra as 50 mais recentes de cada coluna (a consulta de encerradas pagina), com o total no contador.
- Só botões (sem arrastar e soltar) na tela de cobranças.

**Observações**
- **Som no painel:** o navegador só toca som depois de um clique ou tecla na página; com "Manter conectado", ao reabrir o navegador, o primeiro aviso pode vir sem som até um clique. O aviso aparece sempre.
- O aviso chega só a quem está com o painel aberto; quem abre depois vê a coluna "A cobrar".
- O app Windows não mostra as cobranças (é dos atendentes); um administrador que atende recebe a mensagem no app e o app a ignora.

## Ajustes finais nas cobranças e nos cliques (27/10/2026)

**Pedido:** arrastar e soltar também nas cobranças; os botões das cobranças em verde; cliques mais fluidos ("tem botão que precisa clicar uma ou duas vezes").

**Causa dos cliques perdidos** (reproduzida no Edge real): o botão "Assumir" fica dentro de um cartão arrastável. Apertar e mexer a mão uns pixels (6 px no teste) começava a arrastar o cartão, e o clique se perdia. Sem tremor, o clique funcionava.

**Feito**
- `useArrasteDoCartao` (`comum/Componentes.tsx`): o arraste só começa quando se pega o cartão fora dos controles (botões, caixas, rótulos); se começar num controle, o `dragstart` é cancelado e o clique acontece. Usado no quadro da fila e nas cobranças.
- **Cobranças com arrastar e soltar:** o cartão vai para qualquer outra coluna (o mesmo pedido dos botões, com a versão), com o destaque de onde soltar do quadro da fila.
- Botão de avançar das cobranças em **verde** (`botao--sucesso`).
- Todo botão "afunda" um pouco ao ser apertado (`.botao:active`), para o clique se sentir.

**Verificação** (Edge real, banco descartável, roteiro com clique "humano": aperta, mexe 6 px, solta)
- **Antes:** "Assumir" na fila com tremor → **perdeu o clique**.
- **Depois** (rodada limpa): "Assumir" com tremor funcionou; "Fiz cobrança" com tremor funcionou; botão verde; arrastar a #1 de "A cobrar" para "Cobrança realizada" moveu; arrastar na fila pegando no texto do cartão continuou funcionando.
- Painel: tipos, 68 testes e build.

## Senha mínima de 5 caracteres (27/10/2026)

**Pedido do usuário:** mínimo de senha de 5 caracteres (era 8). `Usuario.TamanhoMinimoSenha = 5` vale para o cadastro, a redefinição e o comando `criar-administrador`; dicas do painel (`telas/Usuarios.tsx`) e especificação (S2) ajustadas. Testes com senha curta passaram a usar 4 caracteres. Senhas existentes não mudam.

**Verificação:** build com 0 avisos, `dotnet test --solution` verde, painel recompilado; 0 bancos de teste remanescentes.

## Cobrança sem "Fiz cobrança" (27/10/2026)

**Pedido do usuário:** retirar a opção "Fiz cobrança". A cobrança passa a ter duas etapas: **A cobrar → Cobrança realizada** (botões e arrastar entre as duas colunas; voltar continua possível para corrigir engano).

- `EtapaDaCobranca.CobrancaFeita` saiu; a API recusa a etapa (400). Migração `CobrancaSemFizCobranca`: as demandas em "Fiz cobrança" voltam para "A cobrar" (ainda não recebidas) antes da nova `ck_demandas_cobranca`.
- Eventos antigos do histórico com `CobrancaFeita` continuam legíveis na linha do tempo ("Cobrança: Fiz cobrança").
- **Decisão tomada sozinho (reversível):** o destino das que estavam em "Fiz cobrança" é "A cobrar". No banco de dev não havia nenhuma.

**Verificação:** build com 0 avisos, 468 testes .NET e 68 do painel verdes, 0 bancos de teste remanescentes; migração aplicada no banco de dev.

## Revisão geral do projeto (19/12/2026)

**Pedido do usuário:** revisar o projeto inteiro, achar falhas e melhorar o que der.

**Ponto de partida:** build com 0 avisos; 468 testes .NET e 68 do painel verdes; NuGet sem pacotes vulneráveis (inclusive os transitivos).

**Defeitos encontrados e corrigidos**
- **Permissões da pasta da instalação (segurança, o mais grave):** só `chaves` e a pasta de backup tinham a herança cortada. Criada em `C:\`, a pasta `C:\CentralTI` herda **Modificar para os usuários autenticados**, conferido nesta máquina com `icacls`. Qualquer pessoa que entrasse no servidor poderia trocar o `CentralTI.Api.exe` do serviço ou o `ferramentas\backup.ps1`, que a tarefa agendada executa **como SYSTEM** todo dia (escalada de privilégio). No Windows Server a permissão padrão da raiz é mais restrita, mas ainda deixa os usuários criarem arquivos, o que basta para plantar uma DLL ao lado do executável. Agora o `instalar-servidor.ps1` (passo 6, depois de criar o serviço, para a conta virtual existir) corta a herança de `-Pasta`: sistema e administradores com controle total, o serviço só com leitura e execução. `chaves` continua com escrita para o serviço. Testado numa pasta descartável, com o meu usuário no lugar da conta do serviço: o `backup.ps1` que já existia perdeu a escrita, e a pasta `chaves` continuou gravável.
- **Backup incompleto ficava na pasta:** o `pg_dump` cria o `.dump` mesmo quando a conexão falha (reproduzido com a porta 1). O arquivo vazio ficava com nome de backup válido. Agora o `backup.ps1` apaga o arquivo que não passou na conferência e registra a remoção no `backup.log`. Um backup conferido nunca é apagado nesse caminho. Testado na falha e no sucesso (banco de dev).
- **Dependências do painel com alertas** (`npm audit`): React Router 8.4.0 → **8.5.5** (GHSA-2rq8-3rm6-2w8f e GHSA-qhgm-jj2j-75wj; afetam SSR e o modo de dados, que o painel não usa), Vite 8.3.4 → **8.4.4** (GHSA-p4f5-76q4-ffq7, só o servidor de desenvolvimento) e `ws` 7.5.13 → 7.5.16 (dependência do cliente SignalR, só no Node). Depois: `npm audit` com 0 vulnerabilidades; tipos, 68 testes e build sem nada embutido no `index.html`; no Edge real, `/demandas/1` sem sessão leva ao login.
- Fins de linha dos scripts de `deploy\` padronizados em CRLF (três estavam com LF ou misturados).

**Revisado sem defeito:** transições e idempotência (`ServicoDeDemandas`, `UPDATE ... WHERE`), consultas (escape do LIKE, paginação, índices que cobrem o agendador e a fila), autenticação (tempo igual para login inexistente, carimbo da sessão, link de entrada com hash e uso único, volta só para caminhos internos), hub (origem, grupo da cobrança, nova conferência depois de registrar a conexão), proteção do último administrador, cliente e tempo real do painel, transporte e senha lembrada do app (DPAPI com entropia; certificado de dev só no Debug e em localhost), ACL da pasta de backup.

**Sugestões levadas ao usuário.** Ele respondeu "faça o que achar necessário", e as duas primeiras entraram (seção seguinte). A terceira ficou de fora: "Sair" não invalida no servidor o cookie já emitido. Fazer isso pelo carimbo derrubaria todas as sessões do usuário, inclusive o app; o certo seria uma lista de sessões no banco, e o ganho na rede interna é pequeno.

**Verificação:** build com 0 avisos, `dotnet test --solution` verde, painel recompilado.

## Melhorias depois da revisão e verificação do produto (19/12/2026)

**Pedido do usuário:** "faça o que achar necessário" e, depois, verificar as funcionalidades e dar uma análise sincera do produto.

**Feito**
- **Limite de senhas erradas por endereço** (`Api/Autenticacao/LimiteDeTentativasDeLogin`, singleton): 10 logins recusados em 5 min → `429` com `Retry-After` e "Aguarde N minutos", **antes** de conferir a senha e **sem** gravar no histórico. Campo vazio (400) e login certo não contam. A conta não é bloqueada (a decisão de 19/10 continua valendo): de outro PC, o usuário entra. Na memória: um reinício zera as contagens.
- **App:** o 429 no login vira `Recusada(..., SemResposta: true)`. No login automático, o app tenta de novo a cada 15 s e **não esquece** a senha lembrada (antes, qualquer recusa a apagava).
- **Cópia do backup fora do servidor:** `backup.ps1 -CopiarPara` e `instalar-servidor.ps1 -CopiarBackupPara`. Copia cada backup conferido, confere o tamanho e aplica a mesma regra de dias. Se a cópia falhar, o log registra `FALHA`, mas o backup local continua. Sem a opção, o instalador avisa que os backups ficam só no servidor. Guia, item 9.

**Testes:** `Autenticacao/LimiteDeTentativasTests` (2), com o endereço injetado por cabeçalho num `IStartupFilter` do teste. **Mutação:** sem o `RegistrarFalha`, os 2 falharam; restaurado.

**Verificação do produto** (banco descartável `centralti_visual`, API real, roteiro Node como admin, recepção e 2 técnicos): 35 verificações. Uma delas (duplo envio com a mesma chave) estava errada no roteiro (solicitante de 1 caractere) e foi refeita à parte. Cobertas:
- cadastro e validações;
- disputa simultânea pelo assumir (200 × 409 "já foi assumida por…");
- "Não pegar" e "Lembrar";
- permissões do técnico (não cria, não cancela, não devolve, não conclui a de outro, não mexe na cobrança nem na configuração);
- conclusão com valor, cobrança, devolução, cancelamento, versão velha recusada;
- linha do tempo, encerradas (busca na solução, `%` como texto);
- limite de tentativas.

Capturas de 11 telas no Edge (login, quadro da recepção e do técnico, detalhe, nova demanda, encerradas, cobranças, usuários, configuração, celular) com sessões injetadas por CDP (`Network.setCookie`).

**Problema na verificação:** a primeira preparação do banco descartável caiu no banco de dev (ver a armadilha do `DbConnectionStringBuilder` no `CLAUDE.md`). A migração não mudou nada (o banco já estava em dia), mas o `criar-administrador` criou o `adminv` (id 4) e o evento 170 no `centralti`. O `adminv` foi **desativado** por SQL. Ele não foi apagado: o histórico só aceita acréscimos, e apagar exigiria desligar as triggers.

## Local, contato, correção da demanda e espera no quadro (19/12/2026)

**Pedido do usuário:** faltava ao técnico saber onde ir e como falar com o solicitante; corrigir um erro de digitação exigia cancelar e criar outra (alertando todos de novo); o quadro não mostrava há quanto tempo cada demanda espera; os alertas só existem no app. **Escolhas dele** (perguntas no início): local e contato **opcionais**; correção pela **recepção e pelo administrador**, enquanto a demanda está em aberto; espera como **"desde 14:32 · 12 min"**, com destaque; **alertas no celular não serão necessários**. Registrado em `decisoes-pendentes.md` §00.2.

**Feito**
- **Local e contato** (`Demanda.Local`, até 120; `Demanda.Contato`, até 60; migração `LocalContatoECorrecao`; `ck_demandas_local`/`ck_demandas_contato`: nulos ou com texto). Do pedido de criação ao `DemandaDto`, à fila, ao `AlertaDto` (agendador incluído) e à busca das encerradas.
- **Correção:** `POST /api/demandas/{n}/editar` (`PedidoDeEdicao`: versão, todos os campos de uma vez, chave), política `Editar` (`Permissoes.PodeEditar`), `PermissoesDto.Editar`. `ServicoDeDemandas.EditarAsync` segue o caminho das transições (validar → chave → estado e versão → `UPDATE ... WHERE` aguardando/em atendimento e versão + evento numa transação). Evento **EDICAO** com `alteracoes` (campo, de, para) na linha do tempo. **Não alerta**: só `DemandaAlterada` (os painéis se atualizam); estado, responsável e `proximo_alerta_em` ficam iguais. Sem mudança → 409 "Nenhum dado foi alterado."; encerrada → 409 com o motivo. Validação comum com a abertura (`ValidarDados`).
- **Espera no quadro:** `FilaDto.Agora` (relógio do servidor). O painel guarda a diferença para o relógio do PC (RN-07) e conta a cada 30 s (`regras/espera.ts`). Aguardando: desde a abertura; em atendimento: desde o aceite. Aguardando há 15 min ou mais: fundo âmbar suave e a espera em negrito com relógio (sem faixa).
- **Painel:** `NovaDemanda.tsx` virou o formulário das duas coisas (`NovaDemanda` e `CorrigirDemanda`), com Local e Contato; "Corrigir dados" no detalhe (`regras/acoes.podeCorrigir`), "Salvar correção" desabilitado sem mudança; Local e Contato nos dados; alterações na linha do tempo (`descreverAlteracao`); local no aviso de nova demanda.
- **App:** linha "Local: … · Contato: …" no pop-up (`TextosDoAlerta.LocalEContato`, some sem nenhum dos dois); pop-up de 380 × 300 para **380 × 320**.

**Testes:** `Demandas/CorrecaoTests` (7), `RepeticaoTests.Correcao_nao_alerta_e_a_repeticao_seguinte_mostra_os_dados_novos`, restrições de local/contato, matriz SEG-01 com a rota nova, `PermissoesTests`, textos do pop-up; painel: `espera.test.ts`, `podeCorrigir`, título e alterações da linha do tempo. Atualizados: lista de rotas (FIL-07, agora com `editar`) e lista de campos da demanda (CA-21). `dotnet build` 0 avisos; `dotnet test --solution` **488 de 488**; painel **88 testes**; 0 bancos `centralti_teste_*`.

**Mutação:** política `Editar` aberta a todos → a matriz falhou no técnico; correção alertando como devolução → o teste "sem alertar ninguém" falhou; espera sem a diferença do servidor → o teste RN-07 falhou. Tudo restaurado (com `touch`) e a suíte inteira rodada de novo com build completo.

**Verificação manual** (banco descartável `centralti_visual`, API real, semeado por `fetch`; navegador pelo Playwright): correção pela API (versão 2, quatro campos com antes e depois), técnico recusado (403), versão velha (409), `agora` na fila; no painel, quadro com local, contato e espera (uma demanda com 25 min destacada), detalhe com a linha do tempo da correção, formulário de correção e uma correção feita pela tela. Log da API sem erros; API parada pelo número do processo; banco apagado. Capturas: `docs/capturas/painel/quadro-espera-e-local.png`, `detalhe-correcao.png`, `corrigir-demanda.png`.

**Problema encontrado na verificação:** o destaque não aparecia porque `.quadro .linha-da-demanda` (mais específica) vencia o fundo; a regra passou a ser `.quadro .linha-da-demanda--esperando-muito`.

**Falta (manual, com o usuário):** ver o pop-up do app com a linha nova (380 × 320) em 125%/150%. A migração `LocalContatoECorrecao` foi aplicada no banco de dev (`centralti`) a pedido do usuário (16 demandas, todas sem local e contato; as duas restrições criadas). No servidor, ela entra pelo pacote de migrações na próxima atualização.

## Visual "premium", filtros das encerradas, resumo da encerrada e sem o Local (19/12/2026, à noite)

**Pedido do usuário:** tirar o Local da abertura do chamado; filtros das encerradas menos poluídos; melhorar o que se vê ao abrir uma encerrada; trocar as explicações embaixo de cada quadro por um ícone (!) com a explicação ao passar o mouse; uma varredura no visual, mais "premium" e coerente entre as telas. Depois: limpar os dados de teste, commitar, subir para o GitHub, apagar o que não é mais necessário e um manual em PDF. Registrado em `decisoes-pendentes.md` §00.3.

**Corte escolhido:** só o painel web. A API, o banco e o app Windows ficam como estão (o Local continua opcional na API; o pop-up do app só o mostra se houver).

**Feito**
- **Local fora do formulário** (`telas/NovaDemanda.tsx`): Título, Empresa, Solicitante | Contato, Descrição. A correção devolve o local que a demanda já tinha (não o apaga sem ninguém ver). O detalhe e o quadro mostram o local só de demandas antigas que o têm.
- **(!) com balão** (`comum/Componentes.tsx`, `Dica`): no título de cada tela (`CabecalhoDaTela`), das janelas (`Modal` com `dica`) e dos campos (a `ajuda` do `Campo` saiu de baixo do campo e foi para o (!) ao lado do rótulo). Abre ao passar o mouse e ao focar pelo teclado; o texto fica ligado ao botão por `aria-describedby`. Saíram os textos fixos da fila, das encerradas, das cobranças, dos usuários, da configuração, da entrada e dos diálogos. Ficou um aviso curto só no cancelar ("Não há como reabrir uma demanda cancelada").
- **Encerradas** (`telas/Encerradas.tsx`, `regras/encerradas.ts`): uma barra só — busca (vale enquanto se digita, 400 ms depois da última tecla, sem encher o histórico), responsável, períodos de um clique (`Periodos`, `datasDoPeriodo`, `periodoDosFiltros`: Tudo, Hoje, 7 dias, 30 dias, Este mês, Personalizado com as duas datas), status em botões (Todas, Concluídas, Canceladas) e "Limpar filtros" só quando há filtro (`temFiltro`). O filtro de solicitante saiu (a busca já procura nele). A linha inteira da tabela abre a demanda; solicitante e empresa embaixo do título; soma dos valores em destaque; a consulta em andamento deixa os dados antigos um pouco apagados.
- **Detalhe** (`telas/DetalheDaDemanda.tsx`): número e status em selos, empresa e abertura embaixo do título; "← Voltar" para a tela de onde se veio (a consulta volta com os filtros); dados com ícones. **Encerrada:** cartão de resumo no alto (quem encerrou e quando; tempo total e de atendimento, por `regras/espera.minutosEntre` sobre horários do servidor; valor; etapa da cobrança; como foi resolvida ou o motivo do cancelamento, lido do evento CANCELAMENTO).
- **Visual:** fio de luz nos vidros, avatar com iniciais (barra e usuários), traço azul no item aberto do menu, símbolo em todos os cartões (`.simbolo`), rótulos pequenos em maiúsculas iguais em tabelas, dados e indicadores, situação do usuário com ponto colorido, cobranças em duas colunas largas com a soma de cada uma, botão principal dos diálogos à direita.

**Testes:** painel **93** (novos: períodos, `temFiltro`, `minutosEntre`; ajustados: filtros sem solicitante). `dotnet build` 0 avisos; `dotnet test --solution` **488 de 488** (sem mudança no servidor); 0 bancos `centralti_teste_*`.

**Mutação:** "7 dias" contando 8 dias → os dois testes de datas falharam; período desconhecido marcado como "Tudo" → o teste do botão marcado falhou. Restaurado (com `touch`) e o build completo rodado de novo.

**Verificação no navegador** (banco descartável `centralti_visual` numa segunda API, porta 7190, semeado pela API: 6 usuários, 13 demandas; Playwright): entrada, quadro da recepção e do técnico, balão do (!), nova demanda sem o Local, encerradas com filtros (7 dias + Concluídas + "impressora" → 1; Personalizado abre as datas; Limpar volta ao endereço sem filtros), clique na linha abrindo o detalhe e "Voltar" de volta à consulta, resumo da concluída e da cancelada (com o motivo), cobranças, concluir, usuários, configuração e tela estreita (420 px, sem rolagem lateral). Log da API sem erros; API parada pelo número do processo; banco apagado. Capturas em `docs/manual/capturas/` (usadas no manual).

**Problemas encontrados na verificação (corrigidos):**
1. O balão escondido (`visibility: hidden`) ainda contava para a rolagem: perto da borda direita, a tela de entrada ganhava barras de rolagem. Agora ele só existe aberto (`display: none` → `block`, com uma animação curta de entrada).
2. A coluna Valor das encerradas: o cabeçalho à direita e os valores à esquerda. `.tabela td` (mais específica) vencia `.tabela__numero`; a regra passou a ser `.tabela .tabela__numero`.
3. Indicadores do resumo quebrando linha ("menos de 1 / min") e "Em atendimento" + "Só as minhas" apertados no cabeçalho da coluna: rótulos mais curtos, valores sem quebra e cabeçalhos que passam o que não cabe para a linha de baixo.

**Limpeza dos dados de teste (pedido do usuário):** a API e o app de dev dele estavam abertos (desde 19:27) e travavam o build; foram fechados pelo número do processo (registro do app intocado: `Run` e `UltimoLogin = erik`). O banco `centralti` foi recriado do zero depois de um backup completo (`%USERPROFILE%\.centralti\backup-centralti-antes-da-limpeza-2026-12-19.dump`, fora do repositório): antes, 4 usuários, 18 demandas e 186 eventos; depois, só o `admin` (id 1, mesma senha do arquivo de sempre), 0 demandas, intervalo 5 e as 8 migrações. Os usuários `ERIK`, `recepcao` e `adminv` não existem mais: o app de dev, ao abrir, terá o login `erik` recusado e esquecerá a senha lembrada.

## Commit, GitHub, manual em PDF e limpeza (19/12/2026, à noite)

**Pedido do usuário:** depois dos ajustes acima, commitar, subir para um repositório no GitHub, apagar o que foi baixado e não é mais necessário e fazer um manual em PDF de como usar o sistema.

**Feito**
- **Primeiro commit** (`b854bc6`, na `main`): 343 arquivos. Antes, conferido que nenhum arquivo do commit contém as senhas de dev (comparação com os arquivos de `%USERPROFILE%\.centralti` e com as senhas dos user-secrets, sem imprimi-las), strings de conexão ou e-mails; `bin`, `obj`, `wwwroot`, `node_modules`, `graphify-out` e `artefatos` ficam fora pelo `.gitignore`.
- **GitHub:** repositório **privado** `ErikDegasperi/central-ti`, criado pela API do GitHub com a credencial que o Git Credential Manager já guardava (nada digitado nem impresso); `origin` → `https://github.com/ErikDegasperi/central-ti.git`, `main` acompanhando `origin/main`.
- **Manual** (`docs/manual/manual-central-ti.pdf`, 22 páginas; fonte em `manual-central-ti.html`, ao lado): como funciona, primeiros passos, recepção, técnicos (app e painel), administrador, telas menores, perguntas frequentes e "quem pode fazer o quê". Gerado pelo Edge sem janela (`--print-to-pdf`, perfil temporário); páginas conferidas em imagem.
- **Capturas novas do app** para o manual (`docs/manual/capturas/app-01` a `app-04`): entrada, janela conectada, resumo e dois alertas com a barra "Não pegar todos". As de `docs/capturas/app/` eram de outubro (o pop-up ainda tinha a faixa lateral). Feitas num banco descartável (`centralti_visual`, API na porta 7180, usuários de teste), com o registro do app do usuário exportado antes e devolvido no fim (`UltimoLogin = erik`, `Run` igual); os alertas foram fotografados sobre um fundo claro temporário, para não aparecer o que estava atrás na tela. Banco apagado, log sem erros. As janelas de nova demanda, concluir e novo usuário foram recortadas das capturas do painel, para ficarem legíveis.
- **Limpeza:** `TestResults\` antigo da raiz; as pastas `bin\Release` e `obj\Release` (cerca de 245 MB, sobras do teste do pacote; o `publicar.ps1` as recria); perfis temporários do Edge e do Playwright das verificações em `%TEMP%`; a pasta de download do PostgreSQL deixada pelo winget; rascunhos de duas sessões anteriores deste projeto. Ficou o que o projeto usa: .NET SDK, PostgreSQL, Node e `node_modules`, `dotnet-ef`, NuGet, Graphify (os ganchos do `.claude/settings.json` o chamam), os plugins do Claude Code e o build Debug (o `Run` do usuário aponta para ele). Depois da limpeza, `dotnet build` com 0 avisos.

**Falta:** a instalação real e o roteiro manual do app (ver "Pendências" no `CLAUDE.md`).
