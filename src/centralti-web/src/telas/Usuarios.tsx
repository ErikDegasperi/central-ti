import { useState, type FormEvent } from 'react';
import { ErroDaApi } from '../api/cliente';
import { Rotas, type Perfil, type Usuario } from '../api/contratos';
import { Avatar, CabecalhoDaTela, Campo, Carregando, Dica, Icone, Mensagem, Modal } from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import { formatarHorario, RotuloDoPerfil } from '../regras/textos';
import { useSessaoAberta } from '../sessao/Sessao';

type Edicao =
  | { tipo: 'novo' }
  | { tipo: 'dados'; usuario: Usuario }
  | { tipo: 'senha'; usuario: Usuario }
  | { tipo: 'desativar'; usuario: Usuario };

/**
 * Usuários (só o administrador, §2): contas locais, um perfil por usuário. "Atende demandas" só vale para o
 * administrador. Ninguém é excluído: quem sai é desativado (perde a sessão e os alertas na hora).
 */
export function Usuarios() {
  const { api, sessao, recarregar: recarregarSessao } = useSessaoAberta();
  const usuarios = useCarregar(() => api.get<Usuario[]>(Rotas.usuarios), [api]);
  const [edicao, setEdicao] = useState<Edicao>();
  const [mensagem, setMensagem] = useState<{ tipo: 'erro' | 'sucesso'; texto: string }>();

  async function concluir(texto: string, usuarioId?: number) {
    setEdicao(undefined);
    setMensagem({ tipo: 'sucesso', texto });
    await usuarios.recarregar();
    if (usuarioId === sessao.id) {
      await recarregarSessao(); // ex.: mudou o próprio "Atende demandas"
    }
  }

  async function reativar(usuario: Usuario) {
    try {
      await api.post(Rotas.reativar(usuario.id));
      await concluir(`${usuario.nome} foi reativado.`);
    } catch (erro) {
      setMensagem({ tipo: 'erro', texto: erro instanceof Error ? erro.message : String(erro) });
    }
  }

  if (usuarios.carregando) {
    return <Carregando />;
  }

  return (
    <>
      <CabecalhoDaTela
        titulo="Usuários"
        dica="Contas locais do Central TI, um perfil por usuário. Ninguém é excluído: quem sai é desativado, perde a sessão e os alertas na hora, e o histórico continua com o nome dele."
        acoes={
          <button type="button" className="botao botao--primario" onClick={() => setEdicao({ tipo: 'novo' })}>
            <Icone nome="mais" /> Novo usuário
          </button>
        }
      />

      {mensagem && (
        <Mensagem tipo={mensagem.tipo} aoFechar={() => setMensagem(undefined)}>
          {mensagem.texto}
        </Mensagem>
      )}
      {usuarios.erro && <Mensagem tipo="erro">Não foi possível carregar os usuários: {usuarios.erro.message}</Mensagem>}

      <section className="cartao">
        <div className="tabela-com-rolagem">
          <table className="tabela">
            <thead>
              <tr>
                <th scope="col">Nome</th>
                <th scope="col">Login</th>
                <th scope="col">Perfil</th>
                <th scope="col">Situação</th>
                <th scope="col">Criado em</th>
                <th scope="col">
                  <span className="so-leitor-de-tela">Ações</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {(usuarios.dados ?? []).map((usuario) => (
                <tr key={usuario.id} className={usuario.ativo ? undefined : 'tabela__inativo'}>
                  <td>
                    <span className="pessoa">
                      <Avatar nome={usuario.nome} pequeno />
                      <span>
                        {usuario.nome}
                        {usuario.id === sessao.id && <span className="etiqueta">você</span>}
                      </span>
                    </span>
                  </td>
                  <td>{usuario.login}</td>
                  <td>
                    {RotuloDoPerfil[usuario.perfil]}
                    {usuario.atendeDemandas && <span className="etiqueta etiqueta--sua">atende demandas</span>}
                  </td>
                  <td>
                    <span className={`situacao situacao--${usuario.ativo ? 'ativo' : 'inativo'}`}>{usuario.ativo ? 'Ativo' : 'Desativado'}</span>
                  </td>
                  <td className="tabela__horario">{formatarHorario(usuario.criadoEm)}</td>
                  <td className="tabela__acoes">
                    <button type="button" className="botao botao--discreto botao--pequeno" onClick={() => setEdicao({ tipo: 'dados', usuario })}>
                      Editar
                    </button>
                    <button type="button" className="botao botao--discreto botao--pequeno" onClick={() => setEdicao({ tipo: 'senha', usuario })}>
                      Senha
                    </button>
                    {usuario.ativo ? (
                      usuario.id !== sessao.id && (
                        <button
                          type="button"
                          className="botao botao--discreto botao--pequeno botao--texto-perigo"
                          onClick={() => setEdicao({ tipo: 'desativar', usuario })}
                        >
                          Desativar
                        </button>
                      )
                    ) : (
                      <button type="button" className="botao botao--discreto botao--pequeno" onClick={() => void reativar(usuario)}>
                        Reativar
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {edicao && (edicao.tipo === 'novo' || edicao.tipo === 'dados') && (
        <FormularioDoUsuario
          usuario={edicao.tipo === 'dados' ? edicao.usuario : undefined}
          proprio={edicao.tipo === 'dados' && edicao.usuario.id === sessao.id}
          aoFechar={() => setEdicao(undefined)}
          aoSalvar={(salvo, novo) => void concluir(novo ? `${salvo.nome} foi criado.` : `${salvo.nome} foi alterado.`, salvo.id)}
        />
      )}
      {edicao?.tipo === 'senha' && (
        <FormularioDeSenha
          usuario={edicao.usuario}
          aoFechar={() => setEdicao(undefined)}
          aoSalvar={() =>
            void concluir(
              edicao.usuario.id === sessao.id
                ? 'Sua senha foi trocada.'
                : `A senha de ${edicao.usuario.nome} foi trocada. As sessões abertas dele foram encerradas.`,
            )
          }
        />
      )}
      {edicao?.tipo === 'desativar' && (
        <ConfirmarDesativacao
          usuario={edicao.usuario}
          aoFechar={() => setEdicao(undefined)}
          aoSalvar={() => void concluir(`${edicao.usuario.nome} foi desativado: perdeu a sessão e não recebe mais alertas.`)}
        />
      )}
    </>
  );
}

const Perfis: Perfil[] = ['Recepcao', 'Tecnico', 'Administrador'];

function FormularioDoUsuario({
  usuario,
  proprio,
  aoFechar,
  aoSalvar,
}: {
  usuario?: Usuario;
  proprio: boolean;
  aoFechar: () => void;
  aoSalvar: (usuario: Usuario, novo: boolean) => void;
}) {
  const { api } = useSessaoAberta();
  const [nome, setNome] = useState(usuario?.nome ?? '');
  const [login, setLogin] = useState(usuario?.login ?? '');
  const [senha, setSenha] = useState('');
  const [perfil, setPerfil] = useState<Perfil>(usuario?.perfil ?? 'Tecnico');
  const [atendeDemandas, setAtendeDemandas] = useState(usuario?.atendeDemandas ?? false);
  const [erro, setErro] = useState<Error>();
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    setEnviando(true);
    setErro(undefined);
    const dados = { nome, login, perfil, atendeDemandas: perfil === 'Administrador' && atendeDemandas };
    try {
      const salvo = usuario
        ? await api.put<Usuario>(Rotas.usuario(usuario.id), dados)
        : await api.post<Usuario>(Rotas.usuarios, { ...dados, senha });
      aoSalvar(salvo, !usuario);
    } catch (falha) {
      setErro(falha instanceof Error ? falha : new Error(String(falha)));
    } finally {
      setEnviando(false);
    }
  }

  const erroDo = (campo: string) => (erro instanceof ErroDaApi ? erro.erroDo(campo) : undefined);
  const erroGeral = erro && !(erro instanceof ErroDaApi && erro.status === 400) ? erro.message : undefined;

  return (
    <Modal
      titulo={usuario ? `Editar ${usuario.nome}` : 'Novo usuário'}
      aberto
      aoFechar={aoFechar}
      rodape={
        <>
          <button type="submit" form="usuario" className="botao botao--primario" disabled={enviando}>
            {enviando ? 'Salvando…' : 'Salvar'}
          </button>
          <button type="button" className="botao" onClick={aoFechar}>
            Fechar
          </button>
        </>
      }
    >
      <form id="usuario" onSubmit={enviar} noValidate>
        {erroGeral && <Mensagem tipo="erro">{erroGeral}</Mensagem>}
        <Campo rotulo="Nome" valor={nome} aoMudar={setNome} erro={erroDo('nome')} obrigatorio maximo={120} autoFocus />
        <Campo rotulo="Login" valor={login} aoMudar={setLogin} erro={erroDo('login')} obrigatorio maximo={60} autoComplete="off" />
        {!usuario && (
          <Campo
            rotulo="Senha"
            valor={senha}
            aoMudar={setSenha}
            erro={erroDo('senha')}
            obrigatorio
            tipo="password"
            autoComplete="new-password"
            ajuda="Mínimo de 5 caracteres."
          />
        )}
        <div className={`campo${erroDo('perfil') ? ' campo--erro' : ''}`}>
          <div className="campo__topo">
            <label htmlFor="perfil">Perfil</label>
            <Dica rotulo="Sobre o campo Perfil">
              {proprio
                ? 'Você não pode mudar o próprio perfil.'
                : 'Um perfil por usuário. Recepção cria e acompanha as demandas; Técnico recebe os alertas e atende; Administrador faz tudo e cuida dos usuários e da configuração.'}
            </Dica>
          </div>
          <select
            id="perfil"
            value={perfil}
            disabled={proprio}
            onChange={(e) => {
              const novo = e.target.value as Perfil;
              setPerfil(novo);
              if (novo !== 'Administrador') {
                setAtendeDemandas(false);
              }
            }}
          >
            {Perfis.map((p) => (
              <option key={p} value={p}>
                {RotuloDoPerfil[p]}
              </option>
            ))}
          </select>
          <div className="campo__rodape">{erroDo('perfil') && <span className="campo__erro">{erroDo('perfil')}</span>}</div>
        </div>
        <div className="linha-com-dica">
        <label className={`caixa${perfil !== 'Administrador' ? ' caixa--desligada' : ''}`}>
          <input
            type="checkbox"
            checked={perfil === 'Administrador' && atendeDemandas}
            disabled={perfil !== 'Administrador'}
            onChange={(e) => setAtendeDemandas(e.target.checked)}
          />
          <span>Atende demandas</span>
        </label>
        <Dica rotulo="Sobre Atende demandas">Recebe os alertas e assume demandas como um técnico. Só vale para o administrador.</Dica>
        </div>
        {erroDo('atendeDemandas') && <span className="campo__erro">{erroDo('atendeDemandas')}</span>}
      </form>
    </Modal>
  );
}

function FormularioDeSenha({ usuario, aoFechar, aoSalvar }: { usuario: Usuario; aoFechar: () => void; aoSalvar: () => void }) {
  const { api } = useSessaoAberta();
  const [senha, setSenha] = useState('');
  const [erro, setErro] = useState<Error>();
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    setEnviando(true);
    setErro(undefined);
    try {
      await api.put(Rotas.senha(usuario.id), { senha });
      aoSalvar();
    } catch (falha) {
      setErro(falha instanceof Error ? falha : new Error(String(falha)));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      titulo={`Nova senha para ${usuario.nome}`}
      aberto
      aoFechar={aoFechar}
      rodape={
        <>
          <button type="submit" form="senha" className="botao botao--primario" disabled={enviando}>
            {enviando ? 'Salvando…' : 'Trocar senha'}
          </button>
          <button type="button" className="botao" onClick={aoFechar}>
            Fechar
          </button>
        </>
      }
    >
      <form id="senha" onSubmit={enviar} noValidate>
        {erro && !(erro instanceof ErroDaApi && erro.status === 400) && <Mensagem tipo="erro">{erro.message}</Mensagem>}
        <Campo
          rotulo="Nova senha"
          valor={senha}
          aoMudar={setSenha}
          erro={erro instanceof ErroDaApi ? erro.erroDo('senha') : undefined}
          obrigatorio
          tipo="password"
          autoComplete="new-password"
          autoFocus
          ajuda="Mínimo de 5 caracteres. As sessões abertas do usuário se encerram."
        />
      </form>
    </Modal>
  );
}

function ConfirmarDesativacao({ usuario, aoFechar, aoSalvar }: { usuario: Usuario; aoFechar: () => void; aoSalvar: () => void }) {
  const { api } = useSessaoAberta();
  const [erro, setErro] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function desativar() {
    setEnviando(true);
    try {
      await api.post(Rotas.desativar(usuario.id));
      aoSalvar();
    } catch (falha) {
      setErro(falha instanceof Error ? falha.message : String(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      titulo={`Desativar ${usuario.nome}?`}
      aberto
      aoFechar={aoFechar}
      dica="Demandas que estiverem com ele continuam em atendimento até a recepção devolvê-las à fila."

      rodape={
        <>
          <button type="button" className="botao botao--perigo" disabled={enviando} onClick={() => void desativar()}>
            {enviando ? 'Desativando…' : 'Desativar'}
          </button>
          <button type="button" className="botao" onClick={aoFechar}>
            Voltar
          </button>
        </>
      }
    >
      {erro && <Mensagem tipo="erro">{erro}</Mensagem>}
      <p className="confirmacao">
        {usuario.nome} perde a sessão na hora, não entra mais e não recebe alertas. Nada é apagado; dá para reativar depois.
      </p>
    </Modal>
  );
}
