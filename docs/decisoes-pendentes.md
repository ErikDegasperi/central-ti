# Decisões pendentes

> **Atualizado no início da Fase 3 (18/10/2026).**
> - A **seção 00** traz as decisões congeladas da Fase 3, que **prevalecem sobre todas as demais**.
> - A **seção 0** mostra o estado após a diretriz de simplificação e vale onde a 00 não a substitui.
> - As seções A–E registram a revisão 1 e só valem onde as seções 00 e 0 não as substituem.
> - O **Anexo** preserva sem alterações o registro original da Fase 1.
>
> Estados: **Aprovada** · **Aprovada com alteração** · **Pendente** · **Bloqueada (jurídico)** · **Substituída** · **Fora do MVP**.
> Fatos sobre o TomTicket continuam nos documentos de referência da Fase 1. Este documento trata só de decisões para o **nosso** produto.

## 00. Decisões congeladas da Fase 3 (implementação)

Registradas em 18/10/2026. Não serão reabertas sem autorização explícita.

| Tema | Decisão | Substitui |
|---|---|---|
| Stack | ASP.NET Core, SignalR, WPF, PostgreSQL, EF Core, React + TypeScript | Q28 |
| Ambiente | Servidor Windows na rede interna; banco no servidor interno | Q29 |
| Prioridade | **Não existe** (nenhum campo, nível, cor ou filtro) | Seção 0.1 (prioridades visuais), AT8 |
| Demanda | Identificador, título, descrição, solicitante, **setor/local**, status, responsável, autor, datas, histórico | S4 (setor/local é novo) |
| Administrador | "Atende demandas: Sim/Não", sem perfil separado; faz **tudo o que a recepção faz, inclusive criar demandas**. Esclarecido em 19/10/2026: a **recepção é quem abre demandas no dia a dia**; abrir é um privilégio do administrador por ser o administrador do sistema, sem regra diferente | C1; N7 (para o administrador) |
| Não pegar / Não consigo pegar | Registros individuais; não impedem alertas posteriores | C2 |
| Devolução | O técnico não devolve; recepção ou administrador devolvem, e todos voltam a ser alertados | C3 |
| Conclusão | Técnico responsável, recepção ou administrador; registra-se quem executou | C5 |
| Encerradas | Consulta simples: período, status, responsável, solicitante, busca, total | C4 |
| Painel do técnico | Também com as 4 ações do alerta | — |
| Mantidos (18/10/2026) | Silenciar por 1 hora · pop-up silencioso no navegador · clique no alerta abre a demanda | — |
| Bloqueio por tentativas de login | **Não há, por enquanto** (decidido em 19/10/2026). A proteção contra força bruta é o custo do hash da senha. Pode ser revisto depois | Q23 (parte "bloqueio por tentativas") |
| Ainda pendentes | Q30 (volume, só para testes de carga) · J1 (jurídico) | — |

### 00.1 Ajustes pedidos pelo responsável em 26/10/2026 (depois da Etapa 12)

Autorizados explicitamente; **prevalecem sobre a tabela acima e sobre a especificação v0.3** onde divergirem.

| Tema | Decisão | Substitui |
|---|---|---|
| Empresa | O campo "setor/local" passa a se chamar **Empresa** (obrigatório, texto livre, 2 a 120 caracteres). A coluna foi renomeada, sem perder dados | Demanda: "setor/local" |
| Respostas ao alerta | **Três ações:** Assumir, Não pegar e Lembrar em 1 hora. **"Não consigo pegar" saiu** (app e painel); os eventos antigos continuam no histórico | Q13 (4 ações); "Não pegar / Não consigo pegar" (C2) |
| Atendente ocupado | Quem tem alguma demanda **em atendimento não recebe alertas** (criação, devolução, repetição, fim do "Lembrar"). Ao assumir, os outros pop-ups dele fecham em todos os PCs. Volta a receber na **próxima repetição** depois de não ter mais nenhuma com ele (escolha do responsável: não na hora). Se todos estiverem ocupados, ninguém é alertado, e a demanda espera na fila do painel | Q01 / RN-15 ("ocupados ou não") e ALR-08 |
| Pop-ups do app | **Uma fileira** no canto inferior direito, o mais antigo embaixo; os que não cabem esperam a vez. Acima dela, a barra com **"Não pegar todos"** | DUP-07 (colunas novas à esquerda) |
| Conclusão | Ao concluir, **valor do chamado (R$)** e **como foi resolvido**, os dois **opcionais**. Ficam na demanda e no evento; aparecem no detalhe, na linha do tempo e na consulta de encerradas (com a soma do filtro) | C5 (complemento) |
| Login | **App:** "Lembrar a senha" (cifrada pelo Windows para a conta do Windows; o app entra sozinho ao abrir; "Sair da conta" a esquece). **Painel:** "Manter conectado" (cookie por 30 dias sem uso) e o navegador pode salvar a senha. Custo aceito: quem usar o PC com aquela conta entra como o técnico | Decisão da Etapa 10 ("a senha nunca é guardada") |
| Quadro | A fila do painel vira um **quadro com arrastar e soltar**: Aguardando · Em atendimento · Concluídas hoje. Arrastar faz a ação (assumir, devolver, concluir); a **lixeira cancela** (o histórico fica; não há exclusão). Os botões continuam | — |
| Visual | Revisão de ortografia, formatação e visual "vidro" (liquid glass) limpo, feita com o Playwright | — |

### 00.2 Ajustes pedidos pelo responsável em 19/12/2026

Autorizados explicitamente ("pode ajustar isso", com as escolhas feitas nas perguntas); **prevalecem sobre as tabelas acima e sobre a especificação v0.3** onde divergirem.

