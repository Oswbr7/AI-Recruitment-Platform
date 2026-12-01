import { useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";

import { toast } from "sonner";

import { Button } from "@/components/ui/button";
import { AuthCard } from "../components/AuthCard";
import { AuthHeader } from "../components/AuthHeader";
import { AuthLayout } from "../layouts/AuthLayout";

import { AuthApi } from "../api/AuthApi";

/**
 * Restablecimiento de contraseña con el token del email (C3 auth). El token
 * es de un solo uso y vive 1h; token inválido/expirado/usado → 400.
 */
export function ResetPasswordPage() {
    const [searchParams] = useSearchParams();
    const navigate = useNavigate();

    const token = searchParams.get("token") ?? "";

    const [password, setPassword] = useState("");
    const [confirm, setConfirm] = useState("");
    const [loading, setLoading] = useState(false);

    async function handleSubmit(e: React.FormEvent) {
        e.preventDefault();

        if (password.length < 8) {
            toast.error("Password must contain at least 8 characters.");
            return;
        }

        if (password !== confirm) {
            toast.error("Passwords do not match.");
            return;
        }

        setLoading(true);
        try {
            await AuthApi.resetPassword(token, password);
            toast.success("Password reset. Sign in with your new password.");
            navigate("/login");
        } catch (error: any) {
            toast.error(
                error?.response?.status === 400
                    ? "The reset token is invalid, expired or already used."
                    : "Could not reset the password.",
            );
        } finally {
            setLoading(false);
        }
    }

    if (!token) {
        return (
            <AuthLayout>
                <AuthCard>
                    <AuthHeader />
                    <div className="space-y-4 text-center">
                        <p className="text-sm text-muted-foreground">
                            This reset link is missing its token.
                        </p>
                        <Link
                            to="/forgot-password"
                            className="text-sm font-medium text-primary hover:underline"
                        >
                            Request a new one →
                        </Link>
                    </div>
                </AuthCard>
            </AuthLayout>
        );
    }

    return (
        <AuthLayout>
            <AuthCard>
                <AuthHeader />

                <form onSubmit={handleSubmit} className="space-y-6">
                    <div>
                        <label htmlFor="password" className="mb-1.5 block text-sm font-medium">
                            New password
                        </label>
                        <input
                            id="password"
                            type="password"
                            required
                            minLength={8}
                            className="w-full rounded-md border bg-background px-3 py-2 text-sm"
                            placeholder="••••••••"
                            value={password}
                            onChange={(e) => setPassword(e.target.value)}
                        />
                    </div>

                    <div>
                        <label htmlFor="confirm" className="mb-1.5 block text-sm font-medium">
                            Confirm new password
                        </label>
                        <input
                            id="confirm"
                            type="password"
                            required
                            minLength={8}
                            className="w-full rounded-md border bg-background px-3 py-2 text-sm"
                            placeholder="••••••••"
                            value={confirm}
                            onChange={(e) => setConfirm(e.target.value)}
                        />
                    </div>

                    <Button type="submit" className="w-full" disabled={loading}>
                        {loading ? "Resetting…" : "Reset password"}
                    </Button>
                </form>
            </AuthCard>
        </AuthLayout>
    );
}
