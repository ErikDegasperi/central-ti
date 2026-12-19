import { useEffect, useRef, useState, type FormEvent } from 'react';
import { ErroDaApi, ErroDeRede, novaChaveDeIdempotencia } from '../api/cliente';
import { Rotas, type Demanda } from '../api/contratos';
import { Campo, Mensagem, Modal } from '../comum/Componentes';
import { useSessaoAberta } from '../sessao/Sessao';

const Vazio = { titulo: '', solicitante: '', empresa: '', contato: '', descricao: '' };
type Campos = typeof Vazio;

const camposDa = (demanda: Demanda): Campos => ({
  titulo: demanda.titulo,
  solicitante: demanda.solicitante,
  empresa: demanda.empresa,
  contato: demanda.contato ?? '',
  descricao: demanda.descricao ?? '',
});

/**
 * Os opcionais vazios vão como nulos. O local saiu do formulário a pedido do usuário (19/12/2026); a API ainda o aceita:
 * a correção devolve o local que a demanda já tinha, para não apagá-lo sem ninguém ver.
 */
const corpo = (campos: Campos, demanda?: Demanda) => ({
  ...campos,
  descricao: campos.descricao.trim() === '' ? null : campos.descricao,
  contato: campos.contato.trim() === '' ? null : campos.contato,
  local: demanda?.local ?? null,
});

/**
 * Nova demanda (recepção e administrador). Os campos seguem a especificação §3.1, com o contato opcional
 * (19/12/2026); o servidor valida e devolve o erro de cada campo (RN-05). A mesma chave de idempotência vale para o
 * formulário inteiro: se a resposta se perder e o usuário enviar de novo, a demanda é criada uma vez só (RN-14).
 */
export function NovaDemanda({ aberta, aoFechar, aoCriar }: { aberta: boolean; aoFechar: () => void; aoCriar: (numero: number) => void }) {
  return <FormularioDaDemanda aberto={aberta} aoFechar={aoFechar} aoSalvar={(d) => aoCriar(d.numero)} />;
}

/**
 * Corrigir os dados da demanda em aberto (recepção e administrador, desde 19/12/2026), sem cancelar e criar outra: não
 * alerta ninguém de novo. Vai com a versão que está na tela: se a demanda mudou nesse meio-tempo, o servidor recusa.
 */
export function CorrigirDemanda({
  demanda,
  aberto,
  aoFechar,
  aoCorrigir,
}: {
  demanda: Demanda;
  aberto: boolean;
  aoFechar: () => void;
  aoCorrigir: (corrigida: Demanda) => void;
}) {
  return <FormularioDaDemanda demanda={demanda} aberto={aberto} aoFechar={aoFechar} aoSalvar={aoCorrigir} />;
}

function FormularioDaDemanda({
  demanda,
  aberto,
  aoFechar,
  aoSalvar,
}: {
  /** Sem demanda: cria uma nova; com ela: corrige. */
  demanda?: Demanda;
  aberto: boolean;
  aoFechar: () => void;
  aoSalvar: (demanda: Demanda) => void;
}) {
  const { api } = useSessaoAberta();
  const [campos, setCampos] = useState(Vazio);
  const [erro, setErro] = useState<Error>();
  const [enviando, setEnviando] = useState(false);
  const chave = useRef(novaChaveDeIdempotencia());
  const corrigindo = demanda !== undefined;

  useEffect(() => {
    if (aberto) {
      setCampos(demanda ? camposDa(demanda) : Vazio);
      setErro(undefined);
      chave.current = novaChaveDeIdempotencia();
    }
    // Só ao abrir: uma atualização da demanda enquanto o formulário está aberto não apaga o que já foi digitado.
  }, [aberto]);

  const mudar = (campo: keyof Campos) => (valor: string) => setCampos((atuais) => ({ ...atuais, [campo]: valor }));
  const erroDo = (campo: string) => (erro instanceof ErroDaApi ? erro.erroDo(campo) : undefined);
  const semMudanca = demanda !== undefined && JSON.stringify(corpo(campos, demanda)) === JSON.stringify(corpo(camposDa(demanda), demanda));

  async function enviar(evento?: FormEvent) {
    evento?.preventDefault();
    setEnviando(true);
    setErro(undefined);
    try {
      const salva = demanda
        ? await api.post<Demanda>(Rotas.editar(demanda.numero), {
            ...corpo(campos, demanda),
            versao: demanda.versao,
            chaveIdempotencia: chave.current,
          })
        : await api.post<Demanda>(Rotas.demandas, { ...corpo(campos), chaveIdempotencia: chave.current });
      aoSalvar(salva);
    } catch (falha) {
      setErro(falha instanceof Error ? falha : new Error(String(falha)));
    } finally {
      setEnviando(false);
    }
  }

  const erroGeral =
    erro instanceof ErroDeRede
      ? corrigindo
        ? 'Sem resposta do servidor. Envie de novo: a correção não é aplicada duas vezes.'
        : 'Sem resposta do servidor. Envie de novo: se a demanda já tiver sido criada, ela não é duplicada.'
      : erro && !(erro instanceof ErroDaApi && erro.status === 400)
        ? erro.message
        : undefined;
  const idDoFormulario = corrigindo ? 'corrigir-demanda' : 'nova-demanda';

  return (
    <Modal
      titulo={corrigindo ? `Corrigir a demanda #${demanda.numero}` : 'Nova demanda'}
      aberto={aberto}
      aoFechar={aoFechar}
      dica={
        corrigindo
          ? 'A correção fica na linha do tempo, com o antes e o depois. Ninguém é alertado de novo.'
          : 'Ao criar, todos os atendentes livres são alertados na hora. O primeiro que assumir fica com a demanda.'
      }
      rodape={
        <>
          <button type="submit" form={idDoFormulario} className="botao botao--primario" disabled={enviando || semMudanca}>
            {corrigindo ? (enviando ? 'Salvando…' : 'Salvar correção') : enviando ? 'Criando…' : 'Criar demanda'}
          </button>
          <button type="button" className="botao" onClick={aoFechar}>
            Fechar
          </button>
        </>
      }
    >
      <form id={idDoFormulario} onSubmit={enviar} noValidate>
        {erroGeral && <Mensagem tipo="erro">{erroGeral}</Mensagem>}
        <Campo rotulo="Título" valor={campos.titulo} aoMudar={mudar('titulo')} erro={erroDo('titulo')} obrigatorio maximo={120} autoFocus />
        <Campo rotulo="Empresa" valor={campos.empresa} aoMudar={mudar('empresa')} erro={erroDo('empresa')} obrigatorio maximo={120} />
        <div className="campos-lado-a-lado">
          <Campo rotulo="Solicitante" valor={campos.solicitante} aoMudar={mudar('solicitante')} erro={erroDo('solicitante')} obrigatorio maximo={120} />
          <Campo
            rotulo="Contato"
            valor={campos.contato}
            aoMudar={mudar('contato')}
            erro={erroDo('contato')}
            maximo={60}
            ajuda="Opcional. Ramal ou telefone de quem pediu."
          />
        </div>
        <Campo
          rotulo="Descrição"
          valor={campos.descricao}
          aoMudar={mudar('descricao')}
          erro={erroDo('descricao')}
          maximo={2000}
          multilinha
          ajuda="Opcional. Os técnicos veem o começo dela no alerta."
        />
      </form>
    </Modal>
  );
}
