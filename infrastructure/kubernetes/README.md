# Kubernetes — AI Recruitment Platform

Manifiestos de la plataforma: **Kustomize** (`base/` + overlays `staging`/`production`),
Postgres en un StatefulSet (decisión de aprendizaje — en producción real, base
gestionada), un Job de migraciones por servicio (EF migrations bundle, ver
`docs/architecture.md` §9) y un **nginx Ingress como gateway único**.

## Estructura

```
kubernetes/
├── base/                    # recursos comunes (sin namespace, sin secretos)
│   ├── postgres/            # StatefulSet + Service + ConfigMap init-db
│   ├── auth-service.yaml    # Deployment + Service + Job de migración
│   ├── job-service.yaml     #   (idem para los 5 servicios)
│   ├── candidate-service.yaml
│   ├── company-service.yaml
│   ├── interview-service.yaml
│   ├── frontend.yaml        # Deployment + Service
│   └── ingress.yaml         # gateway: recruitment.local -> /api/* + frontend
├── overlays/
│   ├── staging/             # namespace recruitment-staging, tag latest
│   └── production/          # namespace recruitment, tag fijado por CD (SHA)
├── secrets/                 # cómo crear recruitment-secrets (NO versionar)
├── kind-config.yaml         # cluster local de práctica
└── README.md
```

## Puesta en marcha en kind (cluster local)

