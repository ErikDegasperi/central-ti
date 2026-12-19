# Evidências e limitações

> Fase 1 — investigação, coleta de **18/10/2026**. Este documento é o índice das fontes citadas nos demais (códigos R*, L*, W*, IMG*) e registra o que **não** pôde ser feito.

## 1. Ambiente e ferramentas

| Item | Valor |
|---|---|
| Máquina | Windows 11 Home 10.0.26200, x64, escala de tela 125% |
| REA | `rea-agents` **6.7.0** via CLI (`npx -y rea-agents@6.7.0 …`); catálogo de 153 comandos / 207 ferramentas MCP; skill v42 |
| Servidor MCP do REA | **Não conectou nesta sessão** (timeout de 30 s na inicialização; registro `claude_code` correto). Todo o trabalho foi feito pela **CLI**, que oferece as mesmas operações |
| Provedores | Ghidra 12.1.4 + JDK 21 disponíveis, mas **não usados**: o executável é o runtime padrão do Electron, e o comportamento do app está em JavaScript. IDA, JADX, Kuna e Hopper não configurados (desnecessários) |
| Navegadores | Chrome 155 (observação via CDP, perfis temporários isolados), Edge 155 (não usado) |
| Pesquisa web | Busca e leitura de páginas públicas. **As leituras de página passam por um resumo automático**: as citações em texto foram conferidas visualmente sempre que havia captura; as demais podem ter pequenas imprecisões de paráfrase |

## 2. Índice de evidências

### 2.1 REA — arquivos em `docs/evidencias/rea/`

| Código | Arquivo | Evidence ID | Operação | Conteúdo |
|---|---|---|---|---|
| R1 | `01-electron-fuses.json` | `ev_34ca6256…98bb9298` | `inspect_electron_fuses` | Fuses do `tomticket-desktop.exe` (SHA-256 `2f8110e7…ec71d2`) |
| R2 | `02-pe-resources.json` | `ev_83edc164…a081d1` | `inspect_pe_resources` | 53 recursos PE (ícones, cursores, versão, manifesto); executado com `--max-file-bytes 268435456` |
| R4 | `04-javascript-application.json` | `ev_b06ec26e…cb185b62d` | `analyze_javascript_application` | `app.asar` (SHA-256 `b6ecd744…3601e`): grafo de 40 nós, 6 arquivos relevantes, 2 BrowserWindow, preload, contextBridge, endpoints, grafo semântico (704 nós) |
| R5 | `05-web-login-screenshot.json` | `ev_28a171b9…c3d301` | `capture_web_screenshot` | Login do console, viewport 1783 × 985 → `capturas/web-01-login-desktop.png` |
| R6 | `06-web-login-page.json` | `ev_906ffca0…eb2eb87` | `inspect_web_page` (acessibilidade; **sem** scripts e sem storage) | Árvore de acessibilidade (96 nós) e lista de 17 recursos carregados |
| R7 | `07-web-login-screenshot-estreito.json` | `ev_2dec383c…29f712` | `capture_web_screenshot` | Login em 508 × 1054 → `capturas/web-02-login-estreito.png` |
| R8 | `08-desktop-browser-targets.json` | `ev_716ecff4…cbca22` | `list_browser_targets` | Alvo único do app desktop; User-Agent com Electron 33.1.0 / Chromium 130 |
| R9 | `09-desktop-electron-targets.json` | `ev_a2dfb926…fceec` | `list_electron_targets` | 0 páginas `file://` |
| R10 | `10-desktop-login-screenshot.json` | `ev_6693228e…1f2451` | `capture_web_screenshot` | Conteúdo da janela desktop → `capturas/desktop-02-pagina-interna-login.png` |

### 2.2 Observações locais

