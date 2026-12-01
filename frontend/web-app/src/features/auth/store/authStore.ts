import { create } from "zustand";
import { persist } from "zustand/middleware";

import type { User } from "../types";

type AuthState = {
    accessToken: string | null;

    refreshToken: string | null;

    user: User | null;

    isAuthenticated: boolean;

    login: (token: string, user: User, refreshToken?: string) => void;

    logout: () => void;
};

export const useAuthStore = create<AuthState>()(
    persist(
        (set) => ({
            accessToken: null,

            refreshToken: null,

            user: null,

            isAuthenticated: false,

            login: (token, user, refreshToken) =>
                set({
                    accessToken: token,
                    refreshToken: refreshToken ?? null,
                    user,
                    isAuthenticated: true,
                }),

            logout: () =>
                set({
                    accessToken: null,
                    refreshToken: null,
                    user: null,
                    isAuthenticated: false,
                }),
        }),
        {
            name: "auth-storage",
        },
    ),
);
