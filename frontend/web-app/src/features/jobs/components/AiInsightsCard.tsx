import { toast } from "sonner";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";

import type { JobInsight } from "../services/JobApi";
import { useGenerateJobInsights, useJobInsights } from "../hooks/useJobInsights";

/**
 * AI Insights de una vacante (Etapa 1 del plan de IA, docs/ai-roadmap.md):
 * resumen, skills requeridas, seniority estimada y focos de entrevista,
 * generados por el LLM local (Ollama). Persistidos en backend — la primera
 * carga puede tardar ~30-60s mientras el modelo local piensa.
 */
export function AiInsightsCard({ jobId }: { jobId: string }) {
    const { data, isLoading } = useJobInsights(jobId);
    const generate = useGenerateJobInsights(jobId);

    function handleGenerate() {
        generate.mutate(undefined, {
            onSuccess: () => toast.success("AI insights generated."),
            onError: (error: any) =>
                toast.error(
                    error?.response?.status === 409
                        ? "AI is not enabled. Run Ollama and set Ai:Enabled=true (see docs/ai-roadmap.md)."
                        : (error?.response?.data?.message ?? "Could not generate AI insights."),
                ),
        });
    }

    return (
        <Card>
            <CardHeader>
                <div className="flex items-center justify-between">
                    <CardTitle>AI Insights</CardTitle>

                    {data && (
                        <Button
                            variant="outline"
                            size="sm"
                            disabled={generate.isPending}
                            onClick={handleGenerate}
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
                    <div className="flex flex-col items-center gap-3 py-8">
                        <LoadingSpinner />
                        <p className="text-sm text-muted-foreground">
                            The local model is thinking… this can take up to a minute.
                        </p>
                    </div>
                ) : !data ? (
                    <div className="flex flex-col items-center gap-3 py-8">
                        <p className="text-sm text-muted-foreground">
                            Generate an AI analysis of this job: summary, required skills, seniority
                            estimate and interview focus.
                        </p>

                        <Button onClick={handleGenerate} disabled={generate.isPending}>
                            Generate AI insights
                        </Button>
                    </div>
                ) : (
                    <InsightContent insight={data} />
                )}
            </CardContent>
        </Card>
    );
}

function InsightContent({ insight }: { insight: JobInsight }) {
    return (
        <div className="space-y-5">
            <div>
                <p className="text-sm font-medium text-muted-foreground">Summary</p>
                <p className="mt-1 text-sm">{insight.summary}</p>
            </div>

            <div>
                <p className="mb-2 text-sm font-medium text-muted-foreground">Required skills</p>

                <div className="flex flex-wrap gap-2">
                    {insight.requiredSkills.map((skill) => (
                        <span
                            key={skill}
                            className="rounded-full bg-primary/10 px-3 py-1 text-xs font-medium"
                        >
                            {skill}
                        </span>
                    ))}
                </div>
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
                <div>
                    <p className="text-sm font-medium text-muted-foreground">Seniority estimate</p>

                    <p className="mt-1 text-sm font-semibold">{insight.seniorityEstimate}</p>
                </div>

                <div>
                    <p className="text-sm font-medium text-muted-foreground">Model</p>

                    <p className="mt-1 text-sm text-muted-foreground">{insight.model}</p>
                </div>
            </div>

            <div>
                <p className="mb-2 text-sm font-medium text-muted-foreground">Interview focus</p>

                <ul className="list-disc space-y-1 pl-5 text-sm">
                    {insight.interviewFocus.map((topic) => (
                        <li key={topic}>{topic}</li>
                    ))}
                </ul>
            </div>
        </div>
    );
}
