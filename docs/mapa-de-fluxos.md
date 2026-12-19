# Mapa de fluxos

> Fase 1 — investigação. Fluxos do TomTicket reconstruídos a partir de evidência pública e observação local.
> Legenda: **[O]** observada · **[I]** inferida · **[D]** desconhecida. Telas (T..) e componentes (C..) em [catalogo-de-telas-e-componentes.md](catalogo-de-telas-e-componentes.md); fontes em [evidencias-e-limitacoes.md](evidencias-e-limitacoes.md).
> "Interações" conta cliques ou envios a partir do ponto de partida indicado, sem contar digitação. Contagem **[I]** quando derivada de capturas, não de execução.

## Visão geral

```mermaid
flowchart LR
    A[Abertura<br/>F02 externo · F03 interno · e-mail/API/chat] --> B{Atribuição<br/>automática?}
    B -- não/sem elegível --> Q[Fila do departamento<br/>aba Novos Chamados]
    B -- sim --> V[Vinculado a um atendente]
    Q -->|F04 Me Vincular| V
    V -->|F06 Responder| R[Ciclo cliente ↔ atendente]
    R --> V
    V -->|F09 Transferir p/ Sem Atendente| Q
    V -->|F09 Transferir p/ outro atendente| V
    V -->|F10 Escalonar| E[Chamado filho em outro departamento]
    E -.->|bloqueia finalização do pai| V
    V -->|F12 Finalizar| F[Finalizado]
    V -->|F13 Cancelar| C[Cancelado]
    F -->|F15 Reabrir · limite de dias| V
    V -->|F14 Excluir| L[Lixeira · 7 dias]
    L -->|Restaurar| V
```

## Ciclo de "Situação" (automática) [O W7, IMG9; transições [I]]

```mermaid
stateDiagram-v2
    [*] --> AguardandoAtendente: criado
    AguardandoAtendente --> AguardandoAtendente: atendente vinculado
    AguardandoAtendente --> RespondidoAguardaCliente: atendente responde
    RespondidoAguardaCliente --> RespondidoAguardaAtendente: cliente responde
    RespondidoAguardaAtendente --> RespondidoAguardaCliente: atendente responde
    AguardandoAtendente --> Finalizado
    RespondidoAguardaCliente --> Finalizado
    RespondidoAguardaAtendente --> Finalizado
    AguardandoAtendente --> Cancelado
    RespondidoAguardaCliente --> Cancelado
    RespondidoAguardaAtendente --> Cancelado
    Finalizado --> [*]
    Cancelado --> [*]
```

Nomes oficiais (W7): "Aguardando Atendente", "Respondido, aguardando resposta do cliente", "Respondido, aguardando resposta do atendente", "Finalizado", "Cancelado". Na lista (IMG9) aparecem também os textos "**Sem atendente vinculado**" e "**Aguardando interação do atendente**". **[I]** São variantes de exibição de "Aguardando Atendente" antes e depois da vinculação. O destino de um chamado reaberto, as transições a partir de Cancelado e o efeito de uma transferência sobre a situação são **[D]**.

---

## F01 · Login no console — [O] R5–R7, W25

1. Abrir `console.tomticket.com` (ou o app desktop, que abre direto nessa página).
2. Preencher Conta, Email e Senha (obrigatórios); marcar "Conectar automaticamente" (opcional).
3. "Entrar" → "Meu Painel" (T03/T04).

Desvios: "Esqueceu sua senha?" / "Esqueceu sua conta?". Mensagens de erro, 2FA e bloqueio [D].
**Interações:** 1 (Entrar).

## F02 · Abrir chamado externo em nome do solicitante (equivale à recepção registrando) — [O] W27; [D] validações

1. Menu lateral → **"Novo Chamado"** (botão principal).
2. **Solicitante:** selecionar o cliente; se não existir, clicar em "Adicionar" ao lado e cadastrar sem sair da tela.
3. Preencher Departamento, Categoria, Assunto e Mensagem.
4. Opções: "Receber respostas do solicitante por e-mail"; "Solicitante receberá resposta por e-mail".
5. Prioridade.
6. **Responsável** (só gerente/administrador): escolher o atendente ou deixar em branco.
7. Enviar ("Criar Chamado" no fluxo interno; o rótulo do externo não foi confirmado).

**Resultado:** com responsável definido, o chamado já nasce vinculado. Sem responsável, vai para "Novos Chamados" do departamento ou para a atribuição automática, se ativa (W10).
**Interações [I]:** ≈ 6–8 (abrir, 4–5 seleções, enviar).

