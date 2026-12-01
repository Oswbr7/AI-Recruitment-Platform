# Observabilidad con OpenTelemetry y Prometheus

> Sesión: `docs/sessions/2026-12-01-infra-observabilidad-s3-k8s.md`

## El problema que resuelve

Un microservicio en producción es una caja negra: ¿cuántas requests por
segundo atiende? ¿cuál es el p99 de latencia del endpoint de login? ¿cuánta
memoria usa el GC? Sin observabilidad, la única señal es "los usuarios se
quejan". La observabilidad convierte el comportamiento interno en **datos
medibles** que un sistema externo (Prometheus) recolecta y sobre los que se
pueden hacer dashboards y alertas.

## Los tres pilares y dónde estamos

1. **Métricas** (implementado): números agregados en el tiempo — requests/s,
   latencias (histogramas), uso de GC. Baratas de almacenar, ideales para
   alertas ("p99 > 2s durante 5 min").
2. **Trazas** (implementado, opt-in): el recorrido de UNA request concreta a
   través del sistema (qué llamadas HTTP salientes hizo, cuánto tardó cada
   una). Imprescindible en microservicios para entender latencia distribuida.
3. **Logs** (ya existía): eventos discretos con contexto (Serilog +
   CorrelationId — la correlación entre logs y trazas es el siguiente nivel).

## Cómo funciona la pieza en este proyecto

```
ASP.NET Core / HttpClient / Runtime          OpenTelemetry SDK
(instrumentación automática)  ──eventos──►   (agrega en memoria)
                                                   │
                          /metrics ◄──exporter Prometheus
                              ▲
                    Prometheus scrapea cada 15s (pull, no push)
```

Tres decisiones de diseño que vale la pena entender:

### 1. Pull vs push (Prometheus)

Prometheus **scrapea** (hace HTTP GET a `/metrics` cada X segundos) en vez de
que la app empuje métricas. Ventajas: la app no necesita saber dónde está
Prometheus, un servicio caído se detecta solo (el scrape falla), y probar
localmente es `curl localhost:5000/metrics`. Por eso el endpoint es anónimo:
el scraper no lleva JWT; en producción la protección es de red (el ingress no
expone `/metrics` fuera del cluster).

### 2. El exporter OTLP es opt-in por config

```csharp
if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint))
    tracing.AddOtlpExporter(...);
```

Sin un collector OTLP (Jaeger/Tempo) corriendo, registrar el exporter solo
generaría errores de conexión en cada request. La config
(`Observability:OtlpEndpoint`) decide: sin endpoint, el SDK sigue generando
trazas en memoria pero no las exporta — **costo cero de red**. Cuando mañana
se despliegue un collector, se prende con una env var, sin tocar código.

### 3. Un solo punto de registro (BuildingBlocks)

`AddPlatformObservability(serviceName)` vive en BuildingBlocks y lo llama
`AddPlatformInfrastructure` — los 6 servicios heredan métricas y trazas sin
tocar su `Program.cs`. El `serviceName` identifica cada servicio en las
métricas (`service_name="auth-service"`), que es como Prometheus distingue
quién generó cada serie temporal.

## Lo que se ve en /metrics

```
http_server_request_duration_seconds_count{http_route="/api/auth/login",
  http_request_method="POST", http_response_status_code="200", ...} 42
dotnet_gc_collections_total{gc_heap_generation="gen2"} 3
```

El histograma de duración con labels (ruta, método, status) permite preguntas
como "p99 del login" con una query PromQL:
`histogram_quantile(0.99, rate(http_server_request_duration_seconds_bucket[5m]))`.

## S3 y el patrón provider (el otro tema de la sesión)

`IFileStorage` ya existía (Etapa 3) con una sola implementación local. Añadir
S3 demuestra el valor del puerto/adaptador: el handler de upload de CVs **no
cambió ni una línea** — `AddPlatformStorage` elige la implementación por
config (`Storage:Provider=local|s3`). Las credenciales AWS nunca van en la
config de la app: usa la "cadena por defecto" del SDK (variables de entorno,
o instance profile cuando corra en EKS). Y los tests mockean `IAmazonS3` —
ningún test necesita AWS real, igual que `ILlmClient` se testea sin Ollama.

## Component Kustomize (tercer tema)

Los 6 Deployments repetían el mismo bloque de env (JWT + CORS): un cambio de
política tocaba 6 archivos. Un **Component** de Kustomize es una unidad
reusable de patches que la base incluye una vez (`components:`) y que se
aplica a todos los recursos que matchean el target. Detalle aprendido a las
malas: el patch JSON6902 de append (`/env/-`) exige que el array `env` ya
exista — el frontend no lo tiene, así que el target se acota con
`labelSelector: "app notin (frontend)"`.
