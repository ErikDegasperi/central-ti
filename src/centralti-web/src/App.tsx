import type { ReactNode } from 'react';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router';
import { Carregando } from './comum/Componentes';
import { SessaoProvider, useSessao } from './sessao/Sessao';
import { Cobrancas } from './telas/Cobrancas';
import { Configuracao } from './telas/Configuracao';
import { Console } from './telas/Console';
import { DetalheDaDemanda } from './telas/DetalheDaDemanda';
import { Encerradas } from './telas/Encerradas';
import { Entrar } from './telas/Entrar';
import { Fila } from './telas/Fila';
import { Usuarios } from './telas/Usuarios';
import { TempoRealProvider } from './tempoReal/TempoReal';

// As rotas do painel. A API entrega a mesma página em cada uma delas: se mudar aqui, mude também
// src/CentralTI.Api/Painel/ConfiguracaoDoPainel.cs (Rotas).
export function App() {
  return (
    <BrowserRouter>
      <SessaoProvider>
        <RotasDoPainel />
      </SessaoProvider>
    </BrowserRouter>
  );
}

function RotasDoPainel() {
  const { sessao, carregando } = useSessao();
  if (carregando) {
    return <Carregando />;
  }

  return (
    <Routes>
      <Route path="/entrar" element={<Entrar />} />
      <Route
        element={
          sessao ? (
            <TempoRealProvider>
              <Console />
            </TempoRealProvider>
          ) : (
            <IrParaEntrar />
          )
        }
      >
        <Route index element={<Fila />} />
        <Route path="demandas/:numero" element={<DetalheDaDemanda />} />
        <Route path="encerradas" element={<Encerradas />} />
        <Route path="cobrancas" element={<SoQuemCobra><Cobrancas /></SoQuemCobra>} />
        <Route path="usuarios" element={<SoAdministrador><Usuarios /></SoAdministrador>} />
        <Route path="configuracao" element={<SoAdministrador><Configuracao /></SoAdministrador>} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

/** Sem sessão: vai para o login e volta depois para onde estava (ex.: a demanda aberta pelo pop-up do app, RN-35). */
function IrParaEntrar() {
  const { pathname } = useLocation();
  return <Navigate to={pathname === '/' ? '/entrar' : `/entrar?volta=${encodeURIComponent(pathname)}`} replace />;
}

/** Recepção e administrador (o servidor confere de novo em cada ação). */
function SoQuemCobra({ children }: { children: ReactNode }) {
  const { sessao } = useSessao();
  return sessao?.permissoes.devolverOuCancelar ? children : <Navigate to="/" replace />;
}

function SoAdministrador({ children }: { children: ReactNode }) {
  const { sessao } = useSessao();
  return sessao?.permissoes.administrar ? children : <Navigate to="/" replace />;
}
