# Dimensiones de los embeddings

## Contexto

En la **Etapa 5 de la IA** se utiliza el modelo `nomic-embed-text` para convertir textos en vectores de **768 dimensiones**.

La dimensión está definida en:

- `services/ai-service/src/AiService.Domain/Entities/DocumentEmbedding.cs`
- Constante: `public const int Dimensions = 768;`

También se usa en la configuración de PostgreSQL/pgvector:

- Columna `vector(768)` en `DocumentEmbeddings`
- Migración: `services/ai-service/src/AiService.Infrastructure/Migrations/20261127184138_InitialAiService.cs`
- Conversión entre `float[]` y `Pgvector.Vector`: `services/ai-service/src/AiService.Infrastructure/Persistence/Configurations/DocumentEmbeddingConfiguration.cs`

## Qué significa

Una dimensión es una posición dentro del vector producido por el modelo. `768 dimensiones` significa que cada texto se representa mediante una lista de 768 números:

```text
Texto
  ↓
nomic-embed-text
  ↓
[0.031, -0.184, 0.552, ... 768 números]
```

Cada número es una coordenada que representa patrones aprendidos del lenguaje. Los vectores similares indican textos con significado parecido. Las dimensiones individuales no tienen una interpretación humana directa y no corresponden a palabras concretas.

## Flujo resumido

1. El frontend envía candidatos o una consulta textual al `ai-service`.
2. `OllamaEmbeddingClient` envía el texto a Ollama mediante `/api/embed`.
3. Ollama utiliza `nomic-embed-text` y devuelve un vector de 768 números.
4. El vector se guarda en PostgreSQL con pgvector.
5. Para buscar, se genera un vector para la consulta.
6. pgvector compara ambos vectores con distancia/similitud coseno y devuelve los resultados más cercanos.

## Implementación principal

- Cliente de embeddings: `services/ai-service/src/AiService.Infrastructure/Services/OllamaEmbeddingClient.cs`
- Configuración del modelo: `building-blocks/BuildingBlocks.Application/Abstractions/AI/AiOptions.cs`
- Indexación: `services/ai-service/src/AiService.Application/Features/Search/IndexDocuments/IndexDocumentsHandler.cs`
- Búsqueda: `services/ai-service/src/AiService.Application/Features/Search/SearchCandidates/SearchDocumentsHandler.cs`
- Consulta pgvector: `services/ai-service/src/AiService.Infrastructure/Persistence/Repositories/SearchRepository.cs`
- Pantalla de usuario: `frontend/web-app/src/features/search/pages/SemanticSearchPage.tsx`

## Contexto para una IA gráfica

Explica visualmente qué es una dimensión en un embedding de 768 posiciones, por qué textos parecidos producen vectores cercanos y cómo se realiza la búsqueda semántica.

Incluye un diagrama simple de este flujo:

```text
Texto → Ollama/nomic-embed-text → vector 768D
                                         ↓
Vector de consulta → similitud coseno → ranking de candidatos
```
