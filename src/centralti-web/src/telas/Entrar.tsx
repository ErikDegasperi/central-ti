import { useState, type FormEvent } from 'react';
import { Navigate, useSearchParams } from 'react-router';
import { ErroDaApi } from '../api/cliente';
import { Campo, Dica, Mensagem } from '../comum/Componentes';
import { caminhoDeVolta } from '../regras/navegacao';
import { useSessao } from '../sessao/Sessao';

export function Entrar() {
  const { sessao, entrar, aviso } = useSessao();
  const [parametros] = useSearchParams();
  const [login, setLogin] = useState('');
  const [senha, setSenha] = useState('');
  const [manterConectado, setManterConectado] = useState(false);
  const [erro, setErro] = useState<ErroDaApi | Error>();
  const [enviando, setEnviando] = useState(false);

  if (sessao) {
    return <Navigate to={caminhoDeVolta(parametros.get('volta'))} replace />;
  }

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    setEnviando(true);
    setErro(undefined);
    try {
      await entrar(login, senha, manterConectado);
    } catch (falha) {
      setErro(falha instanceof Error ? falha : new Error(String(falha)));
      setSenha('');
    } finally {
      setEnviando(false);
    }
  }

  const erroDoCampo = (campo: string) => (erro instanceof ErroDaApi ? erro.erroDo(campo) : undefined);
  const erroGeral = erro && !(erro instanceof ErroDaApi && erro.status === 400) ? erro.message : undefined;

  return (
    <div className="entrada">
      <aside className="entrada__marca" aria-hidden="true">
        <div className="marca marca--grande">
          <span className="marca__simbolo">TI</span>
          <span className="marca__nome">Central TI</span>
        </div>
        <p className="entrada__lema">Atendimento interno de TI</p>
        <ul className="entrada__pontos">
          <li>A recepção registra a demanda.</li>
          <li>Os técnicos são alertados na hora.</li>
          <li>Quem assumir primeiro fica com ela.</li>
        </ul>
      </aside>

      <main className="entrada__formulario">
        <form onSubmit={enviar} noValidate>
          <div className="marca marca--compacta">
            <span className="marca__simbolo">TI</span>
            <span className="marca__nome">Central TI</span>
          </div>
          <div className="entrada__titulo">
            <h1>Entrar</h1>
            <Dica>Use o login e a senha cadastrados pelo administrador. Esqueceu a senha? Peça a ele uma nova.</Dica>
          </div>

          {aviso && !erro && <Mensagem tipo="info">{aviso}</Mensagem>}
          {erroGeral && <Mensagem tipo="erro">{erroGeral}</Mensagem>}

          <Campo rotulo="Login" valor={login} aoMudar={setLogin} erro={erroDoCampo('login')} autoFocus autoComplete="username" nome="username" />
          <Campo
            rotulo="Senha"
            valor={senha}
            aoMudar={setSenha}
            erro={erroDoCampo('senha')}
            tipo="password"
            autoComplete="current-password"
            nome="password"
          />
          <div className="linha-com-dica entrada__manter">
            <label className="caixa">
              <input type="checkbox" checked={manterConectado} onChange={(e) => setManterConectado(e.target.checked)} />
              <span>Manter conectado neste computador</span>
            </label>
            <Dica rotulo="Sobre manter conectado" lado="esquerda">Por 30 dias sem uso, ou até você sair. Não use em computador compartilhado.</Dica>
          </div>
          <button type="submit" className="botao botao--primario botao--largo" disabled={enviando}>
            {enviando ? 'Entrando…' : 'Entrar'}
          </button>
        </form>
      </main>
    </div>
  );
}
