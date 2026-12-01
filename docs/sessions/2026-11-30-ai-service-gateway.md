# Sesión 2026-11-30 — Consolidación del ai-service como gateway LLM

> **Tipo**: Arquitectura (ejecución del criterio documentado en `docs/ai-roadmap.md`)
> **Estado al cierre**: ✅ Backend **215/215** · build 0 warnings · **LIVE verificada** (gateway → Ollama real, 8s)

---

## 1. Por qué ahora

El criterio documentado en el roadmap marcaba la extracción cuando hubiera **3+ consumidores con prompts distintos**. Con la sesión E5+ se cumplió: job-service (insights + skills), candidate-service (skills + CV + rerank), interview-service (preguntas + resumen) — cada uno llamando a Ollama por su lado con su propio HttpClient/timeout.

## 2. El diseño: gateway config-driven, cero cambios en handlers

La consolidación se hizo **sin tocar una sola línea de lógica de negocio**:

```
ANTES:  handler → ILlmClient → OllamaLlmClient → Ollama (×3 servicios)

AHORA:  handler → ILlmClient → AiServiceLlmClient ──HTTP──> ai-service
        (mismo contrato)      (BuildingBlocks)              /api/llm/complete
                                                            → OllamaLlmClient → Ollama
```

- **`AiOptions.GatewayUrl`** (nuevo, nullable): la elección de implementación es **config-driven** en `AddPlatformAi` — con `GatewayUrl` se registra `AiServiceLlmClient`; sin ella, `OllamaLlmClient` (modo standalone y el propio ai-service, que nunca se auto-referencia).
- **`AiServiceLlmClient`** (BuildingBlocks.Infrastructure): postea `{systemPrompt, userPrompt}` a `/api/llm/complete` y **propaga el JWT del usuario** desde el `HttpContext` — la llamada servicio-a-servicio hereda la identidad del usuario original (todas las features de IA son user-triggered hoy).
- **`POST /api/llm/complete`** en ai-service: valida prompts, chequea `Ai:Enabled` (409), llama a su `OllamaLlmClient` interno. El ai-service es ahora el ÚNICO punto de salida hacia Ollama.
- **Los 7 prompts y handlers existentes no cambiaron** — solo la línea de DI (exactamente la transición documentada: "OllamaLlmClient se reemplaza por AiServiceClient sin tocar consumidores").

### Configuración aplicada
- **Dev local**: los 3 consumidores con `Ai:GatewayUrl: http://localhost:5005` en appsettings.Development (y se corrigió un gap: candidate/interview no tenían sección `Ai` — quedó completa).
- **Compose**: consumidores con `Ai__GatewayUrl: http://ai-service:8080` (DNS interno — la topología real del gateway); solo el ai-service mantiene `host.docker.internal` hacia Ollama.
- **Kubernetes**: consumidores con `Ai__GatewayUrl: http://ai-service` (DNS del cluster); kustomize renderiza OK.

## 3. Tests (7 nuevos)

- **Gateway endpoint (3)**: devuelve el contenido del LLM y los prompts llegan intactos; 401 sin token; 400 con prompts vacíos.
- **AiServiceLlmClient (3, HttpMessageHandler stub)**: postea los prompts y parsea el envelope; **propaga el header Authorization del usuario**; error del gateway → excepción con el status.
- **Live opt-in (1)**: `/api/llm/complete` contra Ollama real — verde en 8s.

## 4. Verificación

| Comando | Resultado |
|---|---|
| `dotnet build` | ✅ 0 warnings, 0 errores |
| `dotnet test` | ✅ **215/215** (148 unitarios + 67 integración) |
| `docker compose config` / `kubectl kustomize` | ✅ |
| Live gateway (Ollama real) | ✅ 8s |

## 5. Lo que el gateway habilita (siguientes pasos naturales, registrados)

- **Routing de modelos por tarea** (modelo chico para skills, grande para insights) — un solo lugar.
- **Logging de costos/latencia por feature** — un solo punto de observabilidad.
- **Fallback de proveedores** (Ollama caído → OpenAI) — una sola implementación.
- **Rate limiting de IA** — una sola política.
- Embeddings también podrían enrutarse por el gateway cuando haya un segundo consumidor de embeddings (hoy solo el ai-service los usa internamente).
