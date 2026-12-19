# Referência — TomTicket Desktop (Windows)

> Fase 1 — investigação. Data da coleta: **18/10/2026**. Alvo: `C:\Program Files\TomTicket Desktop`, versão **2.2025.0825.1**.
> Legenda: **[O]** observada · **[I]** inferida · **[D]** desconhecida. Os códigos entre colchetes (R1, L2, W2…) apontam para o índice em [evidencias-e-limitacoes.md](evidencias-e-limitacoes.md).

## 1. Resumo executivo

| # | Conclusão | Classe | Fonte |
|---|---|---|---|
| 1 | O app desktop é um **invólucro Electron fino**: a janela principal apenas carrega `https://console.tomticket.com/login`. Toda a interface de atendimento é o **console web**. | [O] | R4, L2 (`main.js:35`), R8, L3 |
| 2 | O código próprio do app tem **6 arquivos** relevantes; `main.js` tem 10.542 bytes. Baseado no modelo `electron-quick-start`. | [O] | R4, L2 |
| 3 | **Não há ícone na bandeja do sistema.** Fechar a janela encerra o app por completo. | [O] código + execução | L2, L3 |
| 4 | **Não há inicialização com o Windows** (nem pelo app, nem pelo instalador). | [O] código + instalador + registro | L2, L3 |
| 5 | **Não há trava de instância única**: duas janelas podem ficar abertas ao mesmo tempo. | [O] código + execução | L2, L3 |
| 6 | **Não há sons** no invólucro. | [O] código | L2 |
| 7 | Notificações: o app expõe `window.api.sendNotification(title, body)` para a página. A implementação provavelmente **não funciona como pretendido** (ver §6). | [O] existência · [I] defeito | L2 (`preload.js`) |
| 8 | Há um **atualizador próprio**: consulta `version.json`, oferece atualização, baixa o instalador e o executa. | [O] | L2 (`main.js:162-280`), L4 |
| 9 | Menu nativo: **Arquivo** (Sobre, Sair) e **Editar** (Desfazer… Selecionar Tudo); menu de contexto com sugestões ortográficas. | [O] | L2, L3 |

**Consequência para o nosso projeto:** o TomTicket Desktop **não** serve de referência para pop-ups, alertas sonoros, bandeja ou início com o Windows: ele não implementa nada disso. A referência de interface e comportamento está no **console web** ([referencia-tomticket-web.md](referencia-tomticket-web.md)). Os recursos de desktop do nosso produto precisarão de desenho próprio (ver [decisoes-pendentes.md](decisoes-pendentes.md)).

## 2. Identificação e tecnologia

| Item | Valor | Classe | Fonte |
|---|---|---|---|
| Executável | `tomticket-desktop.exe`, 189.113.344 bytes, SHA-256 `2f8110e7…ec71d2` | [O] | R1, L1 |
| Versão do arquivo/produto | 2.2025.0825.1 · CompanyName "TomTicket" · build de 25/08/2025 | [O] | L1 |
| Runtime | Electron **33.1.0** / Chromium **130.0.6723.91** | [O] | R8 (User-Agent) |
| User-Agent | `… TomTicket/2.2025.0825.1 Chrome/130.0.6723.91 Electron/33.1.0 …` (a página pode detectar o app pelo UA) | [O] | R8 |
| Empacotamento | `electron-packager` 17 (scripts `package-win/mac/linux`), ASAR habilitado | [O] | L2 (`package.json`) |
| Pacote | `name: com-tomticket-desktop`, `productName: TomTicket`, `description: "Aplicativo desktop para atendimento no TomTicket"` | [O] | L2, R4 |
| Instalador | Inno Setup (`unins000.exe` na pasta; script `installer-64.iss` dentro do asar). AppId `{8F643BA8-2AE1-478C-A37D-79F33BA41CF6}`, idioma pt-BR | [O] | L1, L2 |
| AppUserModelID | `com.tomticket.desktop` (definido no app e no atalho do Menu Iniciar) | [O] | L2 (`main.js:321`, `.iss`) |
| Plataformas previstas | Windows, macOS e Linux (URLs de download por plataforma no atualizador) | [O] | L2 (`main.js:178-195`) |
| Recursos PE | 1 grupo de ícones (6 tamanhos), cursores padrão do Chromium, versão, manifesto | [O] | R2 |

