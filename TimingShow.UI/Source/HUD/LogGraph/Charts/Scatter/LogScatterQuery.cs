using System;
using System.Globalization;

namespace TimingShow.HUD
{
    internal sealed class LogScatterQuery : IEquatable<LogScatterQuery>
    {
        internal static readonly LogScatterQuery Empty = new LogScatterQuery();

        internal bool HasTiming => _hasMinTiming || _hasMaxTiming;
        internal bool HasHit => _hasMinHit || _hasMaxHit;
        internal int JudgeMask => _judgeMask;
        internal bool HasFilter => HasTiming || HasHit || _judgeMask != LogScatterJudgeLegend.AllMask;

        private bool _hasMinTiming;
        private bool _hasMaxTiming;
        private float _minTiming;
        private float _maxTiming;
        private bool _minTimingInclusive = true;
        private bool _maxTimingInclusive = true;
        private bool _hasMinHit;
        private bool _hasMaxHit;
        private int _minHit;
        private int _maxHit;
        private bool _minHitInclusive = true;
        private bool _maxHitInclusive = true;
        private int _judgeMask = LogScatterJudgeLegend.AllMask;

        internal bool IncludesTiming(float value)
        {
            if (_hasMinTiming && (_minTimingInclusive ? value < _minTiming : value <= _minTiming)) return false;
            if (_hasMaxTiming && (_maxTimingInclusive ? value > _maxTiming : value >= _maxTiming)) return false;
            return true;
        }

        internal bool IncludesHit(int ordinal)
        {
            if (_hasMinHit && (_minHitInclusive ? ordinal < _minHit : ordinal <= _minHit)) return false;
            if (_hasMaxHit && (_maxHitInclusive ? ordinal > _maxHit : ordinal >= _maxHit)) return false;
            return true;
        }

        internal static bool TryParse(string text, out LogScatterQuery query)
        {
            query = Empty;
            if (string.IsNullOrWhiteSpace(text)) return true;

            string normalized = text.Replace('：', ':').Replace('～', '~').Replace('，', ',');
            string[] terms = normalized.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            LogScatterQuery result = new LogScatterQuery();
            for (int i = 0; i < terms.Length; i++)
            {
                if (!ApplyTerm(result, terms[i])) return false;
            }

            query = result;
            return true;
        }

        private static bool ApplyTerm(LogScatterQuery query, string term)
        {
            int colon = term.IndexOf(':');
            if (colon < 0)
            {
                if (term[0] == '#') return TryApplyHit(query, term.Substring(1));
                return TryApplyJudge(query, term);
            }
            if (colon == 0) return false;

            string key = term.Substring(0, colon).ToLowerInvariant();
            string value = term.Substring(colon + 1);
            if (value.Length == 0) return false;

            switch (key)
            {
                case "t":
                case "timing":
                case "offset":
                case "偏移":
                    return TryApplyTiming(query, value);
                case "#":
                case "h":
                case "hit":
                case "hits":
                case "n":
                case "count":
                case "index":
                case "idx":
                case "击打":
                case "次数":
                    return TryApplyHit(query, value);
                case "j":
                case "judge":
                case "judgment":
                case "judgement":
                case "result":
                case "判定":
                    return TryApplyJudge(query, value);
                default:
                    return false;
            }
        }

        private static bool TryApplyTiming(LogScatterQuery query, string value)
        {
            if (TrySplitComparator(value, out string comparator, out string operand))
            {
                if (!TryParseNumber(operand, out float bound)) return false;
                bool hasMin = false;
                bool hasMax = false;
                bool minInclusive = true;
                bool maxInclusive = true;
                switch (comparator)
                {
                    case ">=":
                    case "≥":
                        hasMin = true;
                        break;
                    case ">":
                        hasMin = true;
                        minInclusive = false;
                        break;
                    case "<=":
                    case "≤":
                        hasMax = true;
                        break;
                    case "<":
                        hasMax = true;
                        maxInclusive = false;
                        break;
                    case "=":
                    case "==":
                        hasMin = true;
                        hasMax = true;
                        break;
                    default:
                        return false;
                }
                MergeTiming(query, hasMin, bound, minInclusive, hasMax, bound, maxInclusive);
                return true;
            }

            int separator = value.IndexOf("..", StringComparison.Ordinal);
            int separatorLength = 2;
            if (separator < 0)
            {
                separator = value.IndexOf('~');
                separatorLength = 1;
            }

            bool hasLower;
            bool hasUpper;
            float lower = 0f;
            float upper = 0f;
            if (separator < 0)
            {
                if (!TryParseNumber(value, out lower)) return false;
                hasLower = true;
                hasUpper = true;
                upper = lower;
            }
            else
            {
                string lowerText = value.Substring(0, separator);
                string upperText = value.Substring(separator + separatorLength);
                hasLower = lowerText.Length > 0;
                hasUpper = upperText.Length > 0;
                if (!hasLower && !hasUpper) return false;
                if (hasLower && !TryParseNumber(lowerText, out lower)) return false;
                if (hasUpper && !TryParseNumber(upperText, out upper)) return false;
                if (hasLower && hasUpper && lower > upper) return false;
            }

            MergeTiming(query, hasLower, lower, true, hasUpper, upper, true);
            return true;
        }

