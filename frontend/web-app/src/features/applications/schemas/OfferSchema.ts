import { z } from "zod";

/** Oferta: salario opcional, moneda ISO 4217 (3 letras), expiración futura opcional. */
export const offerSchema = z.object({
    salaryAmount: z.coerce.number().min(0, "Salary cannot be negative.").optional(),

    salaryCurrency: z
        .string()
        .trim()
        .length(3, "Currency must be a 3-letter code (e.g. USD).")
        .regex(/^[A-Za-z]{3}$/, "Currency must be a 3-letter code (e.g. USD).")
        .optional(),

    expiresAt: z
        .string()
        .refine((value) => !value || new Date(value) > new Date(), {
            message: "Expiration must be in the future.",
        })
        .optional(),

    message: z.string().trim().max(2000).optional(),
});

export type OfferFormValues = z.infer<typeof offerSchema>;
