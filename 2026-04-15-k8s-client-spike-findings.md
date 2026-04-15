# K8s Client Spike Findings

**Date:** 2026-04-15  
**Cluster:** minikube (local, self-hosted equivalent)  
**Runtime:** .NET 10, KubernetesClient 13.0.1

---

## Results

| # | Question | Result | Notes |
|---|----------|--------|-------|
| 1 | `InClusterConfig()` works in .NET 10 | ✅ PASS | Connected immediately, no auth errors, no extra setup required |
| 2 | `ListNamespacedPodAsync` with label selector discovers all pods | ✅ PASS | Both replicas discovered correctly via `app=data-migration-processor` |
| 3 | Pod IPs reachable from another pod (same namespace) | ✅ PASS | Direct calls to `10.244.2.189` and `10.244.2.188` succeeded |
| 4 | Headless K8s Service required | ✅ NO | Raw pod IP sufficient — no Service of any kind needed |
| 5 | Pod IP changes handled correctly on restart | ✅ PASS | Deleted pod replaced with new name (`q22hv`) and new IP (`10.244.2.190`); picked up automatically on next discovery cycle |

---

## Observations

- `KubernetesClient 13.0.0` does not exist on NuGet; `13.0.1` was resolved (no functional difference).
- Stop/poll/start cycle completed cleanly within a single 30s window on both validation runs.
- Pod restart during an active cycle does not cause errors — the stale pod simply disappears from the next `ListNamespacedPodAsync` response and the new pod (with new IP) appears. No special handling required in the management service.
- `InClusterConfig()` requires no configuration beyond the standard `serviceAccountName` on the pod spec and a `Role`/`RoleBinding` granting `get`/`list` on `pods`.

---

## Impact on Prerequisites V3

Tasks 3–5 in `docs/plans/2026-04-15-prerequisites-v3-k8s-processor-control.md` can proceed as written. No changes to the approach required.

Specific confirmations:
- `KubernetesClientConfiguration.InClusterConfig()` → use as-is in management service DI registration
- `ListNamespacedPodAsync(ns, labelSelector: "app=data-migration-processor")` → confirmed working
- Direct pod IP calls (`http://{podIP}:8081/`) → no headless Service, no K8s Service of any kind needed
- RBAC: `Role` with `get`/`list` on `pods` + `RoleBinding` to the management service service account is sufficient