        private static void MergeTiming(LogScatterQuery query, bool hasMin, float min, bool minInclusive,
            bool hasMax, float max, bool maxInclusive)
        {
            if (hasMin)
            {
                if (!query._hasMinTiming || min > query._minTiming)
                {
                    query._hasMinTiming = true;
                    query._minTiming = min;
                    query._minTimingInclusive = minInclusive;
                }
                else if (min == query._minTiming)
                {
                    query._minTimingInclusive &= minInclusive;
                }
            }

            if (hasMax)
            {
                if (!query._hasMaxTiming || max < query._maxTiming)
                {
                    query._hasMaxTiming = true;
                    query._maxTiming = max;
                    query._maxTimingInclusive = maxInclusive;
                }
                else if (max == query._maxTiming)
                {
                    query._maxTimingInclusive &= maxInclusive;
                }
            }
        }

        private static bool TryApplyHit(LogScatterQuery query, string value)
        {
            if (TrySplitComparator(value, out string comparator, out string operand))
            {
                if (!TryParseHit(operand, out int bound)) return false;
                bool hasMin = false;
                bool hasMax = false;
                bool minInclusive = true;
                bool maxInclusive = true;
                switch (comparator)
                {
                    case ">=":
                    case "≥":
                        hasMin = true;
                        break;
                    case ">":
                        hasMin = true;
                        minInclusive = false;
                        break;
                    case "<=":
                    case "≤":
                        hasMax = true;
                        break;
                    case "<":
                        hasMax = true;
                        maxInclusive = false;
                        break;
                    case "=":
                    case "==":
                        hasMin = true;
                        hasMax = true;
                        break;
                    default:
                        return false;
                }
                MergeHits(query, hasMin, bound, minInclusive, hasMax, bound, maxInclusive);
                return true;
            }

            int separator = value.IndexOf("..", StringComparison.Ordinal);
            int separatorLength = 2;
            bool dashSeparator = false;
            if (separator < 0)
            {
                separator = value.IndexOf('~');
                separatorLength = 1;
            }
            if (separator < 0)
            {
                separator = value.Length > 1 ? value.IndexOf('-', 1) : -1;
                separatorLength = 1;
                dashSeparator = separator > 0;
            }

            bool hasLower;
            bool hasUpper;
            int lower = 0;
            int upper = 0;
            if (separator < 0)
            {
                if (!TryParseHit(value, out lower)) return false;
                hasLower = true;
                hasUpper = true;
                upper = lower;
            }
            else
            {
                string lowerText = value.Substring(0, separator);
                string upperText = value.Substring(separator + separatorLength);
                hasLower = lowerText.Length > 0;
                hasUpper = upperText.Length > 0;
                if (!hasLower && !hasUpper) return false;
                if (dashSeparator && (!hasLower || !hasUpper)) return false;
                if (hasLower && !TryParseHit(lowerText, out lower)) return false;
                if (hasUpper && !TryParseHit(upperText, out upper)) return false;
                if (hasLower && hasUpper && lower > upper) return false;
            }

            MergeHits(query, hasLower, lower, true, hasUpper, upper, true);
            return true;
        }

