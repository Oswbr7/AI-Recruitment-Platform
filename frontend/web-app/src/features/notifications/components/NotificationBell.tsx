import { Bell } from "lucide-react";

import { Button } from "@/components/ui/button";
import {
    DropdownMenu,
    DropdownMenuContent,
    DropdownMenuItem,
    DropdownMenuSeparator,
    DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";

import {
    useMarkAllNotificationsRead,
    useMarkNotificationRead,
    useMyNotifications,
} from "../hooks/useNotifications";

export function NotificationBell() {
    const { data } = useMyNotifications();
    const markRead = useMarkNotificationRead();
    const markAll = useMarkAllNotificationsRead();

    const unread = data?.unreadCount ?? 0;
    const items = data?.items ?? [];

    return (
        <DropdownMenu>
            <DropdownMenuTrigger>
                <Button variant="ghost" size="icon" className="relative">
                    <Bell className="h-5 w-5" />

                    {unread > 0 && (
                        <span className="absolute -right-1 -top-1 flex h-5 min-w-5 items-center justify-center rounded-full bg-red-600 px-1 text-xs font-semibold text-white">
                            {unread > 9 ? "9+" : unread}
                        </span>
                    )}
                </Button>
            </DropdownMenuTrigger>

            <DropdownMenuContent align="end" className="w-80">
                <div className="flex items-center justify-between px-2 py-1.5">
                    <span className="text-sm font-semibold">Notifications</span>

                    {unread > 0 && (
                        <Button
                            variant="ghost"
                            size="sm"
                            className="h-auto px-2 py-1 text-xs"
                            disabled={markAll.isPending}
                            onClick={() => markAll.mutate()}
                        >
                            Mark all read
                        </Button>
                    )}
                </div>

                <DropdownMenuSeparator />

                {items.length === 0 ? (
                    <DropdownMenuItem disabled>No notifications yet</DropdownMenuItem>
                ) : (
                    items.map((notification) => (
                        <DropdownMenuItem
                            key={notification.id}
                            className="flex cursor-pointer flex-col items-start gap-0.5 whitespace-normal"
                            onClick={() => {
                                if (!notification.isRead) markRead.mutate(notification.id);
                            }}
                        >
                            <span
                                className={`text-sm ${notification.isRead ? "text-muted-foreground" : "font-medium"}`}
                            >
                                {notification.message}
                            </span>

                            <span className="text-xs text-muted-foreground">
                                {notification.createdAt.toLocaleString()}
                            </span>
                        </DropdownMenuItem>
                    ))
                )}
            </DropdownMenuContent>
        </DropdownMenu>
    );
}
