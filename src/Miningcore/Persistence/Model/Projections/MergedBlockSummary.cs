namespace Miningcore.Persistence.Model.Projections;

public class MergedBlockSummary
{
    public string PoolId { get; set; }
    public long TotalConfirmedBlocks { get; set; }
    public long TotalPendingBlocks { get; set; }
    public long TotalOrphanedBlocks { get; set; }
    public DateTime? LastMergedBlockTime { get; set; }
}
