using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Miningcore.Api.Responses;
using Miningcore.Configuration;
using Miningcore.Extensions;
using Miningcore.Mining;
using Miningcore.Persistence;
using Miningcore.Persistence.Model.Projections;
using Miningcore.Persistence.Repositories;

namespace Miningcore.Api;

public static class MergedMiningEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/merged", async (
            [FromServices] ClusterConfig config,
            [FromServices] IConnectionFactory cf,
            [FromServices] IBlockRepository blocksRepo,
            [FromServices] IStatsRepository statsRepo,
            [FromServices] ConcurrentDictionary<string, IMiningPool> pools,
            CancellationToken ct) =>
        {
            var enabled = config.Pools.Where(x => x.Enabled).ToArray();
            var parents = enabled.Select(pool => (Pool: pool, Aux: ResolveAuxChains(pool, enabled)))
                .Where(x => x.Aux.Length != 0)
                .ToArray();

            var stats = await LoadStatsAsync(parents.SelectMany(x => x.Aux), cf, blocksRepo, statsRepo, pools, ct);
            return parents.Select(x => CreateResponse(x.Pool.Id, x.Aux, stats)).ToArray();
        });

        api.MapGet("/pools/{poolId}/merged", async Task<Results<Ok<MergedMiningStatsResponse>, NotFound>> (
            string poolId,
            [FromServices] ClusterConfig config,
            [FromServices] IConnectionFactory cf,
            [FromServices] IBlockRepository blocksRepo,
            [FromServices] IStatsRepository statsRepo,
            [FromServices] ConcurrentDictionary<string, IMiningPool> pools,
            CancellationToken ct) =>
        {
            var enabled = config.Pools.Where(x => x.Enabled).ToArray();
            var parent = enabled.FirstOrDefault(x => x.Id == poolId);
            if(parent == null)
                return TypedResults.NotFound();

            var aux = ResolveAuxChains(parent, enabled);
            var stats = await LoadStatsAsync(aux, cf, blocksRepo, statsRepo, pools, ct);
            return TypedResults.Ok(CreateResponse(parent.Id, aux, stats));
        });
    }

    private static AuxChain[] ResolveAuxChains(PoolConfig parent, PoolConfig[] enabledPools)
    {
        var config = parent.Extra.SafeExtensionDataAs<AuxConfig>("extra");
        if(config is not { Enabled: true, AuxDaemons: not null })
            return [];

        var result = new Dictionary<string, AuxChain>(StringComparer.Ordinal);
        foreach(var daemon in config.AuxDaemons)
        {
            if(daemon == null)
                continue;

            var candidates = enabledPools.Where(x => x.Enabled && x.Id != parent.Id);
            PoolConfig aux;
            if(!string.IsNullOrWhiteSpace(daemon.PoolId))
                aux = candidates.FirstOrDefault(x => x.Id == daemon.PoolId);
            else if(!string.IsNullOrWhiteSpace(daemon.Host) && daemon.Port > 0)
            {
                var matches = candidates.Where(x => x.Daemons?.Any(endpoint => endpoint != null &&
                    endpoint.Port == daemon.Port && string.Equals(endpoint.Host, daemon.Host, StringComparison.OrdinalIgnoreCase)) == true)
                    .Take(2).ToArray();
                aux = matches.Length == 1 ? matches[0] : null;
            }
            else
                continue;

            if(aux != null)
                result.TryAdd(aux.Id, new AuxChain(aux.Id, aux.Coin, daemon.ChainId));
        }

        return result.Values.ToArray();
    }

    private static async Task<Dictionary<string, AuxPoolStats>> LoadStatsAsync(IEnumerable<AuxChain> aux,
        IConnectionFactory cf, IBlockRepository blocksRepo, IStatsRepository statsRepo,
        ConcurrentDictionary<string, IMiningPool> pools, CancellationToken ct)
    {
        var poolIds = aux.Select(x => x.PoolId).Distinct(StringComparer.Ordinal).ToArray();
        var result = new Dictionary<string, AuxPoolStats>(StringComparer.Ordinal);
        if(poolIds.Length == 0)
            return result;

        return await cf.Run(async con =>
        {
            var summaries = (await blocksRepo.GetMergedBlockSummariesAsync(con, poolIds, ct))
                .ToDictionary(x => x.PoolId, StringComparer.Ordinal);

            foreach(var id in poolIds)
            {
                pools.TryGetValue(id, out var pool);
                var live = pool?.NetworkStats;
                MergedMiningNetworkStats network = null;
                if(live is { BlockHeight: > 0 })
                    network = new(live.BlockHeight, live.NetworkDifficulty, live.NetworkHashrate);
                else
                {
                    var stored = await statsRepo.GetLastPoolStatsAsync(con, id, ct);
                    if(stored is { BlockHeight: > 0 })
                        network = new((ulong) stored.BlockHeight, stored.NetworkDifficulty, stored.NetworkHashrate);
                }

                summaries.TryGetValue(id, out var blocks);
                var paid = await statsRepo.GetTotalPoolPaymentsAsync(con, id, ct);
                result.Add(id, new AuxPoolStats(blocks, network, paid));
            }

            return result;
        });
    }

    private static MergedMiningStatsResponse CreateResponse(string parentPoolId, AuxChain[] aux,
        Dictionary<string, AuxPoolStats> stats) =>
        new(parentPoolId, aux.Select(chain =>
        {
            var stat = stats[chain.PoolId];
            return new MergedMiningAuxChainStats(chain.PoolId, chain.Coin, chain.ChainId,
                stat.Blocks?.TotalConfirmedBlocks ?? 0, stat.Blocks?.TotalPendingBlocks ?? 0,
                stat.Blocks?.TotalOrphanedBlocks ?? 0, stat.Blocks?.LastMergedBlockTime,
                stat.Network, stat.TotalPoolPaid);
        }).ToArray());

    private record AuxChain(string PoolId, string Coin, int? ChainId);

    private record AuxPoolStats(MergedBlockSummary Blocks, MergedMiningNetworkStats Network, decimal TotalPoolPaid);

    private sealed class AuxConfig
    {
        public bool Enabled { get; set; }
        public AuxDaemon[] AuxDaemons { get; set; }
    }

    private sealed class AuxDaemon
    {
        public string PoolId { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public int? ChainId { get; set; }
    }
}
