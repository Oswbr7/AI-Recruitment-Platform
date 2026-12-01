import axios from "axios";
import type { AxiosInstance, InternalAxiosRequestConfig } from "axios";

import { useAuthStore } from "@/features/auth/store/authStore";
import type { LoginResponse } from "@/features/auth/types";

type RetryableConfig = InternalAxiosRequestConfig & { _retry?: boolean };

/**
 * Refresh single-flight (C2 auth): si varias peticiones reciben 401 a la
 * vez, TODAS esperan el MISMO refresh en curso (una sola llamada al
 * backend; el refresh rota el token, dos llamadas simultáneas harían
 * fallar la segunda por rotación).
 */
let refreshPromise: Promise<string | null> | null = null;

async function refreshAccessToken(): Promise<string | null> {
    const refreshToken = useAuthStore.getState().refreshToken;

    if (!refreshToken) return null;

    try {
        // Cliente pelado por llamada: sin interceptores (evita el bucle
        // 401 → refresh → 401) y sin importar AuthApi (evita ciclo de
        // módulos). El refresh es infrecuente: el costo es negligible.
        const http = axios.create({ baseURL: import.meta.env.VITE_API_URL });

        const response = await http.post<LoginResponse>("/auth/refresh", {
            refreshToken,
        });

        const { accessToken, user, refreshToken: newRefreshToken } = response.data;

        useAuthStore.getState().login(accessToken, user, newRefreshToken);

        return accessToken;
    } catch {
        return null;
    }
}

/**
 * Factory única de clientes HTTP de la plataforma.
 *
 * Interceptores:
 *   - Request: adjunta el JWT Bearer del authStore a cada petición.
 *   - Response: ante un 401 intenta RENOVAR el access token con el refresh
 *     token (single-flight) y reintenta la petición original una vez; si el
 *     refresh falla, cierra la sesión local para que ProtectedRoute redirija
 *     al login. Cualquier otro error se propaga sin tocar.
 */
export function createApiClient(baseURL: string): AxiosInstance {
    const client = axios.create({ baseURL });

    client.interceptors.request.use((config) => {
        const token = useAuthStore.getState().accessToken;

        if (token) {
            config.headers.Authorization = `Bearer ${token}`;
        }

        return config;
    });

    client.interceptors.response.use(
        (response) => response,
        async (error) => {
            const originalRequest = error.config as RetryableConfig | undefined;

            if (error.response?.status !== 401 || !originalRequest) {
                return Promise.reject(error);
            }

            // Ya se reintentó una vez: sesión irrecuperable.
            if (originalRequest._retry) {
                useAuthStore.getState().logout();
                return Promise.reject(error);
            }

            originalRequest._retry = true;

            refreshPromise ??= refreshAccessToken().finally(() => {
                refreshPromise = null;
            });

            const newToken = await refreshPromise;

            if (!newToken) {
                useAuthStore.getState().logout();
                return Promise.reject(error);
            }

            originalRequest.headers.Authorization = `Bearer ${newToken}`;

            return client.request(originalRequest);
        },
    );

    return client;
}
