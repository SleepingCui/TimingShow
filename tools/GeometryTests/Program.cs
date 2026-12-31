using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TimingShow.GeometryTests
{
    internal static class Program
    {
        private const double Eps = 0.01;
        private const bool StatsVisible = true;
        private const bool LogListVisible = false;

        private static int _checks;
        private static int _hardFailures;
        private static int _labelClippedByContainer;
        private static int _labelCases;
        private static int _gridCases;
        private static int _colorCases;
        private static int _colorClampedLabels;
        private static int _sliderResetCases;
        private static int _chromeCases;
        private static int _chromeSelectorOverflows;
        private static int _stableSampleCases;
        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Clipped = new List<string>();

        private static void Main(string[] args)
        {
            string root = FindRepoRoot();
            string libs = Path.Combine(root, "libs");
            string dll = Path.Combine(root, "TimingShow", "bin", "Release", "TimingShow.dll");
            string uiDll = Path.Combine(root, "TimingShow.UI", "bin", "Release", "TimingShow.UI.dll");

            bool dump = args.Length >= 4 && args[0] == "--dump";

            Console.WriteLine("repo   : " + root);
            Console.WriteLine("libs   : " + libs);
            Console.WriteLine("core   : " + dll);
            Console.WriteLine("ui     : " + uiDll);

            if (!File.Exists(dll))
            {
                Console.Error.WriteLine("Cannot find " + dll + "; build TimingShow (Release) first.");
                Environment.Exit(2);
            }

            if (!File.Exists(uiDll))
            {
                Console.Error.WriteLine("Cannot find " + uiDll + "; build TimingShow.UI (Release) first.");
                Environment.Exit(2);
            }

            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string simple = new AssemblyName(e.Name).Name;
                string candidate = Path.Combine(libs, simple + ".dll");
                return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
            };

            _core = Assembly.LoadFrom(dll);
            _ui = Assembly.LoadFrom(uiDll);
            Type window = FindType("TimingShow.HUD.LogGraphWindow.LogGraphWindow");

            MethodInfo contentCore = Require(window, "ContentRectCore");
            MethodInfo containerCore = Require(window, "GraphContainerRectCore");
            MethodInfo rectsCore = Require(window, "GraphRectsCore");

            if (window.GetMethod("PlotRect", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) != null)
            {
                _hardFailures++;
                Failures.Add("LogGraphWindow still exposes a standalone static PlotRect() entry point (two layout implementations exist)");
            }
            if (window.GetMethod("ResolvedPlotRect", BindingFlags.Instance | BindingFlags.NonPublic) == null)
            {
                _hardFailures++;
                Failures.Add("LogGraphWindow is missing ResolvedPlotRect() (the single accessor for this frame's layout result)");
            }
            _checks += 2;

            if (dump)
            {
                DumpCase(contentCore, containerCore, rectsCore,
                    double.Parse(args[1]), double.Parse(args[2]), double.Parse(args[3]),
                    args.Length > 4 ? double.Parse(args[4]) : 64.0,
                    args.Length > 5 ? double.Parse(args[5]) : 0.0);
                return;
            }

            double[] windowWidths = { 480, 600, 900, 1440, 1920, 2560, 700, 480, 1920 };
            double[] windowHeights = { 260, 340, 520, 670, 1080, 1080, 1400, 1080, 260 };
            double[] scales = { 0.75, 1.0, 1.25, 1.5, 2.0, 3.0 };
            double[] labelWidths = { 40, 64, 120, 200 };
            double[] footers = { 0, 20, 40 };

            int cases = 0;

            for (int i = 0; i < windowWidths.Length; i++)
            {
                double w = windowWidths[i];
                double h = windowHeights[i];

                foreach (double scale in scales)
                foreach (double labelWidth in labelWidths)
                foreach (double footer in footers)
                {
                    cases++;
                    RunCase(contentCore, containerCore, rectsCore, w, h, scale, labelWidth, footer);
                }
            }

            RunGridChecks();
            RunColorPanelChecks();
            RunSliderResetChecks();
            RunChromeChecks();
            RunStableSampleChecks();
            RunZoomRangeChecks();

            Console.WriteLine();
            Console.WriteLine("cases             : " + cases);
            Console.WriteLine("assertions        : " + _checks);
            Console.WriteLine("hard failures     : " + _hardFailures);
            Console.WriteLine("labels clipped    : " + _labelClippedByContainer + " / " + _labelCases + " (inside the window but outside graphContainer, entering the RectMask2D clip region)");
            Console.WriteLine("grid line ratios  : " + _gridCases + " sets (all inside the open interval (0,1))");
            Console.WriteLine("color item geom   : " + _colorCases + " sets (extreme combinations clamping label width to 1px: " + _colorClampedLabels + ")");
            Console.WriteLine("slider reset geom : " + _sliderResetCases + " sets (reset button, value column and track stay inside the row)");
            Console.WriteLine("window chrome     : " + _chromeCases + " window/scale combinations (header, sidebar, stats rows, chart selector, clamp)");
            Console.WriteLine("selector overflow : " + _chromeSelectorOverflows + " selector layouts wider than the header room (SelectorRects has no hide/clamp fallback)");
            Console.WriteLine("stable sample     : " + _stableSampleCases + " cases (order, count, determinism, differential, bounded churn)");

            if (Failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Failure details (at most 25):");
                foreach (string line in Failures.Take(25)) Console.WriteLine("  - " + line);
            }

            if (Clipped.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Cases clipped by the container (at most 10, grouped by window size):");
                foreach (string line in Clipped) Console.WriteLine("  - " + line);
            }

            Console.WriteLine();
            Console.WriteLine(_hardFailures == 0 ? "Result: all hard assertions passed." : "Result: hard failures exist, see above.");
            Environment.Exit(_hardFailures == 0 ? 0 : 1);
        }

        private static void RunGridChecks()
        {
            Type drawer = FindType("TimingShow.HUD.ScatterDrawerBase");
            MethodInfo fractions = Require(drawer, "GridLineFractions");

            foreach (int divisions in new[] { -5, 0, 1, 2, 3, 4, 5, 10, 20, 50, 100 })
            {
                int expected = Clamp(divisions, 2, 20) - 1;
                float[] values = (float[])fractions.Invoke(null, new object[] { divisions });
                string id = "grid divisions " + divisions;

                _gridCases++;
                Check(values.Length == expected, id + " : grid line count " + values.Length + " != " + expected);

                for (int i = 0; i < values.Length; i++)
                {
                    Check(values[i] > 0f && values[i] < 1f, id + " : grid line ratio out of range " + values[i]);
                    if (i > 0) Check(values[i] > values[i - 1], id + " : grid line ratios not increasing (" + values[i - 1] + " -> " + values[i] + ")");
                }
            }
        }

        private static void RunColorPanelChecks()
        {
            Type ui = FindType("TimingShow.HUD.LogGraphSettingsUI.LogGraphSettingsUI");
            MethodInfo resetRect = Require(ui, "ColorResetRect");
            MethodInfo labelWidth = Require(ui, "ColorChipLabelWidth");
            MethodInfo swatchSize = Require(ui, "ColorSwatchSize");

            double[] scales = { 0.75, 1.0, 1.25, 1.5, 2.0, 3.0 };
            double[] cellWidths = { 80, 140, 240, 400, 560 };
            double[] chipHeights = { 24, 32, 40, 52, 60 };

            Type rectType = resetRect.GetParameters()[0].ParameterType;

            foreach (double scale in scales)
            foreach (double cellWidth in cellWidths)
            foreach (double chipHeight in chipHeights)
            {
                string id = string.Format("color item {0}x{1} UiScale {2}", cellWidth, chipHeight, scale);
                BoxF chip = new BoxF(0, 0, cellWidth, chipHeight);
                object chipRect = MakeRect(rectType, chip);

                BoxF reset = Box(resetRect.Invoke(null, new object[] { chipRect, (float)scale }));
                double swatch = Convert.ToDouble(swatchSize.Invoke(null, new object[] { (float)chipHeight, (float)scale }));
                double text = Convert.ToDouble(labelWidth.Invoke(null, new object[] { chipRect, (float)scale }));

                _colorCases++;
                Check(chip.Contains(reset, Eps), id + " : reset button escapes the swatch " + reset + " / " + chip);
                Check(reset.Width >= 1 - Eps && reset.Height >= 1 - Eps, id + " : reset button size is invalid " + reset);
                Check(reset.Width <= cellWidth + Eps, id + " : reset button is wider than the swatch " + reset);
                Check(swatch >= 6 - Eps && swatch <= chipHeight + Eps, id + " : swatch size is invalid " + swatch);

                if (cellWidth >= 140 && chipHeight >= 32)
                {
                    Check(text >= 1 - Eps, id + " : label text width clamped below 1px " + text);
                }
                else if (text < 1)
                {
                    _colorClampedLabels++;
                }
            }
        }

        private static void RunSliderResetChecks()
        {
            Type ui = FindType("TimingShow.HUD.LogGraphSettingsUI.LogGraphSettingsUI");
            MethodInfo resetRect = Require(ui, "SliderResetRect");
            MethodInfo valueRect = Require(ui, "SliderValueRect");
            MethodInfo trackRect = Require(ui, "SliderTrackRect");

            double[] scales = { 0.75, 1.0, 1.25, 1.5, 2.0, 2.5, 3.0 };
            double[] rowWidths = { 360, 420, 560, 700, 1120, 1680 };
            Type rectType = resetRect.GetParameters()[0].ParameterType;

            foreach (double scale in scales)
            foreach (double rowWidth in rowWidths)
            {
                string id = string.Format("slider row {0}x{1} UiScale {2}", rowWidth, 22 * scale, scale);
                BoxF row = new BoxF(0, 0, rowWidth, 22 * scale);
                object rowRect = MakeRect(rectType, row);
                BoxF reset = Box(resetRect.Invoke(null, new object[] { rowRect, (float)scale }));
                BoxF value = Box(valueRect.Invoke(null, new object[] { rowRect, (float)scale }));
                BoxF track = Box(trackRect.Invoke(null, new object[] { rowRect, (float)scale }));

                _sliderResetCases++;
                Check(row.Contains(reset, Eps), id + " : reset button escapes the row " + reset + " / " + row);
                Check(row.Contains(value, Eps), id + " : value column escapes the row " + value + " / " + row);
                Check(row.Contains(track, Eps), id + " : track escapes the row " + track + " / " + row);
                Check(reset.Width >= 1 - Eps && reset.Height >= 1 - Eps, id + " : reset button size is invalid " + reset);
                Check(Math.Abs(reset.Width - reset.Height) < Eps, id + " : reset button is not square " + reset);
                Check(value.Width >= 1 - Eps && value.Height >= 1 - Eps, id + " : value column size is invalid " + value);
                Check(reset.X0 >= value.X1 - Eps, id + " : reset button overlaps the value column " + reset + " / " + value);
                Check(track.X1 <= value.X0 - Eps, id + " : track overlaps the value column " + track + " / " + value);
            }
        }

        private static void RunStableSampleChecks()
        {
            Type drawer = FindType("TimingShow.HUD.ScatterDrawerBase");
            MethodInfo select = Require(drawer, "SelectStableSample");
            MethodInfo priority = Require(drawer, "StableSamplePriority");
            int[][] cases =
            {
                new[] { -1, 10 }, new[] { 0, 10 }, new[] { 10, 0 }, new[] { -5, -1 },
                new[] { 2, 2 }, new[] { 5, 10 }, new[] { 37, 5 }, new[] { 4000, 800 },
                new[] { 5000, 800 }, new[] { 5003, 800 }, new[] { 40000, 800 },
                new[] { 5000, 1 }, new[] { 100000, 5000 },
            };

            foreach (int[] pair in cases)
            {
                int total = Math.Max(0, pair[0]);
                int limit = pair[1];
                string id = "stable sample total " + pair[0] + " limit " + limit;
                List<int> candidates = Enumerable.Range(0, total).ToList();
                List<int> snapshot = new List<int>(candidates);
                List<int> selected = StableSample(select, candidates, limit);
                int expected = Math.Max(0, Math.Min(total, limit));
                _stableSampleCases++;

                Check(selected.Count == expected, id + " : count " + selected.Count + " != " + expected);
                Check(candidates.SequenceEqual(snapshot), id + " : input candidates were modified");
                Check(StableSample(select, candidates, limit).SequenceEqual(selected), id + " : result is not deterministic");

                bool ordered = true;
                for (int i = 0; i < selected.Count; i++)
                {
                    if (selected[i] < 0 || selected[i] >= total || (i > 0 && selected[i] <= selected[i - 1])) ordered = false;
                }
                Check(ordered, id + " : sample is not strictly increasing or is out of bounds");
                if (limit >= total) Check(selected.SequenceEqual(candidates), id + " : complete output is not every candidate");
            }

            List<int> sparse = new List<int> { 5, 1, 900, 42, 1000, 99999, 7 };
            sparse.Sort();
            Dictionary<int, ulong> priorities = sparse.ToDictionary(i => i, i => (ulong)priority.Invoke(null, new object[] { i }));
            List<int> expectedSparse = sparse.OrderBy(i => priorities[i]).ThenBy(i => i).Take(3).OrderBy(i => i).ToList();
            Check(StableSample(select, sparse, 3).SequenceEqual(expectedSparse), "stable sample : selected candidates do not match the lowest priorities");

            ulong[] knownPriorities = new ulong[5000];
            for (int i = 0; i < knownPriorities.Length; i++) knownPriorities[i] = (ulong)priority.Invoke(null, new object[] { i });
            Random random = new Random(20261219);
            for (int round = 0; round < 200; round++)
            {
                int total = random.Next(1, knownPriorities.Length + 1);
                int limit = random.Next(1, total + 20);
                List<int> candidates = Enumerable.Range(0, total).ToList();
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int value = candidates[i];
                    candidates[i] = candidates[j];
                    candidates[j] = value;
                }

                List<int> expected = candidates.OrderBy(i => knownPriorities[i]).ThenBy(i => i).Take(limit).OrderBy(i => i).ToList();
                List<int> selected = StableSample(select, candidates, limit);
                _stableSampleCases++;
                Check(selected.SequenceEqual(expected), "stable sample : random case " + round + " total " + total + " limit " + limit + " did not match the ordered priorities");
            }

            CheckStableSampleChurn(select);
        }

        private static void CheckStableSampleChurn(MethodInfo select)
        {
            const int total = 5000;
            const int limit = 800;
            List<int> candidates = Enumerable.Range(0, total).ToList();
            List<int> baseline = StableSample(select, candidates, limit);
            HashSet<int> baselineSet = new HashSet<int>(baseline);

            List<int> appended = new List<int>(candidates) { total };
            List<int> afterAppend = StableSample(select, appended, limit);
            Check(afterAppend.Count == limit, "stable sample : appending one candidate changed the sample count");
            Check(SampleDifference(baseline, afterAppend) <= 2, "stable sample : appending one candidate changed more than one selected index");

            List<int> shifted = Enumerable.Range(1, total).ToList();
            List<int> afterShift = StableSample(select, shifted, limit);
            Check(afterShift.Count == limit, "stable sample : sliding the window changed the sample count");
            Check(SampleDifference(baseline, afterShift) <= 2, "stable sample : sliding the window by one changed more than two selected indices");

            int unselected = candidates.First(i => !baselineSet.Contains(i));
            List<int> withoutUnselected = new List<int>(candidates);
            withoutUnselected.Remove(unselected);
            List<int> afterRemoveUnselected = StableSample(select, withoutUnselected, limit);
            Check(afterRemoveUnselected.SequenceEqual(baseline), "stable sample : removing one unselected candidate changed the sample");

            int removed = baseline[limit / 2];
            List<int> withoutSelected = new List<int>(candidates);
            withoutSelected.Remove(removed);
            List<int> afterRemoveSelected = StableSample(select, withoutSelected, limit);
            Check(afterRemoveSelected.Count == limit && !afterRemoveSelected.Contains(removed), "stable sample : removing one selected candidate did not refill the sample");
            Check(afterRemoveSelected.Except(baseline).Count() == 1, "stable sample : removing one selected candidate added more than one replacement");
            Check(baseline.Except(afterRemoveSelected).SequenceEqual(new[] { removed }), "stable sample : removing one selected candidate changed another selected index");

            List<int> atLimit = Enumerable.Range(0, limit).ToList();
            List<int> atLimitSample = StableSample(select, atLimit, limit);
            Check(atLimitSample.SequenceEqual(atLimit), "stable sample : M == limit did not render every candidate");

            List<int> overLimit = Enumerable.Range(0, limit + 1).ToList();
            List<int> overLimitSample = StableSample(select, overLimit, limit);
            Check(overLimitSample.Count == limit, "stable sample : crossing the limit did not produce exactly limit points");
            Check(SampleDifference(atLimitSample, overLimitSample) <= 2, "stable sample : crossing the limit replaced more than one point");
        }

        private static List<int> StableSample(MethodInfo select, List<int> candidates, int limit)
        {
            List<int> selected = new List<int>();
            select.Invoke(null, new object[] { candidates, limit, selected });
            return selected;
        }

        private static int SampleDifference(List<int> first, List<int> second)
        {
            HashSet<int> difference = new HashSet<int>(first);
            difference.SymmetricExceptWith(second);
            return difference.Count;
        }

        private static void RunChromeChecks()
        {
            Type window = FindType("TimingShow.HUD.LogGraphWindow.LogGraphWindow");
            Type settingsType = FindType("TimingShow.Settings");
            Type modContext = FindType("TimingShow.ModContext");

            FieldInfo settingsField = modContext.GetField("Settings", BindingFlags.Static | BindingFlags.Public);
            FieldInfo scaleField = settingsType.GetField("LogGraph_UIScale", BindingFlags.Instance | BindingFlags.Public);
            object settings = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(settingsType);

            MethodInfo contentCore = Require(window, "ContentRectCore");
            MethodInfo clampSize = Require(window, "ClampSize");
            MethodInfo clampPosition = Require(window, "ClampPosition");
            MethodInfo contentWidth = Require(window, "ContentWidth");
            MethodInfo contentHeight = Require(window, "ContentHeight");
            MethodInfo headerRect = Require(window, "HeaderRect");
            MethodInfo statsColumnWidth = Require(window, "StatsColumnWidth");
            MethodInfo settingsRect = Require(window, "SettingsRect");
            MethodInfo sidebarRect = Require(window, "SidebarRect");
            MethodInfo statsRowMetrics = Require(window, "StatsRowMetrics");
            MethodInfo selectorRects = Require(window, "SelectorRects");

            Type vectorType = clampSize.GetParameters()[0].ParameterType;

            double[] scales = { 0.75, 1.0, 1.25, 1.5, 2.0, 3.0 };
            double[] widths = { 480, 600, 900, 1440, 1920, 2560 };
            double[] heights = { 260, 340, 520, 670, 1080, 1080 };
            double[] screenWidths = { 640, 1280, 1920, 3840 };
            double[] screenHeights = { 480, 720, 1080, 2160 };

            foreach (double scale in scales)
            {
                scaleField.SetValue(settings, (float)scale);
                settingsField.SetValue(null, settings);
                double clampedScale = Math.Min(3.0, Math.Max(0.75, scale));

                double contentInset = PropF(window, "ContentInset");
                double headerHeight = PropF(window, "HeaderHeight");
                double statsMinWidth = PropC(window, "BaseStatsMinWidth") * clampedScale;
                double titleLeft = PropF(window, "TitleLeftPadding");
                double titleRight = PropF(window, "TitleRightPadding");
                double headerPadding = PropF(window, "HeaderPadding");
                double selectorHeight = PropF(window, "SelectorHeight");
                double selectorGap = PropF(window, "SelectorGap");

                Check(Math.Abs(PropF(window, "UiScale") - clampedScale) < 1e-4,
                    "chrome UiScale " + scale + " : UiScale does not reflect LogGraph_UIScale");

                for (int i = 0; i < widths.Length; i++)
                {
                    double w = widths[i];
                    double h = heights[i];
                    string id = string.Format("chrome {0}x{1} UiScale {2}", w, h, scale);
                    _chromeCases++;

                    BoxF windowBox = new BoxF(0, 0, w, h);
                    BoxF content = Box(contentCore.Invoke(null, new object[] { (float)w, (float)h, (float)clampedScale }));
                    double statsPanelWidth = Math.Max(statsMinWidth, content.Width * 0.28);

                    double cw = CallF(contentWidth, (float)w);
                    double ch = CallF(contentHeight, (float)h);
                    Check(Math.Abs(cw - content.Width) < Eps, id + " : ContentWidth disagrees with ContentRectCore " + cw + " vs " + content.Width);
                    Check(Math.Abs(ch - content.Height) < Eps, id + " : ContentHeight disagrees with ContentRectCore " + ch + " vs " + content.Height);
                    Check(Math.Abs(cw - Math.Max(0, w - contentInset * 2)) < Eps, id + " : ContentWidth formula drifted " + cw);
                    Check(Math.Abs(ch - Math.Max(0, h - headerHeight - contentInset * 2)) < Eps, id + " : ContentHeight formula drifted " + ch);
                    Check(windowBox.Contains(content, Eps), id + " : content escapes window " + content);

                    BoxF header = Box(headerRect.Invoke(null, new object[] { (float)w, (float)h }));
                    Check(header.X0 >= -Eps && header.X1 <= w + Eps, id + " : headerRect escapes window horizontally " + header);
                    Check(header.Y0 >= -Eps && header.Y1 <= h + Eps, id + " : headerRect escapes window vertically " + header);
                    Check(Math.Abs(header.Height - headerHeight) < Eps, id + " : headerRect height != HeaderHeight " + header);
                    Check(header.Y0 >= content.Y1 - Eps, id + " : headerRect overlaps content " + header + " / " + content);

                    double statsWidth = CallF(statsColumnWidth, (float)w, true);
                    Check(statsWidth >= statsMinWidth - Eps, id + " : StatsColumnWidth below StatsMinWidth " + statsWidth);
                    Check(statsWidth <= statsPanelWidth + Eps, id + " : StatsColumnWidth above StatsPanelWidth " + statsWidth);
                    double quarter = Math.Max(statsMinWidth, cw * 0.25);
                    Check(statsWidth <= quarter + Eps, id + " : StatsColumnWidth above max(content*0.25, min) " + statsWidth);

                    BoxF sidebar = Box(sidebarRect.Invoke(null, new object[] { (float)w, (float)h, true }));
                    BoxF settingsBox = Box(settingsRect.Invoke(null, new object[] { (float)w, (float)h, StatsVisible, LogListVisible }));
                    Check(Math.Abs(sidebar.Width - statsWidth) < Eps, id + " : SidebarRect width != StatsColumnWidth " + sidebar);
                    Check(Math.Abs(sidebar.Height - ch) < Eps, id + " : SidebarRect height != ContentHeight " + sidebar);
                    Check(content.Contains(sidebar, Eps), id + " : SidebarRect escapes content " + sidebar + " / " + content);
                    Check(content.Contains(settingsBox, Eps), id + " : SettingsRect escapes content " + settingsBox + " / " + content);
                    Check(settingsBox.Width >= 1 - Eps, id + " : SettingsRect width invalid " + settingsBox);
                    Check(settingsBox.X1 <= sidebar.X0 + Eps, id + " : SettingsRect overlaps SidebarRect " + settingsBox + " / " + sidebar);

                    object[] metrics = { (float)ch, 4, 0f, 0f, 0f, 0f, 0f };
                    statsRowMetrics.Invoke(null, metrics);
                    double mHeader = Convert.ToDouble(metrics[2]);
                    double mRowsTop = Convert.ToDouble(metrics[3]);
                    double mRow = Convert.ToDouble(metrics[4]);
                    double mLabel = Convert.ToDouble(metrics[5]);
                    double mValue = Convert.ToDouble(metrics[6]);
                    Check(mHeader >= 1 - Eps, id + " : stats header height invalid " + mHeader);
                    Check(Math.Abs(mRowsTop - mHeader) < Eps, id + " : stats rowsTop != headerHeight " + mRowsTop);
                    Check(mRow >= 1 - Eps, id + " : stats row height invalid " + mRow);
                    Check(mLabel >= -Eps && mLabel <= mRow + Eps, id + " : stats label height invalid " + mLabel + " / row " + mRow);
                    Check(mValue >= 1 - Eps, id + " : stats value height invalid " + mValue);
                    Check(mValue >= mRow - mLabel - Eps, id + " : stats value+label shorter than row " + mValue + "+" + mLabel + " / row " + mRow);
                    Check(mRowsTop + 4 * mRow <= ch + Eps, id + " : stats rows overflow content height " + (mRowsTop + 4 * mRow) + " / " + ch);

                    object sizeVec = MakeVector(vectorType, w, h);
                    object[] chartArgs = { sizeVec, false, null, null };
                    selectorRects.Invoke(null, chartArgs);
                    BoxF chartSelector = Box(chartArgs[2]);
                    BoxF hiddenPlayerSelector = Box(chartArgs[3]);

                    Check(Math.Abs(chartSelector.X1 - (w - titleRight)) < Eps, id + " : chart selector is not right aligned " + chartSelector);
                    Check(Math.Abs(chartSelector.Y1 - (h - headerPadding)) < Eps, id + " : chart selector does not respect the header padding " + chartSelector);
                    Check(Math.Abs(chartSelector.Height - selectorHeight) < Eps, id + " : chart selector height != SelectorHeight " + chartSelector);
                    Check(chartSelector.Height <= headerHeight - headerPadding * 2f + Eps, id + " : chart selector overflows the header band " + chartSelector);
                    Check(chartSelector.Y0 >= h - headerHeight - Eps && chartSelector.Y1 <= h + Eps, id + " : chart selector escapes the header " + chartSelector);
                    Check(hiddenPlayerSelector.Width < Eps && hiddenPlayerSelector.Height < Eps, id + " : player selector is not hidden for single player " + hiddenPlayerSelector);

                    if (w - titleRight - titleLeft >= chartSelector.Width - Eps)
                        Check(chartSelector.X0 >= titleLeft - Eps, id + " : chart selector overlaps the title area " + chartSelector);
                    else
                        _chromeSelectorOverflows++;

                    object[] playerArgs = { sizeVec, true, null, null };
                    selectorRects.Invoke(null, playerArgs);
                    BoxF chartWithPlayer = Box(playerArgs[2]);
                    BoxF playerSelector = Box(playerArgs[3]);

                    Check(chartWithPlayer.Equals(chartSelector), id + " : enabling the player selector moves the chart selector");
                    Check(playerSelector.Width > Eps && Math.Abs(playerSelector.Height - chartSelector.Height) < Eps, id + " : player selector geometry invalid " + playerSelector);
                    Check(Math.Abs(playerSelector.Y0 - chartSelector.Y0) < Eps, id + " : player selector is not on the chart selector row " + playerSelector);
                    Check(Math.Abs(chartSelector.X0 - (playerSelector.X1 + selectorGap)) < Eps, id + " : player selector is not gap-adjacent " + playerSelector + " / " + chartSelector);

                    if (w - titleRight - titleLeft >= chartSelector.Width + selectorGap + playerSelector.Width - Eps)
                        Check(playerSelector.X0 >= titleLeft - Eps, id + " : player selector overlaps the title area " + playerSelector);
                    else
                        _chromeSelectorOverflows++;

                    foreach (double screenW in screenWidths)
                    foreach (double screenH in screenHeights)
                    foreach (double inW in new[] { 100.0, 480.0, 1920.0, 4000.0 })
                    foreach (double inH in new[] { 100.0, 260.0, 1080.0, 3000.0 })
                    {
                        object clamped = clampSize.Invoke(null, new object[] { MakeVector(vectorType, inW, inH), (float)screenW, (float)screenH });
                        double ox = VecX(clamped);
                        double oy = VecY(clamped);
                        Check(ox >= 480 - Eps, id + " : ClampSize width below minimum " + ox);
                        Check(oy >= 260 - Eps, id + " : ClampSize height below minimum " + oy);
                        Check(ox <= Math.Max(480, Math.Min(1920, screenW)) + Eps, id + " : ClampSize width above maximum " + ox);
                        Check(oy <= Math.Max(260, Math.Min(1080, screenH)) + Eps, id + " : ClampSize height above maximum " + oy);

                        object pos = clampPosition.Invoke(null, new object[]
                        {
                            MakeVector(vectorType, -50, screenH + 50),
                            MakeVector(vectorType, ox, oy),
                            (float)screenW, (float)screenH,
                        });
                        double px = VecX(pos);
                        double py = VecY(pos);
                        Check(px >= -Eps && px <= Math.Max(0, screenW - ox) + Eps, id + " : ClampPosition x out of range " + px);
                        Check(py >= -Eps && py <= Math.Max(0, screenH - oy) + Eps, id + " : ClampPosition y out of range " + py);
                    }

                }

                double previousSelectorWidth = -1;
                foreach (double probe in new[] { 480.0, 900.0, 1440.0, 3840.0 })
                {
                    object[] probeArgs = { MakeVector(vectorType, probe, 900), false, null, null };
                    selectorRects.Invoke(null, probeArgs);
                    double probeWidth = Box(probeArgs[2]).Width;
                    if (previousSelectorWidth >= 0)
                        Check(Math.Abs(probeWidth - previousSelectorWidth) < Eps,
                            "chrome UiScale " + scale + " : chart selector width changes with window width " + probe);
                    previousSelectorWidth = probeWidth;
                }
            }
        }

        private static double PropC(Type type, string name)
        {
            FieldInfo f = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) throw new InvalidOperationException("missing static field " + name);
            return Convert.ToDouble(f.GetValue(null));
        }

        private static double PropF(Type type, string name)
        {
            PropertyInfo p = type.GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (p == null) throw new InvalidOperationException("missing static property " + name);
            return Convert.ToDouble(p.GetValue(null));
        }

        private static double CallF(MethodInfo m, params object[] args) => Convert.ToDouble(m.Invoke(null, args));

        private static bool CallBool(MethodInfo m, params object[] args) => Convert.ToBoolean(m.Invoke(null, args));

        private static object MakeVector(Type vectorType, double x, double y) =>
            Activator.CreateInstance(vectorType, (float)x, (float)y);

        private static double VecX(object v) => VecComponent(v, "x");

        private static double VecY(object v) => VecComponent(v, "y");

        private static double VecComponent(object v, string name)
        {
            Type t = v.GetType();
            PropertyInfo p = t.GetProperty(name);
            if (p != null) return Convert.ToDouble(p.GetValue(v));
            FieldInfo f = t.GetField(name);
            if (f == null) throw new InvalidOperationException("vector has no component " + name);
            return Convert.ToDouble(f.GetValue(v));
        }

        private static object MakeRect(Type rectType, BoxF box)
        {
            return Activator.CreateInstance(rectType, (float)box.X, (float)box.Y, (float)box.W, (float)box.H);
        }

        private static BoxF Call(MethodInfo m, double w, double h, double scale)
        {
            return Box(m.Invoke(null, new object[] { (float)w, (float)h, (float)scale }));
        }

        private static BoxF[] CallRects(MethodInfo m, double w, double h, double labelWidth, double footer, double scale)
        {
            object[] args = { (float)w, (float)h, (float)labelWidth, (float)footer, (float)scale, StatsVisible, LogListVisible, null, null, null, null, null, null };
            m.Invoke(null, args);
            return new[] { Box(args[7]), Box(args[8]), Box(args[9]), Box(args[10]), Box(args[11]), Box(args[12]) };
        }

        private static Assembly _core;
        private static Assembly _ui;

        private static Type FindType(string name)
        {
            Type type = _core.GetType(name) ?? _ui.GetType(name);
            if (type == null) throw new InvalidOperationException("missing type " + name + " (not in TimingShow.dll or TimingShow.UI.dll)");
            return type;
        }

        private static MethodInfo Require(Type type, string name)
        {
            MethodInfo m = type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null) throw new InvalidOperationException("missing static method " + name + " (pure-function layout entry point)");
            return m;
        }

        private static void RunZoomRangeChecks()
        {
            Type drawer = FindType("TimingShow.HUD.ScatterDrawerBase");
            Type logDrawer = FindType("TimingShow.HUD.LogScatterDrawer");
            Type liveDrawer = FindType("TimingShow.HUD.TimingScatterDrawer");
            const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            PropertyInfo xLimit = drawer.GetProperty("MaxZoomOutXFactor", instanceFlags);
            PropertyInfo yLimit = drawer.GetProperty("MaxZoomOutYFactor", instanceFlags);
            Check(xLimit != null && yLimit != null, "scatter zoom-out options missing");
            if (xLimit != null && yLimit != null)
            {
                object log = RuntimeHelpers.GetUninitializedObject(logDrawer);
                object live = RuntimeHelpers.GetUninitializedObject(liveDrawer);
                Check(Math.Abs((float)xLimit.GetValue(log) - 1.25f) < Eps, "log scatter x zoom-out limit changed");
                Check(Math.Abs((float)yLimit.GetValue(log) - 2f) < Eps, "log scatter y zoom-out limit changed");
                Check(float.IsPositiveInfinity((float)xLimit.GetValue(live)), "live HUD scatter x zoom-out limit changed");
                Check(float.IsPositiveInfinity((float)yLimit.GetValue(live)), "live HUD scatter y zoom-out limit changed");

                SetDrawerFields(log, 0f, 125000f, 0f, true, -50f, 50f, -2000f, 2000f);
                object[] xLimits = InvokeLimits(drawer.GetMethod("GetXViewLimits", instanceFlags), log);
                Check(Math.Abs((float)xLimits[0] + 15625f) < Eps && Math.Abs((float)xLimits[1] - 140625f) < Eps
                    && Math.Abs((float)xLimits[2] - 125f) < Eps && Math.Abs((float)xLimits[3] - 156250f) < Eps,
                    "log scatter x manual limits changed");
                object[] yLimits = InvokeLimits(drawer.GetMethod("GetYViewLimits", instanceFlags), log);
                Check(Math.Abs((float)yLimits[0] + 100f) < Eps && Math.Abs((float)yLimits[1] - 100f) < Eps
                    && Math.Abs((float)yLimits[2] - 0.1f) < Eps && Math.Abs((float)yLimits[3] - 200f) < Eps,
                    "log scatter y manual limits changed");

                SetDrawerFields(live, 0f, 125000f, 0f, true, -50f, 50f, -2000f, 2000f);
                object[] liveXLimits = InvokeLimits(drawer.GetMethod("GetXViewLimits", instanceFlags), live);
                Check(Math.Abs((float)liveXLimits[0] + 6250f) < Eps && Math.Abs((float)liveXLimits[1] - 131250f) < Eps
                    && Math.Abs((float)liveXLimits[2] - 125f) < Eps && Math.Abs((float)liveXLimits[3] - 137500f) < Eps,
                    "live scatter x limits changed");
                object[] liveYLimits = InvokeLimits(drawer.GetMethod("GetYViewLimits", instanceFlags), live);
                Check(Math.Abs((float)liveYLimits[0] + 10000f) < Eps && Math.Abs((float)liveYLimits[1] - 10000f) < Eps
                    && Math.Abs((float)liveYLimits[2] - 0.1f) < Eps && Math.Abs((float)liveYLimits[3] - 20000f) < Eps,
                    "live scatter y limits changed");

                Check(logDrawer.GetMethod("ResetView", instanceFlags) != null, "scatter reset view entry point missing");
            }

            MethodInfo zoomAxis = drawer.GetMethod("ZoomAxis", BindingFlags.Static | BindingFlags.NonPublic);
            Check(zoomAxis != null, "scatter zoom helper missing");
            if (zoomAxis == null) return;

            string logId = "log scatter zoom";
            float xMin = 0f;
            float xMax = 125000f;
            InvokeZoomAxis(zoomAxis, ref xMin, ref xMax, 0.625f, 1.08f, -15625f, 140625f, 125f, 156250f);
            Check(Math.Abs(xMin + 6250f) < Eps && Math.Abs(xMax - 128750f) < Eps, logId + " : wheel out did not zoom from the default x view " + xMin + ".." + xMax);
            for (int i = 0; i < 100; i++)
                InvokeZoomAxis(zoomAxis, ref xMin, ref xMax, 0.625f, 1.08f, -15625f, 140625f, 125f, 156250f);
            Check(Math.Abs(xMin + 15625f) < Eps && Math.Abs(xMax - 140625f) < Eps, logId + " : x zoom-out did not stop at its limit " + xMin + ".." + xMax);
            InvokeZoomAxis(zoomAxis, ref xMin, ref xMax, 0.625f, 10f, -15625f, 140625f, 125f, 156250f);
            Check(Math.Abs(xMin + 15625f) < Eps && Math.Abs(xMax - 140625f) < Eps, logId + " : further x zoom-out moved beyond its limit " + xMin + ".." + xMax);

            xMin = 0f;
            xMax = 125000f;
            InvokeZoomAxis(zoomAxis, ref xMin, ref xMax, 0.625f, 0.9f, -15625f, 140625f, 125f, 156250f);
            Check(Math.Abs(xMin - 7812.5f) < Eps && Math.Abs(xMax - 120312.5f) < Eps, logId + " : anchored x zoom-in changed " + xMin + ".." + xMax);

            float yMin = -50f;
            float yMax = 50f;
            InvokeZoomAxis(zoomAxis, ref yMin, ref yMax, 0.5f, 1.08f, -100f, 100f, 0.1f, 200f);
            Check(Math.Abs(yMin + 54f) < Eps && Math.Abs(yMax - 54f) < Eps, logId + " : wheel out did not zoom from the default y view " + yMin + ".." + yMax);
            for (int i = 0; i < 100; i++)
                InvokeZoomAxis(zoomAxis, ref yMin, ref yMax, 0.5f, 1.08f, -100f, 100f, 0.1f, 200f);
            Check(Math.Abs(yMin + 100f) < Eps && Math.Abs(yMax - 100f) < Eps, logId + " : y zoom-out did not stop at its limit " + yMin + ".." + yMax);
            InvokeZoomAxis(zoomAxis, ref yMin, ref yMax, 0.5f, 10f, -100f, 100f, 0.1f, 200f);
            Check(Math.Abs(yMin + 100f) < Eps && Math.Abs(yMax - 100f) < Eps, logId + " : further y zoom-out moved beyond its limit " + yMin + ".." + yMax);
            yMin = -50f;
            yMax = 50f;
            InvokeZoomAxis(zoomAxis, ref yMin, ref yMax, 0.5f, 0.9f, -100f, 100f, 0.1f, 200f);
            Check(Math.Abs(yMin + 45f) < Eps && Math.Abs(yMax - 45f) < Eps, logId + " : anchored y zoom-in changed " + yMin + ".." + yMax);

            float liveMin = 0f;
            float liveMax = 125000f;
            InvokeZoomAxis(zoomAxis, ref liveMin, ref liveMax, 0.625f, 10f, -6250f, 131250f, 125f, 137500f);
            Check(Math.Abs(liveMin + 6250f) < Eps && Math.Abs(liveMax - 131250f) < Eps, "live scatter zoom-out range changed " + liveMin + ".." + liveMax);
        }

        private static void InvokeZoomAxis(MethodInfo zoomAxis, ref float min, ref float max, float anchorRatio, float factor,
            float hardMin, float hardMax, float minSpan, float maxSpan)
        {
            object[] args =
            {
                min, max, anchorRatio, factor, hardMin, hardMax, minSpan, maxSpan,
            };
            zoomAxis.Invoke(null, args);
            min = (float)args[0];
            max = (float)args[1];
        }

        private static void SetDrawerFields(object instance, float autoXMin, float autoXMax, float dataXMin, bool useTimeAxis,
            float autoYMin, float autoYMax, float dataYMin, float dataYMax)
        {
            Type type = instance.GetType().BaseType;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetField("_autoXMin", flags).SetValue(instance, autoXMin);
            type.GetField("_autoXMax", flags).SetValue(instance, autoXMax);
            type.GetField("_dataXMin", flags).SetValue(instance, dataXMin);
            type.GetField("_dataXMax", flags).SetValue(instance, 125000f);
            type.GetField("_useTimeAxis", flags).SetValue(instance, useTimeAxis);
            type.GetField("_autoYMin", flags).SetValue(instance, autoYMin);
            type.GetField("_autoYMax", flags).SetValue(instance, autoYMax);
            type.GetField("_dataYMin", flags).SetValue(instance, dataYMin);
            type.GetField("_dataYMax", flags).SetValue(instance, dataYMax);
            type.GetField("_hasData", flags).SetValue(instance, true);
        }

        private static object[] InvokeLimits(MethodInfo method, object instance)
        {
            object[] args = { 0f, 0f, 0f, 0f };
            method.Invoke(instance, args);
            return args;
        }

        private static void RunCase(MethodInfo contentCore, MethodInfo containerCore, MethodInfo rectsCore,
            double w, double h, double scale, double labelWidth, double footer)
        {
            string id = string.Format("window {0}x{1} UiScale {2} labelWidth {3} footer {4}", w, h, scale, labelWidth, footer);

            BoxF window = new BoxF(0, 0, w, h);
            BoxF content = Box(contentCore.Invoke(null, new object[] { (float)w, (float)h, (float)scale }));
            BoxF container = Box(containerCore.Invoke(null, new object[] { (float)w, (float)h, (float)scale, StatsVisible, LogListVisible }));

            object[] args = { (float)w, (float)h, (float)labelWidth, (float)footer, (float)scale, StatsVisible, LogListVisible, null, null, null, null, null, null };
            rectsCore.Invoke(null, args);
            BoxF outContainer = Box(args[7]);
            BoxF yAxis = Box(args[8]);
            BoxF plot = Box(args[9]);
            BoxF xAxis = Box(args[10]);
            BoxF topGutter = Box(args[11]);
            BoxF rightBand = Box(args[12]);

            Check(window.Contains(content, Eps), id + " : content is not contained by window " + content + " / " + window);
            Check(window.Contains(container, Eps), id + " : container is not contained by window " + container + " / " + window);
            Check(content.Contains(container, Eps), id + " : container is not contained by content " + container + " / " + content);
            Check(!container.Equals(window), id + " : container == window (chart border coincides with window border)");
            Check(outContainer.Equals(container), id + " : GraphRectsCore container differs from GraphContainerRectCore");

            foreach (KeyValuePair<string, BoxF> pair in new[]
            {
                new KeyValuePair<string, BoxF>("yAxis", yAxis),
                new KeyValuePair<string, BoxF>("plot", plot),
                new KeyValuePair<string, BoxF>("xAxis", xAxis),
                new KeyValuePair<string, BoxF>("topGutter", topGutter),
                new KeyValuePair<string, BoxF>("rightBand", rightBand),
            })
            {
                Check(container.Contains(pair.Value, Eps), id + " : " + pair.Key + " is not contained by container " + pair.Value + " / " + container);
                Check(window.Contains(pair.Value, Eps), id + " : " + pair.Key + " is not contained by window " + pair.Value + " / " + window);
            }

            Check(plot.Contains(yAxis, Eps), id + " : yAxis is not inside the plot area " + yAxis + " / " + plot);
            Check(plot.Contains(xAxis, Eps), id + " : xAxis is not inside the plot area " + xAxis + " / " + plot);
            Check(plot.Contains(topGutter, Eps), id + " : topGutter is not inside the plot area " + topGutter + " / " + plot);
            Check(plot.Contains(rightBand, Eps), id + " : rightBand is not inside the plot area " + rightBand + " / " + plot);
            Check(yAxis.X1 <= plot.X0 + plot.Width * 0.5 + Eps, id + " : yAxis crosses the plot mid-line");
            Check(xAxis.Y1 <= plot.Y0 + plot.Height * 0.5 + Eps, id + " : xAxis crosses the plot mid-line");
            Check(topGutter.Y0 >= plot.Y1 - plot.Height * 0.5 - Eps, id + " : topGutter crosses the plot mid-line");
            Check(rightBand.X0 >= plot.X1 - plot.Width * 0.5 - Eps, id + " : rightBand crosses the plot mid-line");
            Check(plot.Width >= 1 - Eps && plot.Height >= 1 - Eps, id + " : plot size is invalid " + plot);
            Check(container.Contains(plot, Eps), id + " : plot escapes container " + plot + " / " + container);
            Check(!plot.Equals(window), id + " : plot == window");


            MirrorLabels(id, window, container, plot, yAxis, xAxis, topGutter, rightBand, scale, labelWidth, footer);
        }

        private static void MirrorLabels(string id, BoxF window, BoxF container, BoxF plot,
            BoxF yAxis, BoxF xAxis, BoxF topGutter, BoxF rightBand, double scale, double measuredY, double footer)
        {
            _labelCases++;

            double gap = 6.0 * Math.Max(0.01, scale);
            double bandLeft = yAxis.Width;
            double bandBottom = xAxis.Height;
            double bandRight = rightBand.Width;

            int yFont = Clamp((int)Math.Round(12 * scale), 8, 32);
            double yBoxWidth = measuredY;
            if (bandLeft > 1) yBoxWidth = Math.Min(yBoxWidth, Math.Max(1, bandLeft - gap));
            double yDefaultHeight = 24.0 * (yFont / 12.0);
            double maxHeight = Math.Max(1, plot.Height);
            double topHeight = Math.Min(yDefaultHeight, maxHeight);
            double bottomHeight = Math.Min(yDefaultHeight, maxHeight);
            double midHeight = Math.Min(yDefaultHeight, maxHeight);
            double topCenter = Math.Max(plot.Y1 - topHeight / 2, plot.Y0 + plot.Height * 0.5);
            double bottomCenter = Math.Min(plot.Y0 + bottomHeight / 2, plot.Y0 + plot.Height * 0.5);

            List<BoxF> labels = new List<BoxF>
            {
                new BoxF(plot.X0 + gap, topCenter - topHeight / 2, yBoxWidth, topHeight),
                new BoxF(plot.X0 + gap, plot.Y0 + plot.Height * 0.5 - midHeight / 2, yBoxWidth, midHeight),
                new BoxF(plot.X0 + gap, bottomCenter - bottomHeight / 2, yBoxWidth, bottomHeight),
            };

            int xFont = Clamp((int)Math.Round(11 * scale), 8, 32);
            double xLabelHeight = 16.0 * (xFont / 12.0);
            double axisY = 3.0 * scale;
            if (bandBottom > 1) axisY = Math.Min(axisY, Math.Max(0, bandBottom - xLabelHeight));
            double rowLeft = bandLeft > 1 ? Math.Min(bandLeft, plot.Width * 0.5) : 2 * scale;
            double rowRight = plot.Width - 2 * scale;
            double xMaxWidth = Math.Max(1, (rowRight - rowLeft) * 0.5);
            double xWidth = Math.Min(measuredY * 2.2, xMaxWidth);
            double xHeight = xLabelHeight;
            if (bandBottom > 1) xHeight = Math.Min(xHeight, Math.Max(1, bandBottom - axisY));
            labels.Add(new BoxF(plot.X0 + rowLeft, plot.Y0 + axisY, xWidth, xHeight));
            labels.Add(new BoxF(plot.X1 - 2 * scale - xWidth, plot.Y0 + axisY, xWidth, xHeight));

            int avgFont = Clamp((int)Math.Round(12 * scale), 8, 32);
            double avgWidth = Math.Max(24.0, measuredY * 1.6);
            double ratioWidth = Math.Max(24.0, plot.Width * 0.28);
            if (avgWidth > ratioWidth) avgWidth = ratioWidth;
            if (bandRight > 1)
            {
                double bandWidth = Math.Max(24.0, bandRight - 6 * scale);
                if (avgWidth > bandWidth) avgWidth = bandWidth;
            }
            avgWidth = Math.Min(avgWidth, Math.Max(1, plot.Width - 6 * scale));
            double avgHeight = Math.Min(24.0 * (avgFont / 12.0), Math.Max(1, plot.Height));
            double avgHalf = avgHeight * 0.5;
            double avgCenter = Math.Min(Math.Max(plot.Y0 + plot.Height * 0.5, plot.Y0 + avgHalf), Math.Max(plot.Y0 + avgHalf, plot.Y1 - avgHalf));
            labels.Add(new BoxF(plot.X1 - 6 * scale - avgWidth, avgCenter - avgHeight / 2, avgWidth, avgHeight));

            LastLabels.Clear();
            LastLabels.AddRange(labels);

            string[] labelNames = { "Y-top", "Y-mid", "Y-bottom", "X-start", "X-end", "Avg" };
            for (int i = 0; i < labels.Count; i++)
            {
                BoxF label = labels[i];
                string labelName = i < labelNames.Length ? labelNames[i] : ("#" + i);
                Check(plot.Contains(label, Eps), id + " : label " + labelName + " escapes the plot area " + label + " / " + plot);
                Check(window.Contains(label, Eps), id + " : label " + labelName + " escapes window " + label + " / " + window);

                if (!container.Contains(label, Eps))
                {
                    _labelClippedByContainer++;
                    if (Clipped.Count < 10) Clipped.Add(id + " label " + labelName + " " + label + " outside container " + container);
                }
            }
        }

        private static readonly List<BoxF> LastLabels = new List<BoxF>();

        private static void DumpCase(MethodInfo contentCore, MethodInfo containerCore, MethodInfo rectsCore,
            double w, double h, double scale, double labelWidth, double footer)
        {
            BoxF content = Call(contentCore, w, h, scale);
            BoxF containerCoreRect = Call(containerCore, w, h, scale);
            BoxF[] rects = CallRects(rectsCore, w, h, labelWidth, footer, scale);
            Console.WriteLine();
            Console.WriteLine("window " + w + "x" + h + "  UiScale " + scale + "  labelWidth " + labelWidth + "  footer " + footer);
            Console.WriteLine("  window           " + new BoxF(0, 0, w, h));
            Console.WriteLine("  contentRect      " + content);
            Console.WriteLine("  container(=core) " + containerCoreRect);
            Console.WriteLine("  graphRects.cont  " + rects[0]);
            Console.WriteLine("  yAxisRect        " + rects[1]);
            Console.WriteLine("  plotRect         " + rects[2]);
            Console.WriteLine("  xAxisRect        " + rects[3]);
            Console.WriteLine("  topGutterRect    " + rects[4]);
            Console.WriteLine("  rightBandRect    " + rects[5]);
            MirrorLabels("dump", new BoxF(0, 0, w, h), rects[0], rects[2], rects[1], rects[3], rects[4], rects[5], scale, labelWidth, footer);
            string[] names = { "Y-top", "Y-mid", "Y-bottom", "X-start", "X-end", "Avg" };
            for (int i = 0; i < LastLabels.Count && i < names.Length; i++)
                Console.WriteLine("  " + names[i].PadRight(9) + "       " + LastLabels[i]);
        }

        private static void Check(bool ok, string message)
        {
            _checks++;
            if (ok) return;
            _hardFailures++;
            if (Failures.Count < 200) Failures.Add(message);
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        private static BoxF Box(object rect)
        {
            if (rect == null) throw new ArgumentNullException(nameof(rect));
            Type t = rect.GetType();
            double x = Convert.ToDouble(t.GetProperty("x").GetValue(rect));
            double y = Convert.ToDouble(t.GetProperty("y").GetValue(rect));
            double w = Convert.ToDouble(t.GetProperty("width").GetValue(rect));
            double h = Convert.ToDouble(t.GetProperty("height").GetValue(rect));
            return new BoxF(x, y, w, h);
        }

        private static string FindRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
            {
                if (Directory.Exists(Path.Combine(dir, "libs")) && Directory.Exists(Path.Combine(dir, "TimingShow"))) return dir;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }

            throw new InvalidOperationException("Cannot locate the repository root (it must contain libs/ and TimingShow/)");
        }

        private readonly struct BoxF
        {
            public readonly double X;
            public readonly double Y;
            public readonly double W;
            public readonly double H;

            public BoxF(double x, double y, double w, double h)
            {
                X = x;
                Y = y;
                W = w;
                H = h;
            }

            public double X0 => X;
            public double Y0 => Y;
            public double X1 => X + W;
            public double Y1 => Y + H;
            public double Width => W;
            public double Height => H;

            public bool Contains(BoxF other, double eps) =>
                other.X0 >= X0 - eps && other.Y0 >= Y0 - eps && other.X1 <= X1 + eps && other.Y1 <= Y1 + eps;

            public bool Equals(BoxF other) =>
                Math.Abs(X - other.X) < Eps && Math.Abs(Y - other.Y) < Eps &&
                Math.Abs(W - other.W) < Eps && Math.Abs(H - other.H) < Eps;

            public override string ToString() =>
                string.Format("[{0:F2},{1:F2}]-[{2:F2},{3:F2}]", X0, Y0, X1, Y1);
        }
    }
}
