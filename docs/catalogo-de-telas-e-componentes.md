# Catálogo de telas e componentes

> Fase 1 — investigação. Referência visual e estrutural para recriar uma experiência **equivalente** com código, identidade visual e ativos **próprios**. Nada aqui autoriza copiar logotipo, ilustrações, ícones, textos de marketing ou CSS do TomTicket.
> Legenda: **[O]** observada · **[I]** inferida · **[D]** desconhecida. Geração da interface (G1–G4) definida em [referencia-tomticket-web.md §1](referencia-tomticket-web.md#1-escopo-e-método). As linhas "➜ Para o nosso produto" são **sugestões de desenho**, não observações.

## 1. Tokens visuais observados

### 1.1 Cores (amostragem de pixel; ± pequenas variações por compressão)

| Papel | Valor | Onde | Classe | Fonte |
|---|---|---|---|---|
| Menu lateral (fundo) | `#383D46` (padrão configurável; amostrado `#373D44`) | G4 | [O] | IMG4, IMG2 |
| Menu lateral (item ativo / secundária) | `#575E6C` (amostrado `#565E6C`) | G4 | [O] | IMG4, IMG2 |
| Texto do menu | `#FFFFFF` (padrão; itens inativos renderizam ≈ `#9D9EA1`) | G4 | [O] | IMG4, IMG2 |
| Primária (ações principais) | roxo `#7711FA` ≈ `#7B16FF` | G4 (Novo Chamado, Criar Dashboard, Entrar, links do login, sublinhado de aba) | [O] | R5, IMG2 |
| Botão principal configurável | "Cor Botão Principal" (exemplo do artigo: `#AB2B2B`) | G4 (botões "Criar …" da administração) | [O] | IMG4, W6 |
| Sucesso / confirmação | `#5CB85C` (Finalizar, Me Vincular, Enviar Resposta, Salvar Modificações, Alterar) | G2/G3 | [O] | IMG5, IMG12, IMG15 |
| Fundo da área de conteúdo | `#F0F2F6` | G4 | [O] | IMG2 |
| Superfície (cartões, barra superior) | `#FEFEFC` ≈ branco | G4 | [O] | IMG2 |
| Botão secundário | `#F5F5F5` com borda cinza | G3 | [O] | IMG5 |
| Contador / alerta | `#F74D4F` | G4 (sino) | [O] | IMG2 |
| Selo de status "encerrado" (exemplo) | `#3E4D66` | G3 | [O] | IMG5 |
| Fundo de entrada de status na linha do tempo | `#F0F5F9` | G3 | [O] | IMG5 |
| Prioridade Baixa / Normal / Alta / Urgente | `#42A046` / `#049BE5` / `#FBB30C` / `#E63A34` | G4 (rosca) | [O] aprox. | IMG2 |
| Campo de formulário (login) | fundo `#FAF5FF`, borda `#E8D5FF` | G4 | [O] | R5 |
| Painel de login (degradê) | `#202531` → `#5F2A43` | G4 | [O] | R5 |
| Selos de situação na lista | laranja "Aguardando", verde "Aberto" | G3 | [O] (cor não amostrada) | IMG9 |

### 1.2 Tipografia

| Aspecto | Observação | Classe | Fonte |
|---|---|---|---|
| Família | Sans-serif humanista/geométrica muito parecida com **Inter** nas gerações G3 e G4; Helvetica/Arial (Bootstrap 3) na G2 | [I] (arquivo de fonte não identificado) | R5, IMG5, IMG10 |
| Escala (login, viewport de 1783 px) | H1 ≈ 40 px negrito; subtítulo ≈ 20 px regular; rótulos ≈ 18 px médio; campos ≈ 18 px; botão ≈ 20 px negrito; links do rodapé ≈ 13 px negrito | [O] medido na captura | R5 |
| Escala (painel G4, captura ≈ 1754 px) | Título da página ≈ 24 px; título de widget ≈ 20 px; subtítulo de widget ≈ 13 px; itens de menu ≈ 14 px médio | [O] medido na captura | IMG2 |
| Ênfase | Nome do autor em negrito + papel em cinza claro; selos de status em caixa alta, ≈ 11 px, negrito | [O] | IMG5 |

### 1.3 Forma, espaçamento e ícones

- Cantos: cartões ≈ 12 px (G4); botões e campos ≈ 6–8 px (G4); botões G2/G3 ≈ 3–4 px [O medido].
- Grade de widgets: 4 colunas com ≈ 24 px de espaço entre elas; respiro interno do cartão ≈ 16–20 px [O IMG2].
- Ícones: estilo de contorno (G3/G4, ex.: lixeira, ×, impressora, balões, etiqueta, relógio, play, documento, elo, setas, lápis, lista no menu "Mais") e Font Awesome sólido (G1/G2) [O IMG6, IMG14, R6].
- Sombras: cartões G4 praticamente sem sombra, recortados pelo contraste com o fundo `#F0F2F6` [O IMG2].

➜ **Para o nosso produto:** usar a mesma **estrutura** de tokens (fundo de conteúdo neutro, superfícies brancas, primária saturada, verde para concluir, vermelho para alertas, 4 cores de prioridade), com **paleta e tipografia próprias**.

## 2. Telas

Formato: **ID · nome** — geração · classe · fonte → layout → elementos → estados/interações.

### T01 · Login — G4 · [O] · R5–R7, IMG1
- **Layout:** 2 colunas 50/50 (ilustração | formulário); abaixo de ≈ 768 px, só o formulário.
- **Elementos:** logotipo; H1 "Bem-vindo"; subtítulo; Conta*, Email*, Senha* (ícone à esquerda dentro do campo); botão primário em largura total "Entrar"; caixa "Conectar automaticamente"; links "Criar uma conta", "Esqueceu sua senha?", "Esqueceu sua conta?", "Privacidade", "Termos". (* = obrigatório)
- **Estados:** foco, erro e carregando não observados [D].
- ➜ Nosso produto não é multiempresa: o campo "Conta" não se aplica (ver [decisoes-pendentes.md](decisoes-pendentes.md)).

### T02 · Estrutura do console (menu lateral + barra superior) — G4 · [O] · IMG2, IMG3, W6
- **Menu lateral** ≈ 260 px, escuro: logotipo → botão primário "Novo Chamado ▾" → 13 itens (ícone + rótulo + chevron nos que têm submenu); botão circular de recolher na borda.
- **Barra superior** branca: busca (abre modal) · agenda · sino com contador · chat · avatar ▾.
- **Conteúdo:** fundo `#F0F2F6`; título da página + ações à direita.

### T03 · Meu Painel (dashboards) — G4 · [O] · IMG2, IMG3, W6, W35
- **Topo:** título "Meu Painel[: aba]" + "⋮" + "Criar Dashboard".
- **Abas** de dashboards (Padrão, Atendentes…), "paginados".
- **Grade** de widgets em cartões (título, subtítulo, "⋮"); cartão tracejado "Adicionar Widget".
- **Tipos de widget observados:** estado vazio textual, rosca com legenda, tabela com contadores coloridos, número grande + blocos Hoje/Semana/Mês, lista.

### T04 · Página inicial com abas de chamados — G2 · [O] · IMG10, IMG11, W21
- **Cartão "Meu Painel"** com 6 abas (ver [referencia-tomticket-web.md §5](referencia-tomticket-web.md#5-página-inicial-do-atendente--lista-em-abas)), contador vermelho na aba e botão ↻ à direita.
- **Tabela** com rolagem horizontal; estado vazio "Não foram encontrados chamados.".
- **Interação:** clicar numa linha abre T06 (se sem atendente) ou T07.

### T05 · Lista de chamados / Busca Avançada — G3 · [O] · IMG9, IMG8, W19, W14
- **Topo:** título "Chamados: Busca Avançada" + "Opções ▾".
- **Construtor de filtros** (caixa tracejada verde-água): "Condição do Grupo: E | OU"; linha de regra [coluna ▾] [operador ▾] [valores ▾ em chips] [×]; ações Criar Sub Grupo / Criar Regra / Remover; "Adicionar grupo"; link "Usar Busca Avançada Básica".
- **Ações:** Buscar (verde, esquerda) | Colunas · Exportar ▾ (azul-claro, direita).
- **Resultado:** "{n} Chamados Encontrados" + tabela (colunas configuráveis; selo de situação junto ao assunto; "Não definido" para atendente vazio).
- **Não observado:** paginação, seleção em massa, ordenação por cabeçalho [D].

### T06 · Vincular Chamado (assumir) — G2 · [O] · IMG12, W25
- **Cabeçalho:** "Vincular Chamado: #{n} - {assunto}" + selo "Chamado Interno" (opcional) + "Cancelar".
- **Corpo:** pares rótulo/valor alinhados à direita (Mensagem, Departamento, Categoria, Prioridade, Data/Hora, Inicialização | Cliente, Email).
- **Rodapé:** caixa "Receber respostas do cliente por email"; **"Me Vincular"** (verde, esquerda) / "Cancelar" (direita).
- **Interação:** lápis (editar antes de vincular) no topo direito (W12).

### T07 · Detalhes do Chamado — G3 (+G2) · [O] · IMG5, IMG6, IMG13
- **Cabeçalho:** "Detalhes do Chamado: #{n} - {assunto}" | [⏱] [Mais ▾] [Finalizar] [Cancelar].
- **Grade:** coluna principal ≈ 66% (linha do tempo) + coluna lateral ≈ 33% (cartões Cliente, Informações do Chamado, Rótulos).
- **Linha do tempo:** ver C10; respostas abrem o editor C13 no lugar.

### T08 · Modal Alterar Status — G2 · [O] · IMG16
- Status (seleção) + Comentário (visível ao cliente) → [Alterar] [Fechar].

### T09 · Modal Finalizar Chamado — G2 · [O] · IMG15
- Motivo (editor rico, texto padrão "Chamado finalizado.") + "Exibir respostas padrões" + Tempo de trabalho (HH, MM) → [Finalizar] [Fechar].

### T10 · Modal/tela Transferir Chamado — [O] por texto · W25
- Departamento + Atendente (opção "Sem Atendente") → confirmação. Layout [D] (captura não examinada).

### T11 · Escalonar Chamado (formulário) — [O] por texto · W11
- Departamento, Categoria, Assunto, Mensagem, Prioridade → "Criar Chamado".

### T12 · Novo Chamado (externo/interno) — [O] por texto · W27, W18
- **Externo:** Solicitante (seleção + "Adicionar" para cadastrar sem sair da tela), Departamento, Categoria, Assunto, Mensagem, "Receber respostas do solicitante por e-mail", "Solicitante receberá resposta por e-mail", Prioridade, Responsável (só gerente).
- **Interno:** Departamento, Categoria, Assunto, Mensagem, Prioridade, Representar departamento, Atendente (admin/gerente) → "Criar Chamado".
- Campos obrigatórios e mensagens de validação [D].

### T13 · Configurar Conta (administração) — G3/G4 · [O] · IMG4
- **2 colunas:** navegação de seções à esquerda (campo "Pesquisar..." + lista de links, item ativo com borda) e formulário à direita (título da seção, subseções com H2, pares rótulo + campo + amostra de cor) → "Salvar Modificações" (verde).
- **Seções vistas:** Dados da Empresa, Política de Chamados, Política de Atendimento Online, Horários de Atendimento, Turno Padrão de SLA, Turno Extra de SLA, Blacklist, Chamados Inativos, Logotipo e Cores, Configurar Painel de Help Desk, Interface do Help Desk, Configurar Base de Conhecimento, Interface da Base de Conhecimento, Links Personalizados, API, Login da Empresa, Notificação de Cota de Horário, Impressão de Chamado, Listagem de Chamados, Ordem Inicial…

### T14 · Configurar colunas da listagem — G2 · [O] · IMG8
- Lista de 20 caixas (colunas) + "Exibição de Cores" (Prioridade, Status) → "Salvar Modificações".

### T15 · Grupo de Permissões — [O] · IMG7, W16
- Seções Chamados, Atendimento Online, Relatórios, Clientes, Documentação, Informações de Clientes. Cada uma tem uma seleção "Visualizar" (níveis) e caixas de atividades.

### T16 · Atendimento Online (fila de chat) — G1 · [O] · IMG17, W26
- Área de conversa + coluna "Em Atendimento" / "Em Espera {n}" com botão vermelho "Atender".

### T17 · Auditoria de Dados — [O] por texto · W24
- Lista de registros + filtros (Tipo de operação, Local, Período, Usuário, Atendente, Cliente) + botão "Configurar". Layout [D].

### T18 · Janela do app desktop — [O] · L3, `capturas/desktop-01-janela-login.png`
- Moldura nativa + barra de menu "Arquivo · Editar" + conteúdo web (T01 em diante).

### T19 · Janela "Atualizando" (desktop) — [O] código · L2
- 400 × 250, sem redimensionar; texto central "Baixando atualização" (18 px, sem-serifa) + GIF de carregamento de 40 px.

### T20 · Diálogos nativos (desktop) — [O] código · L2
- "Atualização Disponível" [Sim | Agora não] · "Confirmar" fechar download [Cancelar | Fechar] · "Erro no download" · "Erro ao executar instalador" · "Erro / Sistema operacional não suportado.".

## 3. Componentes

| ID | Componente | Anatomia e estados observados | Classe | Fonte |
|---|---|---|---|---|
| C01 | Botão primário | Fundo roxo, texto branco negrito, cantos arredondados; variante dividida com "▾" (Novo Chamado) | [O] | IMG2, R5 |
| C02 | Botão de confirmação | Verde `#5CB85C`, texto branco (Finalizar, Me Vincular, Enviar Resposta, Alterar, Buscar, Salvar Modificações) | [O] | IMG5, IMG12, IMG9 |
| C03 | Botão secundário | Cinza-claro com borda, texto escuro (Cancelar, Fechar, Mais ▾) | [O] | IMG5, IMG15 |
| C04 | Botão de ação destrutiva | Link/texto vermelho "Remover"; item "Excluir" no menu | [O] | IMG9, IMG6 |
| C05 | Menu suspenso de ações ("Mais") | Lista com ícone + rótulo, grupos separados por filete; reticências ("…") indicam que abre diálogo | [O] | IMG6 |
| C06 | Selo de situação/status | Pílula pequena colorida; caixa alta na linha do tempo; laranja "Aguardando", verde "Aberto" na lista | [O] | IMG5, IMG9 |
| C07 | Contador | Quadrado/pílula vermelho com número branco, sobre ícone ou ao lado do rótulo da aba | [O] | IMG2, IMG11 |
| C08 | Abas | Texto; ativa em negrito + sublinhado (roxo na G4; borda tipo Bootstrap na G2) | [O] | IMG2, IMG10 |
| C09 | Cartão de widget | Superfície branca, título, subtítulo, "⋮", conteúdo, estado vazio centralizado em cinza | [O] | IMG2 |
| C10 | Linha do tempo | Avatar + nome (negrito) + papel (cinza) + data à direita; selos de status; conector vertical verde; fundo distinto para eventos | [O] | IMG5 |
| C11 | Cartão lateral de informações | Cabeçalho cinza com título; pares rótulo (direita) / valor (esquerda); botão "Mostrar Detalhes" | [O] | IMG5, IMG13 |
| C12 | Tabela de chamados | Cabeçalho negrito, linhas com filete, rolagem horizontal, selo junto ao assunto, placeholder "Não definido" | [O] | IMG9, IMG11 |
| C13 | Editor de texto rico | Barra com ≈ 20 ferramentas; área com placeholder; ações de anexo, respostas padrão e tempo | [O] | IMG13, IMG15 |
| C14 | Modal | Cabeçalho com título + "×", corpo com rótulos em negrito acima dos campos, rodapé com confirmar (verde, esquerda do par) + Fechar | [O] | IMG15, IMG16 |
| C15 | Campo com ícone | Rótulo acima, ícone à esquerda dentro do campo, placeholder "Digite …" | [O] | R5 |
| C16 | Construtor de regras | Grupo E/OU, linhas coluna/operador/valores (chips com ×), subgrupos | [O] | IMG9 |
| C17 | Seleção múltipla com chips | Valores como pílulas com "⊗" | [O] | IMG9 |
| C18 | Item de menu lateral | Ícone de contorno + rótulo + chevron; ativo com fundo arredondado | [O] | IMG2 |
| C19 | Busca global | Campo "Pesquisar" compacto na barra superior → resultados em modal | [O] | IMG2, W6 |
| C20 | Sino de notificações | Ícone + contador; lista de notificações [D] (painel aberto não visto) | [O] / [D] | IMG2, W11 |
| C21 | Estado vazio | Frase única em cinza, centralizada no cartão (ex.: "Não há chamados agendados para hoje.") | [O] | IMG2, IMG3 |
| C22 | Placeholder "Adicionar Widget" | Cartão com borda tracejada + ícone de adicionar + rótulo cinza | [O] | IMG2 |
| C23 | Menu nativo e de contexto (desktop) | Arquivo/Editar; sugestões ortográficas + editar | [O] | L2, L3 |

➜ **Para o nosso produto:** C01–C14 cobrem quase todo o fluxo do técnico. **Faltam** no TomTicket os componentes de **pop-up de alerta desktop**, **ações Assumir/Recusar/Adiar** e **indicador de disputa resolvida**. Esses serão de desenho próprio.
