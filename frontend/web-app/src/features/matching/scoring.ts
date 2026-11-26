import type { Candidate } from "@/features/candidates/models/Candidate";
import type { ExperienceLevel, Job } from "@/features/jobs/models/Job";

/**
 * Scoring determinístico candidato-vs-vacante. Es la "AI" del producto en
 * su versión explicable: mismas entradas -> mismos puntos, cada dimensión
 * es auditable en el desglose (nada de cajas negras). Vive en el cliente
 * siguiendo el patrón del Dashboard (agregación cross-feature con TanStack
 * Query + useMemo); si en el futuro el matching requiere datos que el
 * cliente no tiene (p.ej. parsing de CV), su lugar natural es un
 * matching-service backend y esta función migra sin cambios de firma.
 *
 * Pesos (total 100) — v2 con skills estructuradas (Etapa 2, docs/ai-roadmap.md):
 *   location      20  remoto / misma ciudad
 *   experience    20  años de experiencia vs. nivel requerido
 *   salary        15  expectativa dentro del rango de la vacante
 *   pipeline      15  etapa del candidato (más arriba en el pipeline = mejor fit)
 *   keywords      10  solapamiento de términos (residual, cuando no hay skills)
 *   skills        20  solapamiento Jaccard de skills estructuradas (IA)
 */
export interface MatchBreakdown {
    total: number;
    location: number;
    experience: number;
    salary: number;
    pipeline: number;
    keywords: number;
    skills: number;
}

export interface CandidateMatch {
    candidate: Candidate;
    score: number;
    breakdown: MatchBreakdown;
}

/** Años de experiencia que exige cada nivel de vacante (umbrales didácticos). */
const REQUIRED_YEARS: Record<ExperienceLevel, number> = {
    EntryLevel: 0,
    Junior: 1,
    MidLevel: 3,
    Senior: 5,
    Lead: 8,
    Executive: 10,
};

/** Puntos por etapa del pipeline: prioriza candidatos recién entrados. */
const STAGE_POINTS: Record<string, number> = {
    Applied: 15,
    Screening: 12,
    TechnicalInterview: 8,
    HRInterview: 5,
    Offer: 2,
    Hired: 0,
    Rejected: 0,
};

/** Tokens con significado (descarta "con", "and", "the", ruido corto...). */
function tokens(text: string | undefined): string[] {
    if (!text) return [];
    return text
        .toLowerCase()
        .split(/[^a-záéíóúñü0-9]+/)
        .filter((t) => t.length >= 4);
}

function scoreLocation(job: Job, candidate: Candidate): number {
    if (job.remoteType === "Remote") {
        // La vacante es remota: cualquier ubicación sirve, conocida o no.
        return candidate.location ? 16 : 12;
    }

    const jobTokens = tokens(job.location);
    const candidateTokens = tokens(candidate.location);

    if (jobTokens.length === 0 || candidateTokens.length === 0) {
        return 4;
    }

    return candidateTokens.some((t) => jobTokens.includes(t)) ? 20 : 4;
}

function scoreExperience(job: Job, candidate: Candidate): number {
    if (!job.experienceLevel) return 8; // vacante sin nivel: neutral

    const required = REQUIRED_YEARS[job.experienceLevel];
    const years = candidate.yearsOfExperience;

    if (years == null) return 8; // dato ausente: neutral
    if (years >= required) return 20;
    if (years >= required - 1) return 12;
    return 4;
}

function scoreSalary(job: Job, candidate: Candidate): number {
    const expected = candidate.expectedSalary;

    if (expected == null) return 8; // dato ausente: neutral
    if (job.salaryMin == null && job.salaryMax == null) return 8; // rango abierto: neutral

    const withinMin = job.salaryMin == null || expected >= job.salaryMin;
    const withinMax = job.salaryMax == null || expected <= job.salaryMax;

    if (withinMin && withinMax) return 15;
    if (!withinMin) return 8; // pide menos de lo ofrecido: negociable
    return 4; // pide más del techo: riesgo de fuga
}

function scorePipeline(candidate: Candidate): number {
    return STAGE_POINTS[candidate.stage] ?? 0;
}

function scoreKeywords(job: Job, candidate: Candidate): number {
    const jobTokens = new Set([
        ...tokens(job.title),
        ...tokens(job.department),
        ...tokens(job.description),
    ]);
    const candidateTokens = new Set([
        ...tokens(candidate.headline),
        ...tokens(candidate.currentPosition),
        ...tokens(candidate.summary),
    ]);

    if (jobTokens.size === 0 || candidateTokens.size === 0) return 0;

    let overlap = 0;
    for (const token of candidateTokens) {
        if (jobTokens.has(token)) overlap++;
    }

    return Math.min(10, overlap * 4);
}

/**
 * Skills estructuradas (Etapa 2): solapamiento Jaccard × 20. Cuando
 * cualquiera de los dos lados no tiene skills extraídas aún, puntúa
 * neutral (10) — nunca penaliza por datos ausentes.
 */
function scoreSkills(job: Job, candidate: Candidate): number {
    const jobSkills = new Set(job.skills.map((s) => s.toLowerCase()));
    const candidateSkills = new Set(candidate.skills.map((s) => s.toLowerCase()));

    if (jobSkills.size === 0 || candidateSkills.size === 0) return 10; // neutral

    let intersection = 0;
    for (const skill of candidateSkills) {
        if (jobSkills.has(skill)) intersection++;
    }

    const union = jobSkills.size + candidateSkills.size - intersection;

    return Math.round((intersection / union) * 20);
}

export function scoreCandidate(job: Job, candidate: Candidate): MatchBreakdown {
    const location = scoreLocation(job, candidate);
    const experience = scoreExperience(job, candidate);
    const salary = scoreSalary(job, candidate);
    const pipeline = scorePipeline(candidate);
    const keywords = scoreKeywords(job, candidate);
    const skills = scoreSkills(job, candidate);

    return {
        total: location + experience + salary + pipeline + keywords + skills,
        location,
        experience,
        salary,
        pipeline,
        keywords,
        skills,
    };
}

export function rankCandidates(job: Job, candidates: Candidate[]): CandidateMatch[] {
    return candidates
        .map((candidate) => ({
            candidate,
            score: 0, // se rellena con el breakdown
            breakdown: scoreCandidate(job, candidate),
        }))
        .map((match) => ({ ...match, score: match.breakdown.total }))
        .sort((a, b) => b.score - a.score);
}
