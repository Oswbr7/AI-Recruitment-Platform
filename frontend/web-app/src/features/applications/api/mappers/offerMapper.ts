import type { Offer, OfferStatus } from "../../types/Offer";

export interface OfferResponseDto {
    id: string;

    jobApplicationId: string;

    salaryAmount?: number;

    salaryCurrency: string;

    expiresAt: string;

    message?: string;

    status: string;

    offeredAt: string;

    respondedAt?: string;
}

export function toOffer(dto: OfferResponseDto): Offer {
    return {
        ...dto,
        status: dto.status as OfferStatus,
        expiresAt: new Date(dto.expiresAt),
        offeredAt: new Date(dto.offeredAt),
        respondedAt: dto.respondedAt ? new Date(dto.respondedAt) : undefined,
    };
}