| Tema | Decisão | Substitui |
|---|---|---|
| Local e contato | Dois campos novos na demanda: **Local** (onde atender: sala, andar, setor; até 120 caracteres) e **Contato** (ramal ou telefone; até 60). **Os dois opcionais.** Aparecem no pop-up do app, no aviso e no quadro do painel, no detalhe e na busca das encerradas | — (complementa a Empresa de 00.1) |
| Correção da demanda | **Recepção e administrador corrigem** título, descrição, solicitante, empresa, local e contato enquanto a demanda está **aguardando ou em atendimento**. Encerrada não muda. O técnico não corrige. A correção **não gera alerta novo**, não muda o estado, o responsável nem a repetição prevista; sobe a versão e fica na linha do tempo (evento **EDICAO**, com o antes e o depois de cada campo). O pop-up aberto mostra os dados novos na repetição seguinte | "Não há edição de demanda: erro → cancelar e criar outra" |
| Espera no quadro | Cada cartão mostra o horário e a duração: **"Aguardando desde 14:32 · 12 min"** (em atendimento: "Com Fulano desde ... · ..."). Aguardando há **15 min ou mais**: o cartão fica em destaque (fundo âmbar suave, sem faixa). A duração é medida pelo **relógio do servidor** (a fila traz o `agora`), não pelo do PC | "Horários sempre absolutos, nunca 'há X min'" (só no quadro; o horário absoluto continua ao lado) |
| Alertas no celular | **Não vai ser necessário** (resposta do responsável) | — |

### 00.3 Ajustes pedidos pelo responsável em 19/12/2026 (à noite)

Pedidos explícitos; **prevalecem sobre 00.2** onde divergirem.

| Tema | Decisão | Substitui |
|---|---|---|
| Local | **Sai do formulário** de abertura e de correção. A coluna e a API continuam (opcionais): demandas antigas com local ainda o mostram, e a correção não o apaga | O campo Local da abertura (00.2) |
| Filtros das encerradas | Uma barra só: **busca** (já procura no solicitante, que deixou de ter filtro próprio), **períodos de um clique** (Tudo, Hoje, 7 dias, 30 dias, Este mês, Personalizado), **status** (Todas, Concluídas, Canceladas) e **responsável**. Cada filtro vale na hora, sem botão "Filtrar" | Formulário de seis campos com "Filtrar" e "Limpar" |
| Demanda encerrada | O detalhe abre com o **resumo do encerramento**: quem encerrou e quando, tempo total e de atendimento (horários do servidor), valor, etapa da cobrança e como foi resolvida (ou o motivo do cancelamento) | — |
| Explicações | Os textos de explicação embaixo dos títulos das telas, das janelas e dos campos viram um **ícone (!)**; a explicação aparece num balão ao passar o mouse ou ao focar o ícone pelo teclado | Textos fixos de ajuda |
| Visual | Varredura "premium" do painel, sem mudar a identidade (vidro azul): avatar com iniciais, cabeçalho igual em todas as telas, símbolos nos cartões, tabelas com rótulos pequenos, rodapé dos diálogos com o botão principal à direita | — |

## 0. Estado vigente — diretriz de simplificação (revisão 2)

**Princípio:** Recepção cria → técnico recebe alerta → técnico assume → atendimento acontece → atendimento é concluído. O que não melhora diretamente esse fluxo fica fora do MVP. Entre uma solução simples e uma sofisticada, vale a simples.

### 0.1 Decisões anteriores substituídas pela diretriz

| Decisão anterior | Agora vale |
|---|---|
| N10 "Sem prioridade" | **Baixa · Normal · Alta · Urgente**, só para identificação visual; não alteram distribuição, repetição nem som. AT8 volta a valer |
| N2 (a) "Não pegar" não gera realerta | "Não pegar" registra a recusa, e o técnico **continua recebendo** as repetições |
| N2 (b) "Aceitar até [horário]" (reserva) | **Eliminada** |
| AT6 repetição configurável (posta em dúvida na revisão 1) | **Mantida:** intervalo simples configurado pelo administrador, sem limite de repetições |
| N4 todos cancelam; motivo obrigatório para o técnico | Só **recepção e administrador** cancelam; motivo **opcional** |
| N6 o técnico transfere para outro técnico | **Eliminada** (sem transferência no MVP) |
| N5 o técnico não devolve à fila | Mantida. **Recepção e administrador** devolvem à fila (resolve o caso do técnico desativado ou ausente) |
| N13 estados de espera | **Fora do MVP** |
| N9 um perfil por usuário | Mantida. O administrador pode atender como técnico (C1) |
| N7 só a recepção cria demandas | Mantida |

### 0.2 Pendências da revisão 1 — situação

