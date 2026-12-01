import axios from "axios";

import { api } from "@/shared/api/apiClient";

import type { LoginRequest, LoginResponse, RegisterRequest } from "../types";

export class AuthApi {
    static async login(request: LoginRequest) {
        const response = await api.post<LoginResponse>("/auth/login", request);

        return response.data;
    }

    // El backend envuelve el Guid del usuario nuevo en el envelope estandar
    // { success, message, data } — al registrarse aun no hay sesion, asi que
    // el frontend solo confirma y manda a login.
    static async register(request: RegisterRequest): Promise<void> {
        await api.post("/auth/register", request);
    }

    // POST /api/auth/change-password — requiere sesion (el backend toma el
    // user id del claim "sub" del JWT, no del body).
    static async changePassword(request: {
        currentPassword: string;
        newPassword: string;
    }): Promise<void> {
        await api.post("/auth/change-password", request);
    }

    // POST /api/auth/refresh — rota el refresh token (C2 auth). Usa un
    // cliente SIN interceptores para evitar el bucle 401→refresh→401.
    static async refresh(refreshToken: string): Promise<LoginResponse> {
        const response = await axios.post<LoginResponse>(
            `${import.meta.env.VITE_API_URL}/auth/refresh`,
            { refreshToken },
        );

        return response.data;
    }

    // POST /api/auth/logout — revoca el refresh token (idempotente).
    static async logout(refreshToken: string): Promise<void> {
        await api.post("/auth/logout", { refreshToken });
    }

    // POST /api/auth/forgot-password — solicita el token de restablecimiento.
    // En dev (flag del backend) la respuesta incluye devResetToken.
    static async forgotPassword(email: string): Promise<{ devResetToken?: string }> {
        const response = await api.post<{
            data: { message: string; devResetToken?: string };
        }>("/auth/forgot-password", { email });

        return response.data.data;
    }

    // POST /api/auth/reset-password — restablece con el token (un solo uso).
    static async resetPassword(token: string, newPassword: string): Promise<void> {
        await api.post("/auth/reset-password", { token, newPassword });
    }
}
