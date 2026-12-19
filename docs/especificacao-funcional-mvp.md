# Especificação funcional — MVP (v0.3)

> **v0.3 — 18/10/2026 — alinhada às decisões congeladas da Fase 3 (implementação aprovada).** Substitui a v0.2 (mudanças em §13).
>
> **Princípio do MVP:** Recepção cria → técnico recebe alerta → técnico assume → atendimento acontece → atendimento é concluído. O que não melhora diretamente esse fluxo fica para uma fase posterior. [Diretriz]
>
> **Marcadores de origem:**
> - **[Fase 3]**: decisão congelada no início da implementação; prevalece sobre todas as outras.
> - **[Diretriz]**: diretriz de simplificação.
> - **[AT n] [APP n] [ARQ n] [N n]**: decisões anteriores ainda válidas ([decisoes-pendentes.md](decisoes-pendentes.md)).
> - **[Simples · Sn]**: escolhido pela regra "na dúvida, a solução simples"; lista para aprovar em bloco no §12.
> - **[Confirmar Cn]**: usado na v0.2; todas as confirmações foram resolvidas na Fase 3 (§12.1).

## 1. O produto

| Quem | Situação | Ação no sistema |
|---|---|---|
| Recepção | "Tenho uma solicitação de atendimento." | **Cria** a demanda |
| Técnico | "Chegou uma solicitação." | **Recebe o alerta** |
| Técnico | "Vou atender." | **Assume** |
| Técnico | "Não vou atender agora." | **Não pegar** · **Não consigo pegar** · **Lembrar em 1 hora** |
| Sistema | "Ninguém assumiu." | **Continua alertando** |
| Técnico ou recepção | "O atendimento terminou." | **Conclui** |
| Recepção | "Esse técnico não pode continuar." | **Devolve à fila** |
| Recepção ou administrador | "Essa demanda não é mais necessária." | **Cancela** |

## 2. Perfis e permissões

| Regra | Descrição | Base |
|---|---|---|
| RN-01 | Cada usuário tem **um** perfil: Recepção, Técnico ou Administrador | [N9] |
| RN-02 | **Atendente** = Técnico, ou Administrador com "Atende demandas: Sim" no cadastro. O atendente recebe os mesmos alertas e usa as mesmas ações do técnico, sem lógica especial nem perfil separado | [Diretriz Q02, Fase 3] |
| RN-03 | Toda permissão é verificada **no servidor** | [ARQ4] |
| RN-04 | A recepção **nunca** recebe alertas | [AT1, N9] |

✔ permitido · ✘ proibido

| Ação | Recepção | Técnico | Administrador | Base |
|---|---|---|---|---|
| Ver o painel (aguardando e em atendimento) e o histórico das demandas | ✔ | ✔ | ✔ | [ARQ1]; [Simples · S18] |
| Criar demanda | ✔ | ✘ | ✔ | [N7; Fase 3: o administrador faz tudo o que a recepção faz] |
| Receber alerta · Assumir · Não pegar · Não consigo pegar · Lembrar em 1 hora | ✘ | ✔ | ✔ se "Atende demandas" | [AT1, Diretriz Q02] |
| Concluir | ✔ qualquer demanda em atendimento | ✔ só as que assumiu | ✔ qualquer | [Diretriz, Fase 3] |
| Devolver à fila | ✔ | ✘ | ✔ | [Diretriz Q32, N5, Fase 3] |
| Cancelar | ✔ | ✘ | ✔ | [Diretriz Q06] |
| Silenciar o som · Iniciar com o Windows (no próprio app) | — | ✔ | ✔ se atendente | [N14, APP3] |
| Gerenciar usuários | ✘ | ✘ | ✔ | [ARQ3] |
| Definir o intervalo de repetição dos alertas | ✘ | ✘ | ✔ | [Diretriz Q03] |
| Transferir · atribuir · reabrir · editar · excluir | ✘ | ✘ | ✘ | [Diretriz Q07, N6, N7, ARQ5]; editar: [Simples · S3] |

## 3. Dados e validações

### 3.1 Demanda

