import { useState } from 'react';
import { ErroDaApi, novaChaveDeIdempotencia, type ClienteDaApi } from '../api/cliente';
import { Rotas, type Demanda } from '../api/contratos';
import type { Acao } from '../regras/acoes';
import { lerValor } from '../regras/valor';
import { Campo, Modal } from './Componentes';

interface DescricaoDaAcao {
  rotulo: string;
  /**
   * A cor do botão é a do estado para onde a demanda vai (ajuste de 26/10/2026): assumir em azul (Em atendimento),
   * concluir em verde (Concluída), devolver em âmbar (Aguardando), cancelar em vermelho. As respostas ao alerta, que
   * não mudam a demanda, em tons claros: "Não pegar" cinza e "Lembrar em 1 hora" violeta.
   */
  estilo: 'primario' | 'sucesso' | 'perigo' | 'aviso' | 'neutro' | 'adiar';
  /** O que a tela diz depois que o servidor confirmou. */
  feito: string;
}

/** Como cada ação aparece nas telas (o detalhe da demanda e o quadro da fila). */
export const DescricaoDasAcoes: Record<Acao, DescricaoDaAcao> = {
  assumir: { rotulo: 'Assumir', estilo: 'primario', feito: 'Você assumiu esta demanda.' },
  naoPegar: { rotulo: 'Não pegar', estilo: 'neutro', feito: 'Registrado: você não vai pegar esta demanda. Os alertas dela continuam.' },
  lembrarEm1Hora: {
    rotulo: 'Lembrar em 1 hora',
    estilo: 'adiar',
    feito: 'Combinado: os alertas desta demanda voltam para você daqui a 1 hora, se ela ainda estiver aguardando.',
  },
  concluir: { rotulo: 'Concluir', estilo: 'sucesso', feito: 'Demanda concluída.' },
  devolver: { rotulo: 'Devolver à fila', estilo: 'aviso', feito: 'Demanda devolvida à fila: os atendentes livres foram alertados.' },
  cancelar: { rotulo: 'Cancelar demanda', estilo: 'perigo', feito: 'Demanda cancelada.' },
};

/** As ações que pedem dados antes de enviar: o valor e a solução ao concluir; o motivo ao devolver e ao cancelar. */
export type AcaoComDialogo = Extract<Acao, 'concluir' | 'devolver' | 'cancelar'>;

export function pedeDialogo(acao: Acao): acao is AcaoComDialogo {
  return acao === 'concluir' || acao === 'devolver' || acao === 'cancelar';
}

/** O que o diálogo coletou. Textos vazios vão como "sem valor". */
export interface DadosDaAcao {
  motivo?: string;
  valor?: number | null;
  solucao?: string;
}

/**
 * Envia a ação com uma chave nova (RN-14) e a versão que a tela mostra: se alguém mudou a demanda nesse meio-tempo,
 * o servidor recusa e explica (409). O servidor confere de novo a permissão e o estado.
 */
export function enviarAcao(api: ClienteDaApi, demanda: Demanda, acao: Acao, dados: DadosDaAcao = {}): Promise<Demanda> {
  const numero = demanda.numero;
  const chaveIdempotencia = novaChaveDeIdempotencia();
  const comVersao = { versao: demanda.versao, chaveIdempotencia };
  const motivo = dados.motivo?.trim() ? dados.motivo : null;
  const pedidos: Record<Acao, () => Promise<Demanda>> = {
    assumir: () => api.post(Rotas.assumir(numero), { chaveIdempotencia }),
    naoPegar: () => api.post(Rotas.naoPegar(numero), { chaveIdempotencia }),
    lembrarEm1Hora: () => api.post(Rotas.lembrarEm1Hora(numero), { chaveIdempotencia }),
    concluir: () =>
      api.post(Rotas.concluir(numero), { ...comVersao, valor: dados.valor ?? null, solucao: dados.solucao?.trim() ? dados.solucao : null }),
    devolver: () => api.post(Rotas.devolver(numero), { ...comVersao, motivo }),
    cancelar: () => api.post(Rotas.cancelar(numero), { ...comVersao, motivo }),
  };
  return pedidos[acao]();
}

/**
 * O diálogo antes de concluir (valor do chamado e como foi resolvido, os dois opcionais) e antes de devolver ou
 * cancelar (motivo opcional). Os erros por campo do servidor aparecem nos campos; o diálogo continua aberto.
 */
