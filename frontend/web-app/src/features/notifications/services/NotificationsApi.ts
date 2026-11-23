import { candidatesApi } from "@/shared/api/candidatesApiClient";
import type { ApiResponse } from "@/shared/api/types";

import type { AppNotification, MyNotifications } from "../types/Notification";

interface NotificationResponseDto {
    id: string;

    applicationId?: string;

    type: string;

    message: string;

    isRead: boolean;

    createdAt: string;
}

interface MyNotificationsDto {
    items: NotificationResponseDto[];

    totalCount: number;

    unreadCount: number;
}

function toNotification(dto: NotificationResponseDto): AppNotification {
    return {
        id: dto.id,
        applicationId: dto.applicationId ?? undefined,
        type: dto.type,
        message: dto.message,
        isRead: dto.isRead,
        createdAt: new Date(dto.createdAt),
    };
}

export const notificationsApi = {
    async getMine(): Promise<MyNotifications> {
        const response = await candidatesApi.get<ApiResponse<MyNotificationsDto>>(
            "/notifications/mine",
            { params: { page: 1, pageSize: 20 } },
        );

        const data = response.data.data;

        return {
            items: data.items.map(toNotification),
            totalCount: data.totalCount,
            unreadCount: data.unreadCount,
        };
    },

    async markRead(id: string): Promise<void> {
        await candidatesApi.post(`/notifications/${id}/read`);
    },

    async markAllRead(): Promise<void> {
        await candidatesApi.post("/notifications/read-all");
    },
};
