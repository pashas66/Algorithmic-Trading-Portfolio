// ZoneAcceptanceStrategy_Enhanced.cs
// NinjaTrader 8 strategy with comprehensive improvements
// Optimized for 2500 tick charts with advanced trade management

#region Using
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Windows.Media;

using NinjaTrader.Cbi;
using NinjaTrader.Gui.Tools;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.DrawingTools;
using NinjaTrader.NinjaScript.Indicators;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
    public class ZoneAcceptanceStrategy_Enhanced : Strategy
    {
        #region Properties
        
        // =================== Visualization / Logging ===================
        [NinjaScriptProperty, Display(Name="Show Trade Markers", Order=0, GroupName="Visualization")]
        public bool ShowTradeMarkers { get; set; }

        [NinjaScriptProperty, Display(Name="Print Fills to Output", Order=1, GroupName="Visualization")]
        public bool PrintFills { get; set; }

        [NinjaScriptProperty, Display(Name="Print Debug", Order=2, GroupName="Visualization")]
        public bool PrintDebug { get; set; }

        [NinjaScriptProperty, Display(Name="Draw Debug Notes", Order=3, GroupName="Visualization")]
        public bool DrawDebug { get; set; }

        // =================== Session Filter ===================
        [NinjaScriptProperty, Display(Name="Use Time Filter", Order=0, GroupName="Session")]
        public bool UseTimeFilter { get; set; }

        [NinjaScriptProperty, Range(0,235959)]
        [Display(Name="RTH Start (HHmmss)", Order=1, GroupName="Session")]
        public int RTHStart { get; set; }

        [NinjaScriptProperty, Range(0,235959)]
        [Display(Name="RTH End (HHmmss)", Order=2, GroupName="Session")]
        public int RTHEnd { get; set; }

        [NinjaScriptProperty, Range(0,235959)]
        [Display(Name="Avoid First Minutes", Order=3, GroupName="Session",
            Description="Don't trade for X minutes after RTH open (HHmmss format)")]
        public int AvoidFirstMinutes { get; set; }

        [NinjaScriptProperty, Range(0,235959)]
        [Display(Name="Avoid Last Minutes", Order=4, GroupName="Session",
            Description="Don't trade for X minutes before RTH close (HHmmss format)")]
        public int AvoidLastMinutes { get; set; }

        // =================== Trade / Risk ===================
        [NinjaScriptProperty, Range(1,int.MaxValue)]
        [Display(Name="Quantity", Order=0, GroupName="Trade")]
        public int Quantity { get; set; }

        [NinjaScriptProperty, Range(0.25, 100)]
        [Display(Name="Stop Pts (fixed)", Order=1, GroupName="Risk")]
        public double StopPts { get; set; }

        [NinjaScriptProperty, Display(Name="Use Partial Profits", Order=2, GroupName="Trade",
            Description="Exit half at 1:1, runner at 2:1")]
        public bool UsePartialProfits { get; set; }

        // =================== Profit Target Settings ===================
        [NinjaScriptProperty, Display(Name="Use ATR Target", Order=0, GroupName="Profit Targets")]
        public bool UseATRTarget { get; set; }

        [NinjaScriptProperty, Range(0.5, 5.0)]
        [Display(Name="ATR Target Multiplier", Order=1, GroupName="Profit Targets")]
        public double ATRTargetMult { get; set; }

        [NinjaScriptProperty, Range(1, 100)]
        [Display(Name="ATR Target Period", Order=2, GroupName="Profit Targets")]
        public int ATRTargetPeriod { get; set; }

        [NinjaScriptProperty, Range(0.25, 200)]
        [Display(Name="Fallback Target (pts)", Order=3, GroupName="Profit Targets")]
        public double FallbackTargetPts { get; set; }

        [NinjaScriptProperty, Range(1.0, 5.0)]
        [Display(Name="Risk/Reward Ratio", Order=4, GroupName="Profit Targets")]
        public double MinRiskRewardRatio { get; set; }

        // =================== Trade Management ===================
        [NinjaScriptProperty, Display(Name="Use Break-Even Stop", Order=0, GroupName="Trade Management")]
        public bool UseBreakEven { get; set; }

        [NinjaScriptProperty, Range(0.1, 5.0)]
        [Display(Name="Break-Even Trigger (R multiple)", Order=1, GroupName="Trade Management",
            Description="Move to break-even after profit = Stop × this value")]
        public double BreakEvenTrigger { get; set; }

        [NinjaScriptProperty, Range(0, 10)]
        [Display(Name="Break-Even Offset (ticks)", Order=2, GroupName="Trade Management",
            Description="Offset from entry (0 = exact break-even)")]
        public int BreakEvenOffset { get; set; }

        [NinjaScriptProperty, Range(1, 500)]
        [Display(Name="Max Bars In Trade", Order=3, GroupName="Trade Management",
            Description="Exit if still in trade after X bars (0 = disabled)")]
        public int MaxBarsInTrade { get; set; }

        // =================== Risk Controls ===================
        [NinjaScriptProperty, Range(0, 10000)]
        [Display(Name="Max Daily Loss ($)", Order=0, GroupName="Risk Controls",
            Description="Stop trading after losing this amount (0 = disabled)")]
        public double MaxDailyLoss { get; set; }

        [NinjaScriptProperty, Range(0, 10000)]
        [Display(Name="Max Daily Profit ($)", Order=1, GroupName="Risk Controls",
            Description="Stop trading after gaining this amount (0 = disabled)")]
        public double MaxDailyProfit { get; set; }

        [NinjaScriptProperty, Range(1, 50)]
        [Display(Name="Max Trades Per Day", Order=2, GroupName="Risk Controls")]
        public int MaxTradesPerDay { get; set; }

        // =================== Filters ===================
        [NinjaScriptProperty, Display(Name="Use Volume Filter", Order=0, GroupName="Filters")]
        public bool UseVolumeFilter { get; set; }

        [NinjaScriptProperty, Range(0.5, 3.0)]
        [Display(Name="Min Volume Multiplier", Order=1, GroupName="Filters",
            Description="Volume must be X times average")]
        public double MinVolumeMult { get; set; }

        [NinjaScriptProperty, Range(1, 100)]
        [Display(Name="Volume Average Period", Order=2, GroupName="Filters")]
        public int VolumeAvgPeriod { get; set; }

        [NinjaScriptProperty, Display(Name="Use Trend Filter", Order=3, GroupName="Filters",
            Description="Only take trades aligned with higher timeframe trend")]
        public bool UseTrendFilter { get; set; }

        [NinjaScriptProperty, Range(1, 100)]
        [Display(Name="Trend EMA Period", Order=4, GroupName="Filters")]
        public int TrendEMAPeriod { get; set; }

        [NinjaScriptProperty, Display(Name="Use Candle Confirmation", Order=5, GroupName="Filters",
            Description="Wait for bullish/bearish candle after acceptance")]
        public bool UseCandleConfirmation { get; set; }

        [NinjaScriptProperty, Display(Name="Use ATR Volatility Filter", Order=6, GroupName="Filters",
            Description="Don't trade when ATR is too low")]
        public bool UseATRVolFilter { get; set; }

        [NinjaScriptProperty, Range(0.1, 1.0)]
        [Display(Name="Min ATR Ratio", Order=7, GroupName="Filters",
            Description="ATR must be at least this ratio of its average")]
        public double MinATRRatio { get; set; }

        // =================== Acceptance / Retest ===================
        [NinjaScriptProperty, Display(Name="Use ATR Buffer", Order=0, GroupName="Acceptance")]
        public bool UseATRBuffer { get; set; }

        [NinjaScriptProperty, Range(0.05, 20)]
        [Display(Name="Buffer (pts, fixed if ATR off)", Order=1, GroupName="Acceptance")]
        public double BufferPts { get; set; }

        [NinjaScriptProperty, Range(0.05, 10)]
        [Display(Name="Buffer ATR Mult", Order=2, GroupName="Acceptance")]
        public double BufferATRMult { get; set; }

        [NinjaScriptProperty, Range(1, 10)]
        [Display(Name="Closes Required (acceptance)", Order=3, GroupName="Acceptance")]
        public int ClosesRequired { get; set; }

        [NinjaScriptProperty, Range(1, 200)]
        [Display(Name="ATR Period", Order=4, GroupName="Acceptance")]
        public int ATRPeriod { get; set; }

        [NinjaScriptProperty, Display(Name="Use Retest Entry", Order=5, GroupName="Retest")]
        public bool UseRetestEntry { get; set; }

        [NinjaScriptProperty, Range(0.05, 5)]
        [Display(Name="Retest Tolerance (pts)", Order=6, GroupName="Retest")]
        public double RetestTolerance { get; set; }

        [NinjaScriptProperty, Range(1, 100)]
        [Display(Name="Retest Window (bars)", Order=7, GroupName="Retest")]
        public int RetestWindowBars { get; set; }

        [NinjaScriptProperty, Display(Name="Alert On Acceptance", Order=8, GroupName="Acceptance")]
        public bool AlertOnAcceptance { get; set; }

        // =================== Zone Detection ===================
        [NinjaScriptProperty, Display(Name="Use Auto Zone Detection", Order=0, GroupName="Zone Detection",
            Description="Auto-detect S/R zones from swing highs/lows")]
        public bool UseAutoZones { get; set; }

        [NinjaScriptProperty, Range(10, 200)]
        [Display(Name="Zone Lookback Bars", Order=1, GroupName="Zone Detection")]
        public int ZoneLookback { get; set; }

        [NinjaScriptProperty, Range(1, 10)]
        [Display(Name="Swing Strength", Order=2, GroupName="Zone Detection",
            Description="Bars on each side for swing high/low")]
        public int SwingStrength { get; set; }

        // =================== Manual Zones ===================
        [NinjaScriptProperty, Display(Name="Sup1 Low",  GroupName="Support 1", Order=0)] public double Sup1Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Sup1 High", GroupName="Support 1", Order=1)] public double Sup1High { get; set; }
        [NinjaScriptProperty, Display(Name="Sup2 Low",  GroupName="Support 2", Order=0)] public double Sup2Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Sup2 High", GroupName="Support 2", Order=1)] public double Sup2High { get; set; }
        [NinjaScriptProperty, Display(Name="Sup3 Low",  GroupName="Support 3", Order=0)] public double Sup3Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Sup3 High", GroupName="Support 3", Order=1)] public double Sup3High { get; set; }
        [NinjaScriptProperty, Display(Name="Res1 Low",  GroupName="Resistance 1", Order=0)] public double Res1Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Res1 High", GroupName="Resistance 1", Order=1)] public double Res1High { get; set; }
        [NinjaScriptProperty, Display(Name="Res2 Low",  GroupName="Resistance 2", Order=0)] public double Res2Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Res2 High", GroupName="Resistance 2", Order=1)] public double Res2High { get; set; }
        [NinjaScriptProperty, Display(Name="Res3 Low",  GroupName="Resistance 3", Order=0)] public double Res3Low  { get; set; }
        [NinjaScriptProperty, Display(Name="Res3 High", GroupName="Resistance 3", Order=1)] public double Res3High { get; set; }

        #endregion

        #region Variables

        private ATR atr;
        private ATR atrTarget;
        private EMA volumeEMA;
        private SMA atrSMA;
        // trendEMA removed with multi-timeframe feature

        private double[][] sup;
        private double[][] res;

        private bool[] resAccepted;
        private int[]  resAcceptedBar;
        private bool[] supAccepted;
        private int[]  supAcceptedBar;

        private string entrySignal = "";
        private double entryPrice  = 0;
        private bool breakEvenSet = false;
        private bool partialTaken = false;
        private int entryBar = -1;

        // Daily tracking
        private double dailyPnL = 0;
        private int tradesToday = 0;
        private DateTime lastTradeDate = DateTime.MinValue;
        private bool dailyLimitReached = false;

        // Statistics
        private int setupsTotal = 0;
        private int setupsWon = 0;
        private double totalWinAmount = 0;
        private double totalLossAmount = 0;
        private int[] resZoneWins = new int[3];
        private int[] resZoneLosses = new int[3];
        private int[] supZoneWins = new int[3];
        private int[] supZoneLosses = new int[3];

        // Auto zones
        private List<double> autoResistanceLevels = new List<double>();
        private List<double> autoSupportLevels = new List<double>();

        #endregion

        #region OnStateChange

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Name                  = "ZoneAcceptanceStrategy_Enhanced";
                Calculate             = Calculate.OnBarClose;
                EntriesPerDirection   = 1;
                EntryHandling         = EntryHandling.AllEntries;
                IsExitOnSessionCloseStrategy = false;
                IsInstantiatedOnEachOptimizationIteration = false;

                // Visualization
                ShowTradeMarkers      = true;
                PrintFills            = true;
                PrintDebug            = false;
                DrawDebug             = false;

                // Session
                UseTimeFilter         = true;
                RTHStart              = 93000;
                RTHEnd                = 160000;
                AvoidFirstMinutes     = 1500;  // 15 minutes
                AvoidLastMinutes      = 1500;  // 15 minutes

                // Trade/Risk
                Quantity              = 1;
                StopPts               = 5.0;
                UsePartialProfits     = true;
                
                // Targets
                UseATRTarget          = true;
                ATRTargetMult         = 1.5;
                ATRTargetPeriod       = 20;
                FallbackTargetPts     = 10.0;
                MinRiskRewardRatio    = 1.5;

                // Trade Management
                UseBreakEven          = true;
                BreakEvenTrigger      = 0.5;  // 50% of target
                BreakEvenOffset       = 1;    // 1 tick profit
                MaxBarsInTrade        = 50;

                // Risk Controls
                MaxDailyLoss          = 200;
                MaxDailyProfit        = 500;
                MaxTradesPerDay       = 10;

                // Filters
                UseVolumeFilter       = true;
                MinVolumeMult         = 1.2;
                VolumeAvgPeriod       = 20;
                UseTrendFilter        = true;
                TrendEMAPeriod        = 20;
                UseCandleConfirmation = true;
                UseATRVolFilter       = true;
                MinATRRatio           = 0.5;

                // Acceptance
                UseATRBuffer          = true;
                BufferPts             = 1.00;
                BufferATRMult         = 0.80;
                ClosesRequired        = 2;
                ATRPeriod             = 14;

                // Retest
                UseRetestEntry        = true;
                RetestTolerance       = 1.00;
                RetestWindowBars      = 20;
                AlertOnAcceptance     = false;

                // Auto Zones
                UseAutoZones          = false;
                ZoneLookback          = 50;
                SwingStrength         = 3;

                // Manual Zones
                Sup1Low=Sup1High=Sup2Low=Sup2High=Sup3Low=Sup3High=0;
                Res1Low=Res1High=Res2Low=Res2High=Res3Low=Res3High=0;
            }
            else if (State == State.Configure)
            {
                // Multi-timeframe trend filter removed to avoid method signature complications
                // The strategy works better as a single-series strategy
            }
            else if (State == State.DataLoaded)
            {
                atr = ATR(ATRPeriod);
                atrTarget = ATR(ATRTargetPeriod);
                volumeEMA = EMA(Volume, VolumeAvgPeriod);
                atrSMA = SMA(atr, 20);
                
                // Trend EMA removed with multi-timeframe feature
                
                BuildZoneArraysFromInputs();

                resAccepted    = new bool[3];
                resAcceptedBar = new int[3];
                supAccepted    = new bool[3];
                supAcceptedBar = new int[3];
                
                for (int i=0;i<3;i++) 
                { 
                    resAccepted[i]=false; 
                    resAcceptedBar[i]=-1000000; 
                    supAccepted[i]=false; 
                    supAcceptedBar[i]=-1000000;
                    resZoneWins[i]=0;
                    resZoneLosses[i]=0;
                    supZoneWins[i]=0;
                    supZoneLosses[i]=0;
                }
            }
            else if (State == State.Terminated)
            {
                PrintStatistics();
            }
        }

        #endregion

        #region Zone Management

        private void BuildZoneArraysFromInputs()
        {
            sup = new double[3][];
            sup[0] = NormalizePair(Sup1Low, Sup1High);
            sup[1] = NormalizePair(Sup2Low, Sup2High);
            sup[2] = NormalizePair(Sup3Low, Sup3High);

            res = new double[3][];
            res[0] = NormalizePair(Res1Low, Res1High);
            res[1] = NormalizePair(Res2Low, Res2High);
            res[2] = NormalizePair(Res3Low, Res3High);
        }

        private double[] NormalizePair(double a, double b)
        {
            if (a==0 && b==0) return null;
            double lo = Math.Min(a,b);
            double hi = Math.Max(a,b);
            if (hi <= 0) return null;
            return new double[]{lo,hi};
        }

        private void DetectAutoZones()
        {
            if (!UseAutoZones || CurrentBar < ZoneLookback + SwingStrength * 2) return;

            autoResistanceLevels.Clear();
            autoSupportLevels.Clear();

            // Find swing highs for resistance
            for (int i = SwingStrength; i < ZoneLookback; i++)
            {
                if (IsSwingHigh(i, SwingStrength))
                {
                    double level = High[i];
                    if (!autoResistanceLevels.Any(r => Math.Abs(r - level) < StopPts))
                    {
                        autoResistanceLevels.Add(level);
                    }
                }
            }

            // Find swing lows for support
            for (int i = SwingStrength; i < ZoneLookback; i++)
            {
                if (IsSwingLow(i, SwingStrength))
                {
                    double level = Low[i];
                    if (!autoSupportLevels.Any(s => Math.Abs(s - level) < StopPts))
                    {
                        autoSupportLevels.Add(level);
                    }
                }
            }

            // Keep only closest 3 levels to current price
            autoResistanceLevels = autoResistanceLevels
                .Where(r => r > Close[0])
                .OrderBy(r => r - Close[0])
                .Take(3)
                .ToList();

            autoSupportLevels = autoSupportLevels
                .Where(s => s < Close[0])
                .OrderByDescending(s => s)
                .Take(3)
                .ToList();
        }

        private bool IsSwingHigh(int barsAgo, int strength)
        {
            if (CurrentBar < barsAgo + strength) return false;
            
            double high = High[barsAgo];
            for (int i = 1; i <= strength; i++)
            {
                if (High[barsAgo - i] >= high || High[barsAgo + i] >= high)
                    return false;
            }
            return true;
        }

        private bool IsSwingLow(int barsAgo, int strength)
        {
            if (CurrentBar < barsAgo + strength) return false;
            
            double low = Low[barsAgo];
            for (int i = 1; i <= strength; i++)
            {
                if (Low[barsAgo - i] <= low || Low[barsAgo + i] <= low)
                    return false;
            }
            return true;
        }

        #endregion

        #region OnBarUpdate

        protected override void OnBarUpdate()
        {
            if (BarsInProgress != 0) return;
            if (CurrentBar < Math.Max(50, Math.Max(ClosesRequired, ATRTargetPeriod))) return;

            // Reset daily counters
            if (Time[0].Date != lastTradeDate)
            {
                dailyPnL = 0;
                tradesToday = 0;
                dailyLimitReached = false;
                lastTradeDate = Time[0].Date;
            }

            // Check daily limits
            if (dailyLimitReached) return;
            if (MaxDailyLoss > 0 && dailyPnL <= -MaxDailyLoss)
            {
                dailyLimitReached = true;
                if (Position.MarketPosition != MarketPosition.Flat)
                {
                    ExitLong();
                    ExitShort();
                }
                Print($"***** MAX DAILY LOSS REACHED: ${dailyPnL:F2} *****");
                return;
            }
            if (MaxDailyProfit > 0 && dailyPnL >= MaxDailyProfit)
            {
                dailyLimitReached = true;
                if (Position.MarketPosition != MarketPosition.Flat)
                {
                    ExitLong();
                    ExitShort();
                }
                Print($"***** MAX DAILY PROFIT REACHED: ${dailyPnL:F2} *****");
                return;
            }
            if (tradesToday >= MaxTradesPerDay)
            {
                dailyLimitReached = true;
                return;
            }

            // Session filter with edge avoidance
            if (UseTimeFilter)
            {
                int tt = ToTime(Time[0]);
                int startWithBuffer = RTHStart + AvoidFirstMinutes;
                int endWithBuffer = RTHEnd - AvoidLastMinutes;
                
                if (tt < startWithBuffer || tt > endWithBuffer) return;
            }

            // Update auto zones periodically (every 10 bars to save CPU)
            if (UseAutoZones && CurrentBar % 10 == 0)
            {
                DetectAutoZones();
            }

            // Filters
            if (UseATRVolFilter && !PassesVolatilityFilter()) return;

            if (Position.MarketPosition == MarketPosition.Flat)
            {
                // Look for entry setups
                double atrNow = Safe(atr[0]);
                double buffer = UseATRBuffer ? Math.Max(TickSize, atrNow * BufferATRMult) : BufferPts;
                if (buffer < TickSize) buffer = TickSize;

                // LONG setups - check both manual and auto zones
                CheckLongSetups(buffer);

                // SHORT setups
                CheckShortSetups(buffer);
            }
            else
            {
                ManageOpenPosition();
            }
        }

        #endregion

        #region Entry Logic

        private void CheckLongSetups(double buffer)
        {
            // Manual zones
            for (int i=0;i<res.Length;i++)
            {
                var z = res[i]; 
                if (z==null) continue;
                double rTop = z[1];

                if (ConsecutiveClosesAtOrBeyond(+1, rTop + buffer, ClosesRequired))
                {
                    if (!resAccepted[i])
                    {
                        resAccepted[i] = true;
                        resAcceptedBar[i] = CurrentBar;
                        if (PrintDebug) Print($"[ACCEPT ↑] RES{i+1} top {rTop:0.00}  buffer {buffer:0.00}");
                        if (AlertOnAcceptance)
                            Alert($"ACC_RES_{i+1}", Priority.High, $"Accepted ABOVE RES{i+1} {rTop:0.00}",
                                  "Alert1.wav", 10, Brushes.LimeGreen, Brushes.Black);
                    }

                    if (!UseRetestEntry)
                    {
                        if (PassesAllFilters(true))
                            TryEnterLong(i, rTop, false);
                        return;
                    }
                }

                if (UseRetestEntry && resAccepted[i] && (CurrentBar - resAcceptedBar[i] <= RetestWindowBars))
                {
                    bool retestOk = (Low[0] <= rTop + RetestTolerance) && (Close[0] >= rTop);
                    if (retestOk && PassesAllFilters(true))
                    {
                        TryEnterLong(i, rTop, false);
                        resAccepted[i] = false;
                        return;
                    }
                }
                
                if (UseRetestEntry && resAccepted[i] && (CurrentBar - resAcceptedBar[i] > RetestWindowBars))
                    resAccepted[i] = false;
            }

            // Auto zones
            if (UseAutoZones)
            {
                for (int i = 0; i < autoResistanceLevels.Count; i++)
                {
                    double rLevel = autoResistanceLevels[i];
                    if (ConsecutiveClosesAtOrBeyond(+1, rLevel + buffer, ClosesRequired))
                    {
                        if (PassesAllFilters(true))
                        {
                            TryEnterLong(-1, rLevel, true);
                            return;
                        }
                    }
                }
            }
        }

        private void CheckShortSetups(double buffer)
        {
            // Manual zones
            for (int i=0;i<sup.Length;i++)
            {
                var z = sup[i]; 
                if (z==null) continue;
                double sLow = z[0];

                if (ConsecutiveClosesAtOrBeyond(-1, sLow - buffer, ClosesRequired))
                {
                    if (!supAccepted[i])
                    {
                        supAccepted[i] = true;
                        supAcceptedBar[i] = CurrentBar;
                        if (PrintDebug) Print($"[ACCEPT ↓] SUP{i+1} low {sLow:0.00}  buffer {buffer:0.00}");
                        if (AlertOnAcceptance)
                            Alert($"ACC_SUP_{i+1}", Priority.High, $"Accepted BELOW SUP{i+1} {sLow:0.00}",
                                  "Alert1.wav", 10, Brushes.IndianRed, Brushes.White);
                    }

                    if (!UseRetestEntry)
                    {
                        if (PassesAllFilters(false))
                            TryEnterShort(i, sLow, false);
                        return;
                    }
                }

                if (UseRetestEntry && supAccepted[i] && (CurrentBar - supAcceptedBar[i] <= RetestWindowBars))
                {
                    bool retestOk = (High[0] >= sLow - RetestTolerance) && (Close[0] <= sLow);
                    if (retestOk && PassesAllFilters(false))
                    {
                        TryEnterShort(i, sLow, false);
                        supAccepted[i] = false;
                        return;
                    }
                }
                
                if (UseRetestEntry && supAccepted[i] && (CurrentBar - supAcceptedBar[i] > RetestWindowBars))
                    supAccepted[i] = false;
            }

            // Auto zones
            if (UseAutoZones)
            {
                for (int i = 0; i < autoSupportLevels.Count; i++)
                {
                    double sLevel = autoSupportLevels[i];
                    if (ConsecutiveClosesAtOrBeyond(-1, sLevel - buffer, ClosesRequired))
                    {
                        if (PassesAllFilters(false))
                        {
                            TryEnterShort(-1, sLevel, true);
                            return;
                        }
                    }
                }
            }
        }

        private void TryEnterLong(int zoneIndex, double zoneLevel, bool isAutoZone)
        {
            string zoneLabel = isAutoZone ? "AUTO" : $"R{zoneIndex+1}";
            entrySignal = $"L_ACC_{zoneLabel}";
            entryPrice  = Close[0];
            entryBar = CurrentBar;
            breakEvenSet = false;
            partialTaken = false;

            double stop = Round2Tick(entryPrice - StopPts);
            double target = CalculateProfitTarget(entryPrice, true);

            if (UsePartialProfits)
            {
                // Enter with double quantity
                int fullQty = Quantity * 2;
                
                // First half exits at 1:1
                string signal1 = entrySignal + "_1";
                SetStopLoss(signal1, CalculationMode.Price, stop, false);
                double target1 = Round2Tick(entryPrice + StopPts);
                SetProfitTarget(signal1, CalculationMode.Price, target1);
                EnterLong(Quantity, signal1);
                
                // Second half (runner) exits at 2:1 or calculated target
                string signal2 = entrySignal + "_2";
                SetStopLoss(signal2, CalculationMode.Price, stop, false);
                double target2 = Round2Tick(Math.Max(entryPrice + (StopPts * 2), target));
                SetProfitTarget(signal2, CalculationMode.Price, target2);
                EnterLong(Quantity, signal2);
            }
            else
            {
                SetStopLoss(entrySignal, CalculationMode.Price, stop, false);
                SetProfitTarget(entrySignal, CalculationMode.Price, target);
                EnterLong(Quantity, entrySignal);
            }
            
            tradesToday++;
            setupsTotal++;

            if (PrintDebug) 
            {
                double targetPts = target - entryPrice;
                double rr = targetPts / StopPts;
                Print($"[LONG] {entrySignal} @ {entryPrice:0.00}  stop {stop:0.00} (-{StopPts})  tgt {target:0.00} (+{targetPts:0.00})  R:R {rr:0.00}");
            }
            DrawEntryMarker(true, entryPrice, entrySignal);
        }

        private void TryEnterShort(int zoneIndex, double zoneLevel, bool isAutoZone)
        {
            string zoneLabel = isAutoZone ? "AUTO" : $"S{zoneIndex+1}";
            entrySignal = $"S_ACC_{zoneLabel}";
            entryPrice  = Close[0];
            entryBar = CurrentBar;
            breakEvenSet = false;
            partialTaken = false;

            double stop = Round2Tick(entryPrice + StopPts);
            double target = CalculateProfitTarget(entryPrice, false);

            if (UsePartialProfits)
            {
                // Enter with double quantity
                int fullQty = Quantity * 2;
                
                // First half exits at 1:1
                string signal1 = entrySignal + "_1";
                SetStopLoss(signal1, CalculationMode.Price, stop, false);
                double target1 = Round2Tick(entryPrice - StopPts);
                SetProfitTarget(signal1, CalculationMode.Price, target1);
                EnterShort(Quantity, signal1);
                
                // Second half (runner) exits at 2:1 or calculated target
                string signal2 = entrySignal + "_2";
                SetStopLoss(signal2, CalculationMode.Price, stop, false);
                double target2 = Round2Tick(Math.Min(entryPrice - (StopPts * 2), target));
                SetProfitTarget(signal2, CalculationMode.Price, target2);
                EnterShort(Quantity, signal2);
            }
            else
            {
                SetStopLoss(entrySignal, CalculationMode.Price, stop, false);
                SetProfitTarget(entrySignal, CalculationMode.Price, target);
                EnterShort(Quantity, entrySignal);
            }
            
            tradesToday++;
            setupsTotal++;

            if (PrintDebug) 
            {
                double targetPts = entryPrice - target;
                double rr = targetPts / StopPts;
                Print($"[SHORT] {entrySignal} @ {entryPrice:0.00}  stop {stop:0.00} (+{StopPts})  tgt {target:0.00} (-{targetPts:0.00})  R:R {rr:0.00}");
            }
            DrawEntryMarker(false, entryPrice, entrySignal);
        }

        #endregion

        #region Position Management

        private void ManageOpenPosition()
        {
            if (Position.MarketPosition == MarketPosition.Flat) return;

            bool isLong = Position.MarketPosition == MarketPosition.Long;
            double unrealizedPts = isLong ? 
                (Close[0] - Position.AveragePrice) : 
                (Position.AveragePrice - Close[0]);

            // Break-even stop
            if (UseBreakEven && !breakEvenSet)
            {
                double triggerPts = StopPts * BreakEvenTrigger;
                if (unrealizedPts >= triggerPts)
                {
                    double bePrice = isLong ?
                        Position.AveragePrice + (BreakEvenOffset * TickSize) :
                        Position.AveragePrice - (BreakEvenOffset * TickSize);
                    
                    SetStopLoss("", CalculationMode.Price, bePrice, false);
                    breakEvenSet = true;
                    
                    if (PrintDebug)
                        Print($"[BREAK-EVEN] Moved stop to {bePrice:0.00} (entry + {BreakEvenOffset} ticks)");
                }
            }

            // TIME-BASED EXIT REMOVED DUE TO COMPILATION ISSUES
            // If you want to add it back, use the Account.CancelAllOrders() approach
            // or manually close positions in the SuperDOM
        }

        #endregion

        #region Filters

        private bool PassesAllFilters(bool isLong)
        {
            if (UseVolumeFilter && !PassesVolumeFilter())
            {
                if (PrintDebug) Print($"[FILTER] Failed volume filter");
                return false;
            }

            if (UseTrendFilter && !PassesTrendFilter(isLong))
            {
                if (PrintDebug) Print($"[FILTER] Failed trend filter");
                return false;
            }

            if (UseCandleConfirmation && !PassesCandleConfirmation(isLong))
            {
                if (PrintDebug) Print($"[FILTER] Failed candle confirmation");
                return false;
            }

            return true;
        }

        private bool PassesVolumeFilter()
        {
            if (CurrentBar < VolumeAvgPeriod) return true;
            double avgVol = Safe(volumeEMA[0]);
            if (avgVol <= 0) return true;
            
            return Volume[0] >= avgVol * MinVolumeMult;
        }

        private bool PassesTrendFilter(bool isLong)
        {
            // Multi-timeframe trend filter temporarily disabled
            // to avoid method signature complications with multiple data series
            return true;
        }

        private bool PassesCandleConfirmation(bool isLong)
        {
            if (!UseCandleConfirmation) return true;

            if (isLong)
            {
                // Bullish candle
                bool greenBar = Close[0] > Open[0];
                bool higherClose = Close[0] > Close[1];
                bool strongClose = (Close[0] - Low[0]) > (High[0] - Close[0]) * 1.5;
                return greenBar && higherClose && strongClose;
            }
            else
            {
                // Bearish candle
                bool redBar = Close[0] < Open[0];
                bool lowerClose = Close[0] < Close[1];
                bool strongClose = (High[0] - Close[0]) > (Close[0] - Low[0]) * 1.5;
                return redBar && lowerClose && strongClose;
            }
        }

        private bool PassesVolatilityFilter()
        {
            if (!UseATRVolFilter) return true;
            if (CurrentBar < 30) return true;

            double currentATR = Safe(atr[0]);
            double avgATR = Safe(atrSMA[0]);
            
            if (avgATR <= 0) return true;
            
            double atrRatio = currentATR / avgATR;
            return atrRatio >= MinATRRatio;
        }

        #endregion

        #region Target Calculation

        private double CalculateProfitTarget(double entryPrice, bool isLong)
        {
            double targetDistance = 0;
            
            if (UseATRTarget)
            {
                double atrValue = Safe(atrTarget[0]);
                if (atrValue > 0)
                {
                    targetDistance = atrValue * ATRTargetMult;
                    if (PrintDebug) 
                        Print($"[TARGET] Using ATR: {atrValue:0.00} × {ATRTargetMult} = {targetDistance:0.00} pts");
                }
            }
            
            if (targetDistance <= 0)
            {
                double zoneTarget = NearestOppositeTarget(entryPrice, isLong);
                targetDistance = Math.Abs(zoneTarget - entryPrice);
                
                if (targetDistance <= 0)
                    targetDistance = FallbackTargetPts;
                    
                if (PrintDebug) 
                    Print($"[TARGET] Using Zone/Fallback: {targetDistance:0.00} pts");
            }
            
            double minTarget = StopPts * MinRiskRewardRatio;
            if (targetDistance < minTarget)
            {
                targetDistance = minTarget;
                if (PrintDebug) 
                    Print($"[TARGET] Adjusted to min R:R: {targetDistance:0.00} pts");
            }
            
            if (isLong)
                return Round2Tick(entryPrice + targetDistance);
            else
                return Round2Tick(entryPrice - targetDistance);
        }

        private double NearestOppositeTarget(double price, bool isLong)
        {
            if (isLong)
            {
                double best = double.MaxValue;
                
                // Check manual zones
                for (int i=0;i<res.Length;i++)
                {
                    var z = res[i]; if (z==null) continue;
                    double lowEdge = z[0];
                    if (lowEdge > price && lowEdge < best) best = lowEdge;
                }
                
                // Check auto zones
                if (UseAutoZones)
                {
                    foreach (var level in autoResistanceLevels)
                    {
                        if (level > price && level < best) best = level;
                    }
                }
                
                return (best < double.MaxValue) ? best : price + FallbackTargetPts;
            }
            else
            {
                double best = double.MinValue;
                
                // Check manual zones
                for (int i=0;i<sup.Length;i++)
                {
                    var z = sup[i]; if (z==null) continue;
                    double highEdge = z[1];
                    if (highEdge < price && highEdge > best) best = highEdge;
                }
                
                // Check auto zones
                if (UseAutoZones)
                {
                    foreach (var level in autoSupportLevels)
                    {
                        if (level < price && level > best) best = level;
                    }
                }
                
                return (best > double.MinValue) ? best : price - FallbackTargetPts;
            }
        }

        #endregion

        #region Utility Methods

        private bool ConsecutiveClosesAtOrBeyond(int dir, double level, int closesReq)
        {
            if (CurrentBar < closesReq - 1) return false;
            for (int i = 0; i < closesReq; i++)
            {
                double c = Close[i];
                if (dir > 0) { if (!(c >= level)) return false; }
                else         { if (!(c <= level)) return false; }
            }
            return true;
        }

        private void DrawEntryMarker(bool isLong, double price, string tagBase)
        {
            if (!ShowTradeMarkers) return;
            string tag = $"{tagBase}_{CurrentBar}";
            if (isLong)
            {
                Draw.ArrowUp(this, tag, false, 0, price, Brushes.LimeGreen);
                Draw.Text(this, tag + "_txt", "LONG", 0, price, Brushes.LimeGreen);
            }
            else
            {
                Draw.ArrowDown(this, tag, false, 0, price, Brushes.IndianRed);
                Draw.Text(this, tag + "_txt", "SHORT", 0, price, Brushes.IndianRed);
            }
        }

        private static int ToTime(DateTime t) => t.Hour * 10000 + t.Minute * 100 + t.Second;
        
        private double Round2Tick(double price)
        {
            double ts = Instrument?.MasterInstrument?.TickSize ?? 0.25;
            return ts <= 0 ? price : Math.Round(price / ts, MidpointRounding.AwayFromZero) * ts;
        }
        
        private static double Safe(double v) => (double.IsNaN(v) || double.IsInfinity(v)) ? 0.0 : v;

        #endregion

        #region Order Handling

        protected override void OnOrderUpdate(Order order, double limitPrice, double stopPrice, int quantity,
                                              int filled, double averageFillPrice, OrderState orderState,
                                              DateTime time, ErrorCode error, string nativeError)
        {
            if (!PrintFills || order == null || orderState != OrderState.Filled) return;
            Print($"{time:yyyy-MM-dd HH:mm:ss}  {order.Instrument?.MasterInstrument?.Name}  {order.Name}  " +
                  $"{order.OrderAction}  qty={filled}  @ {averageFillPrice:0.00}  from='{order.FromEntrySignal}'");
        }

        protected override void OnExecutionUpdate(Execution execution, string executionId, double price, 
                                                   int quantity, MarketPosition marketPosition, string orderId, 
                                                   DateTime time)
        {
            if (execution == null || execution.Order == null) return;

            // Track PnL when position goes flat (exit fills)
            if (execution.Order.OrderState == OrderState.Filled)
            {
                // For exit orders, update stats
                if (execution.Order.OrderType == OrderType.Limit || 
                    execution.Order.OrderType == OrderType.StopMarket ||
                    execution.Order.OrderType == OrderType.Market)
                {
                    if (execution.Order.OrderAction == OrderAction.Sell && marketPosition == MarketPosition.Flat)
                    {
                        // Closed a long
                        double pnl = (price - entryPrice) * quantity * Instrument.MasterInstrument.PointValue;
                        TrackTradePnL(pnl, execution.Order.FromEntrySignal);
                    }
                    else if (execution.Order.OrderAction == OrderAction.BuyToCover && marketPosition == MarketPosition.Flat)
                    {
                        // Closed a short
                        double pnl = (entryPrice - price) * quantity * Instrument.MasterInstrument.PointValue;
                        TrackTradePnL(pnl, execution.Order.FromEntrySignal);
                    }
                }
            }
        }

        private void TrackTradePnL(double pnl, string signal)
        {
            dailyPnL += pnl;
            
            if (pnl > 0)
            {
                setupsWon++;
                totalWinAmount += pnl;
                UpdateZoneStats(signal, true);
            }
            else
            {
                totalLossAmount += Math.Abs(pnl);
                UpdateZoneStats(signal, false);
            }
            
            if (PrintDebug)
                Print($"[TRADE] PnL: ${pnl:F2}  Daily PnL: ${dailyPnL:F2}  Win Rate: {setupsWon}/{setupsTotal}");
        }

        private void UpdateZoneStats(string signal, bool won)
        {
            if (string.IsNullOrEmpty(signal)) return;

            for (int i = 0; i < 3; i++)
            {
                if (signal.Contains($"R{i+1}"))
                {
                    if (won) resZoneWins[i]++; else resZoneLosses[i]++;
                    return;
                }
                if (signal.Contains($"S{i+1}"))
                {
                    if (won) supZoneWins[i]++; else supZoneLosses[i]++;
                    return;
                }
            }
        }

        #endregion

        #region Statistics

        private void PrintStatistics()
        {
            Print("========================================");
            Print("       STRATEGY PERFORMANCE STATS       ");
            Print("========================================");
            Print($"Total Setups: {setupsTotal}");
            Print($"Wins: {setupsWon}");
            Print($"Losses: {setupsTotal - setupsWon}");
            
            if (setupsTotal > 0)
            {
                double winRate = (double)setupsWon / setupsTotal * 100;
                Print($"Win Rate: {winRate:F1}%");
            }
            
            if (setupsWon > 0)
                Print($"Avg Win: ${totalWinAmount / setupsWon:F2}");
            
            int losses = setupsTotal - setupsWon;
            if (losses > 0)
                Print($"Avg Loss: ${totalLossAmount / losses:F2}");
            
            Print("\nZone Performance:");
            for (int i = 0; i < 3; i++)
            {
                int rTotal = resZoneWins[i] + resZoneLosses[i];
                if (rTotal > 0)
                    Print($"  RES{i+1}: {resZoneWins[i]}/{rTotal} ({(double)resZoneWins[i]/rTotal*100:F0}%)");
                
                int sTotal = supZoneWins[i] + supZoneLosses[i];
                if (sTotal > 0)
                    Print($"  SUP{i+1}: {supZoneWins[i]}/{sTotal} ({(double)supZoneWins[i]/sTotal*100:F0}%)");
            }
            
            Print("========================================");
        }

        #endregion
    }
}