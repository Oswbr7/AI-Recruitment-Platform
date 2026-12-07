import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { queryKeys } from "@/shared/query/queryKeys";

import {
    applicationsApi,
    type ApplicationTransition,
    type GetApplicationsParams,
} from "../services/ApplicationsApi";
import type { OfferRequest } from "../types/Offer";

export function useApplications(params: GetApplicationsParams) {
    const merged = { page: 1, pageSize: 100, ...params };

    return useQuery({
        queryKey: queryKeys.applications.list(merged),
        queryFn: () => applicationsApi.getPaged(merged),
    });
}

export function useMyApplications() {
    return useQuery({
        queryKey: [...queryKeys.applications.all, "mine"] as const,
        queryFn: () => applicationsApi.getMine({ page: 1, pageSize: 100 }),
    });
}

export function useSubmitApplication() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: applicationsApi.submit,
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.applications.all }),
    });
}

export function useApplicationTransition() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: ({ id, transition }: { id: string; transition: ApplicationTransition }) =>
            applicationsApi.transition(id, transition),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.applications.all }),
    });
}

export function useOfferApplication() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: ({ id, request }: { id: string; request: OfferRequest }) =>
            applicationsApi.offer(id, request),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.applications.all }),
    });
}

export function useApplicationOffer(applicationId: string | null) {
    return useQuery({
        queryKey: [...queryKeys.applications.all, "offer", applicationId] as const,
        queryFn: () => applicationsApi.getOffer(applicationId!),
        enabled: applicationId !== null,
        retry: false,
    });
}

export function useRespondToOffer() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: ({ id, accept }: { id: string; accept: boolean }) =>
            applicationsApi.respondToOffer(id, accept),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.applications.all }),
    });
}
