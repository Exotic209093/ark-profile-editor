import { defineConfig } from "vite";

// Tauri expects a fixed dev port and serves dist/ in release builds.
export default defineConfig({
  clearScreen: false,
  server: { port: 5173, strictPort: true },
  build: { target: "chrome110", outDir: "dist", emptyOutDir: true },
});
