import { describe, it, expect, beforeEach } from "vitest";
import { render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";

import { ProtectedRoute } from "@/app/routes/ProtectedRoute";
import { useAuthStore } from "@/features/auth/store/authStore";

const USER = { id: "1", fullName: "Ana", email: "a@b.c", role: "Candidate" };

function renderWithRouter(ui: React.ReactElement, initialPath = "/protegida") {
    return render(
        <MemoryRouter initialEntries={[initialPath]}>
            <Routes>
                <Route path="/login" element={<div>LOGIN PAGE</div>} />
                <Route path="/" element={<div>HOME PAGE</div>} />
                <Route path="/protegida" element={ui} />
            </Routes>
        </MemoryRouter>,
    );
}

beforeEach(() => {
    useAuthStore.getState().logout();
});

describe("ProtectedRoute", () => {
    it("sin token redirige a /login", () => {
        renderWithRouter(
            <ProtectedRoute>
                <div>CONTENIDO PROTEGIDO</div>
            </ProtectedRoute>,
        );

        expect(screen.getByText("LOGIN PAGE")).toBeInTheDocument();
        expect(screen.queryByText("CONTENIDO PROTEGIDO")).not.toBeInTheDocument();
    });

    it("con token y sin roles requeridos renderiza el contenido", () => {
        useAuthStore.getState().login("token", USER);

        renderWithRouter(
            <ProtectedRoute>
                <div>CONTENIDO PROTEGIDO</div>
            </ProtectedRoute>,
        );

        expect(screen.getByText("CONTENIDO PROTEGIDO")).toBeInTheDocument();
    });

    it("con token pero rol NO permitido redirige a /", () => {
        useAuthStore.getState().login("token", USER); // role: Candidate

        renderWithRouter(
            <ProtectedRoute roles={["Admin", "Recruiter"]}>
                <div>SOLO STAFF</div>
            </ProtectedRoute>,
        );

        expect(screen.getByText("HOME PAGE")).toBeInTheDocument();
        expect(screen.queryByText("SOLO STAFF")).not.toBeInTheDocument();
    });

    it("con token y rol permitido renderiza el contenido", () => {
        useAuthStore
            .getState()
            .login("token", { ...USER, role: "Admin" });

        renderWithRouter(
            <ProtectedRoute roles={["Admin", "Recruiter"]}>
                <div>SOLO STAFF</div>
            </ProtectedRoute>,
        );

        expect(screen.getByText("SOLO STAFF")).toBeInTheDocument();
    });
});
