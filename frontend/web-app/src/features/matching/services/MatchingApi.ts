import { candidatesApi } from "@/shared/api/candidatesApiClient";
import type { ApiResponse } from "@/shared/api/types";

import type { Job } from "@/features/jobs/models/Job";

export interface RerankedCandidate {
    candidateId: string;

    fullName: string;

    headline?: string;

    aiRank: number;

    aiScore?: number;

    reason?: string;
}

export interface RerankResult {
    items: RerankedCandidate[];

    model: string;
}

/**
 * Re-ranking de matching con IA (Etapa 4, docs/ai-roadmap.md): envía la
 * vacante (que el cliente ya tiene) y los ids del top-N determinístico; el
 * backend carga los perfiles reales y devuelve el orden de la IA con
 * razones. Puede tardar ~30-90s con el modelo local.
 */
export const matchingApi = {
    async rerank(job: Job, candidateIds: string[]): Promise<RerankResult> {
        const response = await candidatesApi.post<ApiResponse<RerankResult>>("/matching/rerank", {
            job: {
                title: job.title,
                description: job.description,
                experienceLevel: job.experienceLevel,
                location: job.location,
                remoteType: job.remoteType,
                skills: job.skills,
            },
            candidateIds,
        });

        return response.data.data;
    },
};
