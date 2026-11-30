import { interviewsApi } from "@/shared/api/interviewApiClient";
import type { ApiResponse, PagedResult } from "@/shared/api/types";

import { toInterview } from "../api/mappers/interviewMapper";
import type { InterviewResponse } from "../api/dto/InterviewResponse";
import type { Interview } from "../models/Interview";
import type { ScheduleInterviewRequest } from "../types/ScheduleInterviewRequest";
import type { ScheduleInterviewResponse } from "../types/ScheduleInterviewResponse";
import type { UpdateInterviewRequest } from "../types/UpdateInterviewRequest";
import type { GetInterviewsParams } from "../types/GetInterviewsParams";
import type { RescheduleInterviewRequest } from "../types/RescheduleInterviewRequest";

export const interviewApi = {
    async schedule(request: ScheduleInterviewRequest): Promise<ScheduleInterviewResponse> {
        const response = await interviewsApi.post<ApiResponse<ScheduleInterviewResponse>>(
            "/interviews",
            request,
        );

        return response.data.data;
    },

    async getPaged(params: GetInterviewsParams): Promise<PagedResult<Interview>> {
        const response = await interviewsApi.get<ApiResponse<PagedResult<InterviewResponse>>>(
            "/interviews",
            { params },
        );

        return {
            ...response.data.data,

            items: response.data.data.items.map(toInterview),
        };
    },

    async getById(id: string): Promise<Interview> {
        const response = await interviewsApi.get<ApiResponse<InterviewResponse>>(
            `/interviews/${id}`,
        );

        return toInterview(response.data.data);
    },

    async update(id: string, request: UpdateInterviewRequest): Promise<Interview> {
        const response = await interviewsApi.put<ApiResponse<InterviewResponse>>(
            `/interviews/${id}`,
            request,
        );

        return toInterview(response.data.data);
    },

    async remove(id: string): Promise<void> {
        await interviewsApi.delete(`/interviews/${id}`);
    },

    async cancel(id: string): Promise<Interview> {
        const response = await interviewsApi.post<ApiResponse<InterviewResponse>>(
            `/interviews/${id}/cancel`,
        );

        return toInterview(response.data.data);
    },

    async complete(id: string): Promise<Interview> {
        const response = await interviewsApi.post<ApiResponse<InterviewResponse>>(
            `/interviews/${id}/complete`,
        );

        return toInterview(response.data.data);
    },

    async reschedule(id: string, request: RescheduleInterviewRequest): Promise<Interview> {
        const response = await interviewsApi.post<ApiResponse<InterviewResponse>>(
            `/interviews/${id}/reschedule`,
            request,
        );

        return toInterview(response.data.data);
    },

    // Generador de preguntas con IA (E5+, docs/ai-roadmap.md).
    async getQuestions(id: string): Promise<InterviewQuestions | null> {
        try {
            const response = await interviewsApi.get<ApiResponse<InterviewQuestions>>(
                `/interviews/${id}/questions`,
            );

            return response.data.data;
        } catch (error: any) {
            if (error?.response?.status === 404) return null;
            throw error;
        }
    },

    async generateQuestions(
        id: string,
        enrichment: {
            candidateHeadline?: string;
            candidateSkills?: string[];
            jobTitle?: string;
            jobSkills?: string[];
        },
    ): Promise<InterviewQuestions> {
        const response = await interviewsApi.post<ApiResponse<InterviewQuestions>>(
            `/interviews/${id}/questions`,
            enrichment,
        );

        return response.data.data;
    },

    // Resumen de feedback del candidato con IA (E5+, docs/ai-roadmap.md).
    async getFeedbackSummary(candidateId: string): Promise<FeedbackSummary | null> {
        try {
            const response = await interviewsApi.get<ApiResponse<FeedbackSummary>>(
                `/candidates/${candidateId}/feedback-summary`,
            );

            return response.data.data;
        } catch (error: any) {
            if (error?.response?.status === 404) return null;
            throw error;
        }
    },

    async generateFeedbackSummary(candidateId: string): Promise<FeedbackSummary> {
        const response = await interviewsApi.post<ApiResponse<FeedbackSummary>>(
            `/candidates/${candidateId}/feedback-summary`,
        );

        return response.data.data;
    },
};

export interface FeedbackSummary {
    candidateId: string;

    summary: string;

    strengths: string[];

    concerns: string[];

    overallRecommendation: string;

    feedbackCount: number;

    model: string;

    createdAt: string;
}

export interface InterviewQuestion {
    question: string;

    category: string;

    difficulty: string;
}

export interface InterviewQuestions {
    interviewId: string;

    questions: InterviewQuestion[];

    model: string;

    createdAt: string;
}
