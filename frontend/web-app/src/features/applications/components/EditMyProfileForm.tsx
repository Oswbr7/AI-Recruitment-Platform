import { toast } from "sonner";

import { zodResolver } from "@hookform/resolvers/zod";

import { useForm } from "react-hook-form";

import { z } from "zod";

import { Form } from "@/components/ui/form";
import { Button } from "@/components/ui/button";

import { TextField } from "@/shared/components/form/TextField";
import { SubmitButton } from "@/shared/components/form/SubmitButton";

import type { Candidate } from "@/features/candidates/models/Candidate";
import { useUpdateMyProfile } from "@/features/candidates/hooks/useMyProfile";

const editSchema = z.object({
    firstName: z.string().trim().min(1, "First name is required."),

    lastName: z.string().trim().min(1, "Last name is required."),

    email: z
        .string()
        .trim()
        .min(1, "Email is required.")
        .email("Please enter a valid email address."),

    phone: z.string().trim().max(30).optional(),

    location: z.string().trim().max(150).optional(),

    headline: z.string().trim().max(200).optional(),

    summary: z.string().trim().max(2000).optional(),
});

type EditFormValues = z.infer<typeof editSchema>;

export function EditMyProfileForm({
    profile,
    onDone,
}: {
    profile: Candidate;

    onDone: () => void;
}) {
    const updateProfile = useUpdateMyProfile();

    const form = useForm<EditFormValues>({
        resolver: zodResolver(editSchema),
        defaultValues: {
            firstName: profile.firstName,
            lastName: profile.lastName,
            email: profile.email,
            phone: profile.phone ?? "",
            location: profile.location ?? "",
            headline: profile.headline ?? "",
            summary: profile.summary ?? "",
        },
    });

    function onSubmit(values: EditFormValues) {
        updateProfile.mutate(values, {
            onSuccess: () => {
                toast.success("Profile updated.");
                onDone();
            },
            onError: () => toast.error("Could not update the profile."),
        });
    }

    return (
        <Form {...form}>
            <form onSubmit={form.handleSubmit(onSubmit)} className="max-w-md space-y-6">
                <div className="grid grid-cols-2 gap-4">
                    <TextField
                        control={form.control}
                        name="firstName"
                        label="First name"
                        placeholder="John"
                    />

                    <TextField
                        control={form.control}
                        name="lastName"
                        label="Last name"
                        placeholder="Doe"
                    />
                </div>

                <TextField
                    control={form.control}
                    name="email"
                    label="Email"
                    placeholder="john@example.com"
                />

                <TextField
                    control={form.control}
                    name="headline"
                    label="Headline"
                    placeholder="Backend developer"
                />

                <TextField
                    control={form.control}
                    name="location"
                    label="Location"
                    placeholder="Guadalajara"
                />

                <div className="flex gap-2">
                    <SubmitButton loading={updateProfile.isPending}>Save changes</SubmitButton>

                    <Button type="button" variant="outline" onClick={onDone}>
                        Cancel
                    </Button>
                </div>
            </form>
        </Form>
    );
}
