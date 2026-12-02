using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Miningcore.Configuration;
using Miningcore.Payments;
using Miningcore.Persistence.Model;
using Miningcore.Persistence.Repositories;
using NSubstitute;
using Xunit;

namespace Miningcore.Tests.Payments;

public class DevFeeTests
{
    private class Handler : PayoutHandlerBase
    {
        private readonly bool? valid;

        public Handler(IBalanceRepository balances, string symbol, bool? valid, params RewardRecipient[] recipients) : base(
            Substitute.For<Miningcore.Persistence.IConnectionFactory>(), Substitute.For<AutoMapper.IMapper>(),
            Substitute.For<IShareRepository>(), Substitute.For<IBlockRepository>(), balances,
            Substitute.For<IPaymentRepository>(), Substitute.For<Miningcore.Time.IMasterClock>(), Substitute.For<Miningcore.Messaging.IMessageBus>())
        {
            this.valid = valid;
            logger = NLog.LogManager.GetLogger("test");
            poolConfig = new PoolConfig
            {
                Id = "test", Address = "pooladdress",
                Template = new BitcoinTemplate { Symbol = symbol, Name = symbol },
                RewardRecipients = recipients,
                PaymentProcessing = new PoolPaymentProcessingConfig { Enabled = true, MinimumPayment = 1 }
            };
        }

        protected override string LogCategory => "test";
        protected override Task<bool?> CheckDevFeeAddressAsync(string address, CancellationToken ct) => Task.FromResult(valid);
    }

    private static Block NewBlock() => new() { PoolId = "test", BlockHeight = 100, Reward = 1000m };

    [Fact]
    public void Quarter_Percent()
    {
        Assert.Equal(0.25m, DevFee.Percent);
        Assert.Equal(2.5m, DevFee.AmountOf(1000m));
        Assert.Equal(DevFee.Addresses["RVN"], DevFee.AddressFor("rvn"));
        Assert.Null(DevFee.AddressFor("NOSUCHCOIN"));
        Assert.Null(DevFee.AddressFor(null));
        // XMR is also Bonero's symbol: only Monero pools pay it
        Assert.Equal(DevFee.Addresses["XMR"], DevFee.AddressFor("XMR", "monero"));
        Assert.Null(DevFee.AddressFor("XMR", "bonero"));
        Assert.Null(DevFee.AddressFor("XMR"));
    }

    [Fact]
    public async Task Credits_Dev_Fee_After_Pool_Fee()
    {
        var balances = Substitute.For<IBalanceRepository>();
        var h = new Handler(balances, "RVN", true, new RewardRecipient { Address = "operator", Percentage = 1 });

        var remaining = await h.UpdateBlockRewardBalancesAsync(null, null, null, NewBlock(), CancellationToken.None);

        Assert.Equal(1000m - 10m - 2.5m, remaining);
        await balances.Received(1).AddAmountAsync(Arg.Any<IDbConnection>(), Arg.Any<IDbTransaction>(), "test", "operator", 10m, Arg.Any<string>());
        await balances.Received(1).AddAmountAsync(Arg.Any<IDbConnection>(), Arg.Any<IDbTransaction>(), "test", DevFee.Addresses["RVN"], 2.5m, Arg.Is<string>(s => s.Contains("Developer fee")));
    }

    [Fact]
    public async Task No_Dev_Fee_Without_Address()
    {
        var balances = Substitute.For<IBalanceRepository>();
        var h = new Handler(balances, "NOSUCHCOIN", true);

        Assert.Equal(1000m, await h.UpdateBlockRewardBalancesAsync(null, null, null, NewBlock(), CancellationToken.None));
        await balances.DidNotReceiveWithAnyArgs().AddAmountAsync(default, default, default, default, default, default);
    }

    [Theory]
    [InlineData(false)] // the node rejects the address (e.g. testnet)
    [InlineData(null)]  // the node could not be asked right now
    public async Task No_Dev_Fee_When_Address_Not_Valid_On_Chain(bool? valid)
    {
        var balances = Substitute.For<IBalanceRepository>();
        var h = new Handler(balances, "RVN", valid);

        Assert.Equal(1000m, await h.UpdateBlockRewardBalancesAsync(null, null, null, NewBlock(), CancellationToken.None));
        await balances.DidNotReceiveWithAnyArgs().AddAmountAsync(default, default, default, default, default, default);
    }
}
