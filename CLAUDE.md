# Central TI — Central de Atendimento Interno de TI (MVP)

Idioma de trabalho: **português do Brasil** (código, comentários, mensagens, documentos e respostas).

## O que é

Sistema para substituir a comunicação presencial entre recepção e técnicos:

**Recepção cria a demanda → todos os técnicos habilitados recebem alerta → o primeiro que clicar em ASSUMIR fica responsável (atômico no banco) → atendimento → conclusão. Histórico sempre preservado.**

Rede interna apenas, servidor Windows, PostgreSQL no servidor interno, sem acesso externo.

## Estado atual

- **Etapas 0 a 13 concluídas** (a 13 deixou tudo pronto para instalar; a instalação real fica com o usuário, quando ele decidir: guia em `docs/instalacao-servidor-windows.md`) (ambiente, estrutura, PostgreSQL + EF Core, entidades + migrações com restrições e triggers, autenticação e autorização, gestão de usuários, criar/consultar demanda, fila, Assumir atômico, concluir/devolver/cancelar, idempotência, linha do tempo, tempo real por SignalR, alertas, agendador de repetição e "Lembrar em 1 hora", respostas ao alerta, intervalo de repetição, painel web React servido pela API, app Windows WPF, reconexão do app, consulta de encerradas). Depois da Etapa 12, os **ajustes pedidos pelo usuário em 26/10/2026** e, na mesma noite, os **últimos ajustes antes do uso** (foco nos formulários, linha do tempo, cores, barra do app, textos legíveis; ver a seção própria abaixo). Os números de testes estão no fim de `docs/implementacao.md`.
- **19/12/2026 (pedido do usuário; `decisoes-pendentes.md` §00.2):** local e contato opcionais na demanda, **correção da demanda** pela recepção e pelo administrador e espera no quadro (ver "Correção, local e contato" abaixo). Alertas no celular: o usuário disse que não serão necessários.
- **19/12/2026, à noite (§00.3):** o **Local saiu do formulário**, filtros das encerradas numa barra só, **resumo da encerrada** no detalhe, explicações viraram o **(!) com balão** e uma varredura visual "premium" do painel (ver "Visual premium e (!)" abaixo). Os **dados de teste do banco de dev foram apagados** (backup em `%USERPROFILE%\.centralti\`).
- Entre as Etapas 10 e 11, a pedido do usuário: **visual "vidro" (liquid glass)** no painel e no app, com o azul atual (ver "Painel web").
- **Não há próxima etapa de desenvolvimento.** Falta a instalação real e os testes de aceite manuais nela (seção "Testes de aceite manuais" do guia).
- **Primeiro commit em 19/12/2026** (`b854bc6`), a pedido do usuário, na `main`, enviado ao GitHub: repositório **privado** `ErikDegasperi/central-ti` (`origin`; credencial no Git Credential Manager, sem `gh`). Só commitar e enviar quando o usuário pedir.
- **Manual de uso em PDF:** `docs/manual/manual-central-ti.pdf` (fonte `manual-central-ti.html`, capturas em `docs/manual/capturas/`). Mudou uma tela ou regra que o manual descreve → atualizar o HTML e gerar o PDF de novo com o Edge sem janela (comando no comentário do HTML).
- Diário por etapa (feito, verificação, problemas, o que falta): `docs/implementacao.md`. **Atualizar a cada etapa.**
- O usuário escreve pouco e aprova uma etapa de cada vez ("pode iniciar a etapa N"). Quando a divisão entre etapas não estiver nos documentos, escolher o corte mais simples, **dizer qual foi no início** e registrá-lo no diário.

## Pendências

- **Instalação real** (pelo usuário ou pela TI, quando decidirem): seguir `docs/instalacao-servidor-windows.md`. Nunca foi executado aqui, por falta de administrador: a criação do serviço, o firewall, a permissão da chave do certificado, a origem do Visualizador de Eventos e a tarefa de backup.
- **Roteiro manual do app para o usuário** (não verificável por mim): som em alerta novo, repetição e fim do "Lembrar"; "Silenciar por 1 hora"; "Não perturbe" (CA-27); entrada no Windows (CA-24); escalas de 125%/150% e dois monitores (APP-12); suspender o PC com o app aberto e conferir o resumo ao voltar (REC-06).

## Rotina de cada etapa (como o trabalho vem sendo feito)

1. Ler o diário e as regras/testes da especificação que a etapa cobre (RN, CA e IDs do plano de testes); dizer ao usuário o escopo e as decisões técnicas antes de codar.
2. Implementar seguindo os padrões abaixo (Domínio → Aplicação → Infraestrutura → Contratos → API).
3. Testes de integração com PostgreSQL real, citando os IDs (CA-xx, FIM-xx...) nos comentários; toda rota nova entra na matriz SEG-01.
4. `dotnet build` com 0 avisos e `dotnet test --solution` verde; conferir 0 bancos `centralti_teste_*` remanescentes.
5. **Prova por mutação** das proteções não óbvias (desligar, ver o teste certo falhar, restaurar, conferir build).
6. **Verificação manual** contra a API real em Desenvolvimento:
   - subir a API em segundo plano com `dotnet run --project src/CentralTI.Api` e esperar `/saude` responder 200;
   - usar um script PowerShell como `admin` (ver as armadilhas do PS 5.1);
   - conferir o banco e o log (0 erros);
   - parar a API.
   - **Etapa com tela:** verificar no navegador real (ver "Verificação visual do painel").
7. Atualizar `docs/implementacao.md` (feito, verificação, problemas e soluções, decisões técnicas, observações, falta) e este arquivo.
8. Relatório final ao usuário, curto, com:
   - o que entrou;
   - defeitos encontrados e corrigidos;
   - decisões tomadas sozinho (reversíveis);
   - o que ficou para depois;
   - a próxima etapa.
9. Não commitar.

## Regras de trabalho (decididas pelo usuário)

1. Uma etapa por vez. Ao fim de cada uma: rodar testes, corrigir, verificar build, documentar em `docs/implementacao.md`, informar o que falta. Não avançar sobre erro.
2. **Não reabrir decisões congeladas** e **não ampliar o escopo** sem autorização explícita.
3. Decisão bloqueadora → parar e perguntar. Caso contrário, a alternativa **mais simples** compatível com o MVP.
4. Domínio sem dependência de interface. O **servidor é a autoridade** sobre o estado; toda operação crítica (assumir, concluir, cancelar, devolver) é validada no servidor.
5. Banco: migrations do EF Core; **nunca banco em memória**.
6. Não copiar código, identidade visual nem ativos do TomTicket (referência apenas de organização/fluxo; ver "Documentos").

## Stack (versões validadas em 18/10/2026)

| Camada | Tecnologia |
|---|---|
| Backend | ASP.NET Core 10.0.13 (.NET SDK 10.0.402, LTS), SignalR |
| Persistência | EF Core 10.0.13 + Npgsql 10.0.3, **PostgreSQL 18.6** |
| App Windows | WPF (`net10.0-windows`), cliente SignalR |
| Painel | React 19.3.1 + TypeScript 7.0.2 + Vite 8.4.4 + React Router 8.5.5 (modo declarativo) + @microsoft/signalr 10.0.11 |
| Testes | xUnit v3 4.0.2 sobre a Microsoft Testing Platform; painel: Vitest 5.0.3 |

## Estrutura

```
CentralTI.slnx · global.json · Directory.Build.props · Directory.Packages.props · dotnet-tools.json
src\
  CentralTI.Domain          sem dependências
  CentralTI.Application     → Domain (casos de uso, interfaces)
  CentralTI.Infrastructure  → Application (EF Core e as consultas do agendador, hash, relógio)
  CentralTI.Contracts       sem dependências (DTOs/eventos compartilhados API ↔ WPF)
  CentralTI.Api             → Application, Infrastructure, Contracts (hub SignalR e laço do agendador em Realtime\; serve o build do painel)
  CentralTI.Desktop         → Contracts + cliente SignalR (WPF + bandeja do Windows Forms; nunca referencia domínio/aplicação/infraestrutura)
  centralti-web             React + TypeScript; build → CentralTI.Api\wwwroot (ignorado no git)
tests\  Domain.Tests · Application.Tests · IntegrationTests (PostgreSQL real; net10.0-windows, também testa o app contra a API) · Desktop.Tests (sem banco)
deploy\  dev\configurar-banco-dev.ps1 · publicar.ps1 (gera os pacotes em artefatos\, ignorada) · servidor\ (instalar, backup, restaurar, criar administrador, comum) · app\ (instalar e desinstalar nos PCs) · ferramentas\gerar-icone.ps1
docs\
```

As dependências entre camadas são **verificadas por testes de arquitetura**; não as quebre.

## Comandos

```bash
dotnet build CentralTI.slnx                       # avisos são tratados como erro: deve dar 0 avisos
dotnet test --solution CentralTI.slnx             # NÃO usar "dotnet test CentralTI.slnx" (modo VSTest recusado no .NET 10)
dotnet dotnet-ef migrations add <Nome> --project src/CentralTI.Infrastructure --startup-project src/CentralTI.Api
dotnet dotnet-ef database update        --project src/CentralTI.Infrastructure --startup-project src/CentralTI.Api
cd src/centralti-web && npm install && npm run build   # tipos + Vitest + build em CentralTI.Api\wwwroot
cd src/centralti-web && npm test                       # só os testes do painel (Vitest); npm run typecheck só confere tipos
cd src/centralti-web && npm run dev                    # Vite em http://localhost:5173, com proxy para a API (que precisa estar no ar)
powershell -NoProfile -ExecutionPolicy Bypass -File deploy/dev/configurar-banco-dev.ps1   # recria usuário/banco/segredos de dev
powershell -NoProfile -ExecutionPolicy Bypass -File deploy/publicar.ps1 -Servidor https://<nome>   # pacotes de instalação em artefatos\ (API parada)
dotnet run --project src/CentralTI.Api -- criar-administrador   # cria um administrador (primeiro acesso) e encerra; senha sem eco ou por stdin
src\CentralTI.Desktop\bin\Debug\net10.0-windows\CentralTI.Desktop.exe   # o app (servidor em centralti.json); com a API no ar
tests\CentralTI.IntegrationTests\bin\Debug\net10.0-windows\CentralTI.IntegrationTests.exe -class "<Namespace.Classe>"   # só uma classe (também -namespace, -method)
```

API em desenvolvimento: `https://localhost:7180` (rota `/saude` checa o banco: 200 ou 503). Pare a API antes de compilar: o `.exe` em execução trava o build (MSB3027).

## Autenticação (criada na Etapa 4; detalhes em `docs/implementacao.md`)

- Rotas em `CentralTI.Contracts/Autenticacao/RotasDeAutenticacao` (`/api/autenticacao/csrf|entrar|sair|sessao`). Cookie `centralti.sessao` (HttpOnly, Secure, SameSite=Strict, 12 h deslizantes), **revalidado no banco a cada requisição**.
- **Toda rota exige login.** `AllowAnonymous` só com motivo: o teste `Toda_rota_exige_login_salvo_as_rotas_abertas_previstas` lista as abertas (`/saude`, `csrf`, `entrar`, `entrar-por-link`).
- **Link de entrada** (27/10/2026): o app pede `POST link-de-entrada` e abre o navegador em `entrar-por-link?codigo=…` (uso único, 1 min, hash na memória: `LinksDeEntrada`; confere o usuário no banco; `LOGIN_SUCESSO` com `via = "link_do_app"`). No app: `SessaoDeAtendimento.EnderecoComEntradaAsync`.
- **Limite de senhas erradas** (19/12/2026, `LimiteDeTentativasDeLogin`): 10 logins recusados por endereço em 5 min → 429 com `Retry-After`, sem conferir a senha nem gravar no histórico. A conta não é bloqueada. Sem endereço (servidor de testes), não há limite; o teste `LimiteDeTentativasTests` injeta o endereço por cabeçalho. O app trata o 429 como "tente de novo" (não esquece a senha lembrada).
- Autorização por perfil: políticas em `Api/Autenticacao/Politicas` (`CriarDemanda`, `Atender`, `DevolverOuCancelar`, `Administrar`), todas sobre `Domain/Regras/Permissoes`. Concluir depende da demanda: conferir no caso de uso com `Permissoes.PodeConcluir`. Quem está agindo: `PrincipalDoUsuario.Ler(User)` → `UsuarioDaSessao`.
- **Anti-CSRF:** todo POST/PUT/PATCH/DELETE em `/api` exige o cabeçalho `X-CSRF-TOKEN` (de `GET /api/autenticacao/csrf`). O token é ligado ao usuário: pedir outro depois de entrar ou sair.
- Erros em ProblemDetails (JSON). Ação recusada por perfil → 403 "Sem permissão para esta ação."; sem sessão → 401.
- Testes HTTP: `ClienteDaApi.EntrarComoNovoAsync(fabrica, conexao, perfil)` → `SessaoDeTeste` (usuário novo + cliente HTTPS com cookies e token automático); `UsuariosDeTeste.CriarAsync(...)` (senha `UsuariosDeTeste.Senha`, hash calculado uma vez); `ClienteDaApi.LerAsync<T>`. Relógio do servidor controlado: `new FabricaApi(conexao, new RelogioDeTeste(horario))` e mudar `Agora` entre as ações. Use horários perto do real, em segundos inteiros (o PostgreSQL guarda microssegundos).
- Testes de tempo real:
  - `ConexaoDeTeste.AbrirAsync(fabrica, cliente)` abre a conexão SignalR por WebSocket, com os cookies do cliente, e guarda o que chega;
  - para provar que algo **não** chegou, `ConexaoDeTeste.SincronizarAsync(fabrica, conexoes...)` (barreira).
- Testes do agendador:
  - na `FabricaApi`, o agendador fica desligado; o teste chama `AlertasDeTeste.ProcessarAsync(fabrica, relogio, horario)`. Com `agendador: intervalo`, o laço real roda;
  - quem processa alertas ou muda o intervalo usa `banco.BancoMigradoDoGrupoAsync(AlertasDeTeste.Grupo)` e `[Collection(AlertasDeTeste.Grupo)]` (um de cada vez), e confere sempre por demanda.

## Casos de uso e rotas (padrão desde a Etapa 5)

- Caso de uso na Aplicação devolve `Resultado<T>` (`Sucesso`, `Invalido` por campo, `NaoEncontrado`, `Conflito`); a API traduz com `Respostas.De(...)` → 200/201/204, 400, 404, 409. Recusa esperada nunca é exceção.
- Endpoint recebe `UsuarioDaSessao` como parâmetro; autor dos eventos = `usuario.ComoAutor()`.
- Ação + evento na **mesma** transação (RN-12). Se o evento precisa do id gerado, use `IUnidadeDeTrabalho.ExecutarEmTransacaoAsync` (duas gravações). Unicidade do banco → `ConflitoDeUnicidadeException` (mapa em `UnidadeDeTrabalho`) → erro no campo.
- Leituras para as telas: `IConsultasDeDemandas` (sem rastreamento, nomes por junção). **Filtre antes de projetar** para record com construtor; ordene em memória.
- Rotas em `CentralTI.Contracts` (`RotasDeUsuarios`, `RotasDeDemandas`). Toda rota nova entra na matriz `MatrizDePermissoesTests` (SEG-01).
- **Transições de demanda** (Etapa 6), sempre no mesmo caminho do `ServicoDeDemandas`: validar → chave repetida? (`RepetidaAsync`) → ler e conferir **estado e versão antes da permissão** → `TentarAsync` (um `UPDATE ... WHERE estado esperado` + evento numa transação) → se não aplicada, explicar pelo estado atual (409). Concluir/devolver/cancelar exigem `versao`; Assumir não. Toda ação aceita `chaveIdempotencia`.
- **Linha do tempo** (Etapa 7): `GET /api/demandas/{n}/historico`, para todos os perfis.
  - Os eventos vêm na ordem de gravação (id), não do horário.
  - `Tipo` é o código da especificação (`CodigosDeEvento`, no Domínio).
  - Autor e nomes citados ficam como eram no momento da ação.
  - Os dados da ação viram campos tipados (`motivo`, `tecnicoAnterior`, `responsavel`, `lembrarAte`), lidos por `Eventos.ParaLinhaDoTempo` com as mesmas opções de JSON da gravação. Dado novo num evento → campo novo em `DadosDaAcao` e no `EventoDaDemandaDto`.
- **Tempo real e alertas** (Etapa 8):
  - **Hub `/tempo-real`:**
    - só avisa: sem métodos; toda ação passa pela API;
    - fora de `/api`, sem anti-CSRF; `Origin` de outra origem → 403;
    - mensagens: `Alerta`, `DemandaAlterada`, `AlertaRespondido`.
  - **Avisos:** depois de aplicar uma ação (nunca numa repetida pela chave), o `ServicoDeDemandas` chama o `ServicoDeAlertas`. Ele usa a porta `IAvisosEmTempoReal`, implementada em `Api/Realtime/AvisosPorSignalR`.
  - **Destinatários** (`IRepositorioDeAlertas.DestinatariosAsync`): conferidos no banco a cada alerta.
  - **`proximo_alerta_em`:** só a demanda aguardando o tem (`ck_demandas_proximo_alerta`). Toda transição que entra na fila o define; toda que sai, o apaga.
  - **Agendador** (`ServicoDeAlertas.ProcessarVencidosAsync`):
    - marca no banco e só depois envia; nunca alerta em dobro;
    - o fim do "Lembrar" é absorvido pela repetição que vence até a próxima verificação.
  - **Respostas ao alerta:** travam a demanda (`TravarAguardandoAsync`, `FOR SHARE`) e não mudam a versão.
  - **Desativar ou trocar a senha** derruba as conexões (`EncerrarConexoes`).
- **Configuração** (Etapa 8): `GET` e `PUT /api/configuracao` (`intervaloRepeticaoMinutos`, 1–60), só o administrador; mudar antecipa as repetições previstas.

## Painel web (Etapa 9; detalhes em `docs/implementacao.md`)

- **Servido pela API** (mesma origem, sem CORS): `Api/Painel/ConfiguracaoDoPainel`.
  - Os arquivos de `wwwroot` (o build) são abertos; `/assets` com cache longo.
  - As **rotas do painel** (lista explícita `Rotas`: `/`, `/entrar`, `/demandas/{n}`, `/encerradas`, `/usuarios`, `/configuracao`) entregam `index.html` sem login. Elas entram no teste das rotas abertas.
  - Rota nova no painel → acrescentar em `App.tsx` **e** em `Rotas`. Não há "pega-tudo": API inexistente continua 404.
- **Cabeçalhos de segurança** em toda resposta (`CabecalhosDeSeguranca`): nosniff, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` e CSP "só a própria origem", sem `unsafe-inline`. Nada de `<style>` ou `<script>` embutido nem CSS-in-JS: estilos em `src/estilos.css`.
- **Estrutura** (`src/centralti-web/src`):
  - `api/` (contratos e cliente);
  - `regras/` (puras e testadas: botões por perfil, textos, volta do login);
  - `sessao/`;
  - `tempoReal/` (conexão e regras dos pop-ups);
  - `comum/` (componentes e `useCarregar`);
  - `telas/`.
- **Visual "vidro" (liquid glass, pedido do usuário em 20/10/2026), no painel e no app, com o azul do Central TI:**
  - fundo em degradê com manchas de luz azul;
  - superfícies translúcidas (`--vidro`, `--vidro-forte`, `--vidro-borda`, `--vidro-desfoque`) com `backdrop-filter`;
  - menu e barra flutuando; cantos de 10 px (botões e campos) e de 18 a 24 px (cartões, modal, entrada);
  - fallback opaco sem `backdrop-filter` e com `prefers-reduced-transparency`;
  - no app, os mesmos tons em `App.xaml`, mas o **pop-up é sólido** (legível sobre qualquer janela) e tem os cantos arredondados pelo DWM;
  - estrutura de console, paleta e textos próprios; tokens em `:root` no `estilos.css`; fonte do sistema.
  - Capturas em `docs/capturas/painel/` e `docs/capturas/app/`.
- O servidor confere tudo; o painel só decide o que mostrar (`regras/acoes.ts`). Toda ação busca um token CSRF novo e manda `chaveIdempotencia`. Horários sempre absolutos, nunca "há X min" pelo relógio do PC (a espera do quadro mostra a duração ao lado, pelo relógio do servidor).
- **Verificação visual do painel:**
  1. banco descartável `centralti_visual`, com a conexão dos user-secrets trocando só o banco, montada em memória e nunca impressa;
  2. dados semeados pela API;
  3. Edge sem janela, aberto **guardando o número do processo** (`Start-Process -PassThru`), com `--remote-debugging-port`, `--ignore-certificate-errors` e um perfil temporário novo;
  4. o REA no modo **conectado** (`capture_browser_scenario` com `mode: connect`), rodando roteiros e capturas. **Sem o REA** (ele pode não conectar): um script Node (WebSocket nativo do Node 24) comandando o Edge pelo protocolo de depuração (CDP): `Target.createBrowserContext` (um contexto de cookies por usuário), `Page.navigate`, `Runtime.evaluate` (campos do React: setter nativo do `value` + evento `input`) e `Page.captureScreenshot`; tela estreita com `Emulation.setDeviceMetricsOverride`. Os dados são semeados por `fetch` com `NODE_TLS_REJECT_UNAUTHORIZED=0` só nesse processo;
  5. ao final, encerrar o Edge pelo número, parar a API e apagar o banco.

## App Windows (Etapa 10; detalhes em `docs/implementacao.md`)

- **Pastas** (`src/CentralTI.Desktop`):
  - `Servidor/`: configuração (`centralti.json`, só https), cliente HTTP (`ClienteDaCentral`: CSRF novo antes de cada ação, `ErroDaApi`/`ErroDeRede`), conexão em tempo real (`ConexaoEmTempoReal`: reconecta sem fim; a cada falha pergunta à API se a sessão acabou) e `Transporte` (cookies só na memória; o certificado de desenvolvimento só no Debug e só em localhost);
  - `Alertas/`: regras puras (`CentralDeAlertas` com as regras do `AlertaDto`, `Silencio`, textos, desfechos, chaves de idempotência, posições dos pop-ups);
  - `Atendimento/SessaoDeAtendimento`: o núcleo sem interface; avisa a tela por eventos, pelo `despachar` (a thread da interface);
  - `Windows/`: instância única, "Iniciar com o Windows", preferências (HKCU), som, ícones, bandeja, janela sem foco, navegador, log de erros;
  - `Telas/`: janela principal, pop-up e o gerenciador dos pop-ups.
- **Sessão:** só atendentes entram no app. O cookie não sobrevive ao fechamento do app; com "Lembrar a senha" (desde 26/10/2026), o app entra sozinho ao abrir (senha cifrada pela DPAPI em `HKCU\Software\CentralTI\Desktop\SenhaCifrada`). Com o app aberto, `GET /sessao` a cada 30 min renova o prazo de 12 h; um 401 fecha os pop-ups e volta ao login.
- **Regra nova de comportamento vai para o núcleo ou para `Alertas/`**, com teste; as telas só aplicam.
- **Testes:**
  - regras puras, cliente HTTP (servidor falso), registro (chave de teste em `HKCU\Software\CentralTI.Testes\<guid>`, apagada no fim), instância única e som em `Desktop.Tests`;
  - o núcleo contra a API real em `IntegrationTests/Desktop`, com `AppDeTeste` (um "PC": `EntrarAsync(login)`, `ApresentacoesDa(n)`, `FechamentosDa(n)`, `Estados`, `Encerramentos`, `Resumos`, `SincronizarAsync` para provar que algo não apareceu, `EsperarAsync(condição)`) e a rede dele (`app.Rede`, `RedeDeTeste`: `CairRede`/`VoltarRedeAsync`, `PerderOProximoPedido`, `PerderAProximaResposta(cairJunto)`, `ContarPedidos`);
  - o laço da `ConexaoEmTempoReal` sem servidor (`ConexaoEmTempoRealTests`: fábrica de WebSocket falsa com `SkipNegotiation`);
  - bandeja, foco, cliques e capturas: verificação manual (abaixo).
- **Verificação manual do app:**
  1. API em Desenvolvimento no ar; `admin` com "Atende demandas" ligado (desligar no fim);
  2. app aberto guardando o número do processo;
  3. UI Automation pelo PowerShell (login com `ValuePattern.SetValue`, inclusive no `PasswordBox`; a senha lida do arquivo, nunca impressa); cliques reais do mouse nos botões, conferindo a janela em foco antes e depois;
  4. capturas com `CopyFromScreen` depois de `SetProcessDPIAware` (esta máquina usa 125%);
  5. no fim: encerrar o app e a API pelo número do processo e **apagar o valor `CentralTI` do `HKCU\...\Run` e a chave `HKCU\Software\CentralTI`** (o app em Debug os cria ao abrir). **Exceção:** se já existiam antes da verificação, são do usuário (ele usa o app de dev; desde 20/10 o `Run` é dele, e o último login era `erik`). Anote-os antes e devolva-os como estavam.
- **Verificação da reconexão** (Etapa 11): de preferência num banco descartável (`centralti_rec`, como o `centralti_visual`), com repetição curta (2 min).
  - Queda de rede do app: **suspender o processo do app** (`NtSuspendProcess`; o servidor derruba a conexão depois de 30 s sem sinal) e fazer as mudanças depois de uns 45 s.
  - Servidor sem resposta: **suspender o processo da API** (o filho `CentralTI.Api.exe` do `dotnet run`).
  - Sempre retome (`NtResumeProcess`).

## Reconexão (Etapa 11; detalhes em `docs/implementacao.md`)

- **Servidor:** `GET /api/demandas/{n}/acoes/{chave}` (`RotasDeDemandas.Acao`) diz se a ação **do próprio usuário** com essa chave foi registrada naquela demanda (`AcaoRegistradaDto`). Chave não usada, de outro usuário ou de outra demanda → 404, sem revelar nada. Todos os perfis.
- **App, a cada conexão aberta** (inclusive a primeira depois do login), no `SessaoDeAtendimento.SincronizarAsync`: consulta a fila, fecha os pop-ups que saíram dela (RN-46) e mostra **um** resumo (`Alertas/ResumoDaConexao`, `Telas/JanelaDeResumo`: "N aguardando atendimento · M com você", sem som, até o OK).
  - Só fecham os pop-ups abertos **antes** da consulta (`CentralDeAlertas.MarcarConsulta`/`FecharForaDaFila`).
  - Nada da queda vira pop-up: o servidor só avisa quem está conectado.
- **Ação sem resposta** (RN-48): `ExecutarAsync(numero, acao, aoFicarSemResposta)` gera a chave (nova a cada clique) e **nunca reenvia**. Sem resposta, espera a conexão e confere pela chave; se não foi registrada, o desfecho vem do estado atual da demanda (`DesfechoDaAcao.NaoRegistradaComADemanda`).
- **Suspensão** (REC-06): `SystemEvents.PowerModeChanged` (Resume) → `AoRetomarDaSuspensao` → `ConexaoEmTempoReal.ForcarReconexao`.
- **Laço da conexão:** depois de pedida a parada, **qualquer** erro encerra o laço (não só `OperationCanceledException`).

## Encerradas (Etapa 12; detalhes em `docs/implementacao.md`)

- `GET /api/demandas/encerradas` (todos os perfis): `de`/`ate` (ISO com fuso; período do encerramento, início incluído e fim excluído), `status`, `responsavel`, `solicitante`, `busca`, `pagina` (50 por página). Devolve `total`, `somaDoValor` (de todas as encontradas) e as demandas, das mais recentes para as mais antigas. `GET .../encerradas/responsaveis` alimenta o filtro.
- A página é cortada no banco e só depois os nomes são juntados; a ordem é refeita pela posição. `%` e `_` da busca são texto (escape do LIKE).
- Painel: `/encerradas`, filtros no endereço (voltar do detalhe mantém a consulta); regras em `regras/encerradas.ts`.
- Testes: `Demandas/EncerradasTests`, banco próprio do grupo, semeado uma vez e só lido (totais exatos).

## Ajustes de 26/10/2026 (pedidos pelo usuário; `docs/decisoes-pendentes.md` §00.1 prevalece)

- **Empresa** no lugar de "setor/local": coluna `empresa`, `empresa` no JSON, "Informe a empresa.".
- **"Não consigo pegar" saiu** (rota, app, painel). O tipo de evento `NAO_CONSIGO_PEGAR` continua só para os eventos antigos.
- **Valor e solução ao concluir** (`PedidoDeConclusao.Valor`/`Solucao`, opcionais; colunas `valor`/`solucao`; `ck_demandas_conclusao`: só a concluída tem). Ficam também no evento CONCLUSAO. Diálogos das ações em `comum/AcoesDaDemanda.tsx` (detalhe e quadro).
- **Ocupado** (tem demanda em atendimento) não recebe alertas: filtro no `DestinatariosAsync`. Depois do aceite, `AtendenteOcupado` vai para os PCs de quem assumiu: o app fecha todos os pop-ups, o painel limpa os avisos. Na reconexão com algo "com você", o app também fecha tudo.
- **Fileira de pop-ups** (`PosicoesDosPopups`: uma coluna; os que não cabem esperam a vez no `GerenciadorDePopups`) e **barra** `Telas/BarraDosAlertas` com "Não pegar todos" (`SessaoDeAtendimento.NaoPegarTodosAsync`).
- **Lembrar a senha** (app, `Windows/SenhaLembrada`, DPAPI direta; tenta de novo a cada 15 s sem resposta; esquece se recusada e em "Sair da conta") e **Manter conectado** (painel, `PedidoDeLogin.ManterConectado`: cookie persistente de 30 dias deslizantes).
- **Quadro** (`telas/Fila.tsx`, `regras/quadro.ts`): HTML5 drag and drop; Aguardando → Em atendimento = assumir; Em atendimento → Aguardando = devolver; → Concluídas = concluir; lixeira = cancelar. Os botões continuam.
- **Últimos ajustes antes do uso (noite de 26/10/2026):**
  - `Modal` foca o campo com `data-autofocus` depois do `showModal` (antes o foco ia para o "×"); `Campo` com `autocomplete="off"` por padrão;
  - **cor da ação = cor do estado de destino**, no painel (`DescricaoDasAcoes.estilo`: `primario`, `sucesso`, `aviso`, `perigo`, `neutro`, `adiar`) e no app (`BotaoPrincipal`, `BotaoNeutro`, `BotaoAdiar`); colunas do quadro com a cor do estado;
  - linha do tempo: títulos e agrupamento dos "Não pegar" repetidos em `regras/linhaDoTempo.ts` (`tituloDoEvento`, `agruparEventos`);
  - texto suave #3F4B5E (painel e app); resumo da fila em etiquetas coloridas;
  - app: barra azul com sino; pop-up 380 × 300 (`GerenciadorDePopups.Tamanho`).
  - **Cartão inteiro clicável** na fila e nas cobranças (27/10/2026, `abrirAoClicar` em `comum/Componentes.tsx`): menos botões, links, caixas e seleção de texto.
  - **Cartão arrastável com botão dentro:** use `useArrasteDoCartao` (arraste só fora dos controles). Sem ele, um tremor de alguns pixels no clique arrasta o cartão e o clique se perde. Cobranças também têm arrastar e soltar; botão de avançar verde.
  - **Sem faixas coloridas** (o usuário não gostou, 27/10/2026): no quadro, cada coluna tem o símbolo do estado num quadrado suave (`simbolo-do-estado`) e o contador sólido na cor do estado; cartões, aviso e pop-up sem faixa.

## Cobrança das concluídas (27/10/2026; detalhes em `docs/implementacao.md`)

- `EtapaDaCobranca` (`ACobrar` → `CobrancaRealizada`; "Fiz cobrança" saiu no mesmo dia, migração `CobrancaSemFizCobranca`) na coluna `cobranca` da demanda (`ck_demandas_cobranca`: toda concluída tem, nenhuma outra tem). Concluir põe em `ACobrar`.
- `POST /api/demandas/{n}/cobranca` (política `Cobrar` = `Permissoes.PodeCobrar`: recepção e administrador; `versao`, `etapa`, `chaveIdempotencia`), pelo mesmo caminho das transições: sobe a versão, evento `COBRANCA` (`cobranca` na linha do tempo), `DemandaAlterada`.
- Encerradas aceitam `?cobranca=<etapa>`; a tela `/cobrancas` (menu da recepção e do administrador) faz uma consulta por coluna.
- Aviso `NovaCobranca` a cada conclusão, para o grupo `HubDaCentral.GrupoDaCobranca` (quem cobra, pelo perfil do banco ao conectar); o painel não mostra a quem concluiu (`regras/cobranca.ts`), toca duas notas (`tempoReal/som.ts`, Web Audio; só depois de um clique na página) e mostra o aviso pequeno em vidro (`AvisosDeCobranca`, 12 s).
- Testes: `Demandas/CobrancaTests`; `ConexaoDeTeste.CobrancasDa(n)`.

## Correção, local e contato (19/12/2026; detalhes em `docs/implementacao.md`)

- `Demanda.Local` (até 120) e `Demanda.Contato` (até 60), opcionais, da criação ao `AlertaDto` (pop-up: `TextosDoAlerta.LocalEContato`, pop-up 380 × 320).
- `POST /api/demandas/{n}/editar` (`PedidoDeEdicao`, política `Editar` = `Permissoes.PodeEditar`: recepção e administrador; `PermissoesDto.Editar`): substitui todos os dados de uma vez, só aguardando ou em atendimento, com versão e chave, pelo caminho das transições. Evento **EDICAO** com `alteracoes` (campo, de, para). **Não alerta** (só `DemandaAlterada`); não muda estado, responsável nem `proximo_alerta_em`. Painel: `CorrigirDemanda` em `telas/NovaDemanda.tsx`, `regras/acoes.podeCorrigir`.
- **Espera no quadro:** `FilaDto.Agora` (relógio do servidor; RN-07). `regras/espera.ts`: "desde 14:32 · 12 min"; aguardando há 15 min ou mais fica destacado. Fora do quadro, os horários continuam só absolutos.
- Testes: `Demandas/CorrecaoTests`, `RepeticaoTests.Correcao_nao_alerta_...`.
- **O Local saiu do formulário** (19/12/2026, à noite, §00.3): a coluna, a API e o pop-up do app continuam (opcional); a correção devolve o local que a demanda já tinha; o painel só mostra o local de demandas antigas.

## Visual premium e (!) (19/12/2026, à noite; §00.3; detalhes em `docs/implementacao.md`)

- **Nenhum texto de explicação fixo** embaixo de títulos, janelas ou campos: use `Dica` (o (!) com balão, `comum/Componentes.tsx`). Tela: `CabecalhoDaTela({ titulo, dica, acoes })`; janela: `Modal` com `dica`; campo: a `ajuda` do `Campo` já vira (!) ao lado do rótulo. Ícone perto da borda direita: `lado="esquerda"`. Mensagens de erro e o aviso curto do cancelar continuam em texto.
- O balão fechado é `display: none` (com `visibility: hidden` ele criava barras de rolagem perto das bordas). Dentro de `.cartao` (`overflow: hidden`), o balão é cortado: só use (!) em cartão que tenha altura para ele ou com `overflow: visible` (como o resumo da encerrada).
- **Encerradas:** barra única (busca com espera de 400 ms e `replace`, responsável, `Periodos`/`datasDoPeriodo`/`periodoDosFiltros`, status em botões, `temFiltro`); sem filtro de solicitante (a busca cobre). Linha inteira clicável (`abrirAoClicar` no `tr`).
- **Detalhe:** `ResumoDoEncerramento` (tempos por `espera.minutosEntre`, horários do servidor), `Dado` com ícone, `Voltar` (volta no histórico se veio do painel; senão, à fila).
- Peças comuns: `Avatar` (iniciais), `.simbolo` (ícone em quadrado suave no cabeçalho dos cartões), rótulos pequenos com `--rotulo-tamanho`/`--rotulo-espaco`, `--brilho-vidro`, `--sombra-cartao`, chips (`.chip[aria-pressed]`), `.segmentado`. Botão principal dos diálogos à direita (`row-reverse`).
- Capturas novas em `docs/manual/capturas/` (as mesmas do manual).

## Implantação (Etapa 13; detalhes em `docs/implementacao.md` e `docs/instalacao-servidor-windows.md`)

- **Servidor:** serviço do Windows (`AddWindowsService`, nome `CentralTI`, conta virtual `NT SERVICE\CentralTI`), autocontido. Em Produção:
  - `appsettings.Production.json`, gravado pelo instalador: Kestrel com o certificado (`Subject`/`Store`/`Location`) e `ProtecaoDeDados:Pasta`;
  - **sem `ProtecaoDeDados:Pasta`, não sobe** (`ProtecaoDeDados.ExigirEmProducao`); as chaves ficam na pasta, cifradas pela DPAPI da conta do serviço (REC-05);
  - a conexão fica no ambiente do serviço (registro `HKLM\...\Services\CentralTI`, valor `Environment`), nunca em arquivo;
  - avisos e erros no Visualizador de Eventos (origem `CentralTI`, `Logging:EventLog`).
- **Migrações em produção:** executável do `dotnet-ef migrations bundle` (não o script idempotente: as migrações têm SQL escrito à mão), com a conexão só no ambiente do processo.
- **Scripts em `deploy\`** (só ASCII): `publicar.ps1` → `artefatos\CentralTI-servidor(.zip)` e `CentralTI-app(.zip)`; `servidor\instalar-servidor.ps1` (instala e atualiza; `-PrepararBanco` cria o usuário sem CREATEDB e o banco); `backup.ps1`, `restaurar-backup.ps1`, `criar-administrador.ps1`; `app\instalar-app.ps1` (por usuário, cria o `Run` já na instalação: CA-24).
- **Testes:** `ProtecaoDeDadosTests` (`FabricaApi(..., outrasConfiguracoes: ...)`), `LatenciaTests` (NF-01, 50 atendentes). Para testar o pacote sem administrador: as funções de `deploy\servidor\comum.ps1` num banco descartável e o `CentralTI.Api.exe` publicado em Produção com o certificado de dev (`Location: CurrentUser`).

## Ambiente local de desenvolvimento

- PostgreSQL 18.6 como serviço `postgresql-x64-18`, porta 5432. Superusuário `postgres`; a senha está em `%USERPROFILE%\.centralti\postgres-dev-superusuario.txt`. **Nunca imprimir, logar nem commitar senhas ou strings de conexão.**
- Usuário da aplicação `centralti_app`, banco `centralti`. Conexões ficam nos **user-secrets** (`centralti-api`: `ConnectionStrings:CentralTI`; `centralti-testes`: `Testes:ConexaoBase`). No servidor: variável de ambiente `ConnectionStrings__CentralTI`, e o usuário **sem** CREATEDB.
- Administrador de desenvolvimento no banco `centralti`: login `admin` (id 1, **sem** "Atende demandas"), senha em `%USERPROFILE%\.centralti\admin-dev-senha.txt`. O `adminv` (id 4, "Administrador da verificacao") entrou por engano em 19/12/2026 e está **desativado**; o evento 170 (`USUARIO_CRIADO`) é dele.
- Dados do banco de dev (**limpo em 19/12/2026 a pedido do usuário**; backup do que havia em `%USERPROFILE%\.centralti\backup-centralti-antes-da-limpeza-2026-12-19.dump`):
  - só o `admin` (id 1, sem "Atende demandas"), nenhuma demanda; os antigos `ERIK`, `recepcao` e `adminv` e as demandas de teste não existem mais. O que o usuário criar daqui em diante é dele: não mexa;
  - o app de dev do usuário ainda guarda `UltimoLogin = erik` (conta que não existe mais): ao abrir, o login será recusado e a senha lembrada esquecida;
  - intervalo de repetição 5;
  - migrações aplicadas: `Inicial`, `VersaoDaDemanda`, `ProximoAlerta`, `EmpresaNoLugarDoSetorLocal`, `ValorESolucaoNaConclusao` (26/10/2026; o setor/local antigo virou a empresa) e `CobrancaDaConclusao` (27/10/2026; as concluídas que existiam entraram em "A cobrar") e `CobrancaSemFizCobranca` (27/10/2026) e `LocalContatoECorrecao` (19/12/2026; local e contato vazios nas demandas que já existiam);
  - as ações de atendente são verificadas pelos testes de integração; na verificação manual, prefira um banco descartável com usuários próprios. No banco de dev, ligar "Atende demandas" no `admin` e desligar no fim.
- Testes de integração criam um banco `centralti_teste_<guid>` por execução e o apagam ao final (conferir que sobram 0).
- Segurança: a API não sobe sem conexão configurada; mensagens de erro não podem expor credenciais.

## Armadilhas já encontradas

- **Scripts `.ps1` só em ASCII** (ou UTF-8 com BOM): o Windows PowerShell 5.1 lê arquivo sem BOM como ANSI e quebra com acentos.
- `dotnet user-secrets set` não lê JSON pela entrada padrão no PS 5.1; o script de dev grava direto em `%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json`. `dotnet user-secrets init` desformata o `.csproj` — conferir depois.
- Downloads da CDN da EnterpriseDB davam 403 pelo winget: baixar direto e conferir SHA-256 + assinatura antes de instalar.
- Shell: PowerShell 5.1 (sem `&&`); o Bash do Git também está disponível. Saída do `psql` no Windows termina em `\r`: use `tr -d '\r'`.
- **Testes de integração:** use `BancoDeTestes.BancoMigradoCompartilhadoAsync()` e isole os dados (ex.: logins com sufixo único). Criar um banco por teste deixa a suíte lenta e faz o `DROP DATABASE` estourar o tempo. `CriarBancoMigradoAsync()` só quando o teste precisar de banco intocado.
- Testes de restrição conferem **SQLSTATE e nome da restrição**. `ON DELETE RESTRICT` responde **23001** (não 23503); as triggers do histórico também usam 23001, com a mensagem "somente acrescimo".
- SQL bruto nos testes: execute pelo Npgsql. O EF interpreta `{}` como marcador de parâmetro, e o analisador EF1002 barra `SqlQueryRaw` com interpolação (use `SqlQuery` com `FormattableString`).
- O índice `lower(login)` e as triggers do histórico estão escritos à mão na migração `Inicial`. Se recriar a migração, **reacrescente-os**.
- **PS 5.1 canalizando texto para programa .NET** manda um BOM (U+FEFF) no início, e nem o `Trim()` o remove. O comando `criar-administrador` já o descarta; qualquer leitura nova de stdin deve fazer o mesmo.
- **PS 5.1 como cliente HTTP** (verificação manual):
  - não confia no certificado de dev; use um callback compilado com `Add-Type` (callback em scriptblock falha) e não instale o certificado;
  - string do `Get-Content` vira objeto no `ConvertTo-Json`: use `[IO.File]::ReadAllText`;
  - `-WebSession` guarda os cabeçalhos da chamada anterior: limpe `$sessao.Headers`.
- Em Desenvolvimento, pedido malformado vira `BadHttpRequestException`. O tratador de erros a mantém em 400; teste com `RouteHandlerOptions.ThrowOnBadRequest = true` para cobrir esse caminho.
- **Prove que um teste novo pega a falha:** desligue a proteção temporariamente e veja o teste falhar. Na Etapa 4 isso revelou um teste que passava sem testar nada.
- Nos testes, todo login grava `LOGIN_SUCESSO` com o `usuario_id` de quem entrou: ao contar eventos de um autor, filtre pelo tipo.
- Mensagens com números: formate em pt-BR explicitamente (`string.Create(CultureInfo.GetCultureInfo("pt-BR"), ...)`), nunca pela cultura do servidor.
- **Teste que falha uma vez e não se repete é defeito, não azar.** Na Etapa 6, uma falha única do CONC-05 era a ordem das conferências (permissão antes do estado gerava 403 em vez de 409). Procure o caminho que depende da ordem e escreva o teste determinístico dele.
- Numa prova por mutação, confira "0 Erro(s)" no build: se a mudança não compilar, os testes rodam com os binários antigos e "passam". `if (false)` não compila (código inalcançável é aviso, tratado como erro).
- **Ao restaurar o arquivo depois de uma mutação, faça `touch` nele.** Restaurado com `mv`/`cp -p` do backup, ele volta com uma data anterior à da compilação mutada, e o MSBuild continua usando o binário mutado. No fim, rode a suíte inteira com build completo.
- `MapGroup(...)` + `MapPost("")` gera o padrão de rota com barra final (`"/api/demandas/"`).
- PS 5.1: POST sem corpo sai com `Content-Type: application/x-www-form-urlencoded` → 415 numa rota com corpo JSON opcional. Mande `{}`.
- Migração que acrescenta coluna com CHECK: confira o `defaultValue` gerado (o EF põe 0) contra a restrição, senão as linhas existentes quebram a migração.
- Restrição nova sobre dados que já existem (ex.: `ck_demandas_proximo_alerta`): corrija os dados com `migrationBuilder.Sql` **antes** do `AddCheckConstraint`. Ajuste também os testes e ajudantes que gravam direto no banco (`DemandasDeTeste`, `RestricoesDoBancoTests`).
- **SignalR, `StartAsync` do cliente:** termina na resposta do handshake, **antes** de o `OnConnectedAsync` do hub terminar. Nos testes, `ConexaoDeTeste.AbrirAsync` espera a resposta de uma chamada; o servidor só lê as mensagens do cliente depois do `OnConnectedAsync`.
- **Mensagens de tempo real nos testes:** chegam depois do fim da requisição HTTP. Antes de contar o que chegou (inclusive o "antes"), sincronize com a barreira.
- **Agendador nos testes:** a verificação processa todas as demandas do banco, inclusive as de testes anteriores, que continuam repetindo. Confira por demanda, e só no horário em que ela vence.
- **Horário em JSON** (dados de evento) tem 100 ns; no banco, microssegundos. Para o mesmo horário ir aos dois, arredonde antes (`EmMicrossegundos`).
- **`jsonb` reordena as chaves** (as mais curtas primeiro): `{"de": 5, "para": 2, "chave": ...}`.
- **PS 5.1 + `ClientWebSocket`** (verificação manual do tempo real):
  - cancelar um `ReceiveAsync` derruba o WebSocket: espere com `Task.Wait(ms)` e reaproveite a leitura pendente;
  - as mensagens SignalR terminam em `0x1e`.
- C#: spread (`..`) não vale em `new[] { }`; use `T[] x = [.. a, b]`. `Assert.All(lista, Assert.Empty)` é ambíguo; use `r => Assert.Empty(r)`.
- **CSS do quadro:** `.quadro .linha-da-demanda` define o fundo; um modificador do cartão precisa do mesmo prefixo (`.quadro .linha-da-demanda--x`), senão perde.
- **Verificação com o Playwright (MCP):** ele cria `.playwright-mcp\` na raiz do projeto; apague no fim.
- **Proxy do Vite 8 (`http-proxy-3`) e o hub:** o evento `proxyReq` dispara tarde demais para trocar cabeçalhos. Use `changeOrigin: true` (Host) **e** `headers: { origin: api }`: o hub compara o `Origin` com esquema + Host do pedido.
- **Nunca `taskkill /IM msedge.exe`:** encerra todos os Edge do usuário. Abra o navegador de verificação guardando o número do processo e encerre só ele (`taskkill /PID <n> /T /F`).
- **Edge reaberto com o mesmo perfil restaura a sessão** (cookie de sessão volta com as guias): perfil novo a cada verificação.
- **REA, modo conectado:** o tamanho emulado só recorta a captura, não muda o layout. Ajuste a janela do Edge (1392 × 1034 dá uma área de 1366 × 860). O Edge sem janela não desce de cerca de 500 px de largura. O modo `launch` com o Edge travou: use o conectado.
- **Resultado do REA grande demais** vira arquivo em `tool-results`: a captura está em base64 no campo `data_base64`; extraia para PNG e abra.
- **Volta depois do login:** aceite só caminhos que começam com `/`, e nunca `//` nem `/\` (os navegadores tratam os dois como outro site).
- Mutação no painel com Vitest: uma variável não declarada quebra tudo por outro motivo (erro de execução). Faça a mutação que compila e falha pelo motivo certo.
- **Nunca canalizar o `dotnet test` para um comando que pode falhar** (`| grep | sed`): o pipe quebrado mata a suíte no meio e deixa bancos `centralti_teste_*`. Grave a saída num arquivo e filtre depois.
- O executável de testes do xUnit v3 filtra com `-class`, `-namespace` e `-method` (não `--filter-...`).
- **App WPF:**
  - `UseWPF` + `UseWindowsForms`: os usings implícitos `System.Windows.Forms` e `System.Drawing` foram removidos no `.csproj` (nomes repetidos com o WPF). Nos arquivos da bandeja, importe-os explicitamente;
  - `LibraryImport` exige `AllowUnsafeBlocks`;
  - com o app aberto, o build do `CentralTI.Desktop` também trava (MSB3027): feche o app antes de compilar;
  - abrir o app em Debug grava o valor `CentralTI` em `HKCU\...\Run` e a chave `HKCU\Software\CentralTI`: apague depois de cada verificação;
  - no Windows 11, o ícone de um app novo fica na área de **ícones ocultos**. Pela UI Automation: invocar o botão "Mostrar ícones ocultos"; o nome do ícone é "Central TI <dica>";
  - `CornerRadius="999"` não faz pílula no WPF (deforma): use o raio da metade da altura;
  - **antes de abrir o app numa verificação, confira se já há um aberto** (`Get-Process CentralTI.Desktop`): pode ser do usuário. A instância única faz a nova só reabrir a janela dele.
- **PowerShell não diferencia maiúsculas nos nomes de variável:** um parâmetro `$Login` e uma variável `$login` são a mesma.
- **O usuário pode estar no computador durante a verificação manual** (na Etapa 11 ele clicou nos pop-ups do app da verificação).
  - Antes de cada clique real, confira qual janela está sob o cursor (`WindowFromPoint` + `GetAncestor`).
  - Janela de teste sempre no topo: aberta por um processo em segundo plano, ela nasce **atrás** das outras, e o clique cai no programa do usuário.
  - No relatório, separe o que foi seu do que foi dele (o histórico diz quem fez o quê e quando).
- **Foco (CA-25):** o clique num pop-up passa o foco para ele quando a janela em foco já é do próprio app. Para provar que ele não rouba o foco, ponha em foco uma janela **de outro processo**, com um clique real nela.
- **Laço com parada:** o erro de uma tentativa interrompida pela parada nem sempre é `OperationCanceledException`. O `HttpClient` converte; o SignalR (`StartAsync`, fábrica de WebSocket) não. Use `catch (Exception) when (token.IsCancellationRequested)`.
- **PowerShell, parâmetro tipado e variável local com o mesmo nome em outra caixa** (`$SenhaDoPostgres` SecureString e `$senhaDoPostgres` texto) são a mesma variável: a atribuição falha e **a mensagem de erro mostra o valor** (vazou a senha do `postgres` de dev na Etapa 13). Nunca reaproveite o nome de um parâmetro.
- **Configuração dos testes (`WebApplicationFactory`) só chega na montagem do servidor**, depois do registro dos serviços no `Program`: o que depende dela deve ser lido nas opções (`AddOptions<T>().Configure<IConfiguration>`), não em `builder.Configuration`.
- `CA1416` não aceita a conferência de plataforma fora de um lambda: prefira configuração (ex.: `Logging:EventLog:SourceName`) ou confira dentro do lambda.
- **CHECK com `IN` e coluna que pode ser nula:** `NULL IN (...)` dá "desconhecido", e o CHECK **aceita**. Escreva `col IS NOT NULL AND col IN (...)` (achado em `ck_demandas_cobranca`).
- **App, sincronizações que se cruzam:** a da primeira conexão pode responder depois da reconexão; o núcleo descarta a superada (`_sincronizacoes`). Para testar respostas fora de ordem: `RedeDeTeste.SegurarAProximaResposta(filtro)` devolve o que libera a resposta.
- **Texto com `\f`, `\n`... num script Python de edição** (sem `r''`) vira caractere de controle no arquivo (aconteceu num `.csproj`).
- **App de dev aberto pelo "Iniciar com o Windows"** (valor `Run` do usuário) trava o build: feche-o pelo número do processo, preserve o registro dele e avise no relatório.
- **PowerShell e `DbConnectionStringBuilder`:** `$b.ConnectionString = $c` **não** chama a propriedade: o objeto é um dicionário, e o PowerShell grava uma chave "ConnectionString". A troca de banco falha calada, e a API cai no banco de dev (em 19/12/2026, isso criou o `adminv`, id 4, no `centralti`; ele foi desativado). Use `$b.set_ConnectionString($c)` e, antes de gravar qualquer coisa, confira que a string montada contém o banco descartável.
- **CSS, especificidade:** `.tabela th, .tabela td` vence uma classe solta como `.tabela__numero`; use o mesmo prefixo (`.tabela .tabela__numero`), como no quadro.
- **Senha lembrada do usuário** (`SenhaCifrada` do `erik`): abrir o app de dev contra outra API (banco descartável) faz ele tentar entrar sozinho, ser recusado e **apagar a senha**. Antes: `reg export HKCU\Software\CentralTI` para o scratchpad e tirar a `SenhaCifrada`; no fim, apagar a chave, `reg import` e apagar a exportação.

## Regras de negócio congeladas (resumo; fonte: `docs/decisoes-pendentes.md` seção 00 e `docs/especificacao-funcional-mvp.md` v0.3)

- **Perfis:** Recepção, Técnico, Administrador (**um perfil por usuário**). Administrador tem "Atende demandas: Sim/Não"; se Sim, recebe alertas e assume como técnico. **Recepção nunca recebe alertas.**
- **Quem cria demandas:** a recepção, no dia a dia; o administrador também pode (privilégio). Técnico não cria.
- **Demanda:** identificador, título, descrição (opcional), solicitante (texto livre), **empresa (obrigatória; era "setor/local" até 26/10/2026)**, **local e contato (opcionais, desde 19/12/2026)**, status, responsável, autor, datas, histórico. **Não existe prioridade** (nenhum campo, nível, cor ou filtro). **Correção da demanda** (desde 19/12/2026): recepção e administrador corrigem os dados enquanto ela está em aberto, sem novo alerta; fica no histórico (EDICAO).
- **Estados:** Aguardando atendimento → Em atendimento → Concluída; Cancelada; e Em atendimento → Aguardando (devolução). **Concluída e Cancelada são finais; sem reabertura; sem exclusão física.**
- **Assumir:** botão ASSUMIR, evento de histórico **ACEITE**. Primeiro aceite confirmado pelo servidor vence, via `UPDATE ... WHERE status='AguardandoAtendimento'` atômico; quem perde vê "já foi assumida por {nome}". Dois responsáveis nunca.
- **Alertas** (os atendentes ativos **e livres**: quem tem demanda em atendimento não recebe, desde 26/10/2026, e volta na próxima repetição depois de concluir): ações **Assumir · Não pegar · Lembrar em 1 hora** ("Não consigo pegar" saiu em 26/10/2026). "Não pegar" é um registro individual daquela demanda e **não impede alertas posteriores**. "Lembrar em 1 hora" suspende só aquele técnico por 60 min (relógio do servidor). **Repetição** a cada N min (padrão 5, 1–60, configurável só pelo administrador), sem limite; antes de alertar, o servidor reconfere o estado (não alertar se assumida/concluída/cancelada). Devolução à fila alerta de novo todos os livres, inclusive o técnico anterior, e descarta os "Lembrar em 1 hora".
- **Quem faz o quê:** concluir = responsável, recepção ou administrador (registrar quem executou). **Devolver à fila e cancelar = recepção ou administrador** (técnico não devolve; avisa a recepção). Motivo opcional. Sem transferência entre técnicos, sem reserva, sem estados de espera.
- **Reconexão:** sincronizar estado atual e mostrar **um único resumo** (X aguardando, Y com você), qualquer que seja a duração da queda; sem duplicar ações (chave de idempotência) nem aceite inconsistente.
- **App WPF:** bandeja; fechar a janela mantém na bandeja, "Sair" encerra; iniciar com o Windows (opção, padrão ligado, `HKCU\...\Run`); instância única por usuário do Windows (mutex com SID); pop-up próprio simples sem roubar o foco ("NOVA DEMANDA", solicitante, empresa, título, 3 botões), numa **fileira** no canto (os que não cabem esperam), com a barra **"Não pegar todos"**; ao assumir, os outros fecham; **som obrigatório** + "Silenciar por 1 hora"; clicar no conteúdo abre a demanda no navegador padrão. Painel web: pop-up **silencioso** em nova demanda (só link).
- **Painel web:** a fila é um **quadro com arrastar e soltar** (a lixeira cancela; não há exclusão); recepção/admin (criar, fila, quem assumiu, devolver, concluir, cancelar, consultar encerradas); técnico (suas demandas, fila, 3 ações, concluir, histórico); ao concluir, **valor (R$) e como foi resolvido, opcionais**; admin (tudo da recepção + usuários, intervalo de repetição, "Atende demandas"). **Consulta de encerradas:** período, status, responsável, solicitante, busca, total — sem BI.
- **Login:** contas locais; **senha mínima de 5 caracteres** (era 8; 27/10/2026); **sem bloqueio por tentativas, por enquanto** (decidido em 19/10/2026). Desde 26/10/2026: "Lembrar a senha" no app (DPAPI) e "Manter conectado" (30 dias) no painel.
- **Histórico/auditoria:** somente acréscimo (trigger no banco recusa UPDATE/DELETE); cada evento com tipo, demanda, usuário (nome e perfil no momento), data/hora do servidor, estado anterior/novo, dados. Tipos: CRIACAO, ACEITE, NAO_PEGAR, NAO_CONSIGO_PEGAR, LEMBRAR_1H, DEVOLUCAO, CONCLUSAO, CANCELAMENTO + administrativos (login, usuário, configuração). Senhas com hash seguro; sessão por cookie; autorização por perfil no servidor; anti-CSRF.
- **Fora do MVP:** prioridade, chat, portal externo, WhatsApp, e-mail, SLA, escalonamento, balanceamento, limite de demandas, presença/pausa, reserva, transferência, reabertura, estados de espera, base de conhecimento, relatórios avançados/BI, integrações externas, Active Directory, app mobile, multi-empresa, automações.

## Banco (criado na Etapa 3, versão da demanda na Etapa 6, repetição prevista na Etapa 8; detalhes em `docs/implementacao.md`)

Entidades em `src/CentralTI.Domain/Entidades`, mapeamentos em `src/CentralTI.Infrastructure/Persistence/Mapeamento`, migração em `Persistence/Migrations`. Tabelas em português, colunas em snake_case, enums como texto; o tipo de evento é gravado como código (`ACEITE`, `NAO_PEGAR`…; mapa em `Domain/Entidades/CodigosDeEvento`).

`usuarios` (só o Administrador pode ter `atende_demandas`; login único sem diferenciar maiúsculas) · `demandas` (id = número; `versao` ≥ 1, sobe a cada transição — migração `VersaoDaDemanda`; CHECK: Aguardando ⇒ sem responsável; Em atendimento/Concluída ⇒ com responsável e `assumida_em`; Concluída/Cancelada ⇒ `encerrada_em` e `encerrada_por_id`; Aguardando ⇔ `proximo_alerta_em` preenchido — migração `ProximoAlerta`; FKs `RESTRICT`) · `alertas_tecnico` ("Lembrar em 1 hora": PK (demanda_id, tecnico_id), lembrar_ate; gravado com `ON CONFLICT`, apagado pelo agendador ao vencer e pela devolução) · `historico_eventos` (triggers recusam UPDATE/DELETE/TRUNCATE; `chave_idempotencia` única; `dados` jsonb objeto) · `configuracoes` (`IntervaloRepeticaoMinutos`, padrão 5, alterado pelo administrador). "Alterar responsável" não existe como operação: o responsável só muda por Assumir ou Devolver.

## Documentos (`docs/`)

- **Vigentes para implementar:** `especificacao-funcional-mvp.md` (v0.3: RN-01…RN-55, CA-01…CA-33), `plano-de-testes-mvp.md` (v0.3; critérios de saída: todos os P1 aprovados, 1.000 repetições de disputa sem dois responsáveis), `arquitetura-proposta.md` (decisão: .NET + React), `decisoes-pendentes.md` (seção 00 prevalece sobre todas), `implementacao.md` (diário).
- **Fase 1 (referência do TomTicket, não editar):** `referencia-tomticket-web.md`, `referencia-tomticket-desktop.md`, `catalogo-de-telas-e-componentes.md`, `mapa-de-fluxos.md`, `regras-e-comportamentos.md`, `evidencias-e-limitacoes.md`. Mencionam prioridade e outras coisas que **não** valem para o nosso produto. Os Termos de Uso do TomTicket vedam engenharia reversa e obras derivadas: usar só como referência de organização, nunca copiar código, visual ou textos. Revisão jurídica (J1) segue pendente.
- **Pendências restantes:** Q30 (volume, só para testes de carga) e J1 (jurídico).

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- When graphify-out/graph.json exists, run `graphify query "<question>"` before your first grep, search or source-file read for a codebase question, and put this rule in every subagent prompt that explores code. Read raw files only for lines the graph or an earlier read already located. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).
- A committed graphify-out/graph.json is rewritten whole on every build, so a large diff to it in a pull request is expected. Do not flag it as churn or suggest skipping the graph rebuild or its hooks.