export function DialogoDaAcao({
  demanda,
  acao,
  enviando,
  erro,
  aoConfirmar,
  aoFechar,
}: {
  demanda: Demanda;
  acao: AcaoComDialogo | undefined;
  enviando: boolean;
  erro?: ErroDaApi;
  aoConfirmar: (dados: DadosDaAcao) => void;
  aoFechar: () => void;
}) {
  return (
    <Modal titulo={acao ? tituloDo(acao, demanda) : ''} aberto={acao !== undefined} aoFechar={aoFechar} dica={acao && dicaDo(acao, demanda)}>
      {acao && (
        // Recriado a cada abertura: os campos começam vazios.
        <FormularioDaAcao key={`${acao}-${demanda.numero}`} acao={acao} enviando={enviando} erro={erro}
          aoConfirmar={aoConfirmar} aoFechar={aoFechar} />
      )}
    </Modal>
  );
}

function FormularioDaAcao({
  acao,
  enviando,
  erro,
  aoConfirmar,
  aoFechar,
}: {
  acao: AcaoComDialogo;
  enviando: boolean;
  erro?: ErroDaApi;
  aoConfirmar: (dados: DadosDaAcao) => void;
  aoFechar: () => void;
}) {
  const [motivo, setMotivo] = useState('');
  const [valor, setValor] = useState('');
  const [solucao, setSolucao] = useState('');
  const [valorInvalido, setValorInvalido] = useState(false);

  function confirmar() {
    if (acao !== 'concluir') {
      aoConfirmar({ motivo });
      return;
    }

    const lido = lerValor(valor);
    if (lido === undefined) {
      setValorInvalido(true);
      return;
    }

    aoConfirmar({ valor: lido, solucao });
  }

  const descricao = DescricaoDasAcoes[acao];
  return (
    <form
      onSubmit={(evento) => {
        evento.preventDefault();
        confirmar();
      }}
    >
      {acao === 'concluir' ? (
        <>
          <Campo
            rotulo="Valor do chamado (R$)"
            valor={valor}
            aoMudar={(texto) => {
              setValor(texto);
              setValorInvalido(false);
            }}
            erro={valorInvalido ? 'Use um valor como 150,00.' : erro?.erroDo('valor')}
            ajuda="Opcional. Ex.: 150,00. Entra na soma das encerradas e das cobranças."
            autoFocus
          />
          <Campo
            rotulo="Como foi resolvido"
            valor={solucao}
            aoMudar={setSolucao}
            erro={erro?.erroDo('solucao')}
            maximo={2000}
            multilinha
            ajuda="Opcional. Fica no histórico da demanda."
          />
        </>
      ) : (
        <>
          {acao === 'cancelar' && <p className="confirmacao confirmacao--perigo">Não há como reabrir uma demanda cancelada.</p>}
          <Campo rotulo="Motivo" valor={motivo} aoMudar={setMotivo} erro={erro?.erroDo('motivo')} maximo={500} multilinha
            ajuda="Opcional. Fica registrado no histórico." autoFocus />
        </>
      )}
      <div className="modal__acoes">
        <button type="submit" className={`botao botao--${descricao.estilo}`} disabled={enviando}>
          {enviando ? 'Enviando…' : descricao.rotulo}
        </button>
        <button type="button" className="botao" onClick={aoFechar}>
          Voltar
        </button>
      </div>
    </form>
  );
}

/** A explicação de cada diálogo, no (!) ao lado do título (19/12/2026). */
function dicaDo(acao: AcaoComDialogo, demanda: Demanda): string {
  switch (acao) {
    case 'concluir':
      return 'A demanda sai da fila de atendimento e entra em "A cobrar". O valor e como foi resolvido são opcionais e ficam no histórico.';
    case 'devolver':
      return `${demanda.responsavel?.nome ?? 'O técnico'} deixa de ser o responsável, e os atendentes livres são alertados de novo.`;
    case 'cancelar':
      return 'A demanda sai da fila e fica no histórico. Se ela foi registrada com erro, dá para corrigir os dados em vez de cancelar.';
  }
}

function tituloDo(acao: AcaoComDialogo, demanda: Demanda): string {
  switch (acao) {
    case 'concluir':
      return `Concluir a demanda #${demanda.numero}`;
    case 'devolver':
      return `Devolver a demanda #${demanda.numero} à fila?`;
    case 'cancelar':
      return `Cancelar a demanda #${demanda.numero}?`;
  }
}
