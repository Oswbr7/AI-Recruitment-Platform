import { Button } from "@/components/ui/button";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";

/**
 * Sección de skills estructuradas (Etapa 2, docs/ai-roadmap.md): tags +
 * botón de extracción con IA. La extracción reemplaza las skills actuales
 * (regenerable) y puede tardar ~30-60s con el modelo local.
 */
export function SkillsSection({
    skills,
    isExtracting,
    onExtract,
    emptyText = "No skills yet. Extract them from the description with AI.",
}: {
    skills: string[];

    isExtracting: boolean;

    onExtract: () => void;

    emptyText?: string;
}) {
    return (
        <div>
            <div className="mb-2 flex items-center justify-between">
                <p className="text-sm font-medium text-muted-foreground">Skills</p>

                <Button variant="outline" size="sm" disabled={isExtracting} onClick={onExtract}>
                    {isExtracting
                        ? "Extracting…"
                        : skills.length > 0
                          ? "Re-extract with AI"
                          : "Extract with AI"}
                </Button>
            </div>

            {isExtracting ? (
                <div className="flex items-center gap-3 py-4">
                    <LoadingSpinner />
                    <p className="text-sm text-muted-foreground">
                        The local model is reading the text…
                    </p>
                </div>
            ) : skills.length === 0 ? (
                <p className="py-2 text-sm text-muted-foreground">{emptyText}</p>
            ) : (
                <div className="flex flex-wrap gap-2">
                    {skills.map((skill) => (
                        <span
                            key={skill}
                            className="rounded-full bg-primary/10 px-3 py-1 text-xs font-medium"
                        >
                            {skill}
                        </span>
                    ))}
                </div>
            )}
        </div>
    );
}
