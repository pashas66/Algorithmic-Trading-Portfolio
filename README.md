# Algorithmic trading portfolio

I’m Alex Shindman. I’ve traded independently since 1999 and built trading strategies since 2018. I work with C# and NinjaScript in NinjaTrader 8 and develop strategies and chart studies in thinkScript for thinkorswim.

These three C# examples show how I measure changes in the order book, turn a chart pattern into an entry rule, and translate a dollar risk budget into ticks. **Start with the [order flow test](OrderFlow/OfiEngineSelfTest.cs#L11-L29)** to run a small example without a brokerage account, a data feed or NinjaTrader.

## Order flow imbalance

[Calculation](OrderFlow/OfiEngine.cs#L139-L151) · [Rolling features](OrderFlow/OfiEngine.cs#L194-L223) · [Test cases](OrderFlow/OfiEngineSelfTest.cs)

How can the balance of displayed orders change when the best bid and ask stay at the same prices? The first test takes two snapshots 500 milliseconds apart.

| Displayed size | First snapshot | Second snapshot | Contribution to imbalance |
|---|---:|---:|---:|
| Bid at 100 | 50 | 60 | +10 |
| Ask at 101 | 40 | 35 | +5 |
| **Raw imbalance** | | | **+15** |

The bid gained 10 units and the ask lost 5. Both changes increase the imbalance. This measures changes in displayed liquidity. It cannot tell us whether the 5 units disappeared through cancellations or trades.

The engine also calculates one-, two- and five-second totals. The tests cover price changes, logarithmic scaling, repeatability, regression slope and a shift across multiple book levels.

### Run the self-test

Open a fresh PowerShell 7 session in the root of this repository and run both lines.

```powershell
Add-Type -Path ./OrderFlow/OfiEngine.cs, ./OrderFlow/OfiEngineSelfTest.cs
[NinjaTrader.NinjaScript.Strategies.OfiEngineSelfTest]::RunSelfTest()
```

The expected result is `OFI_SELFTEST_PASS assertions=10`. The test uses synthetic order books and sends no orders.

## NinjaTrader 8 strategies

### Trading a break of support or resistance

[Long setup](NinjaTrader/ZoneFlipStrategy.cs#L579-L615) · [Short setup](NinjaTrader/ZoneFlipStrategy.cs#L641-L677) · [Target selection](NinjaTrader/ZoneFlipStrategy.cs#L922-L961)

The strategy counts consecutive closes beyond a price zone and records the bar on which the condition first holds. With retests enabled, a long setup checks whether price touches the former resistance level within a tolerance and closes at or above it. The short setup reverses the test at support. Both paths apply additional filters before they can submit an entry.

The target calculation can use average true range or the nearest opposing zone. The source also shows how the minimum reward-to-risk setting affects that distance.

### Sizing a stop from a dollar budget

[Swing signals](NinjaTrader/MarketStructureStrategy.cs#L174-L185) · [Risk calculation](NinjaTrader/MarketStructureStrategy.cs#L187-L206) · [Trailing stops](NinjaTrader/MarketStructureStrategy.cs#L133-L172)

The strategy looks for higher lows on the long side and lower highs on the short side. It divides the risk budget by the contract count, then divides by the dollar value of one tick. For example, a $100 budget across two contracts at $5 per tick gives a 10-tick stop. Rounding, fees and execution prices can change the realized loss.

This example depends on a custom `MarketStructure` indicator that supplies a `SwingType` series. That indicator is outside this selection.

## Verification and scope

Both strategy files compiled offline against my local NinjaTrader assemblies. The zone strategy produced two warnings. Its `ToTime` method hides an inherited method, and its `partialTaken` field is assigned but never read. The order flow self-test passed all 10 assertions.

The strategies are source examples for review. They contain order submission logic. The offline checks establish compilation and the order flow calculations only. They do not establish live performance or profitability.

The [original MIT license](NinjaTrader/LICENSE) accompanies the two NinjaTrader strategy files.
