# Referência — TomTicket Web (console do atendente)

> Fase 1 — investigação. Data da coleta: **18/10/2026**. Sem conta TomTicket. Telas internas documentadas a partir das **capturas oficiais da central de ajuda** (IMG*) e de **capturas próprias** da tela pública de login (R5–R7).
> Legenda: **[O]** observada · **[I]** inferida · **[D]** desconhecida. Códigos de fonte em [evidencias-e-limitacoes.md](evidencias-e-limitacoes.md).

## 1. Escopo e método

- **Fontes públicas:** site oficial (W1–W4), central de ajuda `tomticket.tomticket.com/kb` (W5–W37) e documentação da API (W30–W33).
- **Observação direta:** só a tela pública `https://console.tomticket.com/login`, em largura de desktop (1783 × 985) e estreita (508 × 1054). Capturas, árvore de acessibilidade e lista de recursos carregados via REA (R5–R7).
- **Não feito:** login, telas internas ao vivo, análise dos scripts do console (Termos de Uso, cláusula 4.1, item 3; ver [decisoes-pendentes.md](decisoes-pendentes.md#1-jurídico-e-acesso)).
- **Atenção às gerações de interface:** as capturas oficiais vêm de épocas diferentes. A central informa que a "Nova Interface 2026" está sendo aplicada **gradualmente** (W6). Por isso cada observação visual indica a geração.

| Geração | Período das capturas | Marca visual |
|---|---|---|
| G1 "clássica" | ≤ 2019 | Menu lateral escuro com botão laranja "Novo Chamado" e busca no menu; seções "Gestão", "Relatórios e Gráficos" (IMG17) |
| G2 | 2023 | "Meu Painel" com abas de chamados; estilo Bootstrap 3 (botões verdes, modais com cabeçalho cinza) (IMG10–IMG16) |
| G3 | 2025 | Detalhes do chamado com menu "Mais" com ícones de contorno; Busca Avançada (IMG5, IMG6, IMG9) |
| G4 "Nova Interface 2026" | 2026 | Menu lateral `#383D46` com botão roxo "Novo Chamado", barra superior com busca/agenda/sino/chat/avatar, dashboards em abas (IMG1–IMG4, W6) |

## 2. Plataforma

| Item | Valor | Classe | Fonte |
|---|---|---|---|
| Endereço do console | `https://console.tomticket.com` (login em `/login`, painel em `/dashboard`) | [O] | R5, IMG2 |
| Modelo | SaaS na nuvem, multiempresa: o login pede **Conta** (empresa), Email e Senha | [O] | R6, W25 |
| Tecnologia do front-end | SPA no padrão de build do Angular CLI (`runtime.*.js`, `polyfills.*.js`, `main.*.js`, `styles.*.css`) | [I] por nomes de arquivo | R6 |
| Ícones | Font Awesome (regular, solid, brands) | [O] | R6 |
| Borda | Cloudflare (script `rocket-loader`) | [O] | R6 |
| Instalação local | Nenhuma opção de servidor próprio encontrada nas fontes públicas | [D] | W1, W3 |
| Painéis | Painel do Atendente (console), Painel do Cliente (portal externo), Base de Conhecimento pública | [O] | W1, W36 |
| Apps | Desktop (Win/Mac/Linux), Help Desk (atendentes), Atendimento (chat), Meu Suporte (clientes) | [O] | W2 |

## 3. Tela de login — observação direta [O R5, R6, R7]

**Layout em largura de desktop** (`capturas/web-01-login-desktop.png`):
- **Duas colunas, metade cada.** À esquerda, painel ilustrativo com degradê escuro (`#202531` no topo → `#5F2A43` na base). Ele traz ícones de ticket em baixa opacidade e cartões flutuantes de exemplo: gráfico "Deadline vs Satisfação", rosca "Satisfação do cliente", botão vermelho "Novo chamado ▾", cartão "Chamado #123 · John Smith · Análise - iniciado" e cartão de chat WhatsApp.
- À direita, fundo branco com formulário centralizado de largura fixa (≈ 437 px):
  1. Logotipo (imagem "Login TomTicket").
  2. Título H1 **"Bem-vindo"** (peso forte, ≈ 40 px).
  3. Subtítulo H3 "Por favor insira seus dados para fazer login." (cinza-azulado).
  4. Campos com rótulo acima e ícone à esquerda dentro do campo:
     - **Conta** (ícone de prédio, placeholder "Digite sua conta...")
     - **Email** (ícone de envelope, "Digite seu email...")
     - **Senha** (ícone de cadeado, "Digite sua senha...")

     Os três são **obrigatórios** (`required`). Fundo lilás muito claro `#FAF5FF`, borda `#E8D5FF`, cantos arredondados (≈ 6 px), altura ≈ 52 px.
  5. Botão **"Entrar"** em largura total, roxo `#7B16FF`, texto branco em negrito, cantos arredondados.
  6. Caixa de seleção "Conectar automaticamente" (desmarcada).
  7. "Não possui uma conta? **Criar uma conta**" (link roxo).
  8. Links centralizados, roxos e em negrito: "Esqueceu sua senha?" e "Esqueceu sua conta?".
  9. Rodapé à direita: "Privacidade" e "Termos".

**Largura estreita** (`capturas/web-02-login-estreito.png`, viewport de 508 px): o painel ilustrativo **some**, o formulário ocupa a largura toda com margens de ≈ 38 px e o logotipo fica maior. A ordem e os elementos não mudam.

**Dentro do app desktop** (`capturas/desktop-02-pagina-interna-login.png`): mesma página. Na janela de 1024 × 768 lógicos, o rodapé fica abaixo da dobra e aparece barra de rolagem vertical (L3).

**Não observado:** mensagens de erro de login, validação ao enviar vazio, bloqueio por tentativas e autenticação em dois fatores na tela (a 2FA existe, segundo W35 #21) [D].

## 4. Estrutura do console (geração G4, 2026) — por capturas oficiais [O IMG2, IMG3, W6]

```
┌──────────────┬──────────────────────────────────────────────────────────────┐
│ [logo]     ◀ │                   [🔍 Pesquisar] [📅] [🔔64] [💬] [avatar ▾] │  ← barra superior branca
│ [Novo Chamado▾]├──────────────────────────────────────────────────────────────┤
│ ⌂ Início     │ Meu Painel: Atendentes                 ⋮  [Criar Dashboard] │
│ ▭ Chamados  ▾│ Padrão | Atendentes | Teste            ← abas (sublinhado roxo)│
│ ▭ Meus Cham.▾│ ┌────────────┐ ┌────────────┐ ┌────────────┐ ┌ ─ ─ ─ ─ ─ ┐ │
│ ▦ Quadros    │ │Deadline no │ │Agenda do   │ │Chamados    │   Adicionar   │
│ 💬 Atendim. ▾│ │Dia       ⋮ │ │Dia       ⋮ │ │Abertos   ⋮ │ │  Widget   │ │
│ 👥 Clientes ▾│ │(estado     │ │(estado     │ │(rosca por  │               │
│ ◔ Relatórios▾│ │  vazio)    │ │  vazio)    │ │ prioridade)│ └ ─ ─ ─ ─ ─ ┘ │
│ 📣 Avisos    │ └────────────┘ └────────────┘ └────────────┘               │
│ 🎓 Base Con.▾│                                                              │
│ ⚙ Administr.▾│                fundo da área de conteúdo #F0F2F6             │
│ ▤ Planos & A▾│                                                              │
│ 🔧 Integraç. │                                                              │
│ ⓘ Ajuda & S.▾│                                                              │
└──────────────┴──────────────────────────────────────────────────────────────┘
  menu lateral #373D44 (≈ padrão #383D46), item ativo #565E6C (≈ #575E6C)
```

| Região | Elementos observados | Fonte |
|---|---|---|
| Menu lateral (≈ 260 px) | Logotipo; botão **"Novo Chamado ▾"** roxo (`#7711FA`) com seta para escolher interno/externo; itens com ícone de contorno + rótulo + chevron: Início, Chamados, Meus Chamados, Quadros, Atendimento, Clientes, Relatórios, Avisos, Base de Conhecimento, Administração, Planos & Assinatura, Integrações, Ajuda & Suporte. Item ativo com fundo cinza arredondado | IMG2, IMG3 |
| Recolher menu | Botão circular "‹" na borda do menu; recolhe para ampliar a área útil | IMG2, W6 |
| Barra superior | Campo "Pesquisar" (abre **resultados em modal**), ícone de agenda, **sino com contador vermelho** (`#F74D4F`, ex.: 64), ícone de chat, avatar com menu | IMG2, W6 |
| Título da página | "Meu Painel" / "Meu Painel: {aba}" (≈ 24 px, cinza-escuro) | IMG2, IMG3 |
| Abas de dashboards | Texto; aba ativa em negrito com sublinhado roxo (`#7622F3`); "dashboards paginados" | IMG2, W6 |
| Ações da página | Menu "⋮" + botão roxo "Criar Dashboard" | IMG2 |
| Widgets | Cartões brancos (`#FEFEFC`) com cantos arredondados (≈ 12 px), título ≈ 20 px, subtítulo cinza pequeno, menu "⋮"; grade de 4 colunas; cartão tracejado "Adicionar Widget" | IMG2, IMG3 |

**Submenus** (rótulos observados em capturas e artigos): Chamados → Busca Avançada (W19), Smart Views (W20); Meus Chamados → Internos (W18), Smart Views; Atendimento → Atendimento, Histórico, Meu Histórico, Mensagens Offline, Status de Atendentes (IMG17, G1); Relatórios → Atendimento (chat), Chamados, Outros (W6); Administração → Atendentes, Departamentos, Categorias, Status de Chamado, SLA, Smart View, Configurações da Conta… (W35).

## 5. Página inicial do atendente — lista em abas [O W21, W25, IMG10, IMG11]

Abas (G2; na G4 viram o widget "Lista de Chamados"):

| Aba | Critério | Quem vê |
|---|---|---|
| **Novos Chamados** | Sem atendente vinculado (a fila) | Todos com permissão de visualização |
| **Chamados Respondidos** | Vinculados ao atendente; cliente respondeu | Atendente |
| **Novos Chamados Vinculados** | Vinculados ao atendente; ainda sem resposta de nenhuma das partes | Atendente |
| **Abertos** | Todos os abertos do atendente | Atendente |
| **Abertos da Equipe** | Todos os abertos de todos os atendentes | Administradores (e gerentes, segundo W25) |
| **Aguardando Ação da Equipe** | Vinculados a atendentes, sem resposta de nenhuma das partes | Administradores (e gerentes, segundo W25) |

- Aba com novidades mostra **contador vermelho** ao lado do nome (ex.: "Novos Chamados 1") (IMG11).
- Botão de **atualizar (↻)** à direita das abas (G2, IMG10). O widget G4 "é atualizado automaticamente" ao criar, responder ou finalizar chamado (W21).
- Estado vazio: "Não foram encontrados chamados." centralizado (IMG10).
- A ordenação de cada aba é configurável: Administração > Configurações da Conta > Ordenação Inicial, com coluna e direção (W13).

## 6. Lista de chamados / Busca Avançada [O IMG9, IMG11, IMG8, W14, W19]

- **Tabela** com cabeçalhos em negrito, linhas separadas por filete e rolagem horizontal quando há muitas colunas (IMG11).
- **Colunas disponíveis** (configuráveis pelo administrador; os atendentes precisam sair e entrar de novo para ver a mudança): Protocolo, Assunto, Marca, Departamento, Cliente, Organização, Categoria, Data/Hora, Primeira Resposta, Última Situação, Inicialização, Deadline, Agendamento, Status, Situação, Origem, Aberto Por, Prioridade, Atendente, Progresso do SLA. "Exibição de Cores" opcional para Prioridade e Status (IMG8).
- **Exemplo observado** (G3, IMG9):

  | Protocolo | Assunto | Departamento | Cliente | Data/Hora | Situação | Atendente |
  |---|---|---|---|---|---|---|
  | #4 | Busca Avançada `Aguardando` | Departamento Padrão | Cliente José | 15/05/2025 11:46:32 | Aguardando interação do atendente | Suporte Demonstração |
  | #3 | Agendado pra amanhã `Aguardando` | … | … | 13/05/2025 15:47:11 | Sem atendente vinculado | Não definido |
  | #1 | Criando um chamado `Aberto` | … | … | 13/05/2025 14:57:56 | Respondido, aguardando resposta do cliente | Suporte Demonstração |

  O assunto vem acompanhado de um **selo pequeno**: laranja "Aguardando" ou verde "Aberto". Atendente vazio aparece como "Não definido". Data no formato `dd/mm/aaaa hh:mm:ss`. Contador acima da tabela: "**4** Chamados Encontrados".
- **Construtor de busca:** grupos com condição "E | OU" alternável; regra = coluna + operador + valor (seleção múltipla em chips). Ações: "Criar Sub Grupo", "Criar Regra", "Remover" (vermelho), "Adicionar grupo", "Usar Busca Avançada Básica", **Buscar** (verde), **Colunas** e **Exportar ▾** (XLS/HTML) em azul-claro, "Opções ▾" para salvar filtros (W19, IMG9).
- **Smart Views:** filtros salvos pelo administrador que aparecem como atalhos sob Chamados e/ou Meus Chamados, com opção "apenas administradores" (W20).
- **Não observado:** paginação, ações em massa, ordenação clicando no cabeçalho [D].

## 7. Vincular-se a um chamado (assumir) [O IMG12, W25, W12]

Ao abrir um chamado de "Novos Chamados", aparece a tela **"Vincular Chamado: #{protocolo} - {assunto}"** (G2):
- Selo "Chamado Interno" (verde-azulado) quando for o caso; botão "Cancelar" no topo.
- Pares rótulo/valor: Mensagem, Departamento, Categoria, Prioridade, Data/Hora, Inicialização · separador · Cliente, Email.
- Caixa "Receber respostas do cliente por email".
- Botão verde **"Me Vincular"** (à esquerda) e "Cancelar" (à direita).
- Antes de vincular, o lápis ao lado de "Excluir" permite editar Mensagem, Departamento, Categoria e Prioridade (W12).
- Administradores e gerentes podem definir **outro** atendente (W25).

## 8. Detalhes do chamado [O IMG5, IMG6, IMG13, W25]

**Cabeçalho:** "Detalhes do Chamado: #{protocolo} - {assunto}". À direita: botão de **cronômetro** (ícone), **"Mais ▾"**, **"Finalizar"** (verde `#5CB85C`) e **"Cancelar"** (cinza-claro `#F5F5F5`).

**Coluna principal (≈ 2/3) — linha do tempo:**
- Cada entrada: avatar circular, **nome em negrito** + papel em cinza ("Atendente"), data/hora à direita em cinza claro (`23/09/2025 15:28`), texto da mensagem.
- Mudanças de status aparecem como **selos em caixa alta** com a cor do status (ex.: "STATUS PARA CHAMADOS - INICIADO" em verde, "… - ENCERRADO" em azul-escuro `#3E4D66`). Entradas consecutivas são ligadas por uma **linha vertical verde**, e entradas de status têm fundo levemente azulado (`#F0F5F9`).
- Link/botão "↩ Responder" sob a mensagem. Ele abre um **editor rico** (negrito, itálico, sublinhado, cor, fonte, tamanho, alinhamento, listas, recuo, citação, imagem, tabela, link, sub/sobrescrito, limpar formatação) com placeholder "Insira aqui a resposta do chamado." e botões **"Enviar Resposta"** (verde), respostas padrão, anexo e tempo de trabalho (G2, IMG13).

**Coluna lateral (≈ 1/3) — cartões:**
- **Cliente:** Cliente, Organização, Email e botão "Mostrar Detalhes" (G3).
- **Informações do Chamado:** Responsável, Departamento, Categoria, Criado em (G2).
- **Rótulos:** seletor "Adicionar rótulos" (G3).

**Menu "Mais"** (G3, IMG6), em três grupos separados por filete:
1. Excluir · Cancelar · Imprimir
2. Comentário Interno… · Alterar Status… · Horários Cronometrados · Iniciar Cronômetro · Solicitar Ação
3. Escalonar Chamado · Transferir · Editar · Log de Alterações

Na G2 (IMG14), o mesmo menu tinha: Excluir, Cancelar, Imprimir | Comentar…, Alterar Status… | Escalonar Chamado, Transferir Chamado, Editar Chamado.

## 9. Modais observados [O]

| Modal | Conteúdo | Fonte |
|---|---|---|
| **Alterar Status** | Título; "Status:" (seleção "Escolher Status..."); "Comentário:" (área de texto, placeholder "Caso necessário, insira aqui o motivo do novo status. Esta mensagem é visível ao cliente."); rodapé **[Alterar]** verde + [Fechar] | IMG16 |
| **Finalizar Chamado** | "Motivo:" com editor rico pré-preenchido "Chamado finalizado."; link "Exibir respostas padrões"; "Tempo de trabalho:" HH / MM; rodapé **[Finalizar]** verde + [Fechar]; "×" no canto | IMG15 |
| Transferir Chamado | Departamento + Atendente; "Sem Atendente" devolve o chamado a "Novos Chamados" do departamento | W25 (campos por texto; captura não examinada) |
| Escalonar Chamado | Departamento, Categoria, Assunto, Mensagem, Prioridade → "Criar Chamado" | W11 |

## 10. Atendimento online (chat) — referência periférica [O IMG17, W26, W37]

Tela "Atendimento Online" (G1): área de conversa à esquerda; coluna direita com **"Em Atendimento"** e **"Em Espera {n}"**, com botão vermelho **"Atender"**. A pessoa em espera aparece com nome e e-mail. Ao atender, a conversa vai para "Conversas Abertas" (W26). O ícone de chat na barra superior mostra um contador próprio (IMG17). Pausas de atendimento, atribuição automática e limite de atendimentos por atendente existem (W37). Recusar um atendimento não aparece nas fontes [D].

## 11. Notificações e tempo real

| Mecanismo | Detalhe | Classe | Fonte |
|---|---|---|---|
| Sino na barra superior | Contador vermelho; recebe, por exemplo, respostas a chamados escalonados para quem os criou | [O] | IMG2, W11 |
| Contadores nas abas | "Novos Chamados 1" | [O] | IMG11 |
| E-mail ao atendente | "Receber respostas do cliente por email" (na vinculação/abertura); preferências de e-mail do administrador | [O] | IMG12, W27, W35 #54 |
| Navegador / push / e-mail | Avisos da **agenda** do atendente (10 min antes, configurável) | [O] | W22 |
| Aviso sonoro | "Aviso Sonoro de Novo Atendimento" e "Aviso Sonoro de Nova Mensagem" constam na lista de recursos (contexto de atendimento online). Gatilho, som e configuração não documentados | [O] existência · [D] detalhes | W3 |
| Som ou pop-up para **novo chamado** | Não documentado | [D] | — |
| Atualização automática | Widget "Lista de Chamados" atualiza sozinho em criação, resposta e finalização; widgets de chat "em tempo real" | [O] afirmação · [D] mecanismo (WebSocket, polling…) | W21, W35 |
| Modo TV | Exibir o painel administrativo numa TV ou monitor | [O] existência | W36 #17 |

## 12. Relatórios e painéis [O W29, W35, W6]

- Relatórios básicos agrupados em **Atendimento (chat)**, **Chamados** e **Outros**. Na G4, escolher um relatório abre um **modal de filtros** sem sair da tela (W6). Exemplo: Backlog (criados/finalizados por dia e em aberto; tabela e gráfico) (W29).
- Relatórios personalizados (chamados, clientes, organizações, chats, histórico) com filtros pelos campos padrão e personalizados (W29).
- **Widgets de dashboard** (lista completa em W35 #72–123), por exemplo: Lista de Chamados; Deadline no Dia; Inicialização no Dia; Agenda do Dia; Chamados Abertos por Prioridade/Status/Situação/Departamento; Total de Chamados por Atendente/Departamento/Status (com e sem listagem); Tempo Médio de Primeira Resposta; Tempo Médio até Encerramento; Rankings por atendente; Satisfação; Chamados Abertos/Fechados na Semana.
- Rosca "Chamados Abertos por prioridade" com legenda **Baixa** (verde `#42A046`), **Normal** (azul `#049BE5`), **Alta** (amarelo `#FBB30C`) e **Urgente** (vermelho `#E63A34`) (IMG2; cores amostradas de GIF, aproximadas).
- Tabela "Total de Chamados Abertos por Status": nome do status + contador em selo quadrado na cor do status (IMG3).
- "Chamados Agendados": número grande + blocos Hoje / Semana / Mês em tons de azul (IMG3).

## 13. Usuários, permissões e auditoria — resumo

Detalhes em [regras-e-comportamentos.md](regras-e-comportamentos.md#7-perfis-e-permissões).

- Perfis: **Administrador** (política "Herdar permissões de administrador"), **Gerente de Departamento**, **Atendente** (regido por um *Grupo de Permissões*), **Trainee** (Enterprise) e **Cliente** (Painel do Cliente). Um atendente também pode abrir chamados internos para outros departamentos ("cliente interno") (W15, W16, W18).
- Permissão de **visualização** de chamados, com 5 níveis (IMG7, W16):
  1. Todos os departamentos
  2. Departamentos vinculados
  3. Apenas vinculados e sem atendente (departamentos vinculados)
  4. Apenas vinculados e sem atendente (geral)
  5. Apenas vinculados
- **Auditoria de Dados** (administrador): data/hora, autor, tipo de usuário, IP, navegador, sistema, operação e valores anterior/novo (mascarados). Cobre exclusões, exportações, relatórios, clientes, atendentes e configurações (W24). **Log de Alterações** por chamado no menu "Mais" (IMG6).

## 14. API (resumo para o catálogo de campos) [O W30–W33]

Entidade chamado (`GET /v2.0/ticket/detail`):
- **Identificação:** `id`, `protocol`, `subject`, `message`, `mimetype`
- **Classificação:** `priority` (1 Baixo, 2 Normal, 3 Alto, 4 Urgente), `ticket_type` (Internal/External), `customer`, `organization`, `category`, `department`, `operator` (atendente vinculado)
- **Estado:** `situation` (`id`, `description`, `apply_date`), `current_status` e histórico `status[]` (início e fim com atendente e data)
- **Datas e SLA:** `creation_date`, `schedule_date`, `first_reply_date`, `end_date`, `sla.startup`/`sla.deadline` (`date`, `accomplished`)
- **Tempo e custo:** `work_time`, `elapsed_time` (segundos), `cost`
- **Outros:** `evaluation` (nota 1–5: Péssimo…Ótimo; `problem_solved`; `comment`), `attachments[]`, `replies[]` (`sender_type` C/A, anexos, tempo de trabalho), `custom_fields` (abertura/encerramento/avaliação), `parent_ticket_id`, `reopened`, `closed_by_inactivity`, `tags[]`, `stopwatch[]`

Operações: consultar, criar, responder (atendente/cliente), finalizar, **vincular atendente**, **transferir** (departamento e/ou atendente), comentar, avaliar, iniciar/encerrar status. A vinculação **não documenta** erro específico para "chamado já vinculado" (só 401/403/404) (W32).
