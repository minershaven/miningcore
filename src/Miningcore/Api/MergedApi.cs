using System.Collections.Concurrent;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Miningcore.Api.Extensions;
using Miningcore.Configuration;
using Miningcore.Mining;
using Miningcore.Persistence;
using Miningcore.Persistence.Repositories;
using NLog;

namespace Miningcore.Api;

public static class MergedApi
{
    private static readonly ILogger logger = LogManager.GetCurrentClassLogger();

    public static void MapMergedApi(this RouteGroupBuilder api)
    {
        api.MapGet("/merged/stats", async (
            [FromServices] ClusterConfig clusterConfig,
            [FromServices] IConnectionFactory cf,
            [FromServices] IStatsRepository statsRepo,
            [FromServices] IBlockRepository blocksRepo,
            [FromServices] IMapper mapper,
            [FromServices] ConcurrentDictionary<string, IMiningPool> pools,
            HttpContext httpContext) =>
        {
            var ct = httpContext.RequestAborted;

            var perPool = await Task.WhenAll(clusterConfig.Pools.Where(x => x.Enabled).Select(async config =>
            {
                try
                {
                    var stats = await cf.Run(con => statsRepo.GetLastPoolStatsAsync(con, config.Id, ct));
                    pools.TryGetValue(config.Id, out var pool);
                    var info = config.ToPoolInfo(mapper, stats, pool, clusterConfig.Proxied);

                    return new
                    {
                        poolId = config.Id,
                        coin = info.Coin?.Type,
                        hashrate = info.PoolStats?.PoolHashrate ?? 0,
                        miners = info.PoolStats?.ConnectedMiners ?? 0,
                        workers = info.PoolStats?.ConnectedWorkers ?? 0,
                        totalPaid = await cf.Run(con => statsRepo.GetTotalPoolPaymentsAsync(con, config.Id, ct)),
                        totalBlocks = await cf.Run(con => blocksRepo.GetPoolBlockCountAsync(con, config.Id, ct)),
                        confirmedBlocks = await cf.Run(con => blocksRepo.GetTotalConfirmedBlocksAsync(con, config.Id, ct)),
                        pendingBlocks = await cf.Run(con => blocksRepo.GetTotalPendingBlocksAsync(con, config.Id, ct))
                    };
                }
                catch(Exception ex)
                {
                    logger.Error(() => $"merged stats: pool {config.Id}: {ex.Message}");
                    return null;
                }
            }));

            var rows = perPool.Where(x => x != null).ToArray();

            return Results.Json(new
            {
                poolCount = rows.Length,
                totalMiners = rows.Sum(x => x.miners),
                totalWorkers = rows.Sum(x => x.workers),
                totalBlocks = rows.Sum(x => (long) x.totalBlocks),
                totalConfirmedBlocks = rows.Sum(x => (long) x.confirmedBlocks),
                totalPendingBlocks = rows.Sum(x => (long) x.pendingBlocks),
                pools = rows
            });
        });
    }
}
