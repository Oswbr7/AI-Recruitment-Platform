import { AuthApi } from "@/features/auth/api/AuthApi";
import { useAuthStore } from "@/features/auth/store/authStore";

import { SessionService } from "../SessionService";

import type { LoginRequest } from "@/features/auth/types";

export class AuthApplicationService {
    static async login(request: LoginRequest) {
        const response = await AuthApi.login(request);

        SessionService.login(response.accessToken, response.user, response.refreshToken);

        return response;
    }

    static logout() {
        const refreshToken = useAuthStore.getState().refreshToken;

        // Revoca el refresh token en el backend (idempotente, fire-and-forget)
        // y limpia la sesión local.
        if (refreshToken) {
            AuthApi.logout(refreshToken).catch(() => undefined);
        }

        SessionService.logout();
    }
}
