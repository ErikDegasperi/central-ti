import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// Endereço da API em desenvolvimento (ver src/CentralTI.Api/Properties/launchSettings.json).
const api = 'https://localhost:7180';

export default defineConfig({
  plugins: [react()],
  build: {
    // O painel é servido pela própria API (mesma origem: sem CORS).
    outDir: '../CentralTI.Api/wwwroot',
    emptyOutDir: true,
  },
  server: {
    proxy: {
      '/api': { target: api, secure: false },
      // O servidor do Vite roda em outra porta, e o navegador informa essa origem; a API recusa conexões em tempo real
      // de outra origem (VerificacaoDeOrigem: Origin = esquema + Host do pedido). Só em desenvolvimento, o proxy se
      // apresenta como a própria API: Host (changeOrigin) e Origin (headers, na negociação e no WebSocket).
      '/tempo-real': { target: api, secure: false, ws: true, changeOrigin: true, headers: { origin: api } },
    },
  },
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts'],
  },
});