"S" = escolha pela regra da simplicidade, listada em [especificacao-funcional-mvp.md §12.2](especificacao-funcional-mvp.md#122-escolhas-pela-regra-da-simplicidade-aprovar-em-bloco).

| ID | Situação |
|---|---|
| Q01 | Resolvida: **sem limite** de demandas por técnico |
| Q02 | Resolvida: o administrador pode atender, com as mesmas regras do técnico (forma de cadastro: C1) |
| Q03 | Resolvida: repetição mantida, intervalo configurável |
| Q04, Q05 | **Eliminadas** (sem reserva) |
| Q06 | Resolvida: recepção e administrador cancelam; motivo opcional (S15) |
| Q07 | Resolvida: sem transferência; usa-se devolver à fila |
| Q08 | Resolvida (S12): pop-up silencioso para atendentes, só com link |
| Q09 | Resolvida (S10): o mesmo técnico pode usar vários PCs |
| Q10 | Resolvida (S11): toda reconexão mostra só o resumo. Obs.: a diretriz usou "Q10" para prioridades; o tema original (quedas curtas) foi resolvido aqui |
| Q11 | **Eliminada** (sem estados de espera) |
| Q12 | Resolvida: som a cada apresentação; "Silenciar por 1 hora" (S7) |
| Q13 | Resolvida: 4 ações (Assumir, Não pegar, Lembrar em 1 hora, Não consigo pegar), sem campo de observação |
| Q14 | Resolvida: devolver à fila é uma ação da recepção ou do administrador |
| Q15, Q16 | Resolvidas (S4): título, solicitante em texto livre, prioridade; descrição opcional |
| Q17 | Resolvida: a recepção vê o painel (precisa dele para concluir, devolver e cancelar) |
| Q18 | Resolvida (S19): concluir sem campo de solução |
| Q19 | Resolvida (S3): sem edição |
| Q20 | Resolvida (S9): iniciar com o Windows ligado por padrão |
| Q21 | Resolvida: pop-up próprio com som e ações; o clique abre a demanda no navegador (S8) |
| Q22 | Resolvida (S16): instalador, sem atualização automática |
| Q23 | Resolvida (S2): contas locais |
| Q24 | Resolvida (S14): histórico guardado sem prazo de exclusão |
| Q25 | **Pendente → C4** (relatórios fora do MVP?) |
| Q26 | Resolvida (S6): mostra o nome de quem assumiu |
| Q27 | Resolvida (S18): todos os perfis veem o histórico |
| Q28, Q29 | **Pendentes:** escolha entre as opções de [arquitetura-proposta.md](arquitetura-proposta.md) |
| Q30 | **Pendente** (não bloqueia; serve aos testes de carga) |
| Q31 | Resolvida: sem limite de "Lembrar em 1 hora" |
| Q32 | Resolvida: recepção e administrador devolvem à fila |
| Q33 / J1 | **Pendente:** revisão jurídica (só afeta referências visuais ao TomTicket) |

### 0.3 O que ainda depende de você

1. **Confirmações C1–C5** ([especificação §12.1](especificacao-funcional-mvp.md#121-confirmações-interpretações-minhas)).
2. **Aprovar em bloco as escolhas S1–S20** ([especificação §12.2](especificacao-funcional-mvp.md#122-escolhas-pela-regra-da-simplicidade-aprovar-em-bloco)).
3. **Q28 e Q29**, para escolher a opção A ou B; **Q30** quando possível.
4. **J1**, revisão jurídica.

## A. Origem das decisões

| Código | Origem |
|---|---|
| AT1–AT9 | Fase 2, "Decisões aprovadas — Atendimento e distribuição", itens 1–9 |
| APP1–APP7 | Fase 2, "Decisões aprovadas — Aplicativo Windows", itens 1–7 |
| ARQ1–ARQ7 | Fase 2, "Arquitetura e perfis", tópicos 1–7, na ordem do texto |
| N1–N14 | Respostas do responsável às perguntas N1–N14 (registradas literalmente na seção C.2) |
| Q01–Q33 | Pendências abertas nesta fase (seção E) |

**Correspondência de códigos:** as decisões do aplicativo da Fase 1 chamadas "W-1…W-8" passam a se chamar **APP-1…APP-8**, para não colidir com as fontes web W1–W37. O texto original do Anexo não foi alterado.

## B. Estado das decisões da Fase 1

| ID | Tema | Estado | Decisão vigente / observação | Base |
|---|---|---|---|---|
| J1 | Revisão jurídica dos Termos | **Pendente** | Sem resposta até agora | — |
| J2 | Até onde reproduzir | **Bloqueada (jurídico)** | Restrição já em vigor: não copiar código, identidade visual nem ativos protegidos | Instrução da Fase 2, item 6 |
| J3 | Conta de teste do TomTicket | **Bloqueada (jurídico)** | Depende de J1 | — |
| J4 | Mensagens de erro do login do TomTicket | **Pendente** (baixa prioridade) | Sem impacto no MVP | — |
| P1 | Terminologia | **Aprovada com alteração** | "Demanda", "assumir/aceite", "Não pegar", "Lembrar em 1 hora", "Não consigo pegar". Rótulos finais em Q13 | AT3–AT5 |
| P2 | Modelo de estados | **Aprovada com alteração** | Na fila · Reservada · Em atendimento · Em espera · Concluída · Cancelada. "Alertando" foi descartado (o alerta é por técnico, não estado da demanda). Detalhes em Q04, Q06, Q11 | AT2–AT7, N2, N4, N7, N13 |
| P3 | Prioridades | **Substituída** | **Não há prioridade no MVP.** AT8 também fica substituída | N10 |
| P4 | Permissões da recepção | **Pendente** (parcialmente decidida) | Só a recepção registra demandas; não recebe alertas; pode cancelar com motivo opcional. O restante em Q17 | N7, N9, N4, AT1 |
| P5 | Departamentos/filas | **Fora do MVP** (implícito) — confirmar | AT1 manda alertar todos os técnicos para toda demanda: fila única | AT1 |
| P6 | Transferência e escalonamento | **Aprovada com alteração** | Técnico transfere para outro técnico: sim. Técnico devolve à fila: não. Escalonamento pai-filho: fora do MVP. Detalhes em Q07 | N5, N6 |
| P7 | Chat, portal do cliente, base de conhecimento etc. | **Fora do MVP** — confirmar | Regra "nenhuma funcionalidade adicional fora do MVP" | ARQ7 |
| P8 | SLA | **Pendente** | Proposta: só tempos medidos nos relatórios, sem metas (Q25) | — |
| P9 | Campos da demanda | **Pendente** | Q15, Q16 | — |
| A1 | Quem recebe alerta | **Aprovada** | Todos os técnicos habilitados, inclusive os que estão ocupados. A recepção nunca recebe | AT1, N1, N8, N9 |
| A2 | Regra da disputa | **Aprovada** | Primeiro aceite validado atomicamente pelo servidor. O que o perdedor vê fica em Q26 | AT2 |
| A3 | Recusar | **Aprovada com alteração** | Individual, sem motivo obrigatório, sem novo alerta para quem recusou, sem aviso ao administrador | AT3, N2 |
| A4 | Adiar | **Aprovada com alteração** | 60 minutos fixos. Limite de adiamentos sucessivos em Q31 | AT4 |
| A5 | Ninguém assume | **Aprovada com alteração** | A demanda permanece na fila. Repetição de alertas em Q03 | AT6, N3 |
| A6 | Presença (Online/Pausa) | **Substituída** | Todos recebem sempre; "Não consigo pegar" vale só para aquela demanda | N1 |
| A7 | Devolver à fila | **Substituída** | Técnico não devolve; administrador não atribui. A volta à fila só acontece por reserva vencida (Q14) | N5, N6 |
| A8 | Reabrir concluída | **Substituída** | Concluída não reabre | N7 |
| A9 | Auditoria | **Aprovada** | Registrar todos os eventos de AT9, com autor e horário | AT9, ARQ5, ARQ6 |
| APP-1 | Bandeja | **Aprovada** | Fechar mantém na bandeja; sair pelo menu encerra | APP1, APP2 |
| APP-2 | Iniciar com o Windows | **Aprovada com alteração** | Opcional e configurável. Padrão e quem configura em Q20 | APP3 |
| APP-3 | Instância única | **Aprovada** | Uma por usuário do Windows. Uso em vários PCs em Q09 | APP4 |
| APP-4 | Formato do alerta | **Pendente** | A variação por prioridade caiu com N10. Toast ou janela própria em Q21 | N10 |
| APP-5 | Som | **Aprovada com alteração** | Obrigatório, com mudo temporário. Repetição e durações em Q12 | N14 |
| APP-6 | Papel do app / onde abre a demanda | **Pendente** | Q21 | APP6 |
| APP-7 | Tecnologia do app | **Pendente** | Opções em [arquitetura-proposta.md](arquitetura-proposta.md) (Q28) | — |
| APP-8 | Distribuição e atualização do app | **Pendente** | Q22 | — |
| I1 | Tempo real | **Aprovada** | Tecnologia na arquitetura | ARQ1 |
| I2 | Autenticação | **Pendente** | Q23 | ARQ4 |
| I3 | Banco e servidor | **Aprovada** | Dentro da empresa, sem acesso externo. Tecnologia na arquitetura (Q29) | ARQ2 |
| I4 | E-mail | **Fora do MVP** — confirmar | ARQ7 | — |
| I5 | Relatórios | **Pendente** | Lista e definições propostas na especificação, §12 (Q25) | — |
| I6 | Modo TV | **Fora do MVP** | O painel compartilhado em tempo real cobre a necessidade | ARQ1 |

## C. Decisões da Fase 2

### C.1 Decisões aprovadas (resumo fiel)

| Código | Decisão | Situação |
|---|---|---|
| AT1 | Todos os técnicos habilitados recebem alertas de novas demandas; a recepção não entra automaticamente no grupo alertado | Vigente |
| AT2 | O primeiro aceite validado atomicamente pelo servidor define o responsável; aceites concorrentes nunca geram dois responsáveis | Vigente |
| AT3 | "Não pegar" registra recusa individual, sem justificativa obrigatória; a demanda continua na fila e o técnico pode assumir depois | Vigente |
| AT4 | "Lembrar em 1 hora" adia só o alerta daquele técnico por 60 min; o alerta só volta se a demanda seguir aberta e sem responsável | Vigente |
| AT5 | "Não consigo pegar" registra indisponibilidade individual, separada da recusa | Vigente; detalhada por N1 |
| AT6 | Se ninguém assumir, a demanda permanece na fila; a repetição dos alertas é configurável pelo administrador | Vigente; **em conflito com N2** (ver D, X2) |
| AT7 | Quando alguém assume ou a demanda deixa de estar disponível, os alertas pendentes incompatíveis são cancelados | Vigente |
| AT8 | A prioridade altera só a apresentação visual | **Substituída por N10** |
| AT9 | Registrar no histórico: aceites, recusas, indisponibilidades, adiamentos, mudanças de estado, devoluções à fila e conclusões | Vigente; "devoluções à fila" detalhadas em Q14 |
| APP1 | Bandeja do sistema | Vigente |
| APP2 | Fechar a janela mantém o app na bandeja; sair pelo menu encerra | Vigente |
| APP3 | Inicialização com o Windows opcional e configurável | Vigente |
| APP4 | Uma única instância ativa por usuário do Windows | Vigente |
| APP5 | A notificação mostra título, solicitante, prioridade, horário, resumo e ações relevantes | Vigente **sem "prioridade"** (N10) |
| APP6 | Clicar no conteúdo abre a demanda; todas as ações são validadas pelo servidor | Vigente |
| APP7 | Desconexões e reconexões sem alertas duplicados nem estados inconsistentes | Vigente |
| ARQ1 | Painel web compartilhado com atualização em tempo real | Vigente |
| ARQ2 | Servidor e banco dentro da empresa, sem acesso externo na v1 | Vigente |
| ARQ3 | Perfis: recepção, técnico, administrador | Vigente; um perfil por usuário (N9) |
| ARQ4 | Autenticação, autorização no servidor, validação de entradas e auditoria | Vigente |
| ARQ5 | Sem exclusão física de demandas | Vigente |
| ARQ6 | Preservar o histórico e identificar autor e horário das ações | Vigente |
| ARQ7 | Nenhuma funcionalidade fora do MVP sem justificativa | Vigente |

### C.2 Respostas N1–N14 (texto literal + interpretação adotada)

| # | Resposta (literal) | Interpretação adotada na especificação | Ainda em aberto |
|---|---|---|---|
| N1 | "Não consigo/Em atendimento, a cada chamado que chega todos devem receber o chamado, mesmo que naquele momento ele não consiga pegar, ele vizualiza os próximos que abrir, o não consigo é apenas, não consigo agora." | "Não consigo pegar" vale **só para aquela demanda, naquele momento**. Não é um estado do técnico: ele continua recebendo alertas de todas as novas demandas, mesmo ocupado | Rótulo final do botão (Q13) |
| N2 | "O realerta só funciona se o técnico preencher a opção de esperar (quero que adicione uma opção também de aceitar o atendimento, mas até um horário especifíco, caso ele não pegue o atendimento até aquele horário chega um alerta para todos novamente como se fosse um chamado não atendido), se preencher outra opção como não pegar, vai aparecer para ele esse chamado." | (a) Só "Lembrar em 1 hora" gera novo alerta para aquele técnico. "Não pegar" e "Não consigo pegar" não realertam; a demanda **continua visível na fila** para ele. (b) **Nova função aprovada: "Aceitar até [horário]"** (reserva). Se o técnico não iniciar o atendimento até o horário, a demanda volta à fila e **todos** são alertados de novo, como uma demanda nova | Q03 (repetição de AT6), Q04 e Q05 (regras da reserva) |
| N3 | "O alerta é só uma ferramenta, terá a fila o técnico poderá pegar a qualquer momento, não deixa de ser uma demanda, alguém terá que pegar em algum momento." | A fila é a fonte principal. Qualquer técnico pode assumir uma demanda da fila a qualquer momento, inclusive quem recusou, adiou ou disse que não consegue. O alerta é só um aviso | — |
| N4 | "Todos, Técnico o motivo é obrigatório, para recepção é opcional." | Existe o estado **Cancelada**. Recepção, técnico e administrador podem cancelar. Motivo obrigatório para técnico, opcional para recepção | Escopo do técnico e motivo do administrador (Q06) |
| N5 | "Não quero opção de técnico devolver, ou ele pega o atendimento, adia ou recusa." | Não existe a ação "devolver à fila" | Q14 |
| N6 | "Não quero a opção do ADM atribuir, mas sim o técnico pode transferir para outro técnico." | O administrador não atribui nem reatribui. O responsável pode transferir para outro técnico | Q07; e o que fazer com técnico desativado ou ausente (Q32) |
| N7 | "Não, concluída foi concluída, apenas a recepção poderá abrir demandas" | Concluída é estado final. **Só o perfil Recepção registra demandas** (técnico e administrador não) | — |
| N8 | "SIM" | Técnico ocupado continua recebendo alertas (coerente com N1) | **Ambíguo:** existe limite de demandas simultâneas? Qual? (Q01) |
| N9 | "Um perfil por usuário, um perfil pode ter permissão de usuário e sim, receber alerta, alerta apenas para os técnicos, recepção (quem cria o chamado, não recebe alerta)" | Um perfil por usuário. Alertas só para quem atende; a recepção nunca recebe | **Ambíguo:** o administrador pode atender e receber alertas? (Q02) |
| N10 | "Sem prioridade" | Não há campo nem comportamento de prioridade | — |
| N11 | "Alerta apenas no app instalado, mas gostaria de um POP-UP sem som no navegador" | Alerta completo (com som e ações) só no app Windows. No painel web, pop-up **silencioso** | Quem vê, quais eventos, se tem ações (Q08); vários PCs (Q09) |
| N12 | "Sim, mas apenas avisando que existe X demandas na fila, não vários alertas, apenas as demandas que estão na fila." | Ao conectar, o técnico recebe **um único aviso** "Existem X demandas na fila", e não um alerta por demanda | Quedas curtas e adiamentos vencidos com o técnico offline (Q10) |
| N13 | "Sim" | Estados de espera entram no MVP | Nomes, motivo, efeito nas métricas (Q11) |
| N14 | "Som é obrigatório, e existe mudo temporário" | Todo alerta toca som; o técnico pode silenciar temporariamente | Repetição e durações (Q12) |

## D. Contradições encontradas e tratamento

| # | Contradição | Tratamento |
|---|---|---|
| X1 | AT8 e APP5 contam com prioridade × N10 "Sem prioridade" | N10 prevalece por ser posterior e explícita. AT8 fica substituída e a notificação não mostra prioridade |
| X2 | AT6 (repetição configurável pelo administrador) × N2 ("o realerta só funciona se o técnico preencher a opção de esperar") | **Pendente (Q03).** A especificação não define repetição automática até a decisão |
| X3 | AT9 ("devoluções à fila") × N5 (técnico não devolve) e N6 (administrador não atribui) | Interpretação provisória: "devolução à fila" = volta **automática** por reserva vencida. Confirmar (Q14) |
| X4 | AT2 (o primeiro aceite define o responsável) × N2 (aceite com horário) | Interpretação provisória: a reserva é um aceite exclusivo. Confirmar se outros podem assumir durante a reserva (Q04) |
| X5 | N8 e N9 com redação ambígua | Q01 e Q02 |
| X6 | N6 (só o responsável transfere; o administrador não atribui) × técnico desativado ou ausente com demandas em aberto | **Lacuna:** ninguém consegue mover essas demandas (Q32) |
| X7 | Códigos W-n (decisões do app) × W1–W37 (fontes web) | Renomeados para APP-n (seção A) |

## E. Pendências abertas para aprovação

"Bloqueia" indica a parte da especificação que fica incompleta sem a resposta.

| ID | Pergunta | Opções | Bloqueia |
|---|---|---|---|
| **Q01** | N8 "SIM": existe **limite de demandas simultâneas** por técnico? | a) Sem limite · b) Limite N, configurável pelo administrador; ao atingir, o técnico **continua recebendo alertas** (N1) mas não consegue assumir | RN de aceite, testes de aceite |
| **Q02** | O **administrador** pode atender (assumir, reservar) e receber alertas? | a) Não, só o perfil Técnico · b) Sim, o administrador também atende | Matriz de permissões, distribuição |
| **Q03** | A **repetição automática** de AT6 continua existindo depois de N2? | a) Não; AT6 fica substituída (o realerta só vem de "Lembrar em 1 hora") · b) Sim, só para técnicos **sem resposta**, com intervalo e máximo definidos pelo administrador | Regras de alerta, testes de duplicidade |
| **Q04** | Regras da **reserva** ("Aceitar até [horário]"): (i) outros técnicos podem assumir durante a reserva? (ii) prazo mínimo e máximo (mesmo dia? até X horas?) (iii) o reservante pode desistir antes do prazo? (desistir seria uma devolução, que N5 proíbe) | (i) a) não, é exclusiva · b) sim; (ii) valores; (iii) a) não · b) sim, volta à fila e realerta todos | Estados, aceite, testes de reserva |
| **Q05** | Quando a reserva vence, "alerta para todos" inclui quem já tinha recusado, dito "não consigo" ou adiado? E o próprio reservante? | a) Todos os técnicos, como numa demanda nova · b) Todos, menos o reservante · c) Só quem não tinha respondido | Distribuição, testes |
| **Q06** | **Cancelamento:** o técnico pode cancelar qualquer demanda (na fila, de outro responsável) ou só as que estão com ele? O administrador precisa informar motivo? | Escopo do técnico: a) só as próprias · b) as próprias e as da fila · c) qualquer uma. Motivo do administrador: obrigatório ou opcional | Transições, permissões |
| **Q07** | **Transferência:** o técnico de destino precisa aceitar? Motivo obrigatório? Pode transferir para técnico ocupado ou sem app aberto? Transferir demanda em espera ou reservada? O destino recebe alerta com som? | a) Transferência direta, com alerta e som ao destino · b) Exige aceite do destino (se recusar, volta para quem transferiu) | Transições, alertas, testes |
| **Q08** | **Pop-up silencioso no navegador:** quem vê (técnicos? administrador? recepção?), para quais eventos (nova demanda, reserva vencida, transferência recebida) e se tem ações | a) Só informa, com link para a demanda · b) Tem as mesmas ações do app (sem som) | Painel web |
| **Q09** | Um técnico pode usar o app em **mais de um PC** ao mesmo tempo (a instância única é por usuário do Windows)? | a) Sim; alerta em todos, e a ação num PC encerra o alerta nos outros · b) Não; o novo login desconecta o anterior | Conexão, testes |
| **Q10** | Reconexão: uma **queda curta** (ex.: < 60 s) também vira só o resumo de N12, ou os alertas ocorridos durante a queda são entregues? Um adiamento que vence com o técnico offline entra só no resumo? | a) Toda (re)conexão gera só o resumo · b) Abaixo de X s, entregar os alertas perdidos; acima, resumo | Conexão, testes de reconexão |
| **Q11** | **Estados de espera:** nomes ("Aguardando usuário", "Aguardando terceiro"?), motivo obrigatório?, quem coloca e retira, se o tempo em espera conta nas métricas | — | Estados, métricas |
| **Q12** | **Som:** toca uma vez ou repete até o técnico agir? Durações do mudo temporário (ex.: 15/30/60 min)? O resumo de N12 também toca som? | — | App, testes |
| **Q13** | **Rótulos finais** das ações: "Assumir", "Aceitar até…", "Lembrar em 1 hora", "Não pegar", "Não consigo pegar" (N1 cita "Não consigo/Em atendimento")? Haverá campo de observação **opcional** em "Não pegar" e "Não consigo pegar"? | — | Interface |
| **Q14** | "Devoluções à fila" (AT9) passam a significar só a **volta automática por reserva vencida**? | a) Sim · b) Outro caso | Histórico |
| **Q15** | **Campos da demanda** além de título, solicitante e descrição (local/setor, ramal/contato, categoria, patrimônio do equipamento?) e quais são obrigatórios | — | Campos, validações |
| **Q16** | **Solicitante:** cadastro de pessoas (busca) ou nome em texto livre? | a) Cadastro · b) Texto livre · c) Texto livre com sugestão dos anteriores | Campos |
| **Q17** | **Recepção:** vê o painel com todas as demandas? Vê o histórico? Edita a demanda depois de registrar? | — | Permissões |
| **Q18** | Concluir exige **descrição da solução**? | a) Obrigatória · b) Opcional · c) Não existe | Conclusão, relatórios |
| **Q19** | **Edição** depois do registro: quem pode, quais campos, até qual estado? (Os valores anterior e novo sempre vão para o histórico) | — | Campos, histórico |
| **Q20** | **Iniciar com o Windows:** vem ligado ou desligado? Quem configura: o usuário no app, a TI por política, ou ambos? | — | App |
| **Q21** | **Formato do alerta** no app: toast do Windows ou janela própria "sempre no topo"? E **onde abre** a demanda ao clicar: janela do app (painel embutido) ou navegador padrão? | Ver [arquitetura-proposta.md](arquitetura-proposta.md) | App |
| **Q22** | **Distribuição e atualização** do app: instalador distribuído pela TI (GPO/Intune/SCCM) ou atualização automática a partir do servidor interno? | — | Arquitetura |
| **Q23** | **Autenticação:** Active Directory/LDAP ou contas locais? Política de senha e bloqueio por tentativas? | — | Segurança |
| **Q24** | **Retenção** do histórico e da auditoria (indefinida ou X anos)? | — | Banco, auditoria |
| **Q25** | **Relatórios:** aprovar a lista e as definições da especificação, §12. Tempo corrido ou horário comercial? A espera desconta do tempo de atendimento? Quem acessa os relatórios? | — | Relatórios |
| **Q26** | Quem **perde a disputa** vê o nome de quem assumiu? | a) "Demanda já assumida por {nome}" · b) "Demanda já assumida" | Interface |
| **Q27** | Quem vê o **histórico completo** de uma demanda (técnicos, recepção, administrador)? | — | Permissões |
| **Q28** | **Competências da equipe** que vai desenvolver e manter (.NET, JavaScript/TypeScript, outra?) | — | Escolha de tecnologia |
| **Q29** | **Infraestrutura existente:** Windows Server ou Linux? SQL Server já licenciado? Active Directory? Ferramenta de distribuição de software? | — | Arquitetura |
| **Q30** | **Volume esperado:** número de técnicos, de recepcionistas e de demandas por dia | — | Dimensionamento, testes de carga |
| **Q31** | Limite de **adiamentos sucessivos** ("Lembrar em 1 hora") para a mesma demanda? | a) Sem limite · b) N vezes | Alertas |
| **Q32** | **Técnico desativado ou ausente** com demandas em atendimento, em espera ou reservadas: como elas saem dele, se só ele transfere (N6) e ninguém atribui? | a) Bloquear a desativação até ele transferir ou concluir · b) Permitir ao administrador uma transferência excepcional, auditada · c) Devolver à fila na desativação | Permissões, estados |
| **Q33** | **Revisão jurídica** (J1): resultado necessário antes de usar qualquer referência visual do TomTicket além da organização geral | — | Fase de desenho |

