# Plano de testes — MVP (v0.3)

> **v0.3 — 18/10/2026 — alinhado às decisões congeladas da Fase 3.** Substitui a v0.2.
> Base: [especificacao-funcional-mvp.md](especificacao-funcional-mvp.md) v0.3 (RN, CA, S).
> As confirmações C1–C5 foram resolvidas na Fase 3; nenhum teste depende mais delas.

## 1. Estratégia

| Nível | O que cobre | Como |
|---|---|---|
| Unitário | Transições de estado, regras de repetição e "Lembrar em 1 hora", validações | Automatizado |
| Integração | Aceite atômico, idempotência, agendamento de alertas, histórico somente acréscimo | Automatizado, com o **mesmo banco** da produção |
| Ponta a ponta | App Windows + painel + servidor | Automatizado onde der; manual para som, bandeja e foco |
| Concorrência | Disputa pelo "Assumir" | Script que dispara requisições sincronizadas |

**Invariantes**, conferidas por consulta ao banco no fim de cada suíte:
- **I-1:** nenhuma demanda com mais de um responsável;
- **I-2:** nenhuma demanda Concluída ou Cancelada mudou depois;
- **I-3:** toda transição tem o seu evento de histórico;
- **I-4:** nenhum alerta apresentado duas vezes (pelo identificador da apresentação).

## 2. Ambiente e dados

- Servidor de teste isolado, com o mesmo banco da produção.
- **Relógio do servidor substituível** no ambiente de teste, para avançar os intervalos de repetição e a 1 hora do "Lembrar".
- 3 PCs ou VMs Windows com o app; 2 navegadores; um jeito de cortar a rede de cada PC (desligar o adaptador ou regra de firewall).
- **Usuários:**
  - R1 (Recepção);
  - T1–T10 (Técnico);
  - A1 (Administrador **com** "Atende demandas");
  - A2 (Administrador **sem** "Atende demandas");
  - T11 (técnico inativo).
- Intervalo de repetição de 5 min, salvo quando o teste indicar outro valor.

Prioridade do teste: **P1** bloqueia a entrega · **P2** importante.

## 3. Aceite concorrente (CONC)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| CONC-01 | T1 e T2 clicam Assumir na mesma demanda, sincronizados | 1 responsável; o outro vê "já foi assumida por {nome}"; 1 aceite no histórico | RN-11, RN-22, CA-13 | P1 |
| CONC-02 | 10 atendentes (incluindo A1) clicam Assumir juntos, 5 vezes cada | 1 responsável; 49 recusas; invariantes ok | RN-09, CA-13 | P1 |
| CONC-03 | Repetir CONC-01 1.000 vezes com demandas novas | 0 ocorrências de dois responsáveis | RN-09 | P1 |
| CONC-04 | T1 assume enquanto R1 cancela | Final: Em atendimento **ou** Cancelada, nunca os dois; histórico só com o que foi aplicado | RN-11, CA-14 | P1 |
| CONC-05 | R1 devolve à fila enquanto T1 (responsável) conclui | Final: Aguardando **ou** Concluída; um evento aplicado e a outra ação recusada | RN-11 | P1 |
| CONC-06 | Duplo clique de T1 em Assumir (100 ms) | 1 aceite; a segunda resposta é igual (mesma chave) ou "já é sua" | RN-14, CA-15 | P1 |
| CONC-07 | T1 assume pelo app e pelo painel ao mesmo tempo | 1 aceite; nenhum erro de estado | RN-11, RN-21 | P2 |
| CONC-08 | Resposta do servidor atrasada; o app reenvia com a mesma chave | Mesmo resultado; 1 evento | RN-14, RN-48 | P1 |
| CONC-09 | Assumir no exato instante de uma repetição | 1 responsável; a repetição não é entregue depois do aceite (ou o pop-up se fecha em ≤ 2 s) | RN-23 | P1 |

## 4. Alertas e repetição (ALR)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| ALR-01 | R1 cria uma demanda | T1–T10 e A1 conectados recebem 1 pop-up com som em ≤ 2 s; R1, A2 e T11 não recebem | RN-15, RN-16, CA-06 | P1 |
| ALR-02 | Ninguém responde | Repetição aos 5, 10 e 15 min, sem limite | RN-17, CA-07 | P1 |
| ALR-03 | Repetição com o pop-up ainda aberto | O mesmo pop-up vem para a frente e toca o som; não abre um segundo | RN-24 | P1 |
| ALR-04 | T1 "Não pegar" | Pop-up fecha; T1 recebe a próxima repetição | RN-18, CA-08 | P1 |
| ALR-05 | T1 "Não consigo pegar" | Pop-up fecha; registro do tipo indisponibilidade; T1 recebe a próxima repetição | RN-19, CA-09 | P1 |
| ALR-06 | T2 assume aos 7 min | Nenhuma repetição aos 10 min; os pop-ups abertos se fecham | RN-23 | P1 |
| ALR-07 | R1 cancela aos 7 min | Igual a ALR-06 | RN-23, CA-19 | P1 |
| ALR-08 | T1 com 3 demandas em atendimento | Recebe alertas normalmente (sem limite) | RN-15 | P1 |
| ALR-09 | Inspecionar API, banco, painel e pop-up | Nenhum campo, nível, cor ou filtro de prioridade | RN-25, CA-21 | P1 |
| ALR-10 | Administrador muda o intervalo de 5 para 2 min | Repetições seguintes a cada 2 min; mudança registrada no histórico administrativo | RN-17, RN-53 | P2 |
| ALR-11 | Responder a uma demanda já assumida (pop-up desatualizado) | "Esta demanda não está mais disponível"; o pop-up fecha; nada é registrado | RN-26 | P1 |
| ALR-12 | T1 desativado pelo administrador | Para de receber alertas; não entra mais | §3.2 | P2 |

## 5. Alertas duplicados (DUP)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| DUP-01 | O servidor reenvia o mesmo evento de alerta (endpoint de teste) | 1 pop-up, 1 som | RN-47, CA-30 | P1 |
| DUP-02 | Reconexão logo após receber um alerta | O pop-up não reaparece nem toca de novo; aparece só o resumo | RN-45, RN-47 | P1 |
| DUP-03 | O fim do "Lembrar em 1 hora" coincide com uma repetição | 1 apresentação só | RN-24, RN-47 | P1 |
| DUP-04 | Segunda instância do app para o mesmo usuário do Windows | Não abre; nenhum alerta em dobro | RN-29, CA-23 | P1 |
| DUP-05 | T1 conectado em 2 PCs | Os dois recebem; a ação num PC fecha o pop-up no outro; 1 evento | RN-50 | P2 |
| DUP-06 | Servidor reinicia com alertas pendentes | Ao reconectar: só o resumo; nenhuma repetição em dobro depois | RN-45, RN-49 | P1 |
| DUP-07 | R1 cria 5 demandas em 10 s | T1 recebe 5 pop-ups distintos, uma vez cada | RN-24 | P2 |

## 6. Reconexão (REC)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| REC-01 | T1 sem rede por 5 min; 3 demandas criadas, 1 assumida | Ao voltar: **um** resumo ("2 aguardando atendimento; 0 com você"); nenhum pop-up individual; as repetições seguintes chegam normalmente | RN-45, CA-28 | P1 |
| REC-02 | Queda de 10 s com 1 demanda criada nesse meio-tempo | Mesmo comportamento: só o resumo (S11) | RN-45 | P1 |
| REC-03 | Pop-up aberto; outro técnico assume durante a queda | O pop-up fecha ao reconectar | RN-46 | P1 |
| REC-04 | Rede cai entre o clique em Assumir e a resposta | O app mostra o resultado real consultado; nada é reenviado; 1 evento | RN-48, CA-29 | P1 |
| REC-05 | Serviço do servidor reiniciado | App e painel reconectam sozinhos; o ícone da bandeja volta a "conectado" | RN-37, RN-51 | P1 |
| REC-06 | PC suspenso por 15 min e retomado | Reconecta e mostra o resumo | RN-45 | P2 |
| REC-07 | Sem rede, tentar Assumir | Botões desativados e "Sem conexão"; nada é enviado depois | RN-36 | P1 |
| REC-08 | Painel web sem rede por 1 min | "Reconectando…" e depois o estado atual, sem recarregar a página | RN-51 | P1 |
| REC-09 | "Lembrar em 1 hora" vence com T1 desconectado | Nada fica pendente; ao conectar, T1 vê o resumo | RN-45, RN-49 | P1 |

