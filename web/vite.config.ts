import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { port: 4200, host: true, proxy: { '/api': { target: 'https://win.silverruler.cloud', changeOrigin: true } } },
  build: { target: 'es2022' },
});