| Campo | Quem preenche | Obrigatório | Regra | Base |
|---|---|---|---|---|
| Número | Sistema | — | Sequencial, único, imutável; exibido como "#123" | [Simples] |
| Título | Recepção | Sim | 3–120 caracteres | [APP5]; limites [Simples] |
| Solicitante | Recepção | Sim | Texto livre, 2–120 caracteres | [APP5]; [Simples · S4] |
| Setor/local | Recepção | Sim | Texto livre, 2–120 caracteres | [Fase 3] |
| Descrição | Recepção | Não | Até 2.000 caracteres | [Simples · S4] |
| Estado | Sistema | — | §4 | — |
| Atendente responsável | Sistema | — | Definido só por "Assumir"; removido ao devolver à fila | [AT2] |
| Criada por / em | Sistema | — | Usuário autenticado; horário do servidor | [ARQ6] |
| Versão | Sistema | — | Controle de concorrência | [derivada de AT2] |
| Motivo (ao devolver ou cancelar) | Quem executa | Não | Até 500 caracteres | [Diretriz Q32, Q06]; [Simples · S15] |

### 3.2 Usuário e configuração

| Item | Regra | Base |
|---|---|---|
| Nome | Obrigatório, 2–120 caracteres | — |
| Login | Obrigatório e único | — |
| Senha | Mínimo de 5 caracteres (era 8; pedido do usuário em 27/10/2026), guardada só como hash; contas locais | [Simples · S2] |
| Perfil | Exatamente um | [N9] |
| Atende demandas | Sim/Não; só para Administrador | [Fase 3] |
| Ativo | Só usuários ativos entram e recebem alertas | — |
| Intervalo de repetição dos alertas | Minutos, de 1 a 60, padrão 5. Configuração única do sistema | [Diretriz Q03]; [Simples · S1] |

### 3.3 Regras gerais

| Regra | Descrição | Base |
|---|---|---|
| RN-05 | Toda entrada é validada no servidor; um erro devolve mensagem por campo e não grava nada | [ARQ4] |
| RN-06 | Textos são exibidos como texto puro; nenhuma marcação é interpretada | [ARQ4] |
| RN-07 | Todos os horários vêm do relógio do servidor | [ARQ6] |
| RN-08 | A demanda **não é editada** depois de criada. Se houve erro, a recepção cancela e cria outra | [Simples · S3] |

## 4. Estados e transições

| Estado | Significado | Final? |
|---|---|---|
| **Aguardando atendimento** | Na fila, sem responsável; alertas ativos | Não |
| **Em atendimento** | Com um atendente responsável | Não |
| **Concluída** | Atendimento terminado | Sim |
| **Cancelada** | Encerrada sem atendimento ou interrompida | Sim |

```mermaid
stateDiagram-v2
    [*] --> Aguardando: T1 Criar (recepção/administrador)
    Aguardando --> EmAtendimento: T2 Assumir (atendente, atômico)
    EmAtendimento --> Concluida: T3 Concluir
    EmAtendimento --> Aguardando: T4 Devolver à fila (recepção/administrador)
    Aguardando --> Cancelada: T5 Cancelar (recepção/administrador)
    EmAtendimento --> Cancelada: T5
    Concluida --> [*]
    Cancelada --> [*]
```

| ID | De → Para | Ação | Quem | Efeitos |
|---|---|---|---|---|
| T1 | — → Aguardando atendimento | Criar | Recepção, administrador | Alerta imediato a todos os atendentes; pop-up silencioso no painel; evento no histórico |
| T2 | Aguardando → Em atendimento | Assumir | Atendente | Só vale se a demanda **ainda** estiver aguardando no momento da gravação. Define o responsável, fecha os pop-ups dessa demanda em todos os apps e para a repetição |
| T3 | Em atendimento → Concluída | Concluir | Responsável, recepção, administrador | Evento no histórico; sem campo de solução ([Simples · S19]) |
| T4 | Em atendimento → Aguardando | Devolver à fila | Recepção, administrador | Remove o responsável (registrado como "técnico anterior"), descarta os "Lembrar em 1 hora" dessa demanda, alerta **todos** os atendentes na hora (inclusive o anterior) e reinicia a repetição ([Simples · S13]). Motivo opcional |
| T5 | Aguardando ou Em atendimento → Cancelada | Cancelar | Recepção, administrador | Fecha os pop-ups, para a repetição; a demanda continua consultável. Motivo opcional |

