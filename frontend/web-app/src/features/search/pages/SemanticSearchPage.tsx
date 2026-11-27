import { useState } from "react";
import { useNavigate } from "react-router-dom";

import { useMutation } from "@tanstack/react-query";
import { toast } from "sonner";
import { Search, Database } from "lucide-react";

import { Button } from "@/components/ui/button";
import { PageContainer } from "@/shared/components/page/PageContainer";
import { PageHeader } from "@/shared/components/page/PageHeader";
import { LoadingSpinner } from "@/shared/components/loading/LoadingSpinner";
import { EmptyState } from "@/shared/components/empty-state/EmptyState";

import { useCandidates } from "@/features/candidates/hooks/useCandidates";
import { searchApi, type SearchHit } from "../services/SearchApi";

/**
 * Búsqueda semántica (E5, docs/ai-roadmap.md): indexa candidatos en el
 * ai-service (embeddings de nomic-embed-text en pgvector) y busca por
 * significado, no por keywords — "backend con docker" encuentra perfiles
 * aunque no usen esas palabras exactas.
 */
export function SemanticSearchPage() {
    const navigate = useNavigate();

    const [query, setQuery] = useState("");
    const [results, setResults] = useState<SearchHit[] | null>(null);

    const { data: candidatesData } = useCandidates({ page: 1, pageSize: 100 });

    const index = useMutation({
        mutationFn: async () => {
            const documents = (candidatesData?.items ?? []).map((c) => ({
                sourceId: c.id,
                text: [
                    `${c.firstName} ${c.lastName}`,
                    c.headline,
                    c.currentPosition,
                    c.summary,
                    c.skills.join(", "),
                    c.yearsOfExperience ? `${c.yearsOfExperience} años de experiencia` : null,
                ]
                    .filter(Boolean)
                    .join(". "),
            }));

            return searchApi.indexDocuments("candidate", documents);
        },
        onSuccess: (result) =>
            toast.success(`${result.indexed} candidatos indexados para búsqueda semántica.`),
        onError: () => toast.error("Could not index candidates (is Ollama running?)."),
    });

    const search = useMutation({
        mutationFn: (q: string) => searchApi.search(q, "candidate", 8),
        onSuccess: (hits) => setResults(hits),
        onError: () => toast.error("Search failed (is the ai-service running?)."),
    });

    function handleSearch() {
        if (query.trim().length > 0) search.mutate(query.trim());
    }

    return (
        <PageContainer>
            <PageHeader
                title="Semantic Search"
                description="Search candidates by meaning with local AI embeddings — not just keywords."
            />

            <div className="mb-6 flex items-center gap-3">
                <input
                    className="w-full max-w-lg rounded-md border bg-background px-3 py-2 text-sm"
                    placeholder="e.g. backend developer with Docker experience…"
                    value={query}
                    onChange={(e) => setQuery(e.target.value)}
                    onKeyDown={(e) => e.key === "Enter" && handleSearch()}
                />

                <Button onClick={handleSearch} disabled={search.isPending || !query.trim()}>
                    <Search className="mr-1.5 h-4 w-4" />
                    {search.isPending ? "Searching…" : "Search"}
                </Button>

                <Button
                    variant="outline"
                    disabled={index.isPending || !candidatesData?.items.length}
                    onClick={() => index.mutate()}
                >
                    <Database className="mr-1.5 h-4 w-4" />
                    {index.isPending ? "Indexing…" : "Index candidates"}
                </Button>
            </div>

            {search.isPending || index.isPending ? (
                <div className="flex items-center gap-3 py-8">
                    <LoadingSpinner />
                    <p className="text-sm text-muted-foreground">
                        The local model is computing embeddings…
                    </p>
                </div>
            ) : results === null ? (
                <EmptyState
                    title="Search by meaning"
                    description="Index the candidates once, then search in natural language. Similarity is cosine over local embeddings."
                />
            ) : results.length === 0 ? (
                <EmptyState
                    title="No results"
                    description="Try indexing candidates first, or a different query."
                />
            ) : (
                <div className="space-y-3">
                    {results.map((hit) => (
                        <button
                            key={hit.sourceId}
                            className="block w-full rounded-lg border p-4 text-left transition-colors hover:bg-accent"
                            onClick={() => navigate(`/candidates/${hit.sourceId}`)}
                        >
                            <div className="mb-2 flex items-center justify-between">
                                <span className="text-sm font-medium">
                                    {hit.text.split(".")[0]}
                                </span>

                                <span
                                    className={`rounded-full px-3 py-1 text-xs font-semibold ${
                                        hit.similarity >= 0.7
                                            ? "bg-emerald-100 text-emerald-800 dark:bg-emerald-900 dark:text-emerald-200"
                                            : hit.similarity >= 0.5
                                              ? "bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200"
                                              : "bg-muted text-muted-foreground"
                                    }`}
                                >
                                    {(hit.similarity * 100).toFixed(0)}% similar
                                </span>
                            </div>

                            <p className="line-clamp-2 text-sm text-muted-foreground">{hit.text}</p>
                        </button>
                    ))}
                </div>
            )}
        </PageContainer>
    );
}
