import { describe, it, expect } from "vitest";

import { scoreCandidate, rankCandidates } from "./scoring";
import type { Candidate } from "@/features/candidates/models/Candidate";
import type { Job } from "@/features/jobs/models/Job";

function jobFixture(overrides: Partial<Job> = {}): Job {
    return {
        id: "job-1",
        title: "Backend Developer",
        description: "We need a backend developer with API experience",
        department: "Engineering",
        location: "Guadalajara",
        status: "Published",
        employmentType: "FullTime",
        experienceLevel: "MidLevel",
        remoteType: "OnSite",
        skills: [".NET", "PostgreSQL", "Docker"],
        salaryMin: 3000,
        salaryMax: 5000,
        currency: "USD",
        createdAt: new Date(),
        updatedAt: new Date(),
        ...overrides,
    };
}

function candidateFixture(overrides: Partial<Candidate> = {}): Candidate {
    return {
        id: "cand-1",
        firstName: "María",
        lastName: "López",
        email: "maria@example.com",
        location: "Guadalajara, México",
        headline: "Backend developer",
        currentPosition: "Software Engineer",
        summary: "Backend developer with API experience",
        yearsOfExperience: 4,
        expectedSalary: 4000,
        skills: [".NET", "PostgreSQL", "React"],
        stage: "Applied",
        status: "Active",
        createdAt: new Date(),
        updatedAt: new Date(),
        ...overrides,
    };
}

describe("scoreCandidate", () => {
    it("match fuerte: maxima ubicacion, experiencia, salario, pipeline y keywords", () => {
        const b = scoreCandidate(jobFixture(), candidateFixture());

        expect(b.location).toBe(20); // misma ciudad
        expect(b.experience).toBe(20); // 4 años >= 3 requeridos (MidLevel)
        expect(b.salary).toBe(15); // 4000 dentro de [3000, 5000]
        expect(b.pipeline).toBe(15); // Applied
        expect(b.keywords).toBe(10); // "backend", "developer", "with", "experience"
        expect(b.skills).toBe(10); // Jaccard: {.NET, PG} ∩ → 2/4 × 20 = 10
        expect(b.total).toBe(90);
    });

    it("skills identicas puntuan el maximo de la dimension", () => {
        const b = scoreCandidate(
            jobFixture(),
            candidateFixture({ skills: [".NET", "PostgreSQL", "Docker"] }),
        );

        expect(b.skills).toBe(20); // Jaccard = 1
    });

    it("skills sin solapamiento puntuan cero", () => {
        const b = scoreCandidate(
            jobFixture(),
            candidateFixture({ skills: ["Figma", "Photoshop"] }),
        );

        expect(b.skills).toBe(0);
    });

    it("skills ausentes puntuan neutral, nunca penalizan", () => {
        const sinJobSkills = scoreCandidate(jobFixture({ skills: [] }), candidateFixture());

        const sinCandidateSkills = scoreCandidate(jobFixture(), candidateFixture({ skills: [] }));

        expect(sinJobSkills.skills).toBe(10);
        expect(sinCandidateSkills.skills).toBe(10);
    });

    it("las skills de la IA cambian el ranking", () => {
        // Mismo perfil, una con skills alineadas y otra sin alinear.
        const aligned = candidateFixture({ id: "aligned" });
        const misaligned = candidateFixture({
            id: "misaligned",
            skills: ["Figma", "Photoshop"],
        });

        const ranked = rankCandidates(jobFixture(), [misaligned, aligned]);

        expect(ranked[0].candidate.id).toBe("aligned");
        expect(ranked[0].score).toBeGreaterThan(ranked[1].score);
    });

    it("datos ausentes del candidato puntuan neutral, nunca penalizan", () => {
        const b = scoreCandidate(
            jobFixture(),
            candidateFixture({
                location: undefined,
                yearsOfExperience: undefined,
                expectedSalary: undefined,
                headline: undefined,
                currentPosition: undefined,
                summary: undefined,
            }),
        );

        expect(b.experience).toBe(8);
        expect(b.salary).toBe(8);
        expect(b.keywords).toBe(0);
    });

    it("ubicacion distinta en vacante presencial puntua bajo", () => {
        const b = scoreCandidate(
            jobFixture({ remoteType: "OnSite" }),
            candidateFixture({ location: "Buenos Aires, Argentina" }),
        );

        expect(b.location).toBe(4);
    });

    it("vacante remota acepta cualquier ubicacion", () => {
        const withLocation = scoreCandidate(
            jobFixture({ remoteType: "Remote" }),
            candidateFixture(),
        );
        const withoutLocation = scoreCandidate(
            jobFixture({ remoteType: "Remote" }),
            candidateFixture({ location: undefined }),
        );

        expect(withLocation.location).toBe(16);
        expect(withoutLocation.location).toBe(12);
    });

    it("experiencia por debajo del requerido puntua bajo", () => {
        const b = scoreCandidate(
            jobFixture({ experienceLevel: "Senior" }), // requiere 5
            candidateFixture({ yearsOfExperience: 1 }),
        );

        expect(b.experience).toBe(4);
    });

    it("expectativa salarial arriba del techo puntua bajo", () => {
        const b = scoreCandidate(jobFixture(), candidateFixture({ expectedSalary: 9000 }));

        expect(b.salary).toBe(4);
    });

    it("candidato avanzado en el pipeline puntua menos que uno recien aplicado", () => {
        const late = scoreCandidate(jobFixture(), candidateFixture({ stage: "HRInterview" }));

        expect(late.pipeline).toBe(5);
    });
});

describe("rankCandidates", () => {
    it("ordena de mayor a menor score", () => {
        const strong = candidateFixture({ id: "strong" });
        const weak = candidateFixture({
            id: "weak",
            location: "Buenos Aires, Argentina",
            yearsOfExperience: 0,
            expectedSalary: 9000,
            stage: "HRInterview",
        });

        const ranked = rankCandidates(jobFixture(), [weak, strong]);

        expect(ranked.map((m) => m.candidate.id)).toEqual(["strong", "weak"]);
        expect(ranked[0].score).toBeGreaterThan(ranked[1].score);
    });

    it("lista vacia devuelve lista vacia", () => {
        expect(rankCandidates(jobFixture(), [])).toEqual([]);
    });
});
