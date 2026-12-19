# Regras e comportamentos

> Fase 1 — investigação. **Partes A–C:** o que foi observado ou inferido **no TomTicket**. **Parte D:** regras **já definidas para o nosso produto** e comparação com o TomTicket. As duas coisas não se misturam.
> Legenda: **[O]** observada · **[I]** inferida · **[D]** desconhecida. Fontes em [evidencias-e-limitacoes.md](evidencias-e-limitacoes.md).

## Parte A — Modelo do chamado no TomTicket

### 1. Campos de um chamado

| Campo (UI) | API | Observações | Classe | Fonte |
|---|---|---|---|---|
| Protocolo | `protocol` | Número sequencial exibido como "#n" | [O] | IMG9, W31 |
| Assunto | `subject` | | [O] | W27 |
| Mensagem | `message` + `mimetype` | Texto rico (HTML) ou texto puro | [O] | W31 |
| Solicitante / Cliente | `customer` | Cadastro pode ser criado durante a abertura ("Adicionar") | [O] | W27 |
| Organização | `organization` | | [O] | W31 |
| Departamento | `department` | Define fila e visibilidade | [O] | W27 |
| Categoria | `category` | Vinculada a departamentos | [O] | W35 #5 |
| Prioridade | `priority` | Baixa · Normal · Alta · Urgente (API: 1–4) | [O] | IMG2, IMG12, W31 |
| Atendente / Responsável | `operator` | Vazio = "Não definido" / "Sem atendente vinculado" | [O] | IMG9 |
| Tipo | `ticket_type` | Interno / Externo | [O] | W31, W18 |
| Origem | coluna "Origem" | Ex.: "Painel do Atendente", e-mail, WhatsApp, API… | [O] | IMG11, W10 |
| Aberto Por | coluna | Ex.: "Atendente" | [O] | IMG11 |
| Situação | `situation` | Automática (§2) | [O] | W7 |
| Status | `current_status`, `status[]` | Manual (§3), com histórico de início e fim | [O] | W8, W31 |
| Datas | `creation_date`, `first_reply_date`, `end_date`, `schedule_date` | | [O] | W31 |
| SLA | `sla.startup`, `sla.deadline` (`date`, `accomplished`) | "Inicialização" = prazo da 1ª resposta; "Deadline" = prazo de solução | [O] | W31, W35 #6, #30 |
| Tempo | `work_time`, `elapsed_time` | Apontamento manual ou cronômetro | [O] | W31, W34 #4, #12 |
| Rótulos | `tags[]` | | [O] | IMG5, W31 |
| Anexos | `attachments[]` | Na abertura e nas respostas | [O] | W31 |
| Campos personalizados | `custom_fields.{open,closed,evaluation}` | Na abertura, no encerramento e na avaliação | [O] | W31, W35 #7 |
| Avaliação | `evaluation` | Nota 1–5 (Péssimo…Ótimo), "problema resolvido", comentário | [O] | W31 |
| Pai / filhos | `parent_ticket_id`, `staggered[]` | Escalonamento | [O] | W31, W11 |
| Reaberto / fechado por inatividade | `reopened`, `closed_by_inactivity` | | [O] | W31 |

Obrigatoriedade dos campos e mensagens de validação: **[D]**.

### 2. Situação (automática) [O W7]

| Situação | Gatilho |
|---|---|
| Aguardando Atendente | Criação; também quando um atendente se vincula |
| Respondido, aguardando resposta do cliente | Atendente responde |
| Respondido, aguardando resposta do atendente | Cliente responde |
| Finalizado | Finalização |
| Cancelado | Cancelamento |

Textos de exibição vistos na lista: "Sem atendente vinculado" e "Aguardando interação do atendente" (IMG9). A relação deles com as situações acima é **[I]**. Regras de transição completas: **[D]**.

### 3. Status (manual) [O W8, IMG16, IMG5]