## F03 · Abrir chamado interno (entre departamentos) — [O] W18

1. Seta "▾" do botão "Novo Chamado" → **chamado interno**.
2. Departamento, Categoria, Assunto, Mensagem, Prioridade, "Representar departamento"; Atendente (admin/gerente).
3. **"Criar Chamado"**.
4. Acompanhamento em Meus Chamados → **Internos**. Os internos respondidos aparecem na tela inicial se a política estiver ativa.

## F04 · Assumir chamado da fila ("Me Vincular") — [O] W25, IMG10–IMG12

1. Início → aba **"Novos Chamados"** (contador vermelho mostra quantos há).
2. Clicar no chamado → tela **"Vincular Chamado"** (T06) com o resumo.
3. (Opcional) editar pelo lápis; marcar "Receber respostas do cliente por email".
4. **"Me Vincular"** → o atendente vira responsável e vai para T07 (Detalhes).

**Interações [I]:** 3 (aba → chamado → Me Vincular).
**Concorrência:** o que acontece se dois atendentes clicam "Me Vincular" quase juntos é **[D]**. A API de vinculação não documenta erro de "já vinculado" (W32).
**Alternativa:** administradores e gerentes podem vincular **outro** atendente (W25).

## F05 · Atribuição automática — [O] W10 (Enterprise)

1. Chamado criado **sem atendente** por qualquer origem: painel, e-mail, API, WhatsApp, formulários, recorrência, escalonamento etc.
2. Regra efetiva = a do departamento ("Usar configuração da conta", Desativada, Aleatória, Mais tempo sem chamado).
3. Sem atendente **ativo** elegível no departamento ou na carteira → fica sem atendente (fila).

Notificação ao atendente atribuído: [D].

## F06 · Responder ao cliente — [O] W25, IMG13

1. T07 → "↩ Responder" → editor rico abre no lugar.
2. Texto + (opcional) resposta padrão, anexo, tempo de trabalho (relógio → início/fim → "Aplicar Horário").
3. **"Enviar Resposta"** → a situação passa a "Respondido, aguardando resposta do cliente" (W7).

Restrição: só responde quem está vinculado (permissão "Responder: só chamados vinculados ao próprio atendente", W16).

## F07 · Alterar / encerrar status (manual) — [O] W8, IMG6, IMG16

1. T07 → "Mais" → **"Alterar Status…"** → modal T08.
2. Escolher o status e escrever um comentário opcional (**visível ao cliente**) → **"Alterar"**.
3. Linha do tempo: selo "{STATUS} - INICIADO". Para encerrar: "Mais" → "Encerrar Status Atual" → selo "{STATUS} - ENCERRADO".

Ao finalizar o chamado, o status em andamento é encerrado automaticamente (W8).
**Interações [I]:** 3 (Mais → Alterar Status → Alterar).

## F08 · Comentário interno — [O] W23, W25, IMG6

1. "Mais" → **"Comentário Interno…"** (G3) / "Comentar…" (G2).
2. Texto → salvar. Aparece no histórico com marcador de interno; **não** vai para o cliente.

Edição ou exclusão do comentário e notificação: [D].

## F09 · Transferir (inclui devolver à fila) — [O] W25, W33, IMG6

1. "Mais" → **"Transferir"**.
2. Escolher Departamento e Atendente.
3. Confirmar.

**Regra-chave:** escolher **"Sem Atendente"** devolve o chamado à aba "Novos Chamados" do departamento: é a **reabertura da fila**.
Depende da permissão "Transferir chamado para outro departamento ou atendente" (W16). Efeito sobre a situação e o SLA: [D].

## F10 · Escalonar (chamado filho) — [O] W11

1. "Mais" → **"Escalonar Chamado"** → formulário (Departamento, Categoria, Assunto, Mensagem, Prioridade) → "Criar Chamado".
2. O filho entra na fila do departamento destino; alguém precisa **se vincular**.
3. Respostas no filho geram notificação no **sino** para quem criou o escalonamento; o pai mostra as notificações dos filhos.
4. O pai **só finaliza** depois que todos os filhos estiverem finalizados. O cliente não vê os filhos e o atendente do filho não acessa o pai.

## F11 · Editar chamado — [O] W12