## 7. "Lembrar em 1 hora" (ADI)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| ADI-01 | T1 adia às 10:00; intervalo de 5 min | T2–T10 recebem as repetições; T1 não recebe nada até 11:00 | RN-17, RN-20, CA-10 | P1 |
| ADI-02 | Relógio simulado em +59:59 e depois +60:00 | Nada aos 59:59; alerta com som aos 60:00 (± tolerância do agendador) | RN-20 | P1 |
| ADI-03 | Após o alerta das 11:00, T1 não responde | T1 volta à repetição normal (11:05, 11:10…) | RN-20 | P1 |
| ADI-04 | T2 assume às 10:30 | Nada para T1 às 11:00 | RN-20, CA-11 | P1 |
| ADI-05 | R1 cancela às 10:30 | Nada para T1 às 11:00 | RN-20 | P1 |
| ADI-06 | T1 assume pelo painel às 10:20 | Aceite ok; nada às 11:00 | RN-21 | P1 |
| ADI-07 | Servidor reinicia às 10:30 | Às 11:00 T1 recebe exatamente 1 alerta | RN-49, CA-12 | P1 |
| ADI-08 | T1 adia de novo depois do alerta das 11:00 | Nova suspensão até 12:00; sem limite de vezes | RN-20 | P2 |
| ADI-09 | Relógio do PC de T1 adiantado 2 h | Nenhum efeito: vale o horário do servidor | RN-07 | P2 |
| ADI-10 | T1 adia às 10:00; T2 assume às 10:10; R1 devolve à fila às 10:20 | Às 10:20 **todos**, inclusive T1, recebem o alerta (o adiamento foi descartado); nada extra às 11:00 | T4, S13 | P1 |

## 8. Devolver à fila (FIL)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| FIL-01 | T1 responsável; R1 devolve à fila (sem motivo) | Aguardando; histórico com quem devolveu, horário e técnico anterior; alerta imediato a todos os atendentes, inclusive T1; a repetição recomeça | T4, CA-16 | P1 |
| FIL-02 | Igual a FIL-01, com motivo informado | O motivo aparece no evento | RN-52, S15 | P2 |
| FIL-03 | A2 (administrador) devolve | Funciona como FIL-01 | T4, CA-17 | P1 |
| FIL-04 | T1 tenta devolver (interface e API) | "Sem permissão" | §2, CA-17 | P1 |
| FIL-05 | Depois de devolvida, T2 assume | T2 vira responsável | T2, CA-16 | P1 |
| FIL-06 | Tentar devolver uma demanda que está aguardando | Recusado (só vale para Em atendimento) | RN-11 | P2 |
| FIL-07 | Não existe transferir nem atribuir (interface e API, todos os perfis) | Inexistente ou recusado | §2 | P1 |

## 9. Concluir e cancelar (FIM)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| FIM-01 | T1 (responsável) conclui | Concluída; evento | T3, CA-18 | P1 |
| FIM-02 | R1 conclui a demanda de T1 | Concluída; o evento registra R1 | T3, CA-18 | P1 |
| FIM-03 | A2 conclui a demanda de T1 | Concluída; o evento registra A2 | T3 | P1 |
| FIM-04 | T2 (não responsável) tenta concluir | "Sem permissão" | §2, CA-18 | P1 |
| FIM-05 | R1 cancela uma demanda aguardando, sem motivo | Cancelada; pop-ups fecham; sem novos alertas; continua consultável | T5, CA-19 | P1 |
| FIM-06 | R1 cancela uma demanda em atendimento | Cancelada; evento | T5 | P1 |
| FIM-07 | T1 tenta cancelar | "Sem permissão" | §2, CA-03 | P1 |
| FIM-08 | Qualquer ação sobre uma demanda Concluída ou Cancelada (inclusive reabrir) | Recusada; nada muda | RN-10, CA-20 | P1 |

## 10. Permissões, validação e histórico (SEG)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| SEG-01 | Matriz da §2 testada pela **API**, perfil por perfil e ação por ação | Só o permitido passa; o resto devolve "sem permissão" sem alterar nada | RN-03 | P1 |
| SEG-02 | Técnico tenta criar demanda; administrador cria | Técnico recusado; administrador cria normalmente | CA-02 | P1 |
| SEG-03 | Criar sem título, sem solicitante, sem setor/local; título com 2 e com 121 caracteres | Erro por campo; nada gravado | RN-05, CA-04 | P1 |
| SEG-04 | Texto com `<script>` e HTML | Exibido como texto | RN-06, CA-05 | P1 |
| SEG-05 | Segundo perfil para o mesmo usuário | Recusado | RN-01, CA-01 | P2 |
| SEG-06 | Usuário inativo tenta entrar | Recusado; evento de falha de login | RN-53 | P1 |
| SEG-07 | Ciclo completo (CA-32) | Lista exata de eventos, cada um com autor, perfil e horário do servidor | RN-52, RN-54, CA-32 | P1 |
| SEG-08 | Tentar alterar ou apagar um evento (API, e também UPDATE/DELETE com o usuário de banco da aplicação) | Recusado | RN-55 | P1 |
| SEG-09 | Relógio do cliente errado | Eventos com o horário do servidor | RN-07 | P2 |

