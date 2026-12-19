import { useEffect, useState, type FormEvent } from 'react';
import { ErroDaApi } from '../api/cliente';
import { Rotas, type Configuracao as DadosDaConfiguracao } from '../api/contratos';
import { CabecalhoDaTela, Campo, Carregando, Icone, Mensagem } from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import { useSessaoAberta } from '../sessao/Sessao';

/** Configuração (só o administrador): o intervalo de repetição dos alertas, de 1 a 60 minutos (§3.2). */
export function Configuracao() {
  const { api } = useSessaoAberta();
  const configuracao = useCarregar(() => api.get<DadosDaConfiguracao>(Rotas.configuracao), [api]);
  const [intervalo, setIntervalo] = useState('');
  const [erro, setErro] = useState<Error>();
  const [salva, setSalva] = useState<number>();
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (configuracao.dados) {
      setIntervalo(String(configuracao.dados.intervaloRepeticaoMinutos));
    }
  }, [configuracao.dados]);

  async function salvar(evento: FormEvent) {
    evento.preventDefault();
    setEnviando(true);
    setErro(undefined);
    setSalva(undefined);
    try {
      const minutos = intervalo.trim() === '' ? null : Number(intervalo);
      const nova = await api.put<DadosDaConfiguracao>(Rotas.configuracao, {
        intervaloRepeticaoMinutos: minutos !== null && Number.isInteger(minutos) ? minutos : null,
      });
      setSalva(nova.intervaloRepeticaoMinutos);
    } catch (falha) {
      setErro(falha instanceof Error ? falha : new Error(String(falha)));
    } finally {
      setEnviando(false);
    }
  }

  if (configuracao.carregando) {
    return <Carregando />;
  }

  return (
    <>
      <CabecalhoDaTela titulo="Configuração" dica="Vale para todo o sistema. Toda mudança fica registrada no histórico." />

      {configuracao.erro && <Mensagem tipo="erro">Não foi possível carregar: {configuracao.erro.message}</Mensagem>}
      {salva !== undefined && (
        <Mensagem tipo="sucesso" aoFechar={() => setSalva(undefined)}>
          Intervalo salvo: {salva} {salva === 1 ? 'minuto' : 'minutos'}. As demandas que já aguardam repetem em até esse tempo.
        </Mensagem>
      )}
      {erro && !(erro instanceof ErroDaApi && erro.status === 400) && <Mensagem tipo="erro">{erro.message}</Mensagem>}

      <section className="cartao cartao--estreito" aria-labelledby="titulo-alertas">
        <header className="cartao__cabecalho">
          <span className="simbolo simbolo--azul" aria-hidden="true">
            <Icone nome="relogio" />
          </span>
          <h2 id="titulo-alertas">Alertas</h2>
        </header>
        <form onSubmit={salvar} noValidate className="cartao__corpo">
          <Campo
            rotulo="Intervalo de repetição (minutos)"
            valor={intervalo}
            aoMudar={setIntervalo}
            erro={erro instanceof ErroDaApi ? erro.erroDo('intervaloRepeticaoMinutos') : undefined}
            tipo="number"
            min={1}
            max={60}
            obrigatorio
            ajuda="De 1 a 60. Enquanto ninguém assume, o alerta se repete para os atendentes livres a cada intervalo, sem limite."
          />
          <button type="submit" className="botao botao--primario" disabled={enviando}>
            {enviando ? 'Salvando…' : 'Salvar'}
          </button>
        </form>
      </section>
    </>
  );
}