- **Antes da vinculação:** lápis → Mensagem, Departamento, Categoria, Prioridade.
- **Depois:** "Mais" → "Editar" → todos os campos de abertura, incluindo os personalizados.
- **Nunca editáveis:** data/hora de criação, respostas (de atendente e de cliente), dados de finalização.

## F12 · Finalizar — [O] W25, IMG15; regras extras W5/W34

1. T07 → **"Finalizar"** (verde, topo) → modal T09.
2. Motivo (texto padrão "Chamado finalizado."; respostas padrão disponíveis) + tempo de trabalho (HH:MM).
3. **"Finalizar"**.

Bloqueios possíveis: escalonamentos abertos (W11), checklist incompleto (W34 #11), aprovação de gerente ou cliente (W34 #5–6), justificativa de SLA vencido (W34 #19–20). Avaliação do cliente após a finalização (W34 #26; API `evaluation`).
**Interações [I]:** 2 (Finalizar → Finalizar).

## F13 · Cancelar — [O] existência IMG5/IMG6; [D] fluxo

Botão "Cancelar" no topo de T07 e item "Cancelar" no menu "Mais". A situação vai para "Cancelado" (W7). Confirmação e motivo: [D].

## F14 · Excluir e restaurar — [O] W25, W35 #43, W24

"Mais" → "Excluir" → **Lixeira por 7 dias** → restaurar em Administração > Lixeira. Exclusões ficam na auditoria (se ativada). Depende de permissão (W16).

## F15 · Reabrir chamado finalizado — [O] W28, W16, W34 #21–22; [D] interface

- Permissão "Reabrir chamados finalizados"; limite de dias configurável (ou "Ilimitado").
- Opção de limpar a avaliação anterior ao reabrir.
- No Enterprise, a reabertura pelo cliente pode exigir aprovação.
- Botão, situação resultante e atendente após reabrir: [D].

## F16 · Atendimento online: atender da fila de chat — [O] W26, IMG17

1. Atendimento → Atendimento (ou ícone de chat na barra superior, com contador).
2. "Em Espera {n}" lista nome e e-mail → botão **"Atender"** → a conversa vai para "Conversas Abertas".

Aviso sonoro de novo atendimento ou mensagem existe como recurso (W3); recusar não aparece [D].

## F17 · Busca avançada e exportação — [O] W19, IMG9

1. Chamados → Busca Avançada.
2. Montar grupos e regras (E/OU) → "Buscar".
3. "Colunas" para escolher as colunas · "Exportar ▾" (XLS/HTML) · "Opções ▾" para salvar e compartilhar o filtro.

Exportações ficam na auditoria (W24).

---

## Fluxos do app desktop

### D1 · Iniciar o app — [O] L2, L3
1. Atalho do Menu Iniciar "TomTicket Desktop" (não há atalho na área de trabalho por padrão nem início automático).
2. Janela 1024 × 768 abre direto em `console.tomticket.com/login` → F01.
3. Em paralelo (100 ms): verificação de atualização → D2 se houver versão diferente.

### D2 · Atualização do app desktop — [O] L2 (código); [O] L3 sem atualização disponível

```mermaid
flowchart TD
    S[Início do app] --> G[GET version.json]
    G -->|erro de rede| X[Ignora em silêncio · log no console]
    G -->|versão igual| N[Nada acontece]
    G -->|versão diferente| D{"Atualização Disponível<br/>Deseja atualizar?"}
    D -->|Agora não| N
    D -->|Sim| P[Janela 'Baixando atualização']
    P -->|usuário fecha| C{"Confirmar: fechar interrompe o download"}
    C -->|Cancelar| P
    C -->|Fechar| Q[Aborta e ENCERRA o app]
    P -->|HTTP ≠ 200 ou erro| E1[Erro no download]
    P -->|concluído| I[Executa instalador → encerra o app]
    I -->|falha| E2[Erro ao executar instalador]
```

### D3 · Fechar o app — [O] L2, L3
Clicar no X (ou Arquivo → Sair / Ctrl+Q) → o app **encerra por completo**. Não existe "minimizar para a bandeja". Por consequência, **nenhum alerta chega com o app fechado** [I].

### D4 · Notificação na área de trabalho — [D] (requer conta)
O caminho previsto pelo código é: página → `window.api.sendNotification(title, body)` → notificação. Ver a ressalva de provável defeito em [referencia-tomticket-desktop.md §6](referencia-tomticket-desktop.md#6-notificações-e-sons). Gatilhos (novo chamado? mensagem?), som e clique na notificação: [D].