## 11. Aplicativo Windows (APP)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| APP-01 | Fechar a janela | Ícone na bandeja; alertas continuam | RN-28, CA-22 | P1 |
| APP-02 | Sair pelo menu da bandeja | App encerra | RN-28 | P1 |
| APP-03 | Instância única: mesmo usuário; outro usuário na mesma máquina | Bloqueia o mesmo usuário; permite o outro | RN-29, CA-23 | P1 |
| APP-04 | Instalação nova e entrada no Windows; depois, opção desligada | Inicia; depois não inicia | RN-30, CA-24 | P1 |
| APP-05 | Conteúdo do pop-up | "NOVA DEMANDA", solicitante, setor/local, título, horário, até 140 caracteres da descrição e os 4 botões | RN-32, CA-25 | P1 |
| APP-06 | Técnico digitando em outro programa quando chega o alerta | O pop-up aparece **sem tirar o foco**; o texto digitado não vai para o pop-up | RN-31, CA-25 | P1 |
| APP-07 | Clicar no conteúdo | A demanda abre no navegador padrão | RN-35 | P1 |
| APP-08 | Som em alerta novo, em repetição e no fim do "Lembrar" | Toca nos três casos | RN-33 | P1 |
| APP-09 | "Silenciar por 1 hora" | Pop-ups sem som por 1 hora; depois o som volta sozinho | RN-34, CA-26 | P1 |
| APP-10 | "Não perturbe" do Windows ativo | O pop-up aparece e o som toca | CA-27 | P1 |
| APP-11 | Indicador de conexão na bandeja | Muda ao cortar e ao restaurar a rede | RN-37 | P2 |
| APP-12 | Escala de tela de 125% e 150%; dois monitores | Pop-up legível e visível no monitor principal | — | P2 |

## 12. Painel web (WEB)

| ID | Cenário | Resultado esperado | Ref. | P |
|---|---|---|---|---|
| WEB-01 | Mudança feita no app com 2 navegadores abertos | Os dois painéis atualizam em ≤ 2 s, sem recarregar | RN-38, CA-31 | P1 |
| WEB-02 | Demanda criada | Pop-up silencioso para os atendentes no painel, com link e sem botões; a recepção não vê esse pop-up | RN-41 | P1 |
| WEB-03 | Botões por perfil | Recepção: Nova demanda, Concluir, Devolver, Cancelar. Atendente: Assumir, Não pegar, Lembrar em 1 hora, Não consigo pegar, Concluir (as suas). Administrador: tudo da recepção, mais as ações de atendente se "Atende demandas: Sim" | §2, RN-39, RN-40 | P1 |
| WEB-04 | Detalhe da demanda | Linha do tempo completa | RN-42 | P1 |
| WEB-05 | Consulta de encerradas: período, status, responsável, solicitante e busca | Lista e total corretos | RN-43, CA-33 | P2 |

## 13. Não funcionais (NF)

| ID | Cenário | Resultado esperado | P |
|---|---|---|---|
| NF-01 | Latência do alerta com todos os técnicos conectados (quantidade conforme Q30) | 95% em ≤ 2 s | P1 |
| NF-02 | Acesso de fora da rede interna | Bloqueado | P1 |
| NF-03 | Backup e restauração num servidor limpo | Dados íntegros; invariantes ok | P1 |

## 14. Critérios de saída

- Todos os testes **P1** aprovados, incluindo as 1.000 repetições de CONC-03.
- Invariantes I-1 a I-4 sem violação em todas as suítes.
- Nenhum defeito crítico ou alto em aberto.
- Cenários manuais do app Windows (som, bandeja, foco, "Não perturbe") executados e registrados.

## 15. Rastreabilidade (critério de aceite → testes)

| CA | Testes |
|---|---|
| CA-01 | SEG-05 |
| CA-02, CA-03 | SEG-01, SEG-02, FIM-07 |
| CA-04, CA-05 | SEG-03, SEG-04 |
| CA-06 | ALR-01 |
| CA-07 | ALR-02, ALR-03, ALR-06 |
| CA-08, CA-09 | ALR-04, ALR-05 |
| CA-10 a CA-12 | ADI-01 a ADI-07 |
| CA-13 | CONC-01, CONC-02, CONC-03 |
| CA-14 | CONC-04 |
| CA-15 | CONC-06, CONC-08 |
| CA-16, CA-17 | FIL-01 a FIL-05 |
| CA-18 | FIM-01 a FIM-04 |
| CA-19, CA-20 | FIM-05 a FIM-08, ALR-07 |
| CA-21 | ALR-09 |
| CA-22 a CA-27 | APP-01 a APP-10 |
| CA-28 a CA-30 | REC-01 a REC-04, DUP-01, DUP-02 |
| CA-31 | WEB-01, WEB-02 |
| CA-32 | SEG-07, SEG-08 |
| CA-33 | WEB-05 |