        private static void MergeHits(LogScatterQuery query, bool hasMin, int min, bool minInclusive,
            bool hasMax, int max, bool maxInclusive)
        {
            if (hasMin)
            {
                if (!query._hasMinHit || min > query._minHit)
                {
                    query._hasMinHit = true;
                    query._minHit = min;
                    query._minHitInclusive = minInclusive;
                }
                else if (min == query._minHit)
                {
                    query._minHitInclusive &= minInclusive;
                }
            }

            if (hasMax)
            {
                if (!query._hasMaxHit || max < query._maxHit)
                {
                    query._hasMaxHit = true;
                    query._maxHit = max;
                    query._maxHitInclusive = maxInclusive;
                }
                else if (max == query._maxHit)
                {
                    query._maxHitInclusive &= maxInclusive;
                }
            }
        }

        private static bool TryApplyJudge(LogScatterQuery query, string value)
        {
            string[] names = value.Split(new[] { ',', '|', '/' }, StringSplitOptions.None);
            int mask = 0;
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i].Trim().ToLowerInvariant();
                if (name.Length == 0) return false;
                int bit = JudgeBit(name);
                if (bit < 0) return false;
                if (bit == LogScatterJudgeLegend.Count)
                    mask = LogScatterJudgeLegend.AllMask;
                else
                    mask |= 1 << bit;
            }

            query._judgeMask &= mask;
            return true;
        }

        private static int JudgeBit(string name)
        {
            switch (name)
            {
                case "xp":
                case "x-perfect":
                case "x_perfect":
                case "xperfect":
                    return LogScatterJudgeLegend.XPerfect;
                case "p":
                case "perfect":
                case "earlyperfect":
                case "perfectminus":
                case "perfectplus":
                case "lateperfect":
                case "legacyperfect":
                    return LogScatterJudgeLegend.Perfect;
                case "e":
                case "early":
                case "veryearly":
                case "tooearly":
                    return LogScatterJudgeLegend.Early;
                case "l":
                case "late":
                case "verylate":
                case "toolate":
                    return LogScatterJudgeLegend.Late;
                case "m":
                case "miss":
                case "failmiss":
                case "failoverload":
                    return LogScatterJudgeLegend.Miss;
                case "o":
                case "other":
                case "multipress":
                case "overpress":
                case "midspin":
                case "failedfloor":
                    return LogScatterJudgeLegend.Other;
                case "all":
                case "any":
                case "*":
                    return LogScatterJudgeLegend.Count;
                default:
                    return -1;
            }
        }

        private static bool TrySplitComparator(string value, out string comparator, out string operand)
        {
            comparator = null;
            operand = null;
            string[] comparators = { ">=", "<=", "==", ">", "<", "=", "≥", "≤" };
            for (int i = 0; i < comparators.Length; i++)
            {
                string candidate = comparators[i];
                if (!value.StartsWith(candidate, StringComparison.Ordinal)) continue;
                if (value.Length == candidate.Length) return false;
                comparator = candidate;
                operand = value.Substring(candidate.Length);
                return true;
            }
            return false;
        }

        private static bool TryParseNumber(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text)) return false;
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool TryParseHit(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return false;
            return value > 0;
        }

        public bool Equals(LogScatterQuery other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null) return false;
            return _hasMinTiming == other._hasMinTiming
                && _hasMaxTiming == other._hasMaxTiming
                && _minTiming.Equals(other._minTiming)
                && _maxTiming.Equals(other._maxTiming)
                && _minTimingInclusive == other._minTimingInclusive
                && _maxTimingInclusive == other._maxTimingInclusive
                && _hasMinHit == other._hasMinHit
                && _hasMaxHit == other._hasMaxHit
                && _minHit == other._minHit
                && _maxHit == other._maxHit
                && _minHitInclusive == other._minHitInclusive
                && _maxHitInclusive == other._maxHitInclusive
                && _judgeMask == other._judgeMask;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as LogScatterQuery);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _hasMinTiming.GetHashCode();
                hash = hash * 31 + _hasMaxTiming.GetHashCode();
                hash = hash * 31 + _minTiming.GetHashCode();
                hash = hash * 31 + _maxTiming.GetHashCode();
                hash = hash * 31 + _minTimingInclusive.GetHashCode();
                hash = hash * 31 + _maxTimingInclusive.GetHashCode();
                hash = hash * 31 + _hasMinHit.GetHashCode();
                hash = hash * 31 + _hasMaxHit.GetHashCode();
                hash = hash * 31 + _minHit;
                hash = hash * 31 + _maxHit;
                hash = hash * 31 + _minHitInclusive.GetHashCode();
                hash = hash * 31 + _maxHitInclusive.GetHashCode();
                hash = hash * 31 + _judgeMask;
                return hash;
            }
        }
    }
}
