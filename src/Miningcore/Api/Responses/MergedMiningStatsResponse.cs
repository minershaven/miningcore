namespace Miningcore.Api.Responses;

public record MergedMiningStatsResponse(string ParentPoolId, MergedMiningAuxChainStats[] AuxChains);

public record MergedMiningAuxChainStats(string PoolId, string Coin, int? ChainId,
    long TotalConfirmedBlocks, long TotalPendingBlocks, long TotalOrphanedBlocks,
    DateTime? LastMergedBlockTime, MergedMiningNetworkStats NetworkStats, decimal TotalPoolPaid);

public record MergedMiningNetworkStats(ulong BlockHeight, double NetworkDifficulty, double NetworkHashrate);
