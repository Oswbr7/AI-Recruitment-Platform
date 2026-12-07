import { BrowserRouter, Routes, Route } from "react-router-dom";

import { lazy, Suspense } from "react";

import { LoginPage } from "@/features/auth/pages/LoginPage";
import { RegisterPage } from "@/features/auth/pages/RegisterPage";
import { ForgotPasswordPage } from "@/features/auth/pages/ForgotPasswordPage";
import { ResetPasswordPage } from "@/features/auth/pages/ResetPasswordPage";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";

import { ProtectedRoute } from "./ProtectedRoute";
import { DashboardLayout } from "@/shared/layouts/DashboardLayout";

// Code-splitting por ruta (2026-12-07): el bundle único de ~1.4 MB se parte
// en un chunk por feature. Recharts (dashboard/matching) y TanStack Table
// (todas las tablas) salen del chunk inicial sin configuración extra — el
// bundler los deduplica en chunks compartidos. Las páginas de auth quedan
// eager: son la entrada y deben pintarse al instante.
const DashboardPage = lazy(() =>
    import("@/features/dashboard/pages/DashboardPage").then((m) => ({
        default: m.DashboardPage,
    })),
);
const CandidatesPage = lazy(() =>
    import("@/features/candidates/pages/CandidatesPage").then((m) => ({
        default: m.CandidatesPage,
    })),
);
const CandidatePipelinePage = lazy(() =>
    import("@/features/candidates/pages/CandidatePipelinePage").then((m) => ({
        default: m.CandidatePipelinePage,
    })),
);
const CandidateDetailPage = lazy(() =>
    import("@/features/candidates/pages/CandidateDetailPage").then((m) => ({
        default: m.CandidateDetailPage,
    })),
);
const JobsPage = lazy(() =>
    import("@/features/jobs/pages/JobsPage").then((m) => ({ default: m.JobsPage })),
);
const JobDetailPage = lazy(() =>
    import("@/features/jobs/pages/JobDetailPage").then((m) => ({ default: m.JobDetailPage })),
);
const CompaniesPage = lazy(() =>
    import("@/features/companies/pages/CompaniesPage").then((m) => ({
        default: m.CompaniesPage,
    })),
);
const CompanyDetailPage = lazy(() =>
    import("@/features/companies/pages/CompanyDetailPage").then((m) => ({
        default: m.CompanyDetailPage,
    })),
);
const InterviewsPage = lazy(() =>
    import("@/features/interviews/pages/InterviewsPage").then((m) => ({
        default: m.InterviewsPage,
    })),
);
const InterviewCalendarPage = lazy(() =>
    import("@/features/interviews/pages/InterviewCalendarPage").then((m) => ({
        default: m.InterviewCalendarPage,
    })),
);
const InterviewDetailPage = lazy(() =>
    import("@/features/interviews/pages/InterviewDetailPage").then((m) => ({
        default: m.InterviewDetailPage,
    })),
);
const MatchingPage = lazy(() =>
    import("@/features/matching/pages/MatchingPage").then((m) => ({ default: m.MatchingPage })),
);
const UsersAdminPage = lazy(() =>
    import("@/features/users/pages/UsersAdminPage").then((m) => ({ default: m.UsersAdminPage })),
);
const ApplicationsPage = lazy(() =>
    import("@/features/applications/pages/ApplicationsPage").then((m) => ({
        default: m.ApplicationsPage,
    })),
);
const MyApplicationsPage = lazy(() =>
    import("@/features/applications/pages/MyApplicationsPage").then((m) => ({
        default: m.MyApplicationsPage,
    })),
);
const SemanticSearchPage = lazy(() =>
    import("@/features/search/pages/SemanticSearchPage").then((m) => ({
        default: m.SemanticSearchPage,
    })),
);
const SettingsPage = lazy(() =>
    import("@/features/settings/pages/SettingsPage").then((m) => ({ default: m.SettingsPage })),
);

// Showcase interno de componentes: SOLO disponible en desarrollo.
// La ruta se elimina por completo en builds de prod (import.meta.env.DEV === false).
const UiShowcasePage = lazy(() =>
    import("@/features/ui/pages/UiShowcasePage").then((m) => ({
        default: m.UiShowcasePage,
    })),
);

export function AppRouter() {
    return (
        <BrowserRouter>
            <Routes>
                <Route path="/login" element={<LoginPage />} />

                <Route path="/register" element={<RegisterPage />} />

                <Route path="/forgot-password" element={<ForgotPasswordPage />} />

                <Route path="/reset-password" element={<ResetPasswordPage />} />

                <Route
                    element={
                        <ProtectedRoute>
                            <DashboardLayout />
                        </ProtectedRoute>
                    }
                >
                    {/* Un único Suspense para todas las rutas lazy de la app */}
                    <Route
                        element={
                            <Suspense fallback={<LoadingSpinner />}>
                                <Routes>
                                    <Route index element={<DashboardPage />} />

                                    <Route path="candidates" element={<CandidatesPage />} />

                                    <Route
                                        path="candidates/pipeline"
                                        element={<CandidatePipelinePage />}
                                    />

                                    <Route
                                        path="candidates/:id"
                                        element={<CandidateDetailPage />}
                                    />

                                    <Route path="jobs" element={<JobsPage />} />

                                    <Route path="jobs/:id" element={<JobDetailPage />} />

                                    <Route path="companies" element={<CompaniesPage />} />

                                    <Route path="company/:id" element={<CompanyDetailPage />} />

                                    <Route path="interviews" element={<InterviewsPage />} />

                                    <Route
                                        path="interviews/calendar"
                                        element={<InterviewCalendarPage />}
                                    />

                                    <Route
                                        path="interviews/:id"
                                        element={<InterviewDetailPage />}
                                    />

                                    {/* Dev-only: showcase interno de la librería de componentes */}
                                    {import.meta.env.DEV && (
                                        <Route path="/ui" element={<UiShowcasePage />} />
                                    )}

                                    <Route
                                        path="matching"
                                        element={
                                            <ProtectedRoute roles={["Admin", "Recruiter"]}>
                                                <MatchingPage />
                                            </ProtectedRoute>
                                        }
                                    />

                                    <Route
                                        path="admin/users"
                                        element={
                                            <ProtectedRoute roles={["Admin"]}>
                                                <UsersAdminPage />
                                            </ProtectedRoute>
                                        }
                                    />

                                    <Route
                                        path="applications"
                                        element={
                                            <ProtectedRoute roles={["Admin", "Recruiter"]}>
                                                <ApplicationsPage />
                                            </ProtectedRoute>
                                        }
                                    />

                                    <Route
                                        path="my-applications"
                                        element={<MyApplicationsPage />}
                                    />

                                    <Route
                                        path="search"
                                        element={
                                            <ProtectedRoute roles={["Admin", "Recruiter"]}>
                                                <SemanticSearchPage />
                                            </ProtectedRoute>
                                        }
                                    />

                                    <Route path="settings" element={<SettingsPage />} />
                                </Routes>
                            </Suspense>
                        }
                    />
                </Route>
            </Routes>
        </BrowserRouter>
    );
}
