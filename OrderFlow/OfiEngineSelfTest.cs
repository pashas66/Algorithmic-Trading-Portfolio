#region Using declarations
using System;
using System.Collections.Generic;
using System.Globalization;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
    public static class OfiEngineSelfTest
    {
        public static string RunSelfTest()
        {
            int assertions = 0;
            CaseA(ref assertions);
            CaseB(ref assertions);
            CaseC(ref assertions);
            LogScaleCompression(ref assertions);
            Determinism(ref assertions);
            LambdaSlope(ref assertions);
            MultiLevelShift(ref assertions);
            return string.Format(CultureInfo.InvariantCulture, "OFI_SELFTEST_PASS assertions={0}", assertions);
        }

        private static void CaseA(ref int assertions)
        {
            OfiEngine.BookSnapshot prev = Snapshot(0, new[] { 100.0 }, new[] { 50.0 }, new[] { 101.0 }, new[] { 40.0 });
            OfiEngine.BookSnapshot curr = Snapshot(500, new[] { 100.0 }, new[] { 60.0 }, new[] { 101.0 }, new[] { 35.0 });
            AssertClose("case_a_raw", 15.0, OfiEngine.ComputeEn(prev, curr, 1), 1e-12, ref assertions);
        }

        private static void CaseB(ref int assertions)
        {
            OfiEngine.BookSnapshot prev = Snapshot(0, new[] { 100.0 }, new[] { 50.0 }, new[] { 102.0 }, new[] { 30.0 });
            OfiEngine.BookSnapshot curr = Snapshot(500, new[] { 101.0 }, new[] { 20.0 }, new[] { 102.0 }, new[] { 30.0 });
            AssertClose("case_b_raw", 20.0, OfiEngine.ComputeEn(prev, curr, 1), 1e-12, ref assertions);
        }

        private static void CaseC(ref int assertions)
        {
            OfiEngine.BookSnapshot prev = Snapshot(0, new[] { 99.0 }, new[] { 10.0 }, new[] { 101.0 }, new[] { 40.0 });
            OfiEngine.BookSnapshot curr = Snapshot(500, new[] { 99.0 }, new[] { 10.0 }, new[] { 100.0 }, new[] { 25.0 });
            AssertClose("case_c_raw", -25.0, OfiEngine.ComputeEn(prev, curr, 1), 1e-12, ref assertions);
        }

        private static void LogScaleCompression(ref int assertions)
        {
            OfiEngine.BookSnapshot prev = Snapshot(0, new[] { 100.0 }, new[] { 50.0 }, new[] { 101.0 }, new[] { 40.0 });
            OfiEngine.BookSnapshot curr = Snapshot(500, new[] { 100.0 }, new[] { 60.0 }, new[] { 101.0 }, new[] { 35.0 });
            double expected = Math.Log(61.0) - Math.Log(51.0) - Math.Log(36.0) + Math.Log(41.0);
            double log = OfiEngine.ComputeEnLog(prev, curr, 1);
            AssertClose("case_a_log", expected, log, 1e-9, ref assertions);
            AssertTrue("log_compresses_tail", Math.Abs(log) < Math.Abs(OfiEngine.ComputeEn(prev, curr, 1)), ref assertions);
        }

        private static void Determinism(ref int assertions)
        {
            OfiEngine a = new OfiEngine(2);
            OfiEngine b = new OfiEngine(2);
            OfiEngine.FeatureSnapshot af = new OfiEngine.FeatureSnapshot();
            OfiEngine.FeatureSnapshot bf = new OfiEngine.FeatureSnapshot();
            foreach (OfiEngine.BookSnapshot snap in Series())
            {
                af = a.Update(snap);
                bf = b.Update(snap);
            }
            AssertClose("deterministic_z", af.OfiZ, bf.OfiZ, 1e-12, ref assertions);
            AssertClose("deterministic_theta", af.OfiTheta, bf.OfiTheta, 1e-12, ref assertions);
            AssertClose("deterministic_lambda", af.LambdaProxy, bf.LambdaProxy, 1e-12, ref assertions);
        }

        private static void LambdaSlope(ref int assertions)
        {
            List<double> x = new List<double>();
            List<double> y = new List<double>();
            const double slope = 0.25;
            for (int i = 1; i <= 8; i++)
            {
                x.Add(i);
                y.Add(i * slope);
            }
            AssertClose("lambda_slope", slope, OfiEngine.CalculateRegressionSlope(x, y), 1e-6, ref assertions);
        }

        private static void MultiLevelShift(ref int assertions)
        {
            OfiEngine.BookSnapshot prev = Snapshot(
                0,
                new[] { 100.0, 99.75 },
                new[] { 50.0, 40.0 },
                new[] { 100.25, 100.5 },
                new[] { 45.0, 35.0 });
            OfiEngine.BookSnapshot curr = Snapshot(
                500,
                new[] { 100.0, 99.75 },
                new[] { 50.0, 40.0 },
                new[] { 100.25, 100.5 },
                new[] { 45.0, 35.0 });
            AssertClose("no_shift_artifact", 0.0, OfiEngine.ComputeEn(prev, curr, 2), 1e-12, ref assertions);
        }

        private static IEnumerable<OfiEngine.BookSnapshot> Series()
        {
            yield return Snapshot(0, new[] { 100.0, 99.75 }, new[] { 50.0, 40.0 }, new[] { 100.25, 100.5 }, new[] { 45.0, 35.0 });
            yield return Snapshot(500, new[] { 100.0, 99.75 }, new[] { 55.0, 35.0 }, new[] { 100.25, 100.5 }, new[] { 40.0, 38.0 });
            yield return Snapshot(1000, new[] { 100.25, 100.0 }, new[] { 42.0, 50.0 }, new[] { 100.5, 100.75 }, new[] { 39.0, 31.0 });
            yield return Snapshot(1500, new[] { 100.25, 100.0 }, new[] { 44.0, 48.0 }, new[] { 100.5, 100.75 }, new[] { 41.0, 33.0 });
            yield return Snapshot(2000, new[] { 100.0, 99.75 }, new[] { 53.0, 43.0 }, new[] { 100.25, 100.5 }, new[] { 44.0, 39.0 });
        }

        private static OfiEngine.BookSnapshot Snapshot(long tsMs, double[] bidPx, double[] bidSz, double[] askPx, double[] askSz)
        {
            return new OfiEngine.BookSnapshot(tsMs, bidPx, bidSz, askPx, askSz);
        }

        private static void AssertClose(string name, double expected, double actual, double tolerance, ref int assertions)
        {
            assertions++;
            if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "{0}: expected {1}, actual {2}", name, expected, actual));
        }

        private static void AssertTrue(string name, bool condition, ref int assertions)
        {
            assertions++;
            if (!condition)
                throw new InvalidOperationException(name + ": expected true");
        }
    }
}
