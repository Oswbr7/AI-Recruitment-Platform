import { toast } from "sonner";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";
import { queryKeys } from "@/shared/query/queryKeys";

import { interviewApi, type FeedbackSummary } from "../../interviews/services/InterviewApi";

const RECOMMENDATION_STYLES: Record<string, string> = {
    StrongHire: "bg-emerald-100 text-emerald-800 dark:bg-emerald-900 dark:text-emerald-200",
    Hire: "bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300",
    Neutral: "bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200",
    NoHire: "bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300",
    StrongNoHire: "bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200",
};

/**
 * Resumen de feedback del candidato con IA (E5+, docs/ai-roadmap.md):
 * agrega TODOS los feedbacks de sus entrevistas en un resumen ejecutivo
 * con fortalezas, preocupaciones y recomendación global — la vista del
 * hiring manager. Cache regenerable en backend.
 */
export function FeedbackSummaryCard({ candidateId }: { candidateId: string }) {
    const queryClient = useQueryClient();
    const summaryKey = [...queryKeys.candidates.detail(candidateId), "feedback-summary"] as const;

    const { data, isLoading } = useQuery({
        queryKey: summaryKey,
        queryFn: () => interviewApi.getFeedbackSummary(candidateId),
    });

    const generate = useMutation({
        mutationFn: () => interviewApi.generateFeedbackSummary(candidateId),
        onSuccess: () => {
            toast.success("Feedback summary generated.");
            queryClient.invalidateQueries({ queryKey: summaryKey });
        },
        onError: (error: any) =>
            toast.error(
                error?.response?.status === 409
                    ? "No interview feedback yet (or AI not enabled)."
                    : "Could not generate the summary.",
            ),
    });

    return (
        <Card>
            <CardHeader>
                <div className="flex items-center justify-between">
                    <CardTitle>Feedback Summary (AI)</CardTitle>

                    {data && (
                        <Button
                            variant="outline"
                            size="sm"
                            disabled={generate.isPending}
                            onClick={() => generate.mutate()}
                        >
                            {generate.isPending ? "Thinking…" : "Regenerate"}
                        </Button>
                    )}
                </div>
            </CardHeader>

            <CardContent>
                {isLoading ? (
                    <LoadingSpinner />
                ) : generate.isPending ? (
                    <div className="flex items-center gap-3 py-6">
                        <LoadingSpinner />
                        <p className="text-sm text-muted-foreground">
                            The local model is reading all the feedback… (~30-60s)
                        </p>
                    </div>
                ) : !data ? (
                    <div className="flex flex-col items-center gap-3 py-6">
                        <p className="text-sm text-muted-foreground">
                            Aggregate all interview feedback into an executive summary with a hiring
                            recommendation.
                        </p>

                        <Button onClick={() => generate.mutate()} disabled={generate.isPending}>
                            Generate summary
                        </Button>
                    </div>
                ) : (
                    <SummaryContent summary={data} />
                )}
            </CardContent>
        </Card>
    );
}

function SummaryContent({ summary }: { summary: FeedbackSummary }) {
    return (
        <div className="space-y-5">
            <div className="flex items-start justify-between gap-4">
                <p className="text-sm">{summary.summary}</p>

                <span
                    className={`shrink-0 rounded-full px-3 py-1 text-xs font-semibold ${RECOMMENDATION_STYLES[summary.overallRecommendation] ?? RECOMMENDATION_STYLES.Neutral}`}
                >
                    {summary.overallRecommendation}
                </span>
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
                <div>
                    <p className="mb-2 text-sm font-semibold text-emerald-700 dark:text-emerald-400">
                        Strengths
                    </p>

                    {summary.strengths.length === 0 ? (
                        <p className="text-sm text-muted-foreground">—</p>
                    ) : (
                        <ul className="list-disc space-y-1 pl-5 text-sm">
                            {summary.strengths.map((item) => (
                                <li key={item}>{item}</li>
                            ))}
                        </ul>
                    )}
                </div>

                <div>
                    <p className="mb-2 text-sm font-semibold text-amber-700 dark:text-amber-400">
                        Concerns
                    </p>

                    {summary.concerns.length === 0 ? (
                        <p className="text-sm text-muted-foreground">None detected.</p>
                    ) : (
                        <ul className="list-disc space-y-1 pl-5 text-sm">
                            {summary.concerns.map((item) => (
                                <li key={item}>{item}</li>
                            ))}
                        </ul>
                    )}
                </div>
            </div>

            <p className="text-xs text-muted-foreground">
                Based on {summary.feedbackCount} feedback{summary.feedbackCount === 1 ? "" : "s"} ·
                Generated with {summary.model}
            </p>
        </div>
    );
}