---

# Anexo — Registro da Fase 1 (preservado sem alterações)

> Fase 1 — investigação. Decisões necessárias antes da Fase 2 (especificação/implementação). Cada item traz o contexto observado, as opções e uma **recomendação**. A recomendação é **sugestão**, não decisão. Fontes em [evidencias-e-limitacoes.md](evidencias-e-limitacoes.md).

## 1. Jurídico e acesso

| ID | Decisão | Contexto | Opções | Recomendação |
|---|---|---|---|---|
| **J1** | Revisão jurídica dos Termos de Uso do TomTicket | A cláusula 4.1 veda ao licenciado: **(2)** obras derivadas; **(3)** engenharia reversa e dedução do código-fonte; **(4)** testes de vulnerabilidade. A 6.x trata de propriedade intelectual; a 18.1, de módulos que copiem o "dicionário de dados" (W4). Vocês não são licenciados (sem conta), mas o app foi baixado do site deles | a) Consultar o jurídico antes de continuar · b) Seguir só com fontes públicas | **a)**. Pontos a levar: (i) a análise já feita do invólucro desktop (L2/R4), registrada de forma transparente; (ii) o objetivo de "reproduzir de perto" |
| **J2** | Até onde "reproduzir de perto" | Organização, fluxos e padrões de interação genéricos (lista + detalhes + menu de ações, abas por estado) são comuns no setor; **aparência distintiva** (paleta exata, ilustrações, textos, logotipo) não é | a) Mesma organização e fluxos, identidade própria · b) Clonar a aparência | **a)**. Os documentos já separam tokens observados de diretrizes próprias |
| **J3** | Conta de teste para observar as telas internas ao vivo | Sem conta, as telas internas vêm de capturas oficiais (4 gerações de interface). Existe cadastro gratuito ("Começar grátis", W1) | a) Criar conta de avaliação (implica **aceitar os Termos**: a partir daí, só uso normal e observação visual, sem análise de código) · b) Seguir só com a documentação | Depende de J1. Se aprovado: você navega e eu observo passivamente (capturas e acessibilidade), cobrindo fila, vinculação concorrente, notificações e sons |
| **J4** | Testar mensagens de erro do login (envio vazio ou inválido) | Ação ativa leve, sem dados reais; hoje **[D]** | a) Executar · b) Dispensar | Baixa prioridade; útil só se quisermos espelhar as mensagens |

