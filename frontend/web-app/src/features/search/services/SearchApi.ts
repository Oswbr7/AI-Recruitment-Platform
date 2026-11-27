import { aiApi } from "@/shared/api/aiApiClient";
import type { ApiResponse } from "@/shared/api/types";

export interface SearchHit {
    sourceId: string;

    sourceType: string;

    text: string;

    similarity: number;
}

export interface IndexResult {
    indexed: number;

    total: number;
}

/**
 * Búsqueda semántica (E5, docs/ai-roadmap.md): el ai-service embebe textos
 * con nomic-embed-text y busca por similitud coseno en pgvector.
 */
export const searchApi = {
    async indexDocuments(
        sourceType: string,
        documents: { sourceId: string; text: string }[],
    ): Promise<IndexResult> {
        const response = await aiApi.post<ApiResponse<IndexResult>>("/search/index", {
            sourceType,
            documents,
        });

        return response.data.data;
    },

    async search(query: string, sourceType = "candidate", limit = 5): Promise<SearchHit[]> {
        const response = await aiApi.get<ApiResponse<SearchHit[]>>("/search", {
            params: { q: query, sourceType, limit },
        });

        return response.data.data;
    },
};
