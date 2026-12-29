#region Using declarations
using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Xml.Serialization;

using NinjaTrader.Cbi;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.Indicators;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
    public class MarketStructure_LH_HL_DollarRisk : Strategy
    {
        // Inputs
        [NinjaScriptProperty]
        [Range(2, int.MaxValue)]
        [Display(Name = "Strength", GroupName = "Market Structure", Order = 0)]
        public int Strength { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Label Offset (Ticks)", GroupName = "Market Structure", Order = 1)]
        public int LabelOffset { get; set; }

        [NinjaScriptProperty]
        [Range(1, 100)]
        [Display(Name = "Contract Size", GroupName = "Risk", Order = 0)]
        public int ContractSize { get; set; }

        [NinjaScriptProperty]
        [Range(1.0, 100000.0)]
        [Display(Name = "Max Dollar Loss per Trade", GroupName = "Risk", Order = 1)]
        public double MaxDollarLossPerTrade { get; set; }

        [NinjaScriptProperty]
        [Range(1.0, 10.0)]
        [Display(Name = "Target R Multiple", GroupName = "Risk", Order = 2)]
        public double TargetRMultiple { get; set; }

        [NinjaScriptProperty]
        [Range(0.0, 10.0)]
        [Display(Name = "Trailing Distance (R)", GroupName = "Risk", Order = 3)]
        public double TrailingDistanceR { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Enable Longs", GroupName = "Signals", Order = 0)]
        public bool EnableLongs { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Enable Shorts", GroupName = "Signals", Order = 1)]
        public bool EnableShorts { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Print Debug", GroupName = "Debug", Order = 0)]
        public bool PrintDebug { get; set; }

        // internal
        private MarketStructure ms;
        private double dollarsPerTick;
        private int currentRiskTicksPerContract;
        private double currentEntryPrice;
        private double currentStopPrice;

        // swing codes (must match indicator)
        private const int SWING_HH = 2;
        private const int SWING_HL = 1;
        private const int SWING_LL = -1;
        private const int SWING_LH = -2;

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Name = "MarketStructure_LH_HL_DollarRisk";
                Calculate = Calculate.OnBarClose;
                EntriesPerDirection = 1;
                EntryHandling = EntryHandling.AllEntries;
                IsExitOnSessionCloseStrategy = false;
                ExitOnSessionCloseSeconds = 10;
                TraceOrders = false;
                IsInstantiatedOnEachOptimizationIteration = false;

                Strength = 10;
                LabelOffset = 5;

                ContractSize = 1;
                MaxDollarLossPerTrade = 300;
                TargetRMultiple = 2.0;
                TrailingDistanceR = 1.0;

                EnableLongs = true;
                EnableShorts = true;

                PrintDebug = true;

                BarsRequiredToTrade = 2 * Strength + 1;
            }
            else if (State == State.DataLoaded)
            {
                ms = MarketStructure(Strength, LabelOffset);
                AddChartIndicator(ms);

                dollarsPerTick = Instrument.MasterInstrument.PointValue * Instrument.MasterInstrument.TickSize;

                if (PrintDebug)
                    Print(string.Format("[INIT] Instrument={0} dollarsPerTick={1:F2}", Instrument.FullName, dollarsPerTick));
            }
        }

        protected override void OnBarUpdate()
        {
            if (BarsInProgress != 0)
                return;

            if (CurrentBar < 2 * Strength + 1)
                return;

            int swingSignal = ms.SwingType[0];  // classification on THIS bar

            if (PrintDebug && swingSignal != 0)
            {
                string name = swingSignal == SWING_HL ? "HL" :
                              swingSignal == SWING_LH ? "LH" :
                              swingSignal == SWING_HH ? "HH" :
                              swingSignal == SWING_LL ? "LL" : "OTHER";

                Print(string.Format("[SWING] {0} at {1} Close={2:F2}",
                                    name, Time[0].ToString("yyyy-MM-dd HH:mm"), Close[0]));
            }

            // Manage trailing stop if in a trade
            if (Position.MarketPosition != MarketPosition.Flat && currentRiskTicksPerContract > 0 && currentEntryPrice > 0)
            {
                double triggerTicks = currentRiskTicksPerContract * TrailingDistanceR;

                if (Position.MarketPosition == MarketPosition.Long)
                {
                    double moveTicks = (Close[0] - currentEntryPrice) / Instrument.MasterInstrument.TickSize;

                    if (moveTicks >= triggerTicks)
                    {
                        double newStop = Close[0] - triggerTicks * Instrument.MasterInstrument.TickSize;
                        if (newStop > currentStopPrice)
                        {
                            currentStopPrice = newStop;
                            SetStopLoss(CalculationMode.Price, currentStopPrice);

                            if (PrintDebug)
                                Print(string.Format("[TRAIL LONG] newStop={0:F2} moveTicks={1:F1}", currentStopPrice, moveTicks));
                        }
                    }
                }
                else if (Position.MarketPosition == MarketPosition.Short)
                {
                    double moveTicks = (currentEntryPrice - Close[0]) / Instrument.MasterInstrument.TickSize;

                    if (moveTicks >= triggerTicks)
                    {
                        double newStop = Close[0] + triggerTicks * Instrument.MasterInstrument.TickSize;
                        if (currentStopPrice == 0 || newStop < currentStopPrice)
                        {
                            currentStopPrice = newStop;
                            SetStopLoss(CalculationMode.Price, currentStopPrice);

                            if (PrintDebug)
                                Print(string.Format("[TRAIL SHORT] newStop={0:F2} moveTicks={1:F1}", currentStopPrice, moveTicks));
                        }
                    }
                }
            }

            // Only look for new entries when flat
            if (Position.MarketPosition != MarketPosition.Flat)
                return;

            if (swingSignal == SWING_HL && EnableLongs)
            {
                EnterWithDollarRisk(true);
            }
            else if (swingSignal == SWING_LH && EnableShorts)
            {
                EnterWithDollarRisk(false);
            }
        }

        private void EnterWithDollarRisk(bool isLong)
        {
            int qty = Math.Max(1, ContractSize);

            double riskPerTrade = MaxDollarLossPerTrade;
            double riskPerContract = riskPerTrade / qty;

            int riskTicks = Math.Max(1, (int)Math.Round(riskPerContract / dollarsPerTick));
            int targetTicks = Math.Max(1, (int)Math.Round(riskTicks * TargetRMultiple));

            currentRiskTicksPerContract = riskTicks;

            if (PrintDebug)
            {
                Print(string.Format("[RISK] MaxDollarLoss={0:F2} contracts={1} → riskPerContract={2:F2} riskTicks={3} targetTicks={4}",
                                    MaxDollarLossPerTrade, qty, riskPerContract, riskTicks, targetTicks));
            }

            SetStopLoss(CalculationMode.Ticks, riskTicks);
            SetProfitTarget(CalculationMode.Ticks, targetTicks);

            if (isLong)
            {
                EnterLong(qty, "HL_Long");
            }
            else
            {
                EnterShort(qty, "LH_Short");
            }
        }

        protected override void OnExecutionUpdate(Execution execution, string executionId,
                                                  double price, int quantity,
                                                  MarketPosition marketPosition,
                                                  string orderId, DateTime time)
        {
            if (execution.Order == null || execution.Order.OrderState != OrderState.Filled)
                return;

            if (execution.Order.Name == "HL_Long" && marketPosition == MarketPosition.Long)
            {
                currentEntryPrice = price;
                currentStopPrice = currentEntryPrice - currentRiskTicksPerContract * Instrument.MasterInstrument.TickSize;

                if (PrintDebug)
                    Print(string.Format("[ENTRY LONG] qty={0} entry={1:F2} stop={2:F2} ticks={3}",
                                        quantity, currentEntryPrice, currentStopPrice, currentRiskTicksPerContract));
            }
            else if (execution.Order.Name == "LH_Short" && marketPosition == MarketPosition.Short)
            {
                currentEntryPrice = price;
                currentStopPrice = currentEntryPrice + currentRiskTicksPerContract * Instrument.MasterInstrument.TickSize;

                if (PrintDebug)
                    Print(string.Format("[ENTRY SHORT] qty={0} entry={1:F2} stop={2:F2} ticks={3}",
                                        quantity, currentEntryPrice, currentStopPrice, currentRiskTicksPerContract));
            }
        }
    }
}
