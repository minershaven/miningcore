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

    /// <summary>
    /// Developer addresses by coin symbol. Not listed (no developer fee): ARRR, whose transparent
    /// addresses can't be paid from shielded payouts.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Addresses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["ABRS"] = "APL5jSXm4vZdTfRaWK8KcNdMkeu6PCZvRm",
        ["BCH2"] = "1CarNi8Ea3iRtXh87Rh47nz9i9wHmMSJrg",
        ["BTC"] = "bc1q5wtvguq8f762q8kmf8ew90fmqgq8wzugcanlew",
        ["BCH"] = "bitcoincash:qz3ed3rsqa8mfgq7mdyl9c4a8vpqqact3qy9fq42xq",
        ["ETC"] = "0x02F4D44dd10707134C327Eb54af25371E6b9CCC9",
        ["XMR"] = "83t5jMGAd1TJ7TWWKgKeugbCCvTRNeSvmbdQX65SyGSbLAXQpZa635oHjPsEXmtCvLCoZMRNLjgzHVR8kS9gEeBrPuvofJB",
        ["BSV"] = "1M5gQ8cBMt1qYvUe9sTQwqnSveADgC6BMf",
        ["BTC1"] = "142sRJfZmVLSg21gJjZrPefaXUnz9RSYvU",
        ["DASH"] = "XfxtcQ2Cy7h1GSbaXgqdvC68gbSx9Tq6G5",
        ["DGB"] = "DGiCzYeifUgssFvYrqCeB837F8qnNWinwJ",
        ["DINGO"] = "DNaFy3v1NxsEA1z49zd7oEEVaT4RCziRJ7",
        ["DOGE"] = "DBbphgsmNfoEFgwgGNmTu9f5fS1wQjBAcD",
        ["ERG"] = "9f9ZHmns4QXpBJMvvGKPPfAE7bzALUw4PpWQLG2w4k36Sw5eVw2",
        ["EVR"] = "EV9tvWhsi8xBJMdGJ2SRrz7cRuP1U15TJF",
        ["FIRO"] = "aJeARzGqsmjL6v7vCcwkE9CXd5EqGxBnV1",
        ["FPOW"] = "FseVxFXB47UwCgH3gPdxGTNqmC9qsBYdzC",
        ["KAS"] = "kaspa:qpgytnqezy0tyxtpjfcgewx3l7yxgr4zlm8r07a2nefnp8s78r0fx47227pyq",
        ["LTC"] = "ltc1qtea0295v7vpz6zjpyy4md05du8x069e7xcqaxj",
        ["NORTH"] = "north1za3mvf9qjy27xcw6u20vg0e60akt7g7xcmyh5p2ge6q936dv3mezqey0s07",
        ["PEP"] = "PswoLacQnuRad4e65hqrwb8nELSuvc2Z1f",
        ["PRL"] = "prl1p452xtmqawkthddjpz55jdadkzykqf7pnlfwtwpcxdjmvuvd869hqcweyld",
        ["QRL"] = "Q01060085ef725491a30a63cdd9d3ae52cc11ef7f35dc8721779b7b4ce785b308986290edb56f5b",
        ["QTC"] = "qzqBDrirxC9y8AmPUx8CreWKhJ8mT8EGxYV7b4APHZBx138dk",
        ["RXD"] = "14Go7EXFrSXDoQCo7zmtURrDNYhu3eRnaN",
        ["RVN"] = "RPNk54Fk17yCCgL29LUAxU2Fu4GUE3mPTb",
        ["SOQ"] = "sq1p79tdfwv3x6xsz3p3lmx40wwlkwfsx9t0fh36eycx43y2n9mjxzzq2v0l9a",
        ["VRSC"] = "RLQRnyRXCLF1yRJPjsCjLduNrcskU9LKFF",
        ["WEC"] = "W1d932Se9ouy67kH5jwzdC3bJnSN3REPpyD",
        ["XBTC"] = "15X1HLqR3b5YJSRGmPf2XdmDezi63mFzDn",
        ["XEC"] = "ecash:qzmdk9sjh0k9csj0lgaz2kq6r6cfexd2gvfpsrnzgt",
        ["ZANO"] = "ZxC6oSspTSvh3LGMwKwSwjcrrMokfK1UwHyW9N2tBM9V7ynwYJ28aeJgdNUjUmeRfFQSWtVGPiyuKd7e9vzQJBiv2sgivyeeb",
        ["ZEC"] = "t1NdRHK3GrQu4qTitViMuhwwdo8UqwWumjA",
        ["ZKAS"] = "zkas:py72yygc0kfqlyak44jl39t9en93hrpvqxmwltlazfssuwp8xejjv59dz3rn0hqrmncs8dcmm6snwlm",
    };

    /// <summary>
    /// Symbols that more than one coin in coins.json uses: the address only applies to the coin with this
    /// coins.json key (e.g. XMR is also Bonero's symbol).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> OnlyForCoin = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["XMR"] = "monero",
    };

    /// <summary>The developer address for a pool's coin, or null when the coin has none.</summary>
    public static string AddressFor(string symbol, string coinId = null)
    {
        if(string.IsNullOrEmpty(symbol) || !Addresses.TryGetValue(symbol, out var a))
            return null;

        if(OnlyForCoin.TryGetValue(symbol, out var only) && !string.Equals(only, coinId, StringComparison.OrdinalIgnoreCase))
            return null;

        return a;
    }

    /// <summary>The developer fee share of a block reward.</summary>
    public static decimal AmountOf(decimal blockReward) => blockReward * (Percent / 100m);
}
