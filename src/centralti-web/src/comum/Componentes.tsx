import { useEffect, useId, useRef, type DragEvent, type MouseEvent, type PointerEvent, type ReactNode } from 'react';
import type { Status } from '../api/contratos';
import { RotuloDoStatus } from '../regras/textos';

// Componentes simples do painel. Todo texto vindo da API entra como texto (o React o escapa): nada de HTML (RN-06).

export function SeloDeStatus({ status }: { status: Status }) {
  return <span className={`selo selo--${status}`}>{RotuloDoStatus[status]}</span>;
}

export type TipoDeMensagem = 'erro' | 'sucesso' | 'info';

/** Recado no topo da tela, lido pelos leitores de tela assim que aparece. */
export function Mensagem({ tipo, children, aoFechar }: { tipo: TipoDeMensagem; children: ReactNode; aoFechar?: () => void }) {
  return (
    <div className={`mensagem mensagem--${tipo}`} role={tipo === 'erro' ? 'alert' : 'status'}>
      <span>{children}</span>
      {aoFechar && (
        <button type="button" className="mensagem__fechar" onClick={aoFechar} aria-label="Fechar recado">
          ×
        </button>
      )}
    </div>
  );
}

/** Janela sobre a tela (o diálogo nativo do navegador: prende o foco e fecha com Esc). */
export function Modal({
  titulo,
  aberto,
  aoFechar,
  children,
  rodape,
  dica,
}: {
  titulo: string;
  aberto: boolean;
  aoFechar: () => void;
  children: ReactNode;
  /** Os botões; um formulário dentro do corpo pode trazer os seus (o Enter envia). */
  rodape?: ReactNode;
  /** A explicação da janela, no (!) ao lado do título (19/12/2026: sem textos de explicação no corpo). */
  dica?: ReactNode;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const idDoTitulo = useId();

  useEffect(() => {
    const elemento = dialogo.current;
    if (!elemento) {
      return;
    }

    if (aberto && !elemento.open) {
      elemento.showModal();
      // O showModal põe o foco no primeiro botão (o "×"), e o autoFocus do React já passou, com a janela fechada: o
      // foco vai para o campo marcado, para quem abre já sair digitando.
      elemento.querySelector<HTMLElement>('[data-autofocus]')?.focus();
    } else if (!aberto && elemento.open) {
      elemento.close();
    }
  }, [aberto]);

  return (
    <dialog
      ref={dialogo}
      className="modal"
      aria-labelledby={idDoTitulo}
      onCancel={(evento) => {
        evento.preventDefault();
        aoFechar();
      }}
    >
      {aberto && (
        <>
          <header className="modal__cabecalho">
            <h2 id={idDoTitulo}>{titulo}</h2>
            {dica && <Dica>{dica}</Dica>}
            <button type="button" className="modal__fechar" onClick={aoFechar} aria-label="Fechar">
              ×
            </button>
          </header>
          <div className="modal__corpo">{children}</div>
          {rodape && <footer className="modal__rodape">{rodape}</footer>}
        </>
      )}
    </dialog>
  );
}

interface PropriedadesDoCampo {
  rotulo: string;
  valor: string;
  aoMudar: (valor: string) => void;
  erro?: string;
  obrigatorio?: boolean;
  maximo?: number;
  tipo?: 'text' | 'password' | 'number';
  multilinha?: boolean;
  ajuda?: string;
  autoFocus?: boolean;
  /** Padrão "off"; o login pede "username"/"current-password", para o navegador oferecer a senha salva. */
  autoComplete?: string;
  /** O `name` do campo: ajuda os gerenciadores de senha do navegador a reconhecer o login. */
  nome?: string;
  min?: number;
  max?: number;
}

/**
 * Rótulo, campo, contador de caracteres e o erro vindo do servidor (RN-05). A ajuda fica no (!) ao lado do rótulo
 * (19/12/2026), e não mais em texto embaixo do campo.
 */
export function Campo(props: PropriedadesDoCampo) {
  const id = useId();
  const idDoErro = `${id}-erro`;
  const { rotulo, valor, aoMudar, erro, obrigatorio, maximo, tipo = 'text', multilinha, ajuda } = props;
  const comum = {
    id,
    value: valor,
    'aria-invalid': erro ? true : undefined,
    'aria-describedby': erro ? idDoErro : undefined,
    required: obrigatorio,
    maxLength: maximo,
    autoFocus: props.autoFocus,
    'data-autofocus': props.autoFocus ? '' : undefined,
    // Sem a lista de sugestões do navegador: ela abre sobre o campo de baixo e "come" o clique nele.
    autoComplete: props.autoComplete ?? 'off',
    name: props.nome,
  };

  return (
    <div className={`campo${erro ? ' campo--erro' : ''}`}>
      <div className="campo__topo">
        <label htmlFor={id}>
          {rotulo}
          {obrigatorio && <span className="campo__obrigatorio" aria-hidden="true"> *</span>}
        </label>
        {ajuda && <Dica rotulo={`Sobre o campo ${rotulo}`}>{ajuda}</Dica>}
      </div>
      {multilinha ? (
        <textarea {...comum} rows={5} onChange={(e) => aoMudar(e.target.value)} />
      ) : (
        <input {...comum} type={tipo} min={props.min} max={props.max} onChange={(e) => aoMudar(e.target.value)} />
      )}
      <div className="campo__rodape">
        {erro && (
          <span id={idDoErro} className="campo__erro">
            {erro}
          </span>
        )}
        {maximo !== undefined && (
          <span className="campo__contador">
            {valor.length}/{maximo}
          </span>
        )}
      </div>
    </div>
  );
}

/**
 * O cartão inteiro abre a demanda (ajuste de 27/10/2026), e não só o título: menos nos botões, links e caixas de dentro
 * dele, e quando o clique só terminou uma seleção de texto. Arrastar não gera clique. O título continua sendo o link,
 * para o teclado e para abrir em outra aba.
 */
export function abrirAoClicar(evento: MouseEvent<HTMLElement>, numero: number, navegar: (caminho: string) => void) {
  const alvo = evento.target as HTMLElement;
  if (alvo.closest(`a, ${Controles}`) || window.getSelection()?.toString()) {
    return;
  }

  navegar(`/demandas/${numero}`);
}

const Controles = 'button, input, label, select, textarea';

/**
 * Cartão arrastável com botões dentro (27/10/2026): apertar um botão e mexer a mão uns pixels começava a arrastar o
 * cartão, e o clique se perdia ("precisa clicar duas vezes"). O arraste só começa quando se pega fora dos controles.
 */
export function useArrasteDoCartao() {
  const noControle = useRef(false);
  return {
    onPointerDown: (evento: PointerEvent<HTMLElement>) => {
      noControle.current = (evento.target as HTMLElement).closest(Controles) !== null;
    },
    /** No onDragStart: cancela o arraste (e devolve falso) se ele começou num controle. */
    pode: (evento: DragEvent<HTMLElement>) => {
      if (noControle.current) {
        evento.preventDefault();
      }

      return !noControle.current;
    },
  };
}

/**
 * O (!) com a explicação de uma tela, janela ou campo (pedido do usuário em 19/12/2026): no lugar dos textos embaixo
 * dos títulos, a explicação aparece num balão ao passar o mouse ou ao focar o ícone pelo teclado. O balão fica sempre
 * no documento, ligado ao botão por `aria-describedby`, para os leitores de tela. `lado="esquerda"`: o balão cresce
 * para a esquerda (ícone perto da borda direita).
 */
export function Dica({ children, rotulo = 'Como funciona', lado }: { children: ReactNode; rotulo?: string; lado?: 'esquerda' }) {
  const id = useId();
  return (
    <span className={`dica${lado ? ` dica--${lado}` : ''}`}>
      <button type="button" className="dica__botao" aria-label={rotulo} aria-describedby={id}>
        <Icone nome="exclamacao" />
      </button>
      <span role="tooltip" id={id} className="dica__balao">
        {children}
      </span>
    </span>
  );
}

/** O alto de cada tela: o título com o (!), o que vem logo abaixo dele (ex.: o resumo da fila) e os botões à direita. */
export function CabecalhoDaTela({
  titulo,
  dica,
  acoes,
  children,
}: {
  titulo: ReactNode;
  dica?: ReactNode;
  acoes?: ReactNode;
  children?: ReactNode;
}) {
  return (
    <header className="cabecalho-da-tela">
      <div className="cabecalho-da-tela__texto">
        <div className="cabecalho-da-tela__titulo">
          <h1>{titulo}</h1>
          {dica && <Dica>{dica}</Dica>}
        </div>
        {children}
      </div>
      {acoes && <div className="acoes">{acoes}</div>}
    </header>
  );
}

/** As iniciais do nome num círculo (barra e usuários): "Maria Lima" → "ML". */
export function Avatar({ nome, pequeno }: { nome: string; pequeno?: boolean }) {
  return (
    <span className={`avatar${pequeno ? ' avatar--pequeno' : ''}`} aria-hidden="true">
      {iniciais(nome)}
    </span>
  );
}

export function iniciais(nome: string): string {
  const partes = nome.trim().split(/\s+/).filter(Boolean);
  if (partes.length === 0) {
    return '?';
  }

  const primeira = partes[0][0];
  const ultima = partes.length > 1 ? partes[partes.length - 1][0] : '';
  return (primeira + ultima).toUpperCase();
}

export function EstadoVazio({ children }: { children: ReactNode }) {
  return <p className="vazio">{children}</p>;
}

export function Carregando() {
  return (
    <p className="carregando" role="status">
      Carregando…
    </p>
  );
}

/** Ícones de traço simples, desenhados para este painel. */
export type NomeDoIcone =
  | 'fila'
  | 'encerradas'
  | 'usuarios'
  | 'configuracao'
  | 'mais'
  | 'sair'
  | 'lixeira'
  | 'aberta'
  | 'assumida'
  | 'devolvida'
  | 'concluida'
  | 'cancelada'
  | 'recusa'
  | 'relogio'
  | 'informacao'
  | 'cifrao'
  | 'enviada'
  | 'exclamacao'
  | 'busca'
  | 'pessoa'
  | 'empresa'
  | 'telefone'
  | 'local'
  | 'calendario'
  | 'voltar'
  | 'texto'
  | 'historico'
  | 'cronometro';

export function Icone({ nome }: { nome: NomeDoIcone }) {
  const caminhos: Record<typeof nome, ReactNode> = {
    fila: (
      <>
        <rect x="3" y="4" width="18" height="4" rx="1" />
        <rect x="3" y="10" width="18" height="4" rx="1" />
        <rect x="3" y="16" width="12" height="4" rx="1" />
      </>
    ),
    encerradas: (
      <>
        <rect x="3.5" y="4" width="17" height="16" rx="2" />
        <path d="M8 12.5l2.5 2.5L16 9.5" />
      </>
    ),
    usuarios: (
      <>
        <circle cx="9" cy="8" r="3.5" />
        <path d="M2.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5" />
        <path d="M15.5 4.8a3.3 3.3 0 0 1 0 6.4M17.5 14.8c2 .7 3.4 2.4 4 5.2" />
      </>
    ),
    configuracao: (
      <>
        <circle cx="12" cy="12" r="3" />
        <path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M5.3 18.7l2.1-2.1M16.6 7.4l2.1-2.1" />
      </>
    ),
    mais: <path d="M12 5v14M5 12h14" />,
    lixeira: (
      <>
        <path d="M4 7h16M9 7V4.5h6V7" />
        <path d="M6 7l1 13h10l1-13M10 11v6M14 11v6" />
      </>
    ),
    sair: (
      <>
        <path d="M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4" />
        <path d="M10 16l-4-4 4-4M6 12h10" />
      </>
    ),
    aberta: (
      <>
        <rect x="5" y="3.5" width="14" height="17" rx="2" />
        <path d="M9 9h6M9 13h6M9 17h3" />
      </>
    ),
    assumida: (
      <>
        <circle cx="10" cy="8" r="3.5" />
        <path d="M3.5 20c.8-3.6 3.4-5.5 6.5-5.5 1.6 0 3 .5 4.1 1.3M15 18l2 2 4-4.5" />
      </>
    ),
    devolvida: <path d="M9 14L4.5 9.5 9 5M4.5 9.5H15a5 5 0 0 1 0 10h-4" />,
    concluida: <path d="M5 12.5l4.5 4.5L19 7.5" />,
    cancelada: <path d="M7 7l10 10M17 7L7 17" />,
    recusa: (
      <>
        <circle cx="12" cy="12" r="8" />
        <path d="M8.5 12h7" />
      </>
    ),
    relogio: (
      <>
        <circle cx="12" cy="12" r="8" />
        <path d="M12 8v4.2l2.8 1.8" />
      </>
    ),
    cifrao: (
      <>
        <circle cx="12" cy="12" r="8.5" />
        <path d="M14.6 9.2c-.5-.9-1.5-1.4-2.6-1.4-1.5 0-2.6.8-2.6 2s1.1 1.7 2.6 2.1 2.7.9 2.7 2.1-1.2 2.1-2.7 2.1c-1.2 0-2.2-.5-2.7-1.5M12 6.3v1.5M12 16.2v1.5" />
      </>
    ),
    enviada: <path d="M20.5 3.5L3.5 10.5l6.5 2.7 2.7 6.5 7.8-16.2zM10 13.2l4.2-4.2" />,
    informacao: (
      <>
        <circle cx="12" cy="12" r="8.5" />
        <path d="M12 11v5.5M12 7.6v.1" />
      </>
    ),
    exclamacao: <path d="M12 5.5v8.5M12 18.4v.1" />,
    busca: (
      <>
        <circle cx="11" cy="11" r="6.5" />
        <path d="M16 16l4.5 4.5" />
      </>
    ),
    pessoa: (
      <>
        <circle cx="12" cy="8" r="3.8" />
        <path d="M4.5 20.5c.9-3.9 3.9-6 7.5-6s6.6 2.1 7.5 6" />
      </>
    ),
    empresa: (
      <>
        <path d="M4 20.5V5.5a1.5 1.5 0 0 1 1.5-1.5h7A1.5 1.5 0 0 1 14 5.5v15M14 10h4.5a1.5 1.5 0 0 1 1.5 1.5v9M2.5 20.5h19" />
        <path d="M7.5 8h3M7.5 12h3M7.5 16h3" />
      </>
    ),
    telefone: (
      <path d="M8.2 3.8l2 4.4-2.1 1.6a11 11 0 0 0 6.1 6.1l1.6-2.1 4.4 2v3a1.8 1.8 0 0 1-2 1.8C10.9 20 4 13.1 3.4 5.8a1.8 1.8 0 0 1 1.8-2z" />
    ),
    local: (
      <>
        <path d="M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11z" />
        <circle cx="12" cy="10" r="2.3" />
      </>
    ),
    calendario: (
      <>
        <rect x="3.5" y="5" width="17" height="15.5" rx="2.5" />
        <path d="M3.5 10h17M8 3v4M16 3v4" />
      </>
    ),
    voltar: <path d="M14.5 6L8.5 12l6 6" />,
    texto: <path d="M5 6.5h14M5 11h14M5 15.5h9" />,
    historico: (
      <>
        <path d="M4 12a8 8 0 1 0 2.4-5.7L4 8.6" />
        <path d="M4 4v4.6h4.6M12 8v4.3l3 1.9" />
      </>
    ),
    cronometro: (
      <>
        <circle cx="12" cy="13.5" r="7" />
        <path d="M12 10v3.8l2.4 1.4M9.5 3h5M18.5 6.5l1.2-1.2" />
      </>
    ),
  };

  return (
    <svg className="icone" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      {caminhos[nome]}
    </svg>
  );
}