## 2. Escopo e modelo do produto

| ID | Decisão | Contexto observado | Opções | Recomendação |
|---|---|---|---|---|
| **P1** | Terminologia | O TomTicket usa "Vincular-se / Me Vincular", "Situação" (automática) e "Status" (manual) | a) "Assumir", "Estado", "Etapa" · b) Termos do TomTicket | **a)**. "Assumir" é o termo dos nossos requisitos e mais claro para técnicos |
| **P2** | Modelo de estados | Duas camadas no TomTicket (situação automática + status configurável) geram textos redundantes na lista (IMG9) | a) Uma máquina de estados explícita · b) Duas camadas como no TomTicket | **a)** na v1. Ex.: *Na fila → Alertando → Em atendimento → Aguardando (solicitante/terceiro) → Concluído / Cancelado*, com "Reaberto" voltando à fila. Etapas livres ficam para depois |
| **P3** | Prioridades | 4 níveis fixos com cores (Baixa/Normal/Alta/Urgente) | a) Mesmos 4 · b) 3 níveis · c) Configuráveis | **a)**, com cores próprias. Definir se a prioridade muda o alerta (som, repetição) |
| **P4** | Perfil "recepção" | Não existe no TomTicket; seria um atendente com permissões restritas | Permissões: abrir chamado, cadastrar solicitante, ver fila e painel, **não** assumir nem concluir? | Confirmar o conjunto exato |
| **P5** | Filas por departamento | O TomTicket organiza tudo por departamento (fila, visibilidade, atribuição) | a) Fila única na v1 · b) Departamentos/equipes já na v1 | Depende da estrutura da empresa de TI. **a)** se houver uma equipe técnica só |
| **P6** | Escalonamento (chamado filho) e transferência | Os dois existem e são distintos no TomTicket (W11, W25) | Incluir na v1? | Transferir/devolver à fila: **sim**. Escalonamento pai-filho: **v2** |
| **P7** | Fora de escopo confirmado? | Chat, WhatsApp, Painel do Cliente, Base de Conhecimento, avaliação, Kanban, cobrança de horas existem no TomTicket | Confirmar exclusão na v1 | Excluir todos; ambiente interno sem acesso externo |
| **P8** | SLA | Inicialização (1ª resposta) e deadline (solução), turnos e feriados (W35) | a) Sem SLA na v1 · b) Só tempos medidos (relatório) · c) SLA completo | **b)**: medir tempo até assumir e até concluir, sem metas configuráveis na v1 |
| **P9** | Campos do chamado | Ver catálogo em [regras-e-comportamentos.md §1](regras-e-comportamentos.md#1-campos-de-um-chamado) | Definir obrigatórios: solicitante, local/setor, categoria, assunto, descrição, prioridade? | Validar com a recepção |

## 3. Alertas, disputa e fila

O TomTicket **não tem referência** para nenhum destes pontos: recusar e adiar não foram encontrados; o comportamento concorrente é desconhecido.

| ID | Decisão | Opções | Recomendação |
|---|---|---|---|
| **A1** | Quem recebe o alerta de um chamado novo | a) Todos os técnicos disponíveis · b) Equipe/departamento · c) Rodízio (um por vez) | **a)** ou **b)**, para gerar a disputa prevista nos requisitos |
| **A2** | Regra da disputa | Primeiro "Assumir" confirmado **pelo servidor** vence, com operação condicional atômica sobre o estado "Alertando/Na fila". Os demais recebem "Já assumido por {técnico}" e o alerta fecha sozinho | Confirmar a mensagem e se o perdedor vê quem ganhou |
| **A3** | Recusar | a) Recusa só para aquele técnico (o chamado segue alertando os demais) · b) Recusa com motivo obrigatório · c) Se todos recusarem → alerta ao administrador | **a)** + **c)**; motivo opcional |
| **A4** | Adiar | Duração (5/10/15 min?), limite de adiamentos, se o técnico adiado ainda pode assumir pelo painel | 5–10 min, limite de 2–3 vezes; pode assumir pelo painel a qualquer momento |
| **A5** | Ninguém assume | Realertar a cada X min, subir o tom do som, avisar o administrador após Y min | Definir X e Y por prioridade |
| **A6** | Disponibilidade do técnico | O TomTicket tem "Status de Atendente" e pausas só no chat (W35, W37) | a) Online/Pausa/Offline no app · b) Sem presença na v1 | **a)**: evita alertar quem está fora |
| **A7** | Devolver à fila | No TomTicket: transferir para "Sem Atendente" (W25) | Quem pode (o próprio técnico? admin?), motivo obrigatório?, realerta? | O técnico pode devolver com motivo; dispara novo alerta |
| **A8** | Reabrir chamado concluído | No TomTicket: permissão + limite de dias (W28) | Quem pode (recepção? admin?), prazo | Recepção e admin; prazo configurável |
| **A9** | Auditoria | No TomTicket a atribuição não registra se foi manual ou automática (W10) | Registrar cada alerta enviado, visto, adiado, recusado, a disputa e o vencedor | **Sim**: trilha completa por chamado, imutável |

