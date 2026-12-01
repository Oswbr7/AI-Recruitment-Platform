#!/usr/bin/env node
/**
 * Chequeo de cobertura de líneas (gate CI, C6).
 *
 * Lee todos los coverage.cobertura.xml generados por coverlet.collector
 * bajo services/ y calcula la cobertura agregada de líneas. Falla (exit 1)
 * si es menor que el umbral pasado como argumento (porcentaje).
 *
 * Uso: node tools/coverage/check-coverage.js <umbral-porcentaje>
 */
const fs = require("fs");
const path = require("path");

const threshold = Number(process.argv[2] ?? "0");
const root = path.join(__dirname, "..", "..", "services");

function* walk(dir) {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, entry.name);
        if (entry.isDirectory()) {
            if (!["bin", "obj", "node_modules"].includes(entry.name)) {
                yield* walk(full);
            }
        } else if (entry.name === "coverage.cobertura.xml") {
            yield full;
        }
    }
}

let totalValid = 0;
let totalCovered = 0;
let files = 0;

for (const file of walk(root)) {
    const xml = fs.readFileSync(file, "utf8");
    const valid = xml.match(/lines-valid="(\d+)"/);
    const covered = xml.match(/lines-covered="(\d+)"/);
    if (!valid || !covered) continue;

    totalValid += Number(valid[1]);
    totalCovered += Number(covered[1]);
    files++;
}

if (files === 0) {
    console.error("No se encontraron archivos coverage.cobertura.xml. Corre primero:");
    console.error('  dotnet test --collect:"XPlat Code Coverage" --settings coverlet.runsettings');
    process.exit(1);
}

const rate = (100 * totalCovered) / totalValid;

console.log(
    `Cobertura de líneas: ${rate.toFixed(1)}% (${totalCovered}/${totalValid} líneas, ${files} reportes)`,
);

if (rate < threshold) {
    console.error(`FALLA: cobertura ${rate.toFixed(1)}% por debajo del umbral ${threshold}%.`);
    process.exit(1);
}

console.log(`OK: cobertura ${rate.toFixed(1)}% >= umbral ${threshold}%.`);
