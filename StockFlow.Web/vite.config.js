import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

const proxy = {
  '^/api(?:/|$)': {
    target: process.env.STOCKFLOW_API_URL || 'http://localhost:5183',
    changeOrigin: true,
    rewrite: (path) => path.replace(/^\/api/, '') || '/',
  },
};

export default defineConfig({
  plugins: [react()],
  server: { host: 'localhost', port: 5173, strictPort: true, proxy },
  preview: { host: 'localhost', proxy },
});
