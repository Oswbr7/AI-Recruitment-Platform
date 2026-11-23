export interface AppNotification {
    id: string;

    applicationId?: string;

    type: string;

    message: string;

    isRead: boolean;

    createdAt: Date;
}

export interface MyNotifications {
    items: AppNotification[];

    totalCount: number;

    unreadCount: number;
}