| Código | Descrição | Método |
|---|---|---|
| L1 | Listagem de `C:\Program Files\TomTicket Desktop` e `resources\`; VersionInfo do executável | PowerShell, só leitura |
| L2 | Leitura dos arquivos do invólucro dentro do `app.asar`: `main.js`, `preload.js`, `renderer.js`, `progress.html`, `package.json`, `installer-32/64.iss`, `README.md`, `.gitignore`, mais a listagem de `assets/`, `icons/`, `Output/`, `node_modules/` | Script próprio de leitura do formato ASAR (abre o arquivo só para leitura). As cópias ficaram **apenas na pasta temporária da sessão**, **fora** de `docs/`. Os documentos citam só caminhos, números de linha e textos de interface |
| L3 | Execução do app em 18/10/2026, ≈ 14h58–15h06: janelas, processos, menu, captura nativa, pasta de dados (só nomes), chaves `Run`/`StartupApproved`/pasta Inicializar, fechamento e segunda instância | PowerShell + CDP; captura nativa com `PrintWindow` (ciente de DPI) → `capturas/desktop-01-janela-login.png` |
| L4 | `https://www.tomticket.com/version.json` → `{"win":"2.2025.0825.1","macos":"2.2025.0825.1","linux":"2.2025.0825.1"}` | Leitura web |

### 2.3 Fontes web (acessadas em 18/10/2026)

| Código | URL |
|---|---|
| W1 | https://www.tomticket.com/ |
| W2 | https://www.tomticket.com/downloads |
| W3 | https://www.tomticket.com/recursos |
| W4 | https://www.tomticket.com/termos-de-uso |
| W5 | https://tomticket.tomticket.com/kb |
| W6 | https://tomticket.tomticket.com/kb/recursos/nova-interface-2026 |
| W7 | https://tomticket.tomticket.com/kb/chamados/situacao-do-chamado |
| W8 | https://tomticket.tomticket.com/kb/status-do-chamado/status-do-chamado |
| W9 | https://tomticket.tomticket.com/kb/chamados/inicializacao-de-chamado |
| W10 | https://tomticket.tomticket.com/kb/chamados/atribuicao-automatica-de-atendentes |
| W11 | https://tomticket.tomticket.com/kb/chamados/escalonamento-de-chamados |
| W12 | https://tomticket.tomticket.com/kb/chamados/modos-de-edicao-de-chamados |
| W13 | https://tomticket.tomticket.com/kb/ordenacao-de-chamados-na-pagina-inicial/ordenacao-de-chamados-na-pagina-inicial |
| W14 | https://tomticket.tomticket.com/kb/configuracoes-da-conta/listagem-de-chamados |
| W15 | https://tomticket.tomticket.com/kb/atendentes/atendentes |
| W16 | https://tomticket.tomticket.com/kb/grupo-de-permissoes/grupo-de-permissoes |
| W17 | https://tomticket.tomticket.com/kb/atualizacoes/atualizacao-agosto-2024 |
| W18 | https://tomticket.tomticket.com/kb/chamados-internos/chamados-internos |
| W19 | https://tomticket.tomticket.com/kb/outros/busca-avancada-dinamica |
| W20 | https://tomticket.tomticket.com/kb/smart-view/smart-view |
| W21 | https://tomticket.tomticket.com/kb/dashboard-personalizada/widget-lista-de-chamados |
| W22 | https://tomticket.tomticket.com/kb/enterprise/notificacoes-da-agenda-do-atendente |
| W23 | https://tomticket.tomticket.com/kb/chamados/inserir-comentario-nos-chamados |
| W24 | https://tomticket.tomticket.com/kb/configuracoes-da-conta/auditoria-de-dados |
| W25 | https://tomticket.tomticket.com/kb/configuracoes-iniciais/introducao-para-atendimento-de-chamados |
| W26 | https://tomticket.tomticket.com/kb/atendimento-online-chat/atendimento-online-chat |
| W27 | https://tomticket.tomticket.com/kb/recursos/chamados-externos-via-painel-do-atendente |
| W28 | https://tomticket.tomticket.com/kb/chamados/limite-de-reabertura-de-chamados |
| W29 | https://tomticket.tomticket.com/kb/relatorios |
| W30 | https://tomticket.tomticket.com/kb/api |
| W31 | https://tomticket.tomticket.com/kb/chamados-api/consultar-chamado-individualmente |
| W32 | https://tomticket.tomticket.com/kb/chamados-api/vincular-atendente-em-um-chamado |
| W33 | https://tomticket.tomticket.com/kb/chamados-api/transferir-chamado-api |
| W34 | https://tomticket.tomticket.com/kb/chamados (índice; "#n" = posição do artigo na lista) |
| W35 | https://tomticket.tomticket.com/kb/gestao (índice; "#n" = posição) |
| W36 | https://tomticket.tomticket.com/kb/recursos (índice; "#n" = posição) |
| W37 | https://tomticket.tomticket.com/kb/atendimento-online-chat |

