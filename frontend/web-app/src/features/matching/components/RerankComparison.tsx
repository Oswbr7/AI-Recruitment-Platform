import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from "@/components/ui/table";
import { Button } from "@/components/ui/button";

import type { RerankResult } from "../services/MatchingApi";
import type { CandidateMatch } from "../scoring";

/**
 * Comparativa baseline determinístico vs re-ranking de IA (Etapa 4,
 * docs/ai-roadmap.md): por candidato, su posición en cada ranking, el delta
 * y la razón que la IA dio. Es "IA medible contra baseline" hecho visible.
 */
export function RerankComparison({
    deterministic,
    rerank,
    onBack,
}: {
    deterministic: CandidateMatch[];

    rerank: RerankResult;

    onBack: () => void;
}) {
    const detRankById = new Map(
        deterministic.map((match, index) => [match.candidate.id, index + 1]),
    );

    return (
        <div className="space-y-4">
            <div className="flex items-center justify-between">
                <p className="text-sm text-muted-foreground">
                    Orden de la IA (modelo <span className="font-medium">{rerank.model}</span>)
                    comparado contra el ranking determinístico.
                </p>

                <Button variant="outline" size="sm" onClick={onBack}>
                    Back to deterministic
                </Button>
            </div>

            <div className="rounded-lg border">
                <Table>
                    <TableHeader>
                        <TableRow>
                            <TableHead>AI rank</TableHead>
                            <TableHead>Candidate</TableHead>
                            <TableHead>Det. rank</TableHead>
                            <TableHead>Δ</TableHead>
                            <TableHead>AI score</TableHead>
                            <TableHead>Reason</TableHead>
                        </TableRow>
                    </TableHeader>

                    <TableBody>
                        {rerank.items.map((item) => {
                            const detRank = detRankById.get(item.candidateId);
                            const delta = detRank !== undefined ? detRank - item.aiRank : 0;

                            return (
                                <TableRow key={item.candidateId}>
                                    <TableCell className="font-semibold">#{item.aiRank}</TableCell>

                                    <TableCell>
                                        <div className="font-medium">{item.fullName}</div>
                                        {item.headline && (
                                            <div className="text-sm text-muted-foreground">
                                                {item.headline}
                                            </div>
                                        )}
                                    </TableCell>

                                    <TableCell className="text-muted-foreground">
                                        {detRank !== undefined ? `#${detRank}` : "—"}
                                    </TableCell>

                                    <TableCell>
                                        {delta > 0 && (
                                            <span className="font-semibold text-emerald-600">
                                                ↑{delta}
                                            </span>
                                        )}
                                        {delta < 0 && (
                                            <span className="font-semibold text-red-600">
                                                ↓{Math.abs(delta)}
                                            </span>
                                        )}
                                        {delta === 0 && (
                                            <span className="text-muted-foreground">=</span>
                                        )}
                                    </TableCell>

                                    <TableCell>{item.aiScore ?? "—"}</TableCell>

                                    <TableCell className="max-w-md text-sm text-muted-foreground">
                                        {item.reason ?? "—"}
                                    </TableCell>
                                </TableRow>
                            );
                        })}
                    </TableBody>
                </Table>
            </div>
        </div>
    );
}
