import { toast } from "sonner";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";
import { queryKeys } from "@/shared/query/queryKeys";

import type { Candidate } from "@/features/candidates/models/Candidate";
import type { Job } from "@/features/jobs/models/Job";

import { interviewApi, type InterviewQuestion } from "../../services/InterviewApi";

const CATEGORY_ORDER = ["Technical", "Behavioral", "Culture"];

const DIFFICULTY_STYLES: Record<string, string> = {
    Easy: "bg-emerald-100 text-emerald-800 dark:bg-emerald-900 dark:text-emerald-200",
    Medium: "bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200",
    Hard: "bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200",
};

/**
 * Preguntas de entrevista generadas con IA (E5+, docs/ai-roadmap.md):
 * personalizadas por la vacante y el perfil del candidato. Cache
 * regenerable en backend; la primera generación tarda ~30-60s.
 */
export function InterviewQuestionsCard({
    interviewId,
    candidate,
    job,
}: {
    interviewId: string;

    candidate?: Candidate;

    job?: Job;
}) {
    const queryClient = useQueryClient();
    const questionsKey = [...queryKeys.interviews.detail(interviewId), "questions"] as const;

    const { data, isLoading } = useQuery({
        queryKey: questionsKey,
        queryFn: () => interviewApi.getQuestions(interviewId),
    });

    const generate = useMutation({
        mutationFn: () =>
            interviewApi.generateQuestions(interviewId, {
                candidateHeadline: candidate?.headline,
                candidateSkills: candidate?.skills,
                jobTitle: job?.title,
                jobSkills: job?.skills,
            }),
        onSuccess: () => {
            toast.success("Interview questions generated.");
            queryClient.invalidateQueries({ queryKey: questionsKey });
        },
        onError: (error: any) =>
            toast.error(
                error?.response?.status === 409
                    ? "AI is not enabled. Run Ollama and set Ai:Enabled=true."
                    : "Could not generate questions.",
            ),
    });

    return (
        <Card>
            <CardHeader>
                <div className="flex items-center justify-between">
                    <CardTitle>Interview Questions (AI)</CardTitle>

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
                            The local model is preparing the questions… (~30-60s)
                        </p>
                    </div>
                ) : !data ? (
                    <div className="flex flex-col items-center gap-3 py-6">
                        <p className="text-sm text-muted-foreground">
                            Generate personalized questions from the job and the candidate's
                            profile.
                        </p>

                        <Button onClick={() => generate.mutate()} disabled={generate.isPending}>
                            Generate questions
                        </Button>
                    </div>
                ) : (
                    <QuestionsByCategory questions={data.questions} model={data.model} />
                )}
            </CardContent>
        </Card>
    );
}

function QuestionsByCategory({
    questions,
    model,
}: {
    questions: InterviewQuestion[];

    model: string;
}) {
    const grouped = CATEGORY_ORDER.map((category) => ({
        category,
        items: questions.filter((q) => q.category.toLowerCase() === category.toLowerCase()),
    })).filter((group) => group.items.length > 0);

    return (
        <div className="space-y-5">
            {grouped.map((group) => (
                <div key={group.category}>
                    <p className="mb-2 text-sm font-semibold">{group.category}</p>

                    <ul className="space-y-2">
                        {group.items.map((item, index) => (
                            <li
                                key={index}
                                className="flex items-start justify-between gap-3 rounded-md border p-3"
                            >
                                <span className="text-sm">{item.question}</span>

                                <span
                                    className={`shrink-0 rounded-full px-2.5 py-0.5 text-xs font-semibold ${DIFFICULTY_STYLES[item.difficulty] ?? DIFFICULTY_STYLES.Medium}`}
                                >
                                    {item.difficulty}
                                </span>
                            </li>
                        ))}
                    </ul>
                </div>
            ))}

            <p className="text-xs text-muted-foreground">
                Generated with {model} · {questions.length} question
                {questions.length === 1 ? "" : "s"}
            </p>
        </div>
    );
}