Fontes de terceiros consultadas e **não usadas como evidência** (dados genéricos ou possivelmente desatualizados): blog.invgate.com, b2bstack.com.br, apps.apple.com.

### 2.4 Imagens oficiais examinadas

Base: `https://tomticket-galeria.s3.amazonaws.com/7/`. Imagens de terceiros: só **referenciadas** por URL, **não copiadas** para `docs/`.

| Código | Arquivo | Mostra | Geração |
|---|---|---|---|
| IMG1 | `304030-1773769306312.png` | Login 2026 (no Edge) | G4 |
| IMG2 | `304072-1773771082004.gif` (1º quadro) | Console 2026: menu lateral, barra superior, Meu Painel com widgets | G4 |
| IMG3 | `304201-1773775518042.gif` (1º quadro) | Console 2026: widgets por status, agendados, departamento | G4 |
| IMG4 | `304141-1773773178387.png` | Configurar Conta → Logotipo e Cores (cores padrão do painel) | G3/G4 |
| IMG5 | `284772-1758652452011.png` | Detalhes do Chamado com selos de status na linha do tempo | G3 |
| IMG6 | `284770-1758652319245.png` | Menu "Mais" completo | G3 |
| IMG7 | `350414-1782398297679.png` | Permissão "Visualizar" (5 níveis) | G4 |
| IMG8 | `79981-listagem.png` | Configuração de colunas da listagem | G2 |
| IMG9 | `262816-1747341575529.gif` (1º quadro) | Busca Avançada + resultado em tabela | G3 |
| IMG10 | `168182-1692991704689.png` | Meu Painel com 6 abas (vazio) | G2 |
| IMG11 | `168186-1692991897814.png` | Novos Chamados com contador e tabela | G2 |
| IMG12 | `168187-1692991929822.png` | Vincular Chamado / "Me Vincular" | G2 |
| IMG13 | `168189-1692992037051.png` | Detalhes + editor de resposta | G2 |
| IMG14 | `168227-1692992590107.png` | Menu "Mais" com "Transferir Chamado" | G2 |
| IMG15 | `168246-1692993445154.png` | Modal Finalizar Chamado | G2 |
| IMG16 | `168221-1692992441888.png` | Modal Alterar Status | G2 |
| IMG17 | `8653-Sele%C3%A7%C3%A3o_014.png` | Atendimento Online: Em Espera / Atender | G1 |

### 2.5 Capturas próprias — `docs/capturas/`

| Arquivo | Dimensões | SHA-256 | Origem |
|---|---|---|---|
| `web-01-login-desktop.png` | 1783 × 985 | `4d7925c5bfe2f51eb235635ad610f4b8313ac09a67d8427bef657281578a597e` | R5 (hash igual ao da Evidence) |
| `web-02-login-estreito.png` | 508 × 1054 | `d62e21cdb414499ba81edbde1145c7434c540b1f5c9a01b272b6d492c07e7331` | R7 |
| `desktop-01-janela-login.png` | 1280 × 960 | `92ccb85b562db5d560cc1c70f3053c8d944841cfeea274a1579f814c2e4d3e32` | L3 (PrintWindow) |
| `desktop-02-pagina-interna-login.png` | viewport 1263 × 882 | `c2a27d1c757c8a19c1ceeec9efbd0c35bb5b67c1d7505baefb090cb321866497` | R10 |

