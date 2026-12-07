import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import path from "path";

export default defineConfig({
    plugins: [react(), tailwindcss()],
    resolve: {
        alias: {
            "@": path.resolve(__dirname, "./src"),
        },
    },
    build: {
        // El núcleo de React sale del chunk de la app: se cachea de forma
        // independiente y ninguna página lazy lo duplica.
        rollupOptions: {
            output: {
                manualChunks(id) {
                    if (
                        /node_modules[\\/](react|react-dom|react-router|react-router-dom|scheduler|@remix-run)[\\/]/.test(
                            id,
                        )
                    ) {
                        return "react-vendor";
                    }
                },
            },
        },
    },
});