## 4. Aplicativo Windows

O TomTicket Desktop não implementa nenhum destes pontos (ver [referencia-tomticket-desktop.md](referencia-tomticket-desktop.md)).

| ID | Decisão | Opções | Recomendação |
|---|---|---|---|
| **W-1** | Bandeja do sistema | Fechar = minimizar para a bandeja · Fechar = sair | **Bandeja**: sem ela, alertas se perdem quando a janela é fechada (comportamento observado no TomTicket) |
| **W-2** | Iniciar com o Windows | Padrão ligado · opcional · via política de TI | Padrão ligado, com opção de desligar |
| **W-3** | Instância única | Sim · Não | **Sim** (o TomTicket permite duplicar, L3) |
| **W-4** | Formato do pop-up | a) Toast nativo do Windows com botões · b) Janela própria "sempre no topo" · c) Ambos | **c)**: janela própria para Urgente/Alta (o "Não Perturbe" do Windows pode suprimir toasts) e toast para o resto. Precisa de botões **Assumir · Recusar · Adiar** |
| **W-5** | Som | Por prioridade; repetir até agir; volume e mudo; respeitar "Não Perturbe"? | Repetir para Urgente; som único para os demais; mudo temporário |
| **W-6** | Papel do app | a) Só alertas + atalho para o painel web · b) Painel web completo dentro do app (como o TomTicket) | **b)** com a camada de alertas nativa por cima; evita duas interfaces |
| **W-7** | Tecnologia do app | Electron · Tauri · .NET (WPF/WinUI) | Decidir na Fase 2. Se for Electron: fuses restritivos, atualização com assinatura e versão do Electron mantida em dia (lições do §8 do desktop) |
| **W-8** | Atualização do app | Sem internet externa | Servidor interno de atualização com **verificação de assinatura**, comparação semântica de versão e atualização silenciosa |

## 5. Infraestrutura

| ID | Decisão | Opções | Recomendação |
|---|---|---|---|
| **I1** | Tempo real | WebSocket · SSE · polling | WebSocket com reconexão e ressincronização do estado ao reconectar |
| **I2** | Autenticação | Contas locais · Active Directory/LDAP (o TomTicket oferece LDAP/AD, W35) | AD/LDAP se a empresa já usa; contas locais como alternativa |
| **I3** | Banco e servidor | SGBD, SO, backup, retenção de auditoria | Definir com a TI; o requisito de disputa atômica exige um banco com transações (ex.: PostgreSQL) |
| **I4** | E-mail | Notificar por e-mail interno? | Fora da v1, salvo se houver SMTP interno |
| **I5** | Relatórios da v1 | O TomTicket tem dezenas (W35 #72–123) | v1: abertos por estado e prioridade, assumidos por técnico, tempo até assumir, tempo até concluir, backlog diário, recusas e adiamentos |
| **I6** | Painel compartilhado (TV) | O TomTicket tem "Modo TV" (W36 #17) | Incluir uma visão de fila para monitor da recepção ou da equipe |
