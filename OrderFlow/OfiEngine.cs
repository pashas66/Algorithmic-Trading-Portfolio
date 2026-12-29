#region Using declarations
using System;
using System.Collections.Generic;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
    public sealed class OfiEngine
    {
        public struct BookSnapshot
        {
            public long TsMs;
            public double[] BidPx;
            public double[] BidSz;
            public double[] AskPx;
            public double[] AskSz;

            public BookSnapshot(long tsMs, double[] bidPx, double[] bidSz, double[] askPx, double[] askSz)
            {
                TsMs = tsMs;
                BidPx = bidPx;
                BidSz = bidSz;
                AskPx = askPx;
                AskSz = askSz;
            }

            public double MidPrice
            {
                get
                {
                    if (BidPx == null || AskPx == null || BidPx.Length == 0 || AskPx.Length == 0)
                        return double.NaN;
                    if (BidPx[0] <= 0 || AskPx[0] <= 0)
                        return double.NaN;
                    return (BidPx[0] + AskPx[0]) * 0.5;
                }
            }

            public BookSnapshot CloneWithLevels(int levels)
            {
                return new BookSnapshot(
                    TsMs,
                    CopyLevels(BidPx, levels),
                    CopyLevels(BidSz, levels),
                    CopyLevels(AskPx, levels),
                    CopyLevels(AskSz, levels));
            }
        }

        public struct FeatureSnapshot
        {
            public long TsMs;
            public double OfiRaw;
            public double OfiLog;
            public double OfiRaw1S;
            public double OfiRaw2S;
            public double OfiRaw5S;
            public double OfiLog1S;
            public double OfiLog2S;
            public double OfiLog5S;
            public double OfiZ;
            public double OfiTheta;
            public double DepthTopN;
            public double LambdaProxy;
            public double OfiMulti;
            public double OfiTop;
            public double MidPrice;
            public double AverageMsPerMidChange;
            public int NonZeroMidChanges;
        }

        private sealed class Bucket
        {
            public long StartMs;
            public double Raw;
            public double Log;
            public double TopLog;
            public double MidChange;
        }

        private readonly int levels;
        private readonly int bucketMs;
        private readonly int rollingBucketLimit;
        private readonly List<Bucket> buckets = new List<Bucket>();
        private BookSnapshot? previous;
        private long firstTsMs = -1;
        private int nonZeroMidChanges;

        public OfiEngine(int levels = 10, int bucketMs = 500, int rollingBucketLimit = 120)
        {
            this.levels = Math.Max(1, levels);
            this.bucketMs = Math.Max(1, bucketMs);
            this.rollingBucketLimit = Math.Max(4, rollingBucketLimit);
        }

        public void Reset()
        {
            buckets.Clear();
            previous = null;
            firstTsMs = -1;
            nonZeroMidChanges = 0;
        }

        public FeatureSnapshot Update(BookSnapshot snapshot)
        {
            int useLevels = ClampLevels(snapshot, levels);
            if (useLevels <= 0)
                return new FeatureSnapshot { TsMs = snapshot.TsMs };

            if (firstTsMs < 0)
                firstTsMs = snapshot.TsMs;

            if (!previous.HasValue)
            {
                previous = snapshot.CloneWithLevels(useLevels);
                return BuildFeatures(snapshot, 0.0, 0.0, 0.0);
            }

            BookSnapshot prev = previous.Value;
            useLevels = Math.Min(useLevels, ClampLevels(prev, levels));
            double raw = ComputeEn(prev, snapshot, useLevels);
            double log = ComputeEnLog(prev, snapshot, useLevels);
            double topLog = ComputeEnLog(prev, snapshot, 1);
            double midChange = 0.0;
            double prevMid = prev.MidPrice;
            double currMid = snapshot.MidPrice;
            if (IsFinite(prevMid) && IsFinite(currMid))
            {
                midChange = currMid - prevMid;
                if (Math.Abs(midChange) > 0.0)
                    nonZeroMidChanges++;
            }

            AddToBucket(snapshot.TsMs, raw, log, topLog, midChange);
            previous = snapshot.CloneWithLevels(useLevels);
            return BuildFeatures(snapshot, raw, log, topLog);
        }

        public static double ComputeEn(BookSnapshot prev, BookSnapshot curr, int levels)
        {
            int useLevels = Math.Min(levels, Math.Min(ClampLevels(prev, levels), ClampLevels(curr, levels)));
            double e = 0.0;
            for (int i = 0; i < useLevels; i++)
            {
                e += (curr.BidPx[i] >= prev.BidPx[i] ? curr.BidSz[i] : 0.0)
                   - (curr.BidPx[i] <= prev.BidPx[i] ? prev.BidSz[i] : 0.0)
                   - (curr.AskPx[i] <= prev.AskPx[i] ? curr.AskSz[i] : 0.0)
                   + (curr.AskPx[i] >= prev.AskPx[i] ? prev.AskSz[i] : 0.0);
            }
            return e;
        }

        public static double ComputeEnLog(BookSnapshot prev, BookSnapshot curr, int levels)
        {
            int useLevels = Math.Min(levels, Math.Min(ClampLevels(prev, levels), ClampLevels(curr, levels)));
            double e = 0.0;
            for (int i = 0; i < useLevels; i++)
            {
                e += (curr.BidPx[i] >= prev.BidPx[i] ? LogSize(curr.BidSz[i]) : 0.0)
                   - (curr.BidPx[i] <= prev.BidPx[i] ? LogSize(prev.BidSz[i]) : 0.0)
                   - (curr.AskPx[i] <= prev.AskPx[i] ? LogSize(curr.AskSz[i]) : 0.0)
                   + (curr.AskPx[i] >= prev.AskPx[i] ? LogSize(prev.AskSz[i]) : 0.0);
            }
            return e;
        }

        public static double CalculateRegressionSlope(IList<double> x, IList<double> y)
        {
            if (x == null || y == null || x.Count != y.Count || x.Count < 2)
                return 0.0;

            double meanX = 0.0;
            double meanY = 0.0;
            for (int i = 0; i < x.Count; i++)
            {
                meanX += x[i];
                meanY += y[i];
            }
            meanX /= x.Count;
            meanY /= y.Count;

            double numerator = 0.0;
            double denominator = 0.0;
            for (int i = 0; i < x.Count; i++)
            {
                double dx = x[i] - meanX;
                numerator += dx * (y[i] - meanY);
                denominator += dx * dx;
            }

            return denominator > 0.0 ? numerator / denominator : 0.0;
        }

        private FeatureSnapshot BuildFeatures(BookSnapshot snapshot, double raw, double log, double topLog)
        {
            double log1 = SumSince(snapshot.TsMs, 1000, b => b.Log);
            double log2 = SumSince(snapshot.TsMs, 2000, b => b.Log);
            double log5 = SumSince(snapshot.TsMs, 5000, b => b.Log);
            double mean = MeanLog();
            double std = StdLog(mean);

            return new FeatureSnapshot
            {
                TsMs = snapshot.TsMs,
                OfiRaw = raw,
                OfiLog = log,
                OfiRaw1S = SumSince(snapshot.TsMs, 1000, b => b.Raw),
                OfiRaw2S = SumSince(snapshot.TsMs, 2000, b => b.Raw),
                OfiRaw5S = SumSince(snapshot.TsMs, 5000, b => b.Raw),
                OfiLog1S = log1,
                OfiLog2S = log2,
                OfiLog5S = log5,
                OfiZ = std > 0.0 ? (log - mean) / std : 0.0,
                OfiTheta = 1.0 - Lag1Autocorr(),
                DepthTopN = SumDepth(snapshot),
                LambdaProxy = LambdaProxy(),
                OfiMulti = log5,
                OfiTop = SumSince(snapshot.TsMs, 5000, b => b.TopLog),
                MidPrice = snapshot.MidPrice,
                AverageMsPerMidChange = AverageMsPerMidChange(snapshot.TsMs),
                NonZeroMidChanges = nonZeroMidChanges
            };
        }

        private void AddToBucket(long tsMs, double raw, double log, double topLog, double midChange)
        {
            long start = tsMs - (tsMs % bucketMs);
            Bucket bucket = buckets.Count > 0 ? buckets[buckets.Count - 1] : null;
            if (bucket == null || bucket.StartMs != start)
            {
                bucket = new Bucket { StartMs = start };
                buckets.Add(bucket);
            }

            bucket.Raw += raw;
            bucket.Log += log;
            bucket.TopLog += topLog;
            bucket.MidChange += midChange;

            while (buckets.Count > rollingBucketLimit)
                buckets.RemoveAt(0);
        }

        private double SumSince(long tsMs, long windowMs, Func<Bucket, double> selector)
        {
            double sum = 0.0;
            long minStart = tsMs - windowMs;
            for (int i = 0; i < buckets.Count; i++)
            {
                if (buckets[i].StartMs >= minStart)
                    sum += selector(buckets[i]);
            }
            return sum;
        }

        private double MeanLog()
        {
            if (buckets.Count == 0)
                return 0.0;
            double sum = 0.0;
            for (int i = 0; i < buckets.Count; i++)
                sum += buckets[i].Log;
            return sum / buckets.Count;
        }

        private double StdLog(double mean)
        {
            if (buckets.Count < 2)
                return 0.0;
            double sum = 0.0;
            for (int i = 0; i < buckets.Count; i++)
            {
                double diff = buckets[i].Log - mean;
                sum += diff * diff;
            }
            return Math.Sqrt(sum / (buckets.Count - 1));
        }

        private double Lag1Autocorr()
        {
            if (buckets.Count < 3)
                return 0.0;

            List<double> x = new List<double>();
            List<double> y = new List<double>();
            for (int i = 1; i < buckets.Count; i++)
            {
                x.Add(buckets[i - 1].Log);
                y.Add(buckets[i].Log);
            }
            double stdX = Std(x);
            double stdY = Std(y);
            if (stdX <= 0.0 || stdY <= 0.0)
                return 0.0;
            return Covariance(x, y) / (stdX * stdY);
        }

        private double LambdaProxy()
        {
            if (buckets.Count < 2)
                return 0.0;

            List<double> x = new List<double>();
            List<double> y = new List<double>();
            for (int i = 0; i < buckets.Count; i++)
            {
                x.Add(buckets[i].Log);
                y.Add(buckets[i].MidChange);
            }
            return CalculateRegressionSlope(x, y);
        }

        private double AverageMsPerMidChange(long tsMs)
        {
            if (firstTsMs < 0 || nonZeroMidChanges <= 0)
                return 1000.0;
            return Math.Max(1.0, (tsMs - firstTsMs) / (double)nonZeroMidChanges);
        }

        private static double SumDepth(BookSnapshot snapshot)
        {
            int useLevels = ClampLevels(snapshot, int.MaxValue);
            double sum = 0.0;
            for (int i = 0; i < useLevels; i++)
                sum += Math.Max(0.0, snapshot.BidSz[i]) + Math.Max(0.0, snapshot.AskSz[i]);
            return sum;
        }

        private static int ClampLevels(BookSnapshot snapshot, int requestedLevels)
        {
            if (snapshot.BidPx == null || snapshot.BidSz == null || snapshot.AskPx == null || snapshot.AskSz == null)
                return 0;
            return Math.Max(0, Math.Min(requestedLevels,
                Math.Min(Math.Min(snapshot.BidPx.Length, snapshot.BidSz.Length),
                    Math.Min(snapshot.AskPx.Length, snapshot.AskSz.Length))));
        }

        private static double LogSize(double size)
        {
            return Math.Log(1.0 + Math.Abs(size));
        }

        private static double[] CopyLevels(double[] values, int levels)
        {
            double[] copy = new double[levels];
            if (values == null)
                return copy;
            Array.Copy(values, copy, Math.Min(values.Length, levels));
            return copy;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double Std(IList<double> values)
        {
            if (values == null || values.Count < 2)
                return 0.0;
            double mean = 0.0;
            for (int i = 0; i < values.Count; i++)
                mean += values[i];
            mean /= values.Count;
            double sum = 0.0;
            for (int i = 0; i < values.Count; i++)
            {
                double diff = values[i] - mean;
                sum += diff * diff;
            }
            return Math.Sqrt(sum / (values.Count - 1));
        }

        private static double Covariance(IList<double> x, IList<double> y)
        {
            if (x == null || y == null || x.Count != y.Count || x.Count < 2)
                return 0.0;
            double meanX = 0.0;
            double meanY = 0.0;
            for (int i = 0; i < x.Count; i++)
            {
                meanX += x[i];
                meanY += y[i];
            }
            meanX /= x.Count;
            meanY /= y.Count;
            double sum = 0.0;
            for (int i = 0; i < x.Count; i++)
                sum += (x[i] - meanX) * (y[i] - meanY);
            return sum / (x.Count - 1);
        }
    }
}
