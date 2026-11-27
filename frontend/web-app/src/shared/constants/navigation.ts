import {
    BrainCircuit,
    BriefcaseBusiness,
    Building2,
    CalendarDays,
    ClipboardList,
    FileText,
    LayoutDashboard,
    Search,
    Settings,
    UserCog,
    Users,
} from "lucide-react";

export type NavItem = {
    title: string;
    href: string;
    icon: typeof LayoutDashboard;
    /** Si se indica, solo visible para estos roles (claim "role" del usuario). */
    roles?: string[];
};

export const navigation: NavItem[] = [
    {
        title: "Dashboard",
        href: "/",
        icon: LayoutDashboard,
    },
    {
        title: "Candidates",
        href: "/candidates",
        icon: Users,
    },
    {
        title: "Jobs",
        href: "/jobs",
        icon: BriefcaseBusiness,
    },
    {
        title: "Companies",
        href: "/companies",
        icon: Building2,
    },
    {
        title: "AI Matching",
        href: "/matching",
        icon: BrainCircuit,
    },
    {
        title: "Semantic Search",
        href: "/search",
        icon: Search,
        roles: ["Admin", "Recruiter"],
    },
    {
        title: "Applications",
        href: "/applications",
        icon: FileText,
        roles: ["Admin", "Recruiter"],
    },
    {
        title: "My Applications",
        href: "/my-applications",
        icon: ClipboardList,
        roles: ["Candidate"],
    },
    {
        title: "Interviews",
        href: "/interviews",
        icon: CalendarDays,
    },
    {
        title: "Users",
        href: "/admin/users",
        icon: UserCog,
        roles: ["Admin"],
    },
    {
        title: "Settings",
        href: "/settings",
        icon: Settings,
    },
];
