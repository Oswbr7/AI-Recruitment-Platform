import { describe, it, expect } from "vitest";
import { render, screen } from "@testing-library/react";
import type { ColumnDef } from "@tanstack/react-table";

import { DataTable } from "@/shared/components/data-table/DataTable";

type Row = { name: string; email: string };

const columns: ColumnDef<Row>[] = [
    { accessorKey: "name", header: "Name" },
    { accessorKey: "email", header: "Email" },
];

const rows: Row[] = [
    { name: "Ana López", email: "ana@example.com" },
    { name: "Luis Pérez", email: "luis@example.com" },
];

describe("DataTable", () => {
    it("muestra el spinner de carga cuando isLoading", () => {
        const { container } = render(
            <DataTable columns={columns} data={[]} isLoading />,
        );

        // LoadingSpinner: svg animate-spin dentro del cuerpo de la tabla.
        expect(container.querySelector(".animate-spin")).toBeInTheDocument();
    });

    it("muestra EmptyState con textos por defecto cuando no hay filas", () => {
        render(<DataTable columns={columns} data={[]} />);

        expect(screen.getByText("No results")).toBeInTheDocument();
        expect(screen.getByText("No records found.")).toBeInTheDocument();
    });

    it("muestra EmptyState con textos personalizados", () => {
        render(
            <DataTable
                columns={columns}
                data={[]}
                emptyTitle="Sin candidatos"
                emptyDescription="Agrega el primero."
            />,
        );

        expect(screen.getByText("Sin candidatos")).toBeInTheDocument();
        expect(screen.getByText("Agrega el primero.")).toBeInTheDocument();
    });

    it("renderiza las filas con sus celdas", () => {
        render(<DataTable columns={columns} data={rows} />);

        expect(screen.getByText("Ana López")).toBeInTheDocument();
        expect(screen.getByText("ana@example.com")).toBeInTheDocument();
        expect(screen.getByText("Luis Pérez")).toBeInTheDocument();
    });

    it("isLoading tiene prioridad sobre las filas", () => {
        const { container } = render(
            <DataTable columns={columns} data={rows} isLoading />,
        );

        expect(container.querySelector(".animate-spin")).toBeInTheDocument();
        expect(screen.queryByText("Ana López")).not.toBeInTheDocument();
    });
});
