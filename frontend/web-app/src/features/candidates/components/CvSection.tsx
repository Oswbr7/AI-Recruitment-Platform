import { useRef } from "react";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { FileText, Download, Sparkles } from "lucide-react";

import { Button } from "@/components/ui/button";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";
import { queryKeys } from "@/shared/query/queryKeys";

import type { Candidate } from "../models/Candidate";
import { cvDownloadUrl, parseCv, uploadCv } from "../services/CandidateApi";

/**
 * Sección CV del candidato (Etapa 3, docs/ai-roadmap.md): subir PDF/DOCX,
 * parsear con IA (estructura el perfil) y descargar el original.
 */
export function CvSection({ candidate }: { candidate: Candidate }) {
    const inputRef = useRef<HTMLInputElement>(null);
    const queryClient = useQueryClient();

    const invalidate = () =>
        queryClient.invalidateQueries({ queryKey: queryKeys.candidates.detail(candidate.id) });

    const upload = useMutation({
        mutationFn: (file: File) => uploadCv(candidate.id, file),
        onSuccess: () => {
            toast.success("CV uploaded.");
            invalidate();
        },
        onError: (error: any) =>
            toast.error(
                error?.response?.status === 409
                    ? "Only PDF or DOCX files up to 10 MB."
                    : "Could not upload the CV.",
            ),
    });

    const parse = useMutation({
        mutationFn: () => parseCv(candidate.id),
        onSuccess: () => {
            toast.success("CV parsed — profile updated with AI.");
            invalidate();
        },
        onError: (error: any) =>
            toast.error(
                error?.response?.status === 409
                    ? "AI is not enabled (or no readable CV text). Check Ollama."
                    : "Could not parse the CV.",
            ),
    });

    return (
        <div>
            <div className="mb-2 flex items-center justify-between">
                <p className="text-sm font-medium text-muted-foreground">CV</p>

                <div className="flex gap-2">
                    {candidate.cvFileName && (
                        <>
                            <Button
                                variant="outline"
                                size="sm"
                                onClick={() => window.open(cvDownloadUrl(candidate.id), "_blank")}
                            >
                                <Download className="mr-1.5 h-4 w-4" />
                                Download
                            </Button>

                            <Button
                                variant="outline"
                                size="sm"
                                disabled={parse.isPending}
                                onClick={() => parse.mutate()}
                            >
                                <Sparkles className="mr-1.5 h-4 w-4" />
                                {parse.isPending ? "Parsing…" : "Parse with AI"}
                            </Button>
                        </>
                    )}

                    <Button
                        variant="outline"
                        size="sm"
                        disabled={upload.isPending}
                        onClick={() => inputRef.current?.click()}
                    >
                        <FileText className="mr-1.5 h-4 w-4" />
                        {candidate.cvFileName ? "Replace CV" : "Upload CV"}
                    </Button>

                    <input
                        ref={inputRef}
                        type="file"
                        accept=".pdf,.docx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                        className="hidden"
                        onChange={(e) => {
                            const file = e.target.files?.[0];
                            if (file) upload.mutate(file);
                            e.target.value = "";
                        }}
                    />
                </div>
            </div>

            {upload.isPending || parse.isPending ? (
                <div className="flex items-center gap-3 py-4">
                    <LoadingSpinner />
                    <p className="text-sm text-muted-foreground">
                        {parse.isPending
                            ? "The local model is reading the CV… (~30-60s)"
                            : "Uploading…"}
                    </p>
                </div>
            ) : candidate.cvFileName ? (
                <p className="text-sm">
                    {candidate.cvFileName}
                    {candidate.cvUploadedAt && (
                        <span className="ml-2 text-muted-foreground">
                            · {candidate.cvUploadedAt.toLocaleDateString()}
                        </span>
                    )}
                </p>
            ) : (
                <p className="py-2 text-sm text-muted-foreground">
                    No CV yet. Upload a PDF or DOCX — then let the AI structure the profile.
                </p>
            )}
        </div>
    );
}