| Regra | Invariante | Base |
|---|---|---|
| RN-09 | No máximo **um** responsável por demanda | [AT2] |
| RN-10 | Concluída e Cancelada são finais; nada as altera | [N7, Diretriz Q06] |
| RN-11 | Toda transição é **atômica e condicional**: só é gravada se o estado for o esperado; senão devolve conflito e não altera nada | [AT2] |
| RN-12 | Toda transição grava seu evento de histórico na **mesma operação** | [AT9, ARQ6] |
| RN-13 | Não há exclusão física | [ARQ5] |
| RN-14 | Uma ação reenviada com a mesma chave de idempotência é aplicada **uma vez** e devolve a mesma resposta | [APP7] |

## 5. Alertas e repetição

| Regra | Descrição | Base |
|---|---|---|
| RN-15 | Destinatários: **todos os atendentes ativos** (RN-02), ocupados ou não. Sem limite de demandas por técnico e sem presença online/offline | [AT1, Diretriz Q01] |
| RN-16 | Quando a demanda entra em Aguardando (T1 ou T4), todos os destinatários com o app conectado recebem o alerta **na hora** | [AT1] |
| RN-17 | **Repetição:** enquanto a demanda estiver aguardando, o alerta é repetido a cada intervalo configurado (contado a partir da entrada na fila) para todos os destinatários, **exceto** quem tem "Lembrar em 1 hora" ativo nela. Sem limite de repetições e sem escalonamento | [Diretriz Q03] |
| RN-18 | **"Não pegar":** registra a recusa e fecha o pop-up. O técnico **continua recebendo** as repetições dessa demanda e os alertas das próximas | [Diretriz Q03] |
| RN-19 | **"Não consigo pegar":** registra a indisponibilidade naquela demanda, com tipo diferente da recusa. No alerta tem o mesmo efeito de "Não pegar" (não impede alertas posteriores); não cria estado global | [Diretriz Q03, Fase 3] |
| RN-20 | **"Lembrar em 1 hora":** fecha o pop-up e suspende os alertas dessa demanda **só para aquele técnico** por 60 minutos (relógio do servidor). Ao fim, se a demanda ainda estiver aguardando, ele recebe o alerta e volta à repetição normal. Pode ser usado de novo, sem limite | [AT4, Diretriz Q03] |
| RN-21 | **Assumir** vale pelo pop-up ou pelo painel, a qualquer momento enquanto a demanda estiver aguardando, inclusive depois de "Não pegar", "Não consigo pegar" ou "Lembrar em 1 hora" | [N3] |
| RN-22 | **Disputa:** só o primeiro "Assumir" é aceito (RN-11). Os demais recebem "Esta demanda já foi assumida por {nome}" | [AT2]; [Simples · S6] |
| RN-23 | Quando a demanda sai de Aguardando (assumida ou cancelada), os pop-ups dela se fecham em todos os apps e as repetições param | [AT7] |
| RN-24 | **Um pop-up por demanda por técnico.** Se uma repetição chega com o pop-up ainda aberto, o app toca o som de novo e traz o pop-up para a frente, sem abrir outro | [APP7]; [Simples] |
| RN-25 | **Não existe prioridade:** todas as demandas são tratadas da mesma forma (nenhum campo, nível, cor ou filtro de prioridade) | [Fase 3] |
| RN-26 | Uma resposta a demanda que já saiu de Aguardando é recusada com "Esta demanda não está mais disponível" e o pop-up se fecha | [AT7] |

## 6. Aplicativo Windows

