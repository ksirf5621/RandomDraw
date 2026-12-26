import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The built bundle is copied into the WinUI project and loaded in WebView2 through
// a virtual host mapping. Everything is local; the app never fetches remote assets.
export default defineConfig({
  plugins: [react()],
  base: './',
  build: {
    outDir: '../RandomDraw.App/GlassAssets',
    emptyOutDir: true,
    target: 'chrome120',
    sourcemap: false,
  },
});
