import { describe, it, expect, vi, beforeEach } from "vitest";
import axios from "axios";
import type { InternalAxiosRequestConfig } from "axios";

vi.mock("axios");

import { useAuthStore } from "@/features/auth/store/authStore";
import { createApiClient } from "@/shared/api/httpClient";

const mockedAxios = vi.mocked(axios, true);

type ReqHandler = (config: InternalAxiosRequestConfig) => InternalAxiosRequestConfig;
type ResErrHandler = (error: unknown) => unknown;

let reqHandler: ReqHandler;
let resErrHandler: ResErrHandler;
let fakeClientPost: ReturnType<typeof vi.fn>;
let fakeClientRetry: ReturnType<typeof vi.fn>;

const USER = { id: "1", fullName: "Ana", email: "a@b.c", role: "Candidate" };

function fakeConfig(): InternalAxiosRequestConfig {
    return { headers: {} } as InternalAxiosRequestConfig;
}

function unauthorizedError(config?: object) {
    return { response: { status: 401 }, config: config ?? fakeConfig() };
}

beforeEach(() => {
    vi.clearAllMocks();
    useAuthStore.getState().logout();

    fakeClientPost = vi.fn();
    fakeClientRetry = vi.fn();

    // axios.create devuelve un cliente falso que CAPTURA los handlers de los
    // interceptores (para invocarlos directamente) y expone post/retry.
    // El MISMO mock sirve para el cliente de la factory y para el refreshHttp
    // (ambos se crean con axios.create).
    mockedAxios.create.mockReturnValue({
        interceptors: {
            request: {
                use: vi.fn((fn: ReqHandler) => {
                    reqHandler = fn;
                }),
            },
            response: {
                use: vi.fn((_ok: unknown, err: ResErrHandler) => {
                    resErrHandler = err;
                }),
            },
        },
        post: fakeClientPost,
        request: fakeClientRetry,
    } as unknown as ReturnType<typeof axios.create>);

    createApiClient("http://test.local");
});

describe("createApiClient - request interceptor", () => {
    it("adjunta el JWT Bearer cuando hay sesion", () => {
        useAuthStore.getState().login("token-123", USER);

        const config = reqHandler(fakeConfig());

        expect(config.headers.Authorization).toBe("Bearer token-123");
    });

    it("no adjunta header cuando no hay sesion", () => {
        const config = reqHandler(fakeConfig());

        expect(config.headers.Authorization).toBeUndefined();
    });
});

describe("createApiClient - response interceptor", () => {
    it("401 sin refresh token cierra la sesion local", async () => {
        // Sesión SIN refresh token (login viejo o expirado).
        useAuthStore.getState().login("token-123", USER);

        const error = unauthorizedError();

        await expect(resErrHandler(error)).rejects.toBe(error);
        expect(useAuthStore.getState().accessToken).toBeNull();
        expect(useAuthStore.getState().isAuthenticated).toBe(false);
    });

    it("401 con refresh valido renueva el token y reintenta la peticion", async () => {
        useAuthStore.getState().login("token-viejo", USER, "refresh-valido");

        fakeClientPost.mockResolvedValue({
            data: {
                accessToken: "token-nuevo",
                refreshToken: "refresh-nuevo",
                expiresAt: new Date().toISOString(),
                user: USER,
            },
        });

        const config = fakeConfig();
        const error = unauthorizedError(config);

        await resErrHandler(error);

        // Se llamó al endpoint de refresh con el token guardado.
        expect(fakeClientPost).toHaveBeenCalledWith("/auth/refresh", {
            refreshToken: "refresh-valido",
        });

        // La sesión quedó renovada.
        expect(useAuthStore.getState().accessToken).toBe("token-nuevo");
        expect(useAuthStore.getState().refreshToken).toBe("refresh-nuevo");

        // La petición original se reintentó con el token nuevo.
        expect(config.headers.Authorization).toBe("Bearer token-nuevo");
        expect(fakeClientRetry).toHaveBeenCalledWith(config);
    });

    it("401 con refresh invalido cierra la sesion", async () => {
        useAuthStore.getState().login("token-viejo", USER, "refresh-invalido");

        fakeClientPost.mockRejectedValue(new Error("401 del refresh"));

        const error = unauthorizedError();

        await expect(resErrHandler(error)).rejects.toBe(error);
        expect(useAuthStore.getState().accessToken).toBeNull();
    });

    it("401 dos veces seguidas (retry ya hecho) cierra la sesion sin reintentar", async () => {
        useAuthStore.getState().login("token-viejo", USER, "refresh-valido");

        const config = fakeConfig();
        (config as { _retry?: boolean })._retry = true;

        const error = unauthorizedError(config);

        await expect(resErrHandler(error)).rejects.toBe(error);
        expect(fakeClientPost).not.toHaveBeenCalled();
        expect(useAuthStore.getState().accessToken).toBeNull();
    });

    it("dos 401 concurrentes comparten UN solo refresh (single-flight)", async () => {
        useAuthStore.getState().login("token-viejo", USER, "refresh-valido");

        let resolveRefresh: (value: unknown) => void;
        fakeClientPost.mockImplementation(
            () =>
                new Promise((resolve) => {
                    resolveRefresh = resolve;
                }),
        );

        const error1 = unauthorizedError(fakeConfig());
        const error2 = unauthorizedError(fakeConfig());

        const p1 = resErrHandler(error1);
        const p2 = resErrHandler(error2);

        // Un solo refresh en vuelo aunque haya dos 401 simultáneos.
        expect(fakeClientPost).toHaveBeenCalledTimes(1);

        resolveRefresh!({
            data: {
                accessToken: "token-nuevo",
                refreshToken: "refresh-nuevo",
                expiresAt: new Date().toISOString(),
                user: USER,
            },
        });

        await Promise.all([p1, p2]);

        expect(useAuthStore.getState().accessToken).toBe("token-nuevo");
        expect(fakeClientRetry).toHaveBeenCalledTimes(2);
    });

    it("otros errores se propagan sin tocar la sesion", async () => {
        useAuthStore.getState().login("token-123", USER);

        const error = { response: { status: 500 }, config: fakeConfig() };

        await expect(resErrHandler(error)).rejects.toBe(error);
        expect(useAuthStore.getState().accessToken).toBe("token-123");
    });
});
