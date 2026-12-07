export const OfferStatus = {
    Pending: "Pending",
    Accepted: "Accepted",
    Declined: "Declined",
    Rescinded: "Rescinded",
} as const;

export type OfferStatus = (typeof OfferStatus)[keyof typeof OfferStatus];

export interface Offer {
    id: string;

    jobApplicationId: string;

    salaryAmount?: number;

    salaryCurrency: string;

    expiresAt: Date;

    message?: string;

    status: OfferStatus;

    offeredAt: Date;

    respondedAt?: Date;
}

export interface OfferRequest {
    salaryAmount?: number;

    salaryCurrency?: string;

    /** ISO date; sin valor el backend aplica el default (7 días). */
    expiresAt?: string;

    message?: string;
}