- O **administrador** cadastra: Nome, Cor, Ativo, "Permitir o cliente finalizar chamados com esse status", "Ignorar finalização por inatividade", Instruções de e-mail, "Pausar deadline ao aplicar o status" (só se o SLA tiver regra de pausa) e Departamentos.
- O **atendente** aplica ("Alterar Status", com comentário **visível ao cliente**) e encerra ("Encerrar Status Atual").
- Todo início e fim fica na linha do tempo com selo colorido. Finalizar o chamado encerra o status ativo.
- Exemplos reais de status (IMG3): Retirada, Encaminhado ao Desenvolvimento, Em andamento, Documentação, Cliente sem Rede, Aprovado, Aguardando aprovação.

### 4. Prioridade [O]

Quatro níveis fixos: **Baixa, Normal, Alta, Urgente** (rótulos da interface; a API usa as formas masculinas Baixo/Alto). Cores na rosca: verde, azul, amarelo e vermelho (IMG2). A prioridade pode ser aplicada automaticamente por regras (W35 #8 "Priorização"), afetar o SLA e servir de filtro. O cliente pode escolher a prioridade se a opção estiver ativa (W34 #13).

## Parte B — Regras de operação no TomTicket

### 5. Fila, vinculação e distribuição

| Regra | Classe | Fonte |
|---|---|---|
| Chamado sem atendente fica na fila do **departamento** (aba "Novos Chamados") | [O] | W21, W25 |
| O atendente **se vincula** ("Me Vincular") e passa a ser o responsável | [O] | W25, IMG12 |
| Administradores e gerentes podem vincular **outro** atendente | [O] | W25 |
| Atendente vinculado que não responde: o chamado fica aguardando indefinidamente (sem devolução automática) | [O] | W9 |
| Vincular-se em departamento ao qual não pertence exige permissão própria | [O] | W16 |
| Responder e finalizar só para chamados **vinculados ao próprio atendente** (atendente comum) | [O] | W16 |
| Atribuição automática (Enterprise): Desativada · Aleatória · Mais tempo sem chamado; vale a regra do departamento sobre a da conta; só atendentes ativos; não indica no chamado se a atribuição foi manual ou automática | [O] | W10 |
| Dois atendentes vinculando ao mesmo tempo | **[D]** | — |
| Recusar um chamado atribuído | **Não encontrado** nas fontes **[D]** | — |
| Adiar ou "soneca" de alerta | **Não encontrado** **[D]**. O mais próximo é o agendamento de chamados (data/hora de início, Enterprise) | W34 #2 |
| Devolver à fila | Transferir com "Sem Atendente" | [O] | W25 |

### 6. Ciclo de vida e restrições

| Regra | Classe | Fonte |
|---|---|---|
| Transferir para departamento e/ou atendente, conforme permissão | [O] | W16, W33 |
| Escalonar cria **filho** interno; o pai só finaliza com todos os filhos finalizados; o cliente não vê os filhos; o atendente do filho não vê o pai | [O] | W11 |
| Finalizar abre modal com motivo e tempo de trabalho | [O] | IMG15 |
| Finalização pode exigir: checklist concluído, aprovação de gerente ou administrador, aprovação do cliente, assinatura do cliente, justificativa de SLA vencido | [O] (recursos opcionais) | W34 |
| Reabrir: permissão + limite de dias (ou ilimitado); opção de limpar a avaliação | [O] | W28, W16, W34 #22 |
| Excluir → Lixeira por 7 dias, com restauração | [O] | W25, W35 #43 |
| Chamados inativos: encerramento automático com aviso prévio; um status pode impedir isso | [O] | W35 #23, W8 |
| Edição: campos de abertura editáveis; criação, respostas e finalização imutáveis | [O] | W12 |
| Comentário interno: só atendentes veem | [O] | W23 |

### 7. Perfis e permissões

| Perfil | Como é definido | Escopo principal | Fonte |
|---|---|---|---|
| **Administrador** | Política "Herdar permissões de administrador" | Tudo, incluindo configurações e (se for o caso) titularidade | W15 |
| **Gerente de Departamento** | Vínculo de gerência no departamento | Vincular atendentes, aprovar/reprovar, ver internos da equipe, dashboard do departamento | W35 #18, #28, #29 |
| **Atendente** | **Grupo de Permissões** (há um "Grupo Padrão") | Configurável (abaixo) | W16 |
| **Trainee** (Enterprise) | Política no cadastro | Respostas sujeitas a aprovação | W15, W17 |
| **Cliente** | Painel do Cliente / apps | Abre e acompanha os próprios chamados | W36 #27 |
| **Acesso Financeiro** | Política adicional | Assinatura e notas fiscais | W15 |

**Permissões do Grupo (chamados)** [O W16]:
- **Visualizar:** 5 níveis (ver [referencia-tomticket-web.md §13](referencia-tomticket-web.md#13-usuários-permissões-e-auditoria--resumo)).
- **Atividades:** Responder (só os próprios), Finalizar (só os próprios), Vincular-se fora dos seus departamentos, Editar, Recalcular SLA, Reabrir, Transferir, Excluir, Ver custos, Ver avaliação, Agendamento, Agendar respostas, Processos internos (Kanban), Aprovar reabertura.
- **Relatórios:** criar/alterar personalizados, executar (básicos, personalizados, gráficos), restringir dados conforme a visualização.
- Também há seções de permissões para Clientes, Documentação e Informações de clientes (e-mail, telefone, IP, localização).
- Mudanças só valem após o atendente **sair e entrar de novo**.

Outros controles [O W35]: atendente ativo/inativo (ocupa licença); vínculo com departamentos por tipo (Chamados / Chats / Ambos); 2FA; LDAP/AD; restrição por IP e por horário (turnos); força mínima de senha; alerta por e-mail de acesso em dispositivo desconhecido.

### 8. Notificações

| Canal | Gatilho conhecido | Classe | Fonte |
|---|---|---|---|
| Sino (in-app) + contador | Ex.: resposta em chamado escalonado → criador do pai | [O] | W11, IMG2 |
| Contador na aba | Novos chamados | [O] | IMG11 |
| E-mail ao atendente | Respostas do cliente (opção na vinculação/abertura); preferências do administrador | [O] | IMG12, W27, W35 #54 |
| E-mail ao cliente | Abertura, respostas, status (instruções de e-mail), finalização; configurável | [O] | W8, W34 #8, W35 #52 |
| Navegador / push (app) / e-mail | Agenda: X minutos antes (padrão 10) | [O] | W22 |
| Aviso sonoro | "Novo Atendimento" e "Nova Mensagem" (lista de recursos; contexto de chat) | [O] existência · [D] detalhes | W3 |
| Desktop | "Alertas para cada novo chamado ou mensagem urgente" (afirmação pública); o invólucro só oferece `sendNotification` | [O] afirmação · [I] implementação frágil | W2, L2 |
| Webhook | Mudanças em chamados e clientes (Enterprise) | [O] | W35 #26, #69 |

### 9. Tempo real

- Afirmações públicas: o widget "Lista de Chamados" atualiza **automaticamente** ao criar, responder ou finalizar; os widgets de chat são "em tempo real"; o marketing fala em "Dashboard em Tempo Real" [O W21, W35, W3].
- A tela inicial clássica tem botão ↻ manual [O IMG10].
- Transporte (WebSocket, SSE ou polling) e latência: **[D]**.

### 10. Auditoria e histórico [O W24, IMG6, W10]

- **Por chamado:** linha do tempo completa (respostas, status, comentários) + "Log de Alterações" (menu "Mais") + auditoria de atribuição (W10).
- **Conta (Auditoria de Dados, administrador):** data/hora, autor e tipo (API, E-mail, Atendente, Cliente…), IP, navegador, SO, operação e valores anterior/novo.
  - Valores antigos aparecem **mascarados** (primeira letra + "*").
  - Desativada por padrão para a maioria dos itens; sempre ativa para configurações da conta, dados da empresa e atendentes.
  - Retenção: **[D]**.

## Parte C — Mensagens e textos observados

| Contexto | Texto | Fonte |
|---|---|---|
| Login | "Bem-vindo" · "Por favor insira seus dados para fazer login." · "Digite sua conta..." / "Digite seu email..." / "Digite sua senha..." · "Conectar automaticamente" · "Não possui uma conta? Criar uma conta" · "Esqueceu sua senha?" · "Esqueceu sua conta?" | R5, R6 |
| Estados vazios | "Não foram encontrados chamados." · "Não há chamados abertos com deadline para hoje." · "Não há chamados agendados para hoje." · "Não há chamados abertos com inicialização para hoje." · "Não há pessoas na fila de atendimento." | IMG10, IMG2, IMG3 |
| Contagem | "{n} Chamados Encontrados" | IMG9 |
| Alterar status | "Caso necessário, insira aqui o motivo do novo status. Esta mensagem é visível ao cliente." | IMG16 |
| Resposta | "Insira aqui a resposta do chamado." | IMG13 |
| Finalizar | Texto padrão do motivo: "Chamado finalizado." | IMG15 |
| Desktop: atualização | "Atualização Disponível" · "Uma atualização está disponível para a versão {X}. Deseja atualizar?" · Sim / Agora não | L2 |
| Desktop: download | "Baixando atualização" · "Confirmar" / "Tem certeza que deseja fechar a janela? O download será interrompido." · Cancelar / Fechar | L2 |
| Desktop: erros | "Erro no download" (+ "Falha no download. Status HTTP: {n}") · "Erro ao executar instalador" · "Sistema operacional não suportado." | L2 |
| Erros de validação e confirmações do console | **[D]** | — |

## Parte D — Nosso produto: regras definidas × TomTicket

### 11. Regras já definidas para o nosso produto (requisitos recebidos, não observações)

1. A recepção registra as demandas.
2. Painel web compartilhado, atualizado em tempo real.
3. Aplicativo Windows com pop-ups e alertas sonoros.
4. Técnicos podem **assumir, recusar ou adiar** os próprios alertas.
5. **Só um técnico assume** cada atendimento inicialmente; disputa resolvida **atomicamente no servidor**.
6. Histórico auditável.
7. Reabertura da fila.
8. Relatórios operacionais.
9. Servidor e banco **dentro da empresa**, sem acesso externo na v1.
10. Perfis: recepção, técnico e administrador.

### 12. Comparação

| Requisito | Equivalente observado no TomTicket | Lacuna / observação |
|---|---|---|
| 1 Recepção registra | Chamado externo aberto pelo atendente em nome do solicitante, com cadastro rápido do cliente (F02) [O] | Não existe perfil "recepção"; seria um atendente com grupo de permissões restrito [I] |
| 2 Painel em tempo real | Widget Lista de Chamados com atualização automática; Modo TV [O afirmação] | Mecanismo [D]; teremos de definir o nosso |
| 3 App Windows com pop-up e som | App desktop = invólucro do console; sem bandeja, sem início com o Windows, sem som próprio, notificação frágil [O/I] | **Sem referência utilizável** → desenho próprio |
| 4 Assumir / recusar / adiar | Assumir = "Me Vincular" [O]; recusar e adiar: não encontrados [D]; devolver à fila = transferir para "Sem Atendente" [O] | Recusar e adiar são **novos** em relação ao TomTicket |
| 5 Um só técnico, disputa atômica | Vinculação torna o atendente responsável [O]; comportamento concorrente [D] | Regra nossa, a especificar (ver decisões) |
| 6 Histórico auditável | Linha do tempo + Log de Alterações + Auditoria de Dados [O] | Atribuição não registra manual vs automática [O W10]; podemos fazer melhor |
| 7 Reabertura da fila | Transferir com "Sem Atendente" volta a "Novos Chamados" [O]; reabrir finalizado com limite de dias [O] | Precisamos de ambos? (decisão) |
| 8 Relatórios | Ampla gama de relatórios e widgets [O] | Escolher o subconjunto da v1 |
| 9 On-premises | SaaS na nuvem (Cloudflare) [O]; on-premises [D] | Arquitetura própria |
| 10 Perfis | Administrador, Gerente de Depto., Atendente (grupos), Trainee, Cliente [O] | Mapear: recepção ≈ atendente restrito; técnico ≈ atendente; admin ≈ administrador |