### 2.1 Arquivos da instalação — `C:\Program Files\TomTicket Desktop` [O L1]

Distribuição padrão do Electron: `chrome_100_percent.pak`, `chrome_200_percent.pak`, `d3dcompiler_47.dll`, `ffmpeg.dll`, `icudtl.dat`, `libEGL.dll`, `libGLESv2.dll`, `LICENSE`, `LICENSES.chromium.html`, `resources.pak`, `snapshot_blob.bin`, `v8_context_snapshot.bin`, `version` (vazio), `vk_swiftshader*.{dll,json}`, `vulkan-1.dll`, `locales\` (55 idiomas), `resources\app.asar` (88,6 MB), `unins000.{exe,dat}`.

### 2.2 Conteúdo do `resources\app.asar` [O L2, R4]

| Caminho | Tamanho | Papel |
|---|---|---|
| `main.js` | 10.542 B | Processo principal (janelas, menu, atualizador) |
| `preload.js` | 218 B | Ponte `contextBridge` → `window.api` |
| `renderer.js` | 174 B | Só comentários (sem código) |
| `progress.html` | 510 B | Janela "Atualizando" |
| `package.json` | 1.139 B | Metadados |
| `assets/icons/{mac,png,win}/…` | — | Ícones (16 a 512 px, `.ico`, `.icns`) e `loader.gif` |
| `icons/` | — | `icon.png`, `macos.png`, `icons.sketch` (arquivo de design) |
| `installer-32.iss`, `installer-64.iss` | ~3,5 KB | Scripts do Inno Setup |
| `Output/tomticket-desktop-instalador-64.exe` | **87 MB** | O próprio instalador, empacotado por engano |
| `README.md`, `LICENSE.md`, `.gitignore` | — | README é o texto original do `electron-quick-start` |
| `node_modules/` | — | 7 entradas; os 6 diretórios estão vazios |

**[I]** Quase todo o tamanho do asar (≈ 87 de 88,6 MB) é o instalador embutido. Não há dependências de runtime além do Electron.

## 3. Janela principal

| Propriedade | Valor | Classe | Fonte |
|---|---|---|---|
| Tamanho inicial | 1024 × 768 (lógicos; 1280 × 960 px físicos em escala de 125%) | [O] | L2 (`main.js:22-32`), L3 |
| Posição | Centralizada pelo sistema; posição e tamanho não são lembrados entre execuções | [I] (nenhum código de persistência) | L2 |
| Título | Muda de "TomTicket" para o `<title>` da página (ex.: "Login - TomTicket") | [O] | L3 |
| Moldura | Nativa do Windows (barra de título no tema do sistema, botões minimizar/maximizar/fechar) | [O] | L3 (`capturas/desktop-01-janela-login.png`) |
| Ícone | `assets/icons/png/64x64.png` | [O] | L2 (`main.js:31`) |
| URL carregada | `https://console.tomticket.com/login` | [O] | R4, L2 (`main.js:35`), R8 |
| `webPreferences` | `contextIsolation: true`, `nodeIntegration: false`, `spellcheck: true`, `preload: preload.js` | [O] | R4 |
| DevTools | Desativado por padrão (linha comentada) | [O] | L2 (`main.js:40`) |
| Navegação externa | Sem tratamento de links externos (`setWindowOpenHandler`/`will-navigate` ausentes) | [O] ausência no código · [D] efeito em execução | L2 |

## 4. Menus

### 4.1 Menu da aplicação [O L2 `main.js:51-118`, L3]

| Menu | Item | Atalho | Comportamento no código |
|---|---|---|---|
| **Arquivo** | Sobre TomTicket: Desktop | — | Só `selector` (exclusivo do macOS) → **[I] sem efeito no Windows** |
| | — separador — | | |
| | Sair | Ctrl+Q | `app.quit()` |
| **Editar** | Desfazer | Ctrl+Z | Só `selector` → **[I] sem efeito pelo menu no Windows**; o atalho de teclado funciona pelo Chromium |
| | Refazer | Shift+Ctrl+Z | idem |
| | Recortar · Copiar · Colar | Ctrl+X · Ctrl+C · Ctrl+V | idem |
| | Selecionar Tudo | Ctrl+A | idem |