| Regra | Descrição | Base |
|---|---|---|
| RN-27 | O app fica na **bandeja** do sistema | [APP1] |
| RN-28 | Fechar a janela mantém o app na bandeja; **Sair** (menu da bandeja) encerra | [APP2] |
| RN-29 | **Uma instância por usuário do Windows.** Uma segunda execução só traz a existente para a frente | [APP4] |
| RN-30 | **Iniciar com o Windows:** opção no menu da bandeja, ligada por padrão | [APP3]; [Simples · S9] |
| RN-31 | O alerta é um **pop-up próprio do app** (janela no canto da tela, sempre visível), e não uma notificação do Windows. Aparece **sem roubar o foco** do que o técnico está fazendo | [Diretriz Q21]; foco: [Simples · S17] |
| RN-32 | O pop-up mostra **"NOVA DEMANDA", solicitante, setor/local, título, horário de criação e início da descrição** (até 140 caracteres), com os botões **ASSUMIR · NÃO PEGAR · LEMBRAR EM 1H · NÃO CONSIGO PEGAR** | [APP5, Fase 3] |
| RN-33 | **Som** a cada apresentação: alerta novo, repetição e fim do "Lembrar em 1 hora" | [N14] |
| RN-34 | **"Silenciar por 1 hora"** no menu da bandeja corta só o som; os pop-ups continuam; o som volta sozinho | [N14]; [Simples · S7] |
| RN-35 | Clicar no conteúdo do pop-up abre a demanda no painel web, no **navegador padrão** | [APP6]; [Simples · S8] |
| RN-36 | Toda ação passa pelo servidor, e o app só mostra o resultado depois da resposta. Sem conexão, os botões ficam desativados com o aviso "Sem conexão" | [APP6, APP7] |
| RN-37 | O ícone da bandeja indica se o app está conectado | [APP7]; [Simples · S17] |

## 7. Painel web

| Regra | Descrição | Base |
|---|---|---|
| RN-38 | Duas listas: **Aguardando atendimento** (por ordem de chegada) e **Em atendimento** (com o responsável). Atualizam sozinhas em até 2 s | [ARQ1]; [Simples · S20] |
| RN-39 | **Recepção e administrador:** botão "Nova demanda"; em cada linha, conforme o estado, Concluir, Devolver à fila e Cancelar | [N7, Diretriz, Fase 3] |
| RN-40 | **Atendentes:** nas demandas aguardando, Assumir, Não pegar, Lembrar em 1 hora e Não consigo pegar; Concluir nas suas; acompanhar o histórico | [N3, Fase 3] |
| RN-41 | Pop-up **silencioso** para os atendentes quando uma demanda entra em Aguardando, com link para ela e **sem botões de ação** | [N11]; [Simples · S12] |
| RN-42 | O detalhe da demanda mostra a linha do tempo (histórico) | [ARQ6] |
| RN-43 | Consulta de demandas encerradas: filtros por período, status (concluída/cancelada), responsável e solicitante, busca por texto e total encontrado. Sem BI nem dashboard | [Fase 3] |

## 8. Conexão e reconexão

| Regra | Descrição | Base |
|---|---|---|
| RN-44 | O servidor é a **fonte de verdade**; app e painel só exibem | [APP7] |
| RN-45 | Em **toda** (re)conexão (abrir o app, voltar da rede ou da suspensão), o app sincroniza e mostra **um único resumo** das demandas relevantes: quantas aguardam atendimento e quantas estão com o próprio técnico. Não há pop-ups individuais do que aconteceu durante a queda; depois disso, as repetições seguem normalmente. A duração da queda não importa | [N12]; [Simples · S11] |
| RN-46 | Na reconexão, pop-ups que deixaram de valer são fechados | [AT7] |
| RN-47 | Cada apresentação de alerta tem identificador único e **nunca é exibida duas vezes** | [APP7] |
| RN-48 | Se a conexão cair durante uma ação, o app consulta o resultado ao reconectar e **nunca reenvia às cegas** | [APP7] |
| RN-49 | A repetição e o "Lembrar em 1 hora" são controlados pelo servidor | [AT4, Diretriz Q03] |
| RN-50 | O mesmo técnico pode estar conectado em mais de um PC: todos recebem os alertas, e a ação feita num fecha o pop-up nos outros | [Simples · S10] |
| RN-51 | O painel web reconecta sozinho e mostra "Reconectando…" enquanto isso | [ARQ1] |

## 9. Histórico

