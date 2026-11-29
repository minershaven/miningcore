using System;
using System.Collections.Concurrent;
using System.Data;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Miningcore.Api;
using Miningcore.Blockchain;
using Miningcore.Configuration;
using Miningcore.Mining;
using Miningcore.Persistence;
using Miningcore.Persistence.Model.Projections;
using Miningcore.Persistence.Repositories;
using Newtonsoft.Json;
using NSubstitute;
using Xunit;
using PoolStats = Miningcore.Persistence.Model.PoolStats;

namespace Miningcore.Tests.Api;

public class MergedMiningEndpointsTests
{
    [Fact]
    public async Task BothRoutesReturnOnlyPublicAuxStats()
    {
        var config = JsonConvert.DeserializeObject<ClusterConfig>("""
            {"pools":[
              {"id":"ltc","coin":"litecoin","enabled":true,"extra":{"enabled":true,"auxDaemons":[
                {"host":"private-rpc","port":22555,"user":"rpc-user","password":"rpc-secret","chainId":98},
                {"poolId":"doge","chainId":98},
                {"poolId":"other","chainId":99}]}},
              {"id":"doge","coin":"dogecoin","enabled":true,"daemons":[{"host":"PRIVATE-RPC","port":22555}]},
              {"id":"other","coin":"othercoin","enabled":true}
            ]}
            """);
        var connection = Substitute.For<IDbConnection>();
        var cf = Substitute.For<IConnectionFactory>();
        cf.OpenConnectionAsync().Returns(connection);
        var blocks = Substitute.For<IBlockRepository>();
        var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        blocks.GetMergedBlockSummariesAsync(connection,
            Arg.Is<string[]>(ids => ids.Length == 2 && ids[0] == "doge" && ids[1] == "other"),
            Arg.Any<CancellationToken>()).Returns(new[]
        {
            new MergedBlockSummary
            {
                PoolId = "doge",
                TotalConfirmedBlocks = 3,
                TotalPendingBlocks = 2,
                TotalOrphanedBlocks = 1,
                LastMergedBlockTime = time
            }
        });
        var stats = Substitute.For<IStatsRepository>();
        stats.GetLastPoolStatsAsync(connection, "doge", Arg.Any<CancellationToken>()).Returns(
            new PoolStats { BlockHeight = 100, NetworkDifficulty = 1800.5, NetworkHashrate = 5000 });
        stats.GetTotalPoolPaymentsAsync(connection, "doge", Arg.Any<CancellationToken>()).Returns(120.5m);
        var otherPool = Substitute.For<IMiningPool>();
        otherPool.NetworkStats.Returns(new BlockchainStats { BlockHeight = 200, NetworkDifficulty = 400.5 });
        var pools = new ConcurrentDictionary<string, IMiningPool>();
        pools.TryAdd("other", otherPool);

        await using var app = await StartApiAsync(config, cf, blocks, stats, pools);
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(app.Urls)) };
        var json = await client.GetStringAsync("/api/pools/ltc/merged");
        Assert.DoesNotContain("private-rpc", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rpc-user", json);
        Assert.DoesNotContain("rpc-secret", json);
        using var detail = JsonDocument.Parse(json);
        Assert.Equal("ltc", detail.RootElement.GetProperty("parentPoolId").GetString());
        var aux = detail.RootElement.GetProperty("auxChains");
        Assert.Equal(2, aux.GetArrayLength());
        var doge = aux[0];
        Assert.Equal("dogecoin", doge.GetProperty("coin").GetString());
        Assert.Equal(98, doge.GetProperty("chainId").GetInt32());
        Assert.Equal(3L, doge.GetProperty("totalConfirmedBlocks").GetInt64());
        Assert.Equal(2L, doge.GetProperty("totalPendingBlocks").GetInt64());
        Assert.Equal(1L, doge.GetProperty("totalOrphanedBlocks").GetInt64());
        Assert.Equal(time, doge.GetProperty("lastMergedBlockTime").GetDateTime());
        Assert.Equal(100L, doge.GetProperty("networkStats").GetProperty("blockHeight").GetInt64());
        Assert.Equal(120.5m, doge.GetProperty("totalPoolPaid").GetDecimal());
        var other = aux[1];
        Assert.Equal(0L, other.GetProperty("totalConfirmedBlocks").GetInt64());
        Assert.Equal(JsonValueKind.Null, other.GetProperty("lastMergedBlockTime").ValueKind);
        Assert.Equal(200L, other.GetProperty("networkStats").GetProperty("blockHeight").GetInt64());

        using var cluster = JsonDocument.Parse(await client.GetStringAsync("/api/merged"));
        Assert.Equal(json, Assert.Single(cluster.RootElement.EnumerateArray()).GetRawText());
    }

    [Fact]
    public async Task UnresolvedAuxPoolsReturnEmptyWithoutOpeningDatabase()
    {
        var config = JsonConvert.DeserializeObject<ClusterConfig>("""
            {"pools":[
              {"id":"parent","enabled":true,"extra":{"enabled":true,"auxDaemons":[
                {"host":"duplicate","port":22555},{"poolId":"disabled"},{"poolId":"parent"},{"poolId":"missing"}]}},
              {"id":"first","enabled":true,"daemons":[{"host":"duplicate","port":22555}]},
              {"id":"second","enabled":true,"daemons":[{"host":"duplicate","port":22555}]},
              {"id":"disabled","enabled":false}
            ]}
            """);
        var cf = Substitute.For<IConnectionFactory>();
        await using var app = await StartApiAsync(config, cf, Substitute.For<IBlockRepository>(),
            Substitute.For<IStatsRepository>(), new());
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(app.Urls)) };

        Assert.Equal("[]", await client.GetStringAsync("/api/merged"));
        using var parent = JsonDocument.Parse(await client.GetStringAsync("/api/pools/parent/merged"));
        Assert.Equal(0, parent.RootElement.GetProperty("auxChains").GetArrayLength());
        using var disabled = await client.GetAsync("/api/pools/disabled/merged");
        using var unknown = await client.GetAsync("/api/pools/missing/merged");
        Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        await cf.DidNotReceive().OpenConnectionAsync();
    }

    private static async Task<WebApplication> StartApiAsync(ClusterConfig config, IConnectionFactory cf,
        IBlockRepository blocks, IStatsRepository stats, ConcurrentDictionary<string, IMiningPool> pools)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(config);
        builder.Services.AddSingleton(cf);
        builder.Services.AddSingleton(blocks);
        builder.Services.AddSingleton(stats);
        builder.Services.AddSingleton(pools);
        var app = builder.Build();
        MergedMiningEndpoints.Map(app.MapGroup("/api"));
        await app.StartAsync();
        return app;
    }
}
