import { useForm, type Resolver } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";

import { Form } from "@/components/ui/form";
import { EntitySheet, EntitySheetHeader, EntitySheetFooter } from "@/shared/components/entity";
import { TextField } from "@/shared/components/form/TextField";
import { SubmitButton } from "@/shared/components/form/SubmitButton";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";
import { FormField, FormItem, FormLabel, FormMessage } from "@/components/ui/form";

import { offerSchema, type OfferFormValues } from "../schemas/OfferSchema";
import { useOfferApplication } from "../hooks/useApplications";

interface Props {
    open: boolean;

    onOpenChange: (open: boolean) => void;

    applicationId: string;
}

/** Formulario de oferta (recruiter): salario, expiración y mensaje al candidato. */
export function OfferSheet({ open, onOpenChange, applicationId }: Props) {
    const offerMutation = useOfferApplication();

    const form = useForm<OfferFormValues>({
        resolver: zodResolver(offerSchema) as Resolver<OfferFormValues>,
        defaultValues: {
            salaryAmount: undefined,
            salaryCurrency: "USD",
            expiresAt: "",
            message: "",
        },
    });

    function onSubmit(values: OfferFormValues) {
        offerMutation.mutate(
            {
                id: applicationId,
                request: {
                    salaryAmount: values.salaryAmount || undefined,
                    salaryCurrency: values.salaryCurrency || undefined,
                    expiresAt: values.expiresAt || undefined,
                    message: values.message || undefined,
                },
            },
            {
                onSuccess: () => {
                    toast.success("Offer sent to the candidate.");
                    onOpenChange(false);
                    form.reset();
                },
                onError: (error: any) =>
                    toast.error(
                        error?.response?.status === 409
                            ? "This application already has an active offer."
                            : "Could not send the offer.",
                    ),
            },
        );
    }

    return (
        <EntitySheet open={open} onOpenChange={onOpenChange}>
            <EntitySheetHeader
                title="Send Offer"
                description="The candidate will see the salary and can accept or decline before it expires."
            />

            <Form {...form}>
                <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-6 px-6 py-6">
                    <div className="grid gap-4 sm:grid-cols-2">
                        <TextField
                            control={form.control}
                            name="salaryAmount"
                            label="Salary (optional)"
                            placeholder="85000"
                            type="number"
                        />

                        <TextField
                            control={form.control}
                            name="salaryCurrency"
                            label="Currency"
                            placeholder="USD"
                        />
                    </div>

                    <TextField
                        control={form.control}
                        name="expiresAt"
                        label="Expires at (optional — defaults to 7 days)"
                        type="date"
                    />

                    <FormField
                        control={form.control}
                        name="message"
                        render={({ field }) => (
                            <FormItem>
                                <FormLabel>Message to the candidate (optional)</FormLabel>

                                <Textarea
                                    {...field}
                                    rows={4}
                                    placeholder="We'd love to have you on the team…"
                                />

                                <FormMessage />
                            </FormItem>
                        )}
                    />

                    <EntitySheetFooter>
                        <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
                            Cancel
                        </Button>

                        <SubmitButton loading={offerMutation.isPending}>
                            {offerMutation.isPending ? "Sending…" : "Send Offer"}
                        </SubmitButton>
                    </EntitySheetFooter>
                </form>
            </Form>
        </EntitySheet>
    );
}
