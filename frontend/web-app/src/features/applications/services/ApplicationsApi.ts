import { candidatesApi } from "@/shared/api/candidatesApiClient";
import type { ApiResponse, PagedResult } from "@/shared/api/types";

import type { ApplicationResponseDto } from "../api/dto/ApplicationResponseDto";
import { toApplication } from "../api/mappers/applicationMapper";
import type { OfferResponseDto } from "../api/mappers/offerMapper";
import { toOffer } from "../api/mappers/offerMapper";
import type { Application } from "../types/Application";
import type { Offer, OfferRequest } from "../types/Offer";

export interface GetApplicationsParams {
    page?: number;

    pageSize?: number;

    candidateId?: string;

    jobId?: string;

    status?: string;

    sortBy?: string;

    sortDirection?: string;
}

export type ApplicationTransition =
    "start-review" | "to-interviewing" | "offer" | "reject" | "withdraw";

export const applicationsApi = {
    async getPaged(params: GetApplicationsParams): Promise<PagedResult<Application>> {
        const response = await candidatesApi.get<ApiResponse<PagedResult<ApplicationResponseDto>>>(
            "/applications",
            { params },
        );

        return {
            ...response.data.data,
            items: response.data.data.items.map(toApplication),
        };
    },

    // Solo las MIS aplicaciones (resolucion sub -> candidato en el backend).
    // Devuelve PagedResult para mantener la forma del hook.
    async getMine(params: { page?: number; pageSize?: number }): Promise<PagedResult<Application>> {
        const response = await candidatesApi.get<ApiResponse<PagedResult<ApplicationResponseDto>>>(
            "/applications/mine",
            { params },
        );

        return {
            ...response.data.data,
            items: response.data.data.items.map(toApplication),
        };
    },

    async submit(request: {
        candidateId: string;
        jobId: string;
        source?: string;
        coverNote?: string;
    }): Promise<void> {
        await candidatesApi.post("/applications", request);
    },

    async transition(id: string, transition: ApplicationTransition): Promise<void> {
        await candidatesApi.post(`/applications/${id}/${transition}`);
    },

    async offer(id: string, request: OfferRequest): Promise<void> {
        await candidatesApi.post(`/applications/${id}/offer`, request);
    },

    /** La oferta más reciente de una aplicación (404 si no existe). */
    async getOffer(id: string): Promise<Offer | null> {
        try {
            const response = await candidatesApi.get<ApiResponse<OfferResponseDto>>(
                `/applications/${id}/offer`,
            );
            return toOffer(response.data.data);
        } catch (error: any) {
            if (error?.response?.status === 404) return null;
            throw error;
        }
    },

    /** El candidato responde la oferta activa de su aplicación. */
    async respondToOffer(id: string, accept: boolean): Promise<void> {
        await candidatesApi.post(`/applications/${id}/offer/${accept ? "accept" : "decline"}`);
    },
};
