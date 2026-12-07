import { toast } from "sonner";

import { StatusBadge } from "@/shared/StatusBadge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";

import { OfferStatus } from "../types/Offer";
import { useApplicationOffer, useRespondToOffer } from "../hooks/useApplications";

const STATUS_LABEL: Record<OfferStatus, string> = {
    [OfferStatus.Pending]: "Pending your response",
    [OfferStatus.Accepted]: "Accepted",
    [OfferStatus.Declined]: "Declined",
    [OfferStatus.Rescinded]: "Rescinded by the company",
};

/**
 * Vista de candidato de la oferta de una aplicación en estado Offered:
 * salario/expiración/mensaje y acciones Aceptar/Declinar (solo si Pending).
 */
export function CandidateOfferActions({ applicationId }: { applicationId: string }) {
    const { data: offer, isLoading } = useApplicationOffer(applicationId);
    const respond = useRespondToOffer();

    if (isLoading) return <Skeleton className="h-16 w-full" />;

    if (!offer) return null;

    const expired = offer.status === OfferStatus.Pending && offer.expiresAt < new Date();
    const canRespond = offer.status === OfferStatus.Pending && !expired;

    function handle(accept: boolean) {
        respond.mutate(
            { id: applicationId, accept },
            {
                onSuccess: () =>
                    toast.success(accept ? "Offer accepted. Congratulations!" : "Offer declined."),
                onError: (error: any) =>
                    toast.error(error?.response?.data?.detail ?? "Could not respond to the offer."),
            },
        );
    }

    return (
        <div className="mt-2 space-y-2 rounded-md border bg-muted/40 p-3">
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
                <span className="font-medium">
                    {offer.salaryAmount
                        ? `${offer.salaryAmount.toLocaleString()} ${offer.salaryCurrency}`
                        : "Offer"}
                </span>

                <span className="text-muted-foreground">
                    Expires {offer.expiresAt.toLocaleDateString()}
                </span>

                <StatusBadge variant={offer.status === OfferStatus.Pending ? "success" : "info"}>
                    {expired ? "Expired" : STATUS_LABEL[offer.status]}
                </StatusBadge>
            </div>

            {offer.message && <p className="text-sm text-muted-foreground">{offer.message}</p>}

            {canRespond && (
                <div className="flex gap-2 pt-1">
                    <Button size="sm" disabled={respond.isPending} onClick={() => handle(true)}>
                        Accept offer
                    </Button>

                    <Button
                        size="sm"
                        variant="outline"
                        disabled={respond.isPending}
                        onClick={() => handle(false)}
                    >
                        Decline
                    </Button>
                </div>
            )}
        </div>
    );
}
