import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// In development, /api calls go to the API on port 8080 (the same path nginx uses in Docker).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "http://localhost:8080",
        rewrite: (path) => path.replace(/^\/api/, ""),
      },
    },
  },
});