As capturas mostram a marca e as ilustrações do TomTicket. São **evidência interna** e não podem ser usadas como ativo do produto.

## 3. O que foi feito, por trilha

| Trilha | Feito | Não feito |
|---|---|---|
| A — pesquisa pública | Site, downloads, recursos, termos; ≈ 40 artigos e índices da central; API; 17 capturas oficiais examinadas | Vídeos do YouTube (não consigo assistir; títulos não coletados) |
| B — ambiente web | Login público em duas larguras: captura, acessibilidade, recursos carregados | Login, telas internas ao vivo, mensagens de erro (sem conta); análise de scripts (Termos) |
| C — desktop | Fuses, recursos PE, análise do asar (REA), leitura do invólucro, execução até o login, ciclo de vida, instâncias, início automático | Notificações reais, sons, telas após o login (sem conta); Ghidra (não aplicável) |

## 4. Limitações

1. **Sem conta TomTicket.** Nenhuma tela interna foi observada ao vivo. Tudo além do login vem de documentação e capturas oficiais, que podem estar desatualizadas ou mostrar configurações específicas, e mistura quatro gerações de interface (G1–G4).
2. **Termos de Uso** (W4, cláusula 4.1, itens 3–4) vedam ao licenciado engenharia reversa e testes de vulnerabilidade. Por isso:
   - não exportei nem analisei os scripts do console web (só nomes de arquivos carregados);
   - não testei vulnerabilidades.

   A análise do invólucro desktop (L2, R4) **foi feita** antes de eu identificar a cláusula e está documentada para a sua avaliação (ver [decisoes-pendentes.md](decisoes-pendentes.md#1-jurídico-e-acesso)).
3. **MCP do REA indisponível** nesta sessão. Usei a CLI: a Evidence fica em arquivos JSON, sem identificadores retidos entre chamadas. O cenário de navegador com ações declaradas (`capture-browser-scenario`) não foi usado porque o esquema de entrada só é exposto via MCP. Usei a rota passiva (`list-browser-targets`, `inspect-web-page`, `capture-web-screenshot`).
4. **`recover_javascript_sources`** exige Wakaru em Linux. Desnecessário aqui, porque o invólucro não é minificado.
5. **Ferramentas de UI nativa do REA** (`capture-native-ui-scenario`, `observe-native-ui`) só funcionam no macOS. As capturas de janela nativa foram feitas com `PrintWindow` (Win32).
6. **Interferência do ambiente:** o terminal herda `ELECTRON_RUN_AS_NODE=1` do VS Code. Como o fuse `RunAsNode` do app está habilitado (R1), a 1ª execução rodou como Node puro ("bad option: --remote-debugging-port") e encerrou. Removi a variável **só no processo filho** e repeti. Usuários normais não são afetados.
7. **Cores** amostradas de capturas com compressão (GIF com paleta reduzida), portanto aproximadas. Medidas de fonte e espaçamento estimadas sobre capturas em escala desconhecida.
8. **Resumos automáticos** das páginas web (ver §1) podem conter paráfrases imprecisas. Pontos críticos (abas, menus, campos, modais) foram confirmados em captura.
9. **Momento da coleta:** retrato de 18/10/2026. O console está em transição para a "Nova Interface 2026" (W6).
10. **Efeitos colaterais da execução:** a primeira execução criou `%APPDATA%\TomTicket` (perfil Chromium). O conteúdo não foi lido. Nenhuma configuração do sistema foi alterada pelo app (sem entradas de início automático). A instalação não foi modificada. Os perfis temporários do Chrome ficaram na pasta temporária da sessão.