| Regra | Descrição | Base |
|---|---|---|
| RN-52 | **Eventos da demanda:** criação; cada resposta ao alerta (Não pegar, Não consigo pegar, Lembrar em 1 hora); aceite; devolução à fila (quem, técnico anterior, motivo se informado); conclusão (quem); cancelamento (quem, motivo se informado) | [AT9, Diretriz Q32, Q06] |
| RN-53 | **Eventos administrativos:** login (sucesso e falha), criação, alteração e desativação de usuários, mudança do intervalo de repetição | [ARQ4] |
| RN-54 | Cada evento guarda: data e hora do servidor, autor e perfil, demanda, estado anterior e novo, e os dados da ação | [ARQ6] |
| RN-55 | Somente acréscimo: ninguém altera nem apaga eventos. O histórico é guardado sem prazo de exclusão. Os envios de alerta ficam só num log técnico | [ARQ5, ARQ6]; [Simples · S14] |

## 10. Fora do MVP (fase posterior)

Prioridade (campo, níveis, cores ou filtros) · SLA · escalonamento · balanceamento de carga · limite de demandas · presença online/offline · reserva ("aceitar até") · transferência entre técnicos · estados de espera · edição de demanda · chat · portal do solicitante · base de conhecimento · WhatsApp · e-mail · automações · relatórios avançados e dashboards de BI · níveis de atendimento · regras de alerta por prioridade · departamentos · integração com Active Directory · atualização automática do app · exclusão física · acesso externo. [Diretriz, ARQ2, ARQ5]

## 11. Critérios de aceite

Formato: **Dado** · **Quando** · **Então**. "API" = chamada direta ao servidor, sem a interface.

