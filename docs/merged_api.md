+These routes report existing AuxPoW data. They do not enable merged mining, call aux
<<<<<<< HEAD
+daemons, or change how blocks or payments are recorded. Existing routes and responses
+are unchanged.
+
+| Route | Response |
+| --- | --- |
+| `GET /api/merged` | Array of enabled parent pools with at least one resolved aux pool. Returns `[]` if none are configured. |
+| `GET /api/pools/{poolId}/merged` | A parent summary with `parentPoolId` and `auxChains`. An enabled pool without resolved aux chains returns an empty `auxChains` array. Unknown or disabled pools return `404`. |
+
+Each aux chain includes `poolId`, `coin`, `chainId` (if configured), counts for
+confirmed, pending and orphaned merged blocks, `lastMergedBlockTime` (if present),
+`networkStats` (height, difficulty and hashrate, if available), and `totalPoolPaid`.
+
+## How data is matched
+
+The parent pool must have `extra.enabled: true` and entries under `extra.auxDaemons`.
+Use `poolId` on an aux daemon entry to identify the enabled aux pool explicitly.   
+Without `poolId`, the daemon's `host` and `port` must match exactly one enabled aux
+pool, other than the parent. Missing, disabled and ambiguous matches are skipped.
+Daemon connection details and credentials are never included in these responses.
+
+Block counts and times only include rows stored under the aux pool ID with
+`source = 'merged'`. Those rows do not identify the parent, so the same aux pool
+linked from multiple parents shows the same aux-pool totals under each. Payments
+are also recorded at pool level: `totalPoolPaid` includes both direct and merged
+payouts in that aux pool's currency. Do not add it across currencies or count a
+shared aux pool more than once.
=======