Não há menus "Exibir", "Janela" ou "Ajuda", nem opção de recarregar ou de zoom [O].

### 4.2 Menu de contexto (clique direito) [O L2 `main.js:282-310`]

1. Se a palavra sob o cursor estiver com erro de ortografia: lista de sugestões do dicionário (clicar substitui), seguida de separador.
2. Desfazer · Refazer · — · Recortar · Copiar · Colar · Selecionar Tudo (papéis nativos do Electron, funcionais).

## 5. Ciclo de vida

| Evento | Comportamento | Classe | Fonte |
|---|---|---|---|
| Iniciar | Cria a janela, define o AppUserModelID, monta o menu e, 100 ms depois, verifica atualização | [O] | L2 (`main.js:315-324`) |
| Primeira execução | Cria `%APPDATA%\TomTicket` (perfil Chromium: `Local Storage`, `Session Storage`, `Network`, `Cache`, `Preferences`…) | [O] | L3 (só nomes; conteúdo não lido) |
| Fechar a janela (X) | `window-all-closed` → `app.quit()`; **todos os 4 processos encerram em < 1 s** | [O] | L2 (`main.js:328-334`), L3 |
| Minimizar | Comportamento padrão do Windows (vai para a barra de tarefas) | [I] | L2 (nenhum tratamento) |
| Segunda instância | Abre outra janela independente; **2 janelas "Login - TomTicket" observadas** | [O] | L2 (sem `requestSingleInstanceLock`), L3 |
| Bandeja do sistema | **Inexistente** (nenhum `Tray` no código; nada persiste após fechar) | [O] | L2, L3 |
| Iniciar com o Windows | **Inexistente**: sem `setLoginItemSettings`; o `.iss` não cria entrada em `[Registry]` nem atalho em Inicializar; após a execução, nada com "tom" em `HKCU/HKLM\…\Run`, `StartupApproved\Run` ou na pasta Inicializar | [O] | L2, L3 |
| Após instalar | O instalador oferece "Executar TomTicket Desktop" (`[Run] … postinstall`) | [O] | L2 (`.iss`) |
| Atalhos | Menu Iniciar: `TomTicket Desktop\TomTicket Desktop.lnk` (criado). Área de trabalho: tarefa opcional **desmarcada** por padrão (nenhum atalho encontrado) | [O] | L2, L3 |
| Sessão de login | Persistência de sessão entre reinícios | [D] (requer conta) · [I] provável via perfil Chromium | L3 |

## 6. Notificações e sons

| Pergunta | Resposta | Classe | Fonte |
|---|---|---|---|
| O app cria notificações nativas pelo processo principal (`Notification` do Electron)? | Não | [O] | L2 (bindings de `main.js`), R4 |
| Como a página pode notificar? | `preload.js` expõe `window.api = { isElectron: true, sendNotification(title, body) }` via `contextBridge`; não há IPC | [O] | R4 (context-bridge-api), L2 |
| `sendNotification` funciona? | O preload executa `new Notification({ title, body }).show()`. No mundo isolado do preload, `Notification` é a API **web** (`new Notification(title, options)`), que não tem `.show()`. **[I] provável defeito:** o título viraria texto de objeto e `.show()` lançaria erro. Não verificado em execução (requer login). | [O] código · [I] efeito | L2 |
| O console usa `window.api` ou a Notification API web diretamente? | Não verificado. Não analisei os scripts do console (ver limitações legais) | [D] | — |
| Toasts do Windows | Com o AppUserModelID igual ao atalho do Menu Iniciar, notificações web do Chromium aparecem como toasts do app | [I] | L2 |
| Sons | Nenhum som, áudio ou arquivo sonoro no invólucro; qualquer som viria do console web | [O] ausência · [D] no console | L2, R4 |
| Promessa pública | Página de downloads: "Alertas direto na área de trabalho para cada novo chamado ou mensagem urgente" | [O] (afirmação de marketing) | W2 |

## 7. Atualização automática

