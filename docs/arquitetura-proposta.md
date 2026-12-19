# Arquitetura — opções e decisão para o MVP (v0.3)

> **v0.3 — 18/10/2026.** **Decisão da Fase 3:** Opção A (ASP.NET Core + SignalR + WPF + PostgreSQL), com EF Core, **painel em React + TypeScript** (no lugar das "páginas simples" da v0.2) e **servidor Windows**. A comparação abaixo fica como registro.
> Versões validadas e estrutura da solução: [implementacao.md](implementacao.md).
> Base: [especificacao-funcional-mvp.md](especificacao-funcional-mvp.md) v0.2. Prioridades do MVP: simplicidade, confiabilidade, manutenção fácil, rede interna, tempo real e facilidade para a equipe.

## 1. O que qualquer opção precisa fazer

O desenho é o mesmo nas duas opções; só a tecnologia muda.

| # | Mecanismo | Atende |
|---|---|---|
| 1 | **Um servidor interno e um banco PostgreSQL.** Sem outras peças | ARQ2 |
| 2 | **Aceite atômico:** uma única gravação condicional ("passa para Em atendimento **só se** ainda estiver aguardando"). Se nada foi alterado, outro atendente já assumiu | RN-09, RN-11 |
| 3 | **Repetição e "Lembrar em 1 hora":** o horário do próximo alerta de cada demanda e de cada adiamento fica gravado no banco, e o servidor verifica a cada poucos segundos o que venceu. Sobrevive a reinícios | RN-17, RN-20, RN-49 |
| 4 | **Tempo real:** o app e o painel mantêm uma conexão permanente (WebSocket) com o servidor. Ela só **avisa**; ao (re)conectar, o cliente pede o estado atual e mostra o resumo | RN-44 a RN-48 |
| 5 | **Pop-up próprio e som tocado pelo app**, sem depender das notificações do Windows nem do "Não perturbe" | RN-31, RN-33 |
| 6 | **HTTPS** na rede interna, com certificado da empresa, servido pela própria aplicação; login com contas locais | S2 |

## 2. As duas opções

| | Opção A | Opção B |
|---|---|---|
| Servidor e painel web | ASP.NET Core + SignalR (páginas servidas pelo próprio servidor) | Node.js + Socket.IO (páginas servidas pelo próprio servidor) |
| App Windows | WPF (.NET) | Electron |
| Banco | PostgreSQL | PostgreSQL |
| Linguagem | C# no servidor e no app; HTML/JavaScript simples no painel | JavaScript/TypeScript em tudo |

## 3. Comparação

| Critério | Opção A — .NET + WPF | Opção B — Node + Electron |
|---|---|---|
| **Complexidade** | Uma linguagem no servidor e no app, mas **duas tecnologias de tela**: WPF no app e HTML no painel. A bandeja usa um componente do WinForms dentro do WPF. Reconexão pronta no SignalR | Uma linguagem e **uma tecnologia de tela** (HTML) no app e no painel. Bandeja, instância única e "iniciar com o Windows" são funções prontas do Electron. Reconexão pronta no Socket.IO |
| **Desempenho** | Servidor: folga para dezenas de técnicos. App: ordem de 50–100 MB de memória por PC | Servidor: folga equivalente. App: ordem de 150–300 MB por PC (o Electron inclui um navegador Chromium) |
| **Facilidade de manutenção** | .NET tem versão LTS a cada 2 anos, com 3 anos de suporte; WPF é estável; poucas dependências externas | O Electron lança uma versão principal a cada ~8 semanas e só corrige as 3 mais recentes, então **atualizar o Electron é tarefa recorrente**. Na Fase 1, o invólucro do TomTicket rodava um Chromium com cerca de 10 meses de defasagem. As dependências npm mudam com frequência |
| **Implantação no Windows** | Servidor roda como serviço do Windows de forma nativa. App: instalador + runtime .NET (ou pacote que já inclui o runtime) | Servidor: o Node precisa de um utilitário para rodar como serviço no Windows (no Linux não). App: um instalador de ~80–120 MB, sem pré-requisitos |
| **Notificações** | Janela própria sempre visível, exibida sem tomar o foco; som tocado pelo app | O mesmo, com recursos equivalentes |
| **Experiência da equipe** | Desconhecida (Q28). Favorável se a equipe conhece C#/.NET | Desconhecida (Q28). Favorável se a equipe conhece JavaScript/web |
| **Infraestrutura necessária** | 1 servidor (Windows ou Linux) com runtime .NET; PostgreSQL; certificado interno. Nos PCs, runtime .NET (ou app autocontido) | 1 servidor (Windows ou Linux) com Node.js; PostgreSQL; certificado interno. Nos PCs, nada além do instalador |

## 4. Síntese

| Critério | Vantagem |
|---|---|
| Complexidade | Empate: B um pouco mais simples no app (mesmo HTML do painel); A um pouco mais simples no servidor Windows |
| Desempenho | Empate no servidor; A no app (menos memória) |
| Facilidade de manutenção | **A** (menos atualizações obrigatórias) |
| Implantação no Windows | A no servidor; B no app |
| Notificações | Empate |
| Experiência da equipe | **Decide** (Q28) |
| Infraestrutura | Empate |

**Leitura objetiva:** nos critérios técnicos as opções ficam próximas, com vantagem de A em manutenção. A **experiência da equipe** é o fator que mais muda o resultado. Nenhuma das duas é adotada até Q28 e Q29 serem respondidas.

## 5. Riscos comuns

| Risco | Mitigação (nas duas opções) |
|---|---|
| Dois responsáveis por corrida | Gravação condicional; teste CONC-03 com 1.000 repetições |
| Alertas duplicados após reconexão | Identificador por apresentação e resumo na reconexão (DUP, REC) |
| Servidor único fora do ar | Backup diário com restauração testada; a recepção volta ao procedimento manual até a volta |
| Certificado interno atrasar a entrega | Envolver a TI desde o início |
| Específico de B | Rotina para atualizar o Electron |
| Específico de A | Runtime .NET nos PCs (ou distribuir o app com o runtime incluído) |

## 6. Fora desta proposta

Proxy reverso obrigatório · Redis · filas de mensagens · microsserviços · contêineres/Kubernetes · Active Directory (S2) · atualização automática do app (S16) · frameworks de front-end além do React (o React foi decidido na Fase 3; o build é servido pelo próprio servidor).

## 7. Para decidir

| Pendência | Pergunta |
|---|---|
| Q28 | **Resolvida (Fase 3):** Opção A + React/TypeScript |
| Q29 | **Resolvida (Fase 3):** servidor Windows com PostgreSQL no servidor interno; PCs recebem o app por instalador (S16) |
| Q30 | Quantos técnicos e quantas demandas por dia (para os testes de carga)? |
