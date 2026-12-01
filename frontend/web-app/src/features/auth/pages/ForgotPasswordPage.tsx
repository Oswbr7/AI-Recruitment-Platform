import { useState } from "react";
import { Link } from "react-router-dom";

import { toast } from "sonner";

import { Button } from "@/components/ui/button";
import { AuthCard } from "../components/AuthCard";
import { AuthHeader } from "../components/AuthHeader";
import { AuthLayout } from "../layouts/AuthLayout";

import { AuthApi } from "../api/AuthApi";

/**
 * Solicitud de restablecimiento de contraseña (C3 auth). La respuesta es
 * uniforme (anti-enumeración); en dev el backend expone devResetToken y la
 * página lo muestra con un link directo al reset (la entrega por email es
 * trabajo futuro).
 */
export function ForgotPasswordPage() {
    const [email, setEmail] = useState("");
    const [loading, setLoading] = useState(false);
    const [sent, setSent] = useState(false);
    const [devToken, setDevToken] = useState<string | null>(null);

    async function handleSubmit(e: React.FormEvent) {
        e.preventDefault();
        if (!email.trim()) return;

        setLoading(true);
        try {
            const result = await AuthApi.forgotPassword(email.trim());
            setSent(true);
            setDevToken(result.devResetToken ?? null);
        } catch {
            toast.error("Could not process the request.");
        } finally {
            setLoading(false);
        }
    }

    return (
        <AuthLayout>
            <AuthCard>
                <AuthHeader />

                {sent ? (
                    <div className="space-y-4 text-center">
                        <p className="text-sm text-muted-foreground">
                            If the email is registered, you'll receive instructions to reset your
                            password.
                        </p>

                        {devToken && (
                            <div className="rounded-md border border-amber-300 bg-amber-50 p-3 text-left dark:border-amber-800 dark:bg-amber-950">
                                <p className="mb-2 text-xs font-semibold text-amber-800 dark:text-amber-200">
                                    DEV MODE — token expuesto (sin servicio de email)
                                </p>
                                <Link
                                    to={`/reset-password?token=${encodeURIComponent(devToken)}`}
                                    className="text-sm font-medium text-primary hover:underline"
                                >
                                    Reset your password →
                                </Link>
                            </div>
                        )}

                        <Link
                            to="/login"
                            className="block text-sm font-medium text-primary hover:underline"
                        >
                            Back to sign in
                        </Link>
                    </div>
                ) : (
                    <form onSubmit={handleSubmit} className="space-y-6">
                        <div>
                            <label htmlFor="email" className="mb-1.5 block text-sm font-medium">
                                Email
                            </label>
                            <input
                                id="email"
                                type="email"
                                required
                                className="w-full rounded-md border bg-background px-3 py-2 text-sm"
                                placeholder="john@example.com"
                                value={email}
                                onChange={(e) => setEmail(e.target.value)}
                            />
                        </div>

                        <Button type="submit" className="w-full" disabled={loading}>
                            {loading ? "Sending…" : "Send reset instructions"}
                        </Button>

                        <p className="text-center text-sm text-muted-foreground">
                            Remember your password?{" "}
                            <Link to="/login" className="font-medium text-primary hover:underline">
                                Sign in
                            </Link>
                        </p>
                    </form>
                )}
            </AuthCard>
        </AuthLayout>
    );
}