| ID | Critério | Regras |
|---|---|---|
| CA-01 | Dado um usuário · Quando o administrador tenta lhe dar um segundo perfil · Então o sistema recusa | RN-01 |
| CA-02 | Dado um técnico · Quando tenta criar uma demanda pela API · Então recebe "sem permissão" e nada é criado; a recepção e o administrador criam normalmente | RN-03, §2 |
| CA-03 | Dado um técnico · Quando tenta cancelar ou devolver à fila pela API · Então recebe "sem permissão". Dada a recepção · Quando tenta assumir · Então recebe "sem permissão" | RN-03, §2 |
| CA-04 | Dado o formulário · Quando a recepção envia sem título, sem solicitante ou sem setor/local · Então aparece erro no campo e nada é gravado | RN-05 |
| CA-05 | Dada uma descrição com `<script>` · Quando exibida no painel e no pop-up · Então aparece como texto e nada é executado | RN-06 |
| CA-06 | Dados 3 técnicos conectados, 1 administrador com "Atende demandas", 1 administrador sem ela e 1 recepcionista · Quando uma demanda é criada · Então os 4 atendentes recebem **1** pop-up com som em até 2 s; os outros dois não recebem nada | RN-15, RN-16, RN-04, RN-02 |
| CA-07 | Dado o intervalo de 5 min · Quando ninguém assume · Então o alerta se repete aos 5 e aos 10 min (no mesmo pop-up, se ainda estiver aberto) e para assim que alguém assume | RN-17, RN-23, RN-24 |
| CA-08 | Dado que T1 respondeu "Não pegar" · Quando chega a próxima repetição · Então T1 recebe o alerta de novo | RN-18 |
| CA-09 | Dado que T1 respondeu "Não consigo pegar" · Quando o histórico é consultado · Então a resposta aparece como indisponibilidade, distinta de recusa, e T1 segue a regra de repetição de C2 | RN-19 |
| CA-10 | Dado que T1 escolheu "Lembrar em 1 hora" às 10:00 com intervalo de 5 min · Quando a demanda segue aguardando · Então T2 e T3 recebem as repetições, T1 não recebe nada até 11:00, e às 11:00 T1 recebe o alerta | RN-17, RN-20 |
| CA-11 | Dado que T1 escolheu "Lembrar em 1 hora" às 10:00 · Quando T2 assume às 10:30 · Então T1 não recebe nada às 11:00 | RN-20, RN-23 |
| CA-12 | Dado que T1 escolheu "Lembrar em 1 hora" · Quando o servidor reinicia no meio do período · Então às 11:00 T1 recebe o alerta exatamente uma vez | RN-49, RN-47 |
| CA-13 | Dados 10 atendentes · Quando todos clicam Assumir no mesmo instante · Então **exatamente 1** fica responsável, os outros 9 veem "já foi assumida por {nome}" e todos os pop-ups se fecham em até 2 s | RN-09, RN-11, RN-22, RN-23 |
| CA-14 | Dada uma demanda aguardando · Quando um técnico assume e a recepção cancela no mesmo instante · Então o resultado é Em atendimento **ou** Cancelada, nunca "Cancelada com responsável" | RN-11 |
| CA-15 | Dado um técnico · Quando o mesmo "Assumir" é enviado duas vezes com a mesma chave · Então há um único aceite no histórico e as duas respostas são iguais | RN-14 |
| CA-16 | Dado que T1 é o responsável · Quando a recepção devolve à fila · Então a demanda volta a Aguardando, o histórico registra quem devolveu e o técnico anterior, todos os atendentes (inclusive T1) recebem o alerta na hora, e T2 consegue assumir | T4, RN-52 |
| CA-17 | Dado que T1 é o responsável · Quando o administrador devolve à fila · Então funciona como CA-16. Quando T1 tenta devolver · Então recebe "sem permissão" | T4, §2 |
| CA-18 | Dado que T1 é o responsável · Quando T1, a recepção ou o administrador concluem · Então a demanda fica Concluída. Quando T2 tenta concluir · Então recebe "sem permissão" | T3, §2 |
| CA-19 | Dada uma demanda aguardando · Quando a recepção cancela sem motivo · Então ela fica Cancelada, os pop-ups se fecham, nenhum alerta novo é enviado e a demanda continua consultável | T5, RN-13, RN-23 |
| CA-20 | Dada uma demanda Concluída ou Cancelada · Quando alguém tenta qualquer ação · Então tudo é recusado e nada muda | RN-10 |
| CA-21 | Dadas as telas, o pop-up, os filtros e o banco · Quando inspecionados · Então não existe nenhum campo, nível, cor ou filtro de prioridade | RN-25 |
| CA-22 | Dado o app aberto · Quando o técnico fecha a janela · Então o ícone fica na bandeja e os alertas continuam chegando. Quando escolhe "Sair" · Então o app encerra | RN-27, RN-28 |
| CA-23 | Dado o app aberto · Quando o mesmo usuário do Windows abre o app de novo · Então não surge segundo processo. Quando outro usuário do Windows abre na mesma máquina · Então abre normalmente | RN-29 |
| CA-24 | Dada uma instalação nova · Quando o usuário entra no Windows · Então o app inicia. Com a opção desligada no menu · Então não inicia | RN-30 |
| CA-25 | Dado um alerta · Quando exibido · Então mostra solicitante, setor/local, título, horário, resumo e os 4 botões, **sem tirar o foco** da janela em uso. Quando o técnico clica no conteúdo · Então a demanda abre no navegador | RN-31, RN-32, RN-35 |
| CA-26 | Dado um alerta · Quando apresentado · Então toca som. Com "Silenciar por 1 hora" ativo · Então o pop-up aparece sem som. Depois de 1 hora · Então o som volta | RN-33, RN-34 |
| CA-27 | Dado o "Não perturbe" do Windows ativo · Quando chega um alerta · Então o pop-up aparece e o som toca | RN-31, RN-33 |
| CA-28 | Dado o PC de T1 sem rede por 5 min, durante os quais 3 demandas são criadas e 1 é assumida · Quando a rede volta · Então T1 vê **um único** resumo ("2 aguardando atendimento; 0 com você"), nenhum pop-up individual, e as repetições seguintes chegam normalmente | RN-45, RN-46 |
| CA-29 | Dado que T1 clicou em Assumir e a rede caiu antes da resposta · Quando a rede volta · Então o app mostra o resultado real, sem reenviar a ação | RN-48 |
| CA-30 | Dado um alerta já exibido · Quando o mesmo evento chega de novo ao app · Então não há segundo pop-up nem segundo som | RN-47 |
| CA-31 | Dados dois navegadores com o painel aberto · Quando uma demanda é criada e depois assumida · Então os dois painéis mostram as mudanças em até 2 s, e o pop-up silencioso aparece para os atendentes | RN-38, RN-41 |
| CA-32 | Dado o ciclo criar → Não pegar → Lembrar em 1 hora → assumir → devolver → assumir → concluir · Quando o histórico é consultado · Então cada passo tem um evento com autor e horário do servidor, e ninguém consegue alterar ou apagar eventos | RN-12, RN-52, RN-54, RN-55 |
| CA-33 | Dadas demandas concluídas e canceladas · Quando a consulta é filtrada por período, status, responsável, solicitante e texto · Então a lista e o total batem com os dados | RN-43 |

