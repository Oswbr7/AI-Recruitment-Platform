import axios from "axios";

import { useAuthStore } from "@/features/auth/store/authStore";

// ai-service (E5, búsqueda semántica). Cliente propio: el ai-service vive en
// su puerto (5005 en dev) como los demás microservicios.
export const aiApi = axios.create({
    baseURL: import.meta.env.VITE_AI_API_URL,
});

aiApi.interceptors.request.use((config) => {
    const token = useAuthStore.getState().accessToken;

    if (token) {
        config.headers.Authorization = `Bearer ${token}`;
    }

    return config;
});
