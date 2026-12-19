import { useCallback, useEffect, useRef, useState } from 'react';

export interface Carregamento<T> {
  dados: T | undefined;
  erro: Error | undefined;
  /** Só na primeira carga; as atualizações seguintes mantêm os dados na tela. */
  carregando: boolean;
  recarregar(): Promise<void>;
}

/**
 * Carrega dados da API e os recarrega quando pedido. Uma resposta que chega depois de outra mais nova é descartada,
 * para a tela nunca voltar a um estado antigo.
 */
export function useCarregar<T>(carregar: () => Promise<T>, chaves: readonly unknown[]): Carregamento<T> {
  const [dados, setDados] = useState<T>();
  const [erro, setErro] = useState<Error>();
  const [carregando, setCarregando] = useState(true);
  const ultima = useRef(0);
  const funcao = useRef(carregar);
  funcao.current = carregar;

  const recarregar = useCallback(async () => {
    const esta = ++ultima.current;
    try {
      const novos = await funcao.current();
      if (esta === ultima.current) {
        setDados(novos);
        setErro(undefined);
      }
    } catch (falha) {
      if (esta === ultima.current) {
        setErro(falha instanceof Error ? falha : new Error(String(falha)));
      }
    } finally {
      if (esta === ultima.current) {
        setCarregando(false);
      }
    }
  }, chaves); // as chaves decidem quando recarregar; a função usada é sempre a mais recente

  useEffect(() => {
    setCarregando(true);
    void recarregar();
  }, [recarregar]);

  return { dados, erro, carregando, recarregar };
}