Fluxo completo em [mapa-de-fluxos.md](mapa-de-fluxos.md#d2--atualização-do-app-desktop). Pontos-chave:

| Aspecto | Valor | Classe | Fonte |
|---|---|---|---|
| Gatilho | Ao iniciar (100 ms após `ready`) | [O] | L2 |
| Fonte | `GET https://www.tomticket.com/version.json` → `{ "win", "macos", "linux" }`. Em 18/10/2026: todos `2.2025.0825.1` | [O] | L2, L4 |
| Regra | Oferece atualização se `versão remota !== versão local` (desigualdade de texto, não comparação semântica) | [O] código · [I] também ofereceria rebaixamento | L2 |
| Diálogo | Tipo info · título **"Atualização Disponível"** · "Uma atualização está disponível para a versão {X}. Deseja atualizar?" · **[Sim] [Agora não]** | [O] | L2 (`main.js:200-208`) |
| Download | URL fixa no S3 → pasta temporária do usuário | [O] | L2 |
| Janela de progresso | 400 × 250, sem redimensionar, minimizar ou maximizar; texto "Baixando atualização" + GIF de carregamento; **sem percentual** | [O] | L2 (`main.js:120-135`, `progress.html`) |
| Fechar durante o download | Pergunta: título "Confirmar", "Tem certeza que deseja fechar a janela? O download será interrompido." · **[Cancelar] [Fechar]**. "Fechar" aborta o download **e encerra o app** | [O] | L2 (`main.js:137-159`) |
| Instalação | Executa o instalador baixado e encerra o app | [O] | L2 (`main.js:261-279`) |
| Erros | "Erro no download" (ex.: "Falha no download. Status HTTP: {n}") · "Erro ao executar instalador" · "Sistema operacional não suportado." | [O] | L2 |
| Integridade | Nenhuma verificação de hash ou assinatura do instalador antes de executá-lo | [O] ausência no código | L2 |
| Observado em execução | Nenhum diálogo apareceu (versões iguais) | [O] | L3 |

## 8. Configuração de segurança do Electron (fuses) [O R1]

| Fuse | Estado |
|---|---|
| RunAsNode | habilitado |
| EnableCookieEncryption | desabilitado |
| EnableNodeOptionsEnvironmentVariable | habilitado |
| EnableNodeCliInspectArguments | habilitado |
| EnableEmbeddedAsarIntegrityValidation | desabilitado |
| OnlyLoadAppFromAsar | desabilitado |
| LoadBrowserProcessSpecificV8Snapshot | desabilitado |
| GrantFileProtocolExtraPrivileges | habilitado |

Registro neutro, útil como **lição para o nosso app**: desligar os fuses desnecessários, validar a assinatura das atualizações, manter o Electron atualizado (o Chromium 130 é de out/2024, num build de ago/2025) e não empacotar artefatos de build. Não testei vulnerabilidades (fora do escopo e vedado pelos Termos, cláusula 4.1, item 4).

## 9. Observação em execução — registro [O L3]

Ambiente: Windows 11 Home 10.0.26200, escala de 125%. Execuções em 18/10/2026, aproximadamente das 14h58 às 15h06.

| Passo | Resultado |
|---|---|
| Iniciar com `--remote-debugging-port` | Janela "TomTicket" → "Login - TomTicket" em ≈ 1 s; 4 processos |
| Alvos CDP | 1 página: `https://console.tomticket.com/login`; 0 páginas locais `file://` (nenhuma janela de progresso) |
| Captura da janela nativa | `capturas/desktop-01-janela-login.png` (barra escura, menu Arquivo/Editar, login do console) |
| Captura do conteúdo | `capturas/desktop-02-pagina-interna-login.png` (viewport 1263 × 882) |
| Diálogo de atualização | Não apareceu |
| Fechar pelo X | Todos os processos encerraram em < 1 s |
| Duas instâncias | 2 janelas independentes |
| Início automático | Nenhuma entrada criada |

Uma primeira tentativa falhou por interferência do ambiente, não do app (ver [evidencias-e-limitacoes.md §4](evidencias-e-limitacoes.md#4-limitações)).

## 10. O que não foi possível observar

- Telas após o login, notificações reais, sons e atualização de dados em tempo real: **[D]**, porque não há conta.
- Se o console chama `window.api.sendNotification` ou detecta o desktop pelo User-Agent: **[D]** (exigiria analisar os scripts do console).
- Clique nos itens do menu nativo "Editar" (confirmar a inferência do §4.1): não executado.
- Versões para macOS e Linux: não inspecionadas.