## 12. Para aprovação

### 12.1 Confirmações — resolvidas pela Fase 3

| ID | Resultado |
|---|---|
| C1 | Administrador com "Atende demandas: Sim/Não", sem perfil separado |
| C2 | "Não pegar" e "Não consigo pegar" não impedem alertas posteriores |
| C3 | O técnico não devolve; comunica a recepção, que devolve (ou o administrador) |
| C4 | Só a consulta simples de encerradas (RN-43); sem BI nem relatórios avançados |
| C5 | Recepção e administrador concluem demandas de qualquer técnico; registra-se quem executou |

### 12.2 Escolhas pela regra da simplicidade (aprovar em bloco)

| ID | Escolha |
|---|---|
| S1 | Intervalo de repetição: padrão 5 min, ajustável de 1 a 60 min |
| S2 | Login com contas locais (usuário e senha cadastrados pelo administrador); Active Directory fica para depois |
| S3 | A demanda não é editada depois de criada; se houver erro, cancela e cria outra |
| S4 | Título e solicitante (texto livre) obrigatórios; descrição opcional |
| S5 | *(removida na v0.3: não há prioridade)* |
| S6 | Quem perde a disputa vê "já foi assumida por {nome}" |
| S7 | Silenciar o som: opção única, "por 1 hora" |
| S8 | Clicar no pop-up abre a demanda no navegador padrão |
| S9 | Iniciar com o Windows ligado por padrão; desliga no menu da bandeja |
| S10 | O mesmo técnico pode usar o app em mais de um PC |
| S11 | Toda reconexão mostra só o resumo, qualquer que seja a duração da queda |
| S12 | Pop-up do painel web sem botões de ação, só com link |
| S13 | Devolver à fila descarta os "Lembrar em 1 hora" daquela demanda e alerta todos, inclusive o técnico anterior |
| S14 | Histórico guardado sem prazo de exclusão; envios de alerta só no log técnico |
| S15 | Motivo opcional (texto livre) ao devolver e ao cancelar |
| S16 | App instalado por instalador (manual ou pela TI), sem atualização automática no MVP |
| S17 | O pop-up aparece sem roubar o foco; o ícone da bandeja indica a conexão |
| S18 | Todos os perfis veem o histórico das demandas |
| S19 | Concluir é um clique, sem campo de solução |
| S20 | Painel com duas listas por ordem de chegada; atualização em até 2 s |

### 12.3 Ainda abertos (não bloqueiam a especificação)

- **Q28/Q29:** resolvidas na Fase 3: ASP.NET Core + SignalR + WPF + PostgreSQL + EF Core + React/TypeScript, servidor Windows.
- **Q30:** volume esperado (técnicos e demandas por dia), para os testes de carga.
- **J1:** revisão jurídica, que só afeta referências visuais ao TomTicket.

## 13. Histórico de revisões

| Versão | Data | Mudança |
|---|---|---|
| v0.1 | 18/10/2026 | Primeira versão (87 regras, 6 estados, reserva, espera, transferência, 15 métricas) |
| v0.2 | 18/10/2026 | Simplificada pela diretriz: **saíram** reserva, transferência, estados de espera, cancelamento e motivo obrigatório para técnico, edição, limites, métricas e relatórios (ver C4) e todas as pendências que dependiam deles. **Voltaram** as prioridades (só visuais) e a repetição configurável. **Entrou** "devolver à fila" pela recepção e pelo administrador |
| v0.3 | 18/10/2026 | Alinhada à Fase 3: **sem prioridade**; o **administrador também cria demandas** ("tudo o que a recepção faz", prevalece sobre N7); novo campo obrigatório **setor/local**; técnico usa as 4 ações também no painel; consulta de encerradas com filtros de responsável, solicitante e busca; resumo de reconexão inclui "com você"; C1–C5 resolvidas; stack definida. Mantidos por decisão do responsável: silenciar por 1 hora (RN-34), pop-up silencioso no navegador (RN-41) e clique no alerta abrindo a demanda (RN-35) |
