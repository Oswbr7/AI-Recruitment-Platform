import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { queryKeys } from "@/shared/query/queryKeys";

import { notificationsApi } from "../services/NotificationsApi";

/** Bandeja propia; refetch cada 30s para simular push sin infraestructura. */
export function useMyNotifications() {
    return useQuery({
        queryKey: queryKeys.notifications.mine,
        queryFn: () => notificationsApi.getMine(),
        refetchInterval: 30_000,
    });
}

export function useMarkNotificationRead() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: (id: string) => notificationsApi.markRead(id),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.notifications.all }),
    });
}

export function useMarkAllNotificationsRead() {
    const queryClient = useQueryClient();

    return useMutation({
        mutationFn: () => notificationsApi.markAllRead(),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: queryKeys.notifications.all }),
    });
}
