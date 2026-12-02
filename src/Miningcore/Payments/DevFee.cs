namespace Miningcore.Payments;

/// <summary>
/// Developer fee: 0.25% of every confirmed block reward, credited to the maintainer's address for the
/// pool's coin (on top of the pool's own fee recipients) and paid out by the pool's normal payouts like
/// any other balance. Coins without a developer address below pay no developer fee.
/// See README.md ("Developer fee").
/// </summary>
public static class DevFee
{
    public const decimal Percent = 0.25m;

    /// <summary>Developer addresses by coin symbol (upper case).</summary>
    public static readonly IReadOnlyDictionary<string, string> Addresses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["QRL"] = "Q01060085ef725491a30a63cdd9d3ae52cc11ef7f35dc8721779b7b4ce785b308986290edb56f5b",
        ["QTC"] = "qzqBDrirxC9y8AmPUx8CreWKhJ8mT8EGxYV7b4APHZBx138dk",
        ["ABRS"] = "APL5jSXm4vZdTfRaWK8KcNdMkeu6PCZvRm",
        ["RVN"] = "RPNk54Fk17yCCgL29LUAxU2Fu4GUE3mPTb",
        ["FIRO"] = "aJeARzGqsmjL6v7vCcwkE9CXd5EqGxBnV1",
        ["PRL"] = "prl1p452xtmqawkthddjpz55jdadkzykqf7pnlfwtwpcxdjmvuvd869hqcweyld",
        ["DGB"] = "DGiCzYeifUgssFvYrqCeB837F8qnNWinwJ",
        ["ERG"] = "9fUPRxJEzXGsNQDjT95NU9P2EZf4PXE3xFsE2SAzydMsKGKD6iM",
        ["NORTH"] = "north1za3mvf9qjy27xcw6u20vg0e60akt7g7xcmyh5p2ge6q936dv3mezqey0s07",
        ["XBTC"] = "15X1HLqR3b5YJSRGmPf2XdmDezi63mFzDn",
        ["ZANO"] = "ZxC6oSspTSvh3LGMwKwSwjcrrMokfK1UwHyW9N2tBM9V7ynwYJ28aeJgdNUjUmeRfFQSWtVGPiyuKd7e9vzQJBiv2sgivyeeb",
    };

    /// <summary>The developer address for a coin, or null when the coin has none.</summary>
    public static string AddressFor(string symbol) =>
        !string.IsNullOrEmpty(symbol) && Addresses.TryGetValue(symbol, out var a) ? a : null;

    /// <summary>The developer fee share of a block reward.</summary>
    public static decimal AmountOf(decimal blockReward) => blockReward * (Percent / 100m);
}
