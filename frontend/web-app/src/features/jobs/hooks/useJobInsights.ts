import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { queryKeys } from "@/shared/query/queryKeys";

import { jobApi } from "../services/JobApi";

export function useJobInsights(jobId: string | undefined) {
    return useQuery({
        queryKey: [...queryKeys.jobs.detail(jobId ?? ""), "ai-insights"] as const,
        queryFn: () => jobApi.getInsights(jobId!),
        enabled: Boolean(jobId),
    });
}

export function useGenerateJobInsights(jobId: string | undefined) {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: () => jobApi.generateInsights(jobId!),
        onSuccess: () =>
            queryClient.invalidateQueries({
                queryKey: [...queryKeys.jobs.detail(jobId ?? ""), "ai-insights"],
            }),
    });
}

export function useExtractJobSkills(jobId: string | undefined) {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: () => jobApi.extractSkills(jobId!),
        onSuccess: () =>
            queryClient.invalidateQueries({ queryKey: queryKeys.jobs.detail(jobId ?? "") }),
    });
}