Prerequisitos: Docker, [kind](https://kind.sigs.k8s.io/), kubectl.

```bash
# 1. Cluster
kind create cluster --config kind-config.yaml

# 2. Ingress controller (el de kind, con el node-label del config)
kubectl apply -f https://raw.githubusercontent.com/kubernetes/ingress-nginx/controller-v1.12.1/deploy/static/provider/kind/deploy.yaml
kubectl wait --namespace ingress-nginx \
  --for=condition=ready pod \
  --selector=app.kubernetes.io/component=controller \
  --timeout=90s

# 3. DNS local
echo "127.0.0.1 recruitment.local" | sudo tee -a /etc/hosts   # Windows: C:\Windows\System32\drivers\etc\hosts

# 4. Secretos (una sola vez por namespace)
#    Ver secrets/README.md — requiere POSTGRES_PASSWORD, JWT_KEY (>=32 chars)
#    y los 5 connection strings.

# 5. Imágenes locales con el bundle de migraciones incluido
#    (las imágenes publicadas por cd.yml ya lo llevan; para kind sin GHCR,
#    construir local y cargar al cluster)
for svc in auth-service job-service candidate-service company-service interview-service; do
  docker build -f services/$svc/Dockerfile -t ghcr.io/CHANGE_ME/ai-recruitment/$svc:latest .
done
#    Frontend: build-args con la URL del gateway (mismo origen -> sin CORS)
docker build \
  --build-arg VITE_API_URL=http://recruitment.local/api \
  --build-arg VITE_JOBS_API_URL=http://recruitment.local/api \
  --build-arg VITE_CANDIDATES_API_URL=http://recruitment.local/api \
  --build-arg VITE_COMPANIES_API_URL=http://recruitment.local/api \
  --build-arg VITE_INTERVIEWS_API_URL=http://recruitment.local/api \
  -t ghcr.io/CHANGE_ME/ai-recruitment/frontend:latest frontend/web-app

for img in auth-service job-service candidate-service company-service interview-service frontend; do
  kind load docker-image ghcr.io/CHANGE_ME/ai-recruitment/$img:latest
done

# 6. Cambiar el placeholder del owner en el overlay
sed -i 's|CHANGE_ME|<tu-github-user>|' infrastructure/kubernetes/overlays/staging/kustomization.yaml

# 7. Aplicar
kubectl apply -k infrastructure/kubernetes/overlays/staging
```

## Orden de arranque y migraciones

`kubectl apply -k` crea todo en un paso y **no garantiza orden**. Lo que
ocurre y por qué es seguro:

1. Los **Jobs de migración** arrancan apenas Postgres está listo; aplican
   el esquema con `/app/migrate` (el bundle EF de cada imagen).
2. Los **Deployments** de los servicios pueden arrancar antes de que el
   esquema exista: sus `readinessProbe` (`/health/ready`, que incluye
   chequeo de Postgres) fallan y los pods se reinician hasta que el
   esquema está aplicado — se recuperan solos, sin intervención.

Verificación:

```bash
kubectl -n recruitment-staging get jobs                          # migraciones: COMPLETE
kubectl -n recruitment-staging logs job/auth-service-db-migrate  # log del bundle
kubectl -n recruitment-staging get pods                          # Deployments: 1/1 Ready
kubectl -n recruitment-staging port-forward svc/auth-service 5000:80 &
curl localhost:5000/health/ready
```

**Reaplicar migraciones** (los Jobs son inmutables — `kubectl apply` falla
si el Job ya existe con distinta especificación):

```bash
kubectl -n recruitment-staging delete job auth-service-db-migrate --ignore-not-found
kubectl apply -k infrastructure/kubernetes/overlays/staging
```

## El gateway (ingress)

El navegador solo habla con `http://recruitment.local`:

| Path | Destino |
|---|---|
| `/api/auth`, `/api/users` | auth-service |
| `/api/jobs` | job-service |
| `/api/candidates` | candidate-service |
| `/api/companies` | company-service |
| `/api/interviews` | interview-service |
| `/*` (catch-all) | frontend (SPA) |

Como frontend y APIs comparten origen, **CORS deja de ser necesario** en
este esquema (el valor `Cors__AllowedOrigins__0` se mantiene por si se
sirve el frontend desde otro origen).

## CD — despliegue automatizado (workflow `deploy.yml`)

Pipeline de despliegue (Fase 3): push a `main` → **staging** (automático),
tag `v*` → **production** (approval manual), o manual vía `workflow_dispatch`.

**Setup previo (una sola vez):**

1. **Secrets del repo** (Settings → Secrets and variables → Actions):
   - `KUBECONFIG_STAGING` — kubeconfig del cluster de staging completo (la
     salida de `kubectl config view --minify --flatten` con el contexto
     correcto, codificada como texto plano en el secret).
   - `KUBECONFIG_PRODUCTION` — idem para producción.
2. **Environments** (Settings → Environments):
   - `staging` — sin protection rules (deploy automático).
   - `production` — "Required reviewers" con las personas que aprueban.
3. **Pull de imágenes privadas** (si el paquete GHCR del repo es privado):
   ```bash
   kubectl create secret docker-registry ghcr-pull \
     -n <namespace> \
     --docker-server=ghcr.io \
     --docker-username=<github-user> \
     --docker-password=<PAT con read:packages>
   # y añadir imagePullSecrets: [{name: ghcr-pull}] a los Deployments
   ```

Qué hace cada corrida: renderiza el overlay con `kubectl kustomize`,
sustituye las imágenes al **SHA exacto del commit** (deploy reproducible;
rollback = redeploy del SHA anterior), borra los Jobs de migración
(inmutables), aplica y espera los `rollout status` de los 6 deployments.

## TLS + HSTS (2026-12-01)

El ingress tiene TLS y HSTS activos (HSTS solo tiene sentido detrás de TLS).
El secret `recruitment-tls` se crea UNA vez por namespace con un cert
autofirmado para el cluster de aprendizaje:

```bash
openssl req -x509 -nodes -days 365 -newkey rsa:2048 \
  -keyout tls.key -out tls.crt \
  -subj "/CN=recruitment.local"

kubectl create secret tls recruitment-tls \
  -n <namespace> \
  --cert=tls.crt --key=tls.key
```

El navegador advertirá el cert autofirmado (es el precio del aprendizaje
local); con un dominio real se usaría cert-manager + Let's Encrypt.

## Seed de datos demo (Job)

El seed corre como Job de Kubernetes (NO está en la kustomization base —
se aplica a demanda):

```bash
# La imagen se publica con el CD (seed-demo en la matriz) o se carga local:
docker build -f tools/SeedDemo/Dockerfile -t ghcr.io/<owner>/ai-recruitment/seed-demo:latest .
kind load docker-image ghcr.io/<owner>/ai-recruitment/seed-demo:latest

# Aplicar el job (requiere SEED_ADMIN_EMAIL/SEED_ADMIN_PASSWORD en el secret):
kubectl apply -f infrastructure/kubernetes/jobs/seed-demo-job.yaml -n <namespace>

# Ver el resultado:
kubectl logs job/seed-demo -n <namespace>
```

## Decisiones y límites conscientes (para aprendizaje)

- **Postgres en StatefulSet dentro del clúster**: simple y didáctico. En
  producción real usar una base gestionada (RDS/Cloud SQL) — el resto de
  los manifiestos no cambia (solo el Service/connection strings).
- **Secrets manuales** con `kubectl create secret`: suficiente para kind.
  Producción real: External Secrets Operator o Sealed Secrets.
- **Tag `:latest` en staging**: aceptable mientras staging sigue la punta
  de main. Producción: el CD fija tags SHA (ver overlay production).
- **Migraciones como Job aplicado con el resto**: suficiente para
  aprender. Evolución natural: Helm hooks o un orquestador (Argo CD).
- **Un solo nodo en kind**: los `PodDisruptionBudget`/anti-affinity y las
  réplicas >1 quedan para cuando haya un clúster real.
