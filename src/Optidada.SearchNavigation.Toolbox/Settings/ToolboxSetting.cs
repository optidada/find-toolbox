using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>One <see cref="ToolboxOptions"/> property on the settings page: texts, limits and conversion to and from form text.</summary>
    internal sealed class ToolboxSetting
    {
        private const string General = "Search text";
        private const string Synonyms = "Synonyms";
        private const string Ranking = "Ranking";
        private const string Fuzzy = "Typos and partial words";
        private const string EditView = "Search in the CMS edit view";
        private const string Loading = "Loading synonyms from Find";

        private static readonly Regex MinimumShouldMatchSyntax = new Regex(@"^(-?\d+%?|\d+<-?\d+%?( \d+<-?\d+%?)*)?$");

        /// <summary>All settings, in the order of the page.</summary>
        public static readonly IReadOnlyList<ToolboxSetting> All = new[]
        {
            new ToolboxSetting(nameof(ToolboxOptions.BooleanOperators), General, "AND, OR and NOT in capitals", "Ignore: treated as ordinary text, so pasted text in capitals works. Respect: used as search operators, and the toolbox leaves those searches alone."),
            new ToolboxSetting(nameof(ToolboxOptions.MaxQueryTerms), General, "Most words used from a search", "Words after this are ignored.", 1, 200),
            new ToolboxSetting(nameof(ToolboxOptions.IgnoreStopWords), General, "Ignore filler words", "\"the northwind tv\" finds the same as \"northwind tv\". Used by MinimumShouldMatch() when the search has a language."),
            new ToolboxSetting(nameof(ToolboxOptions.MaxBoostedQueryLength), General, "Longest query with weights", "Find rejects queries over 150 characters that contain weights or typo matching. Synonyms are left out until the query fits. 0 = no limit.", 0, 10000),

            new ToolboxSetting(nameof(ToolboxOptions.SynonymBoost), Synonyms, "Synonym weight", "How much a synonym counts compared to the visitor's own word. 1 = the same.", 0, 10),
            new ToolboxSetting(nameof(ToolboxOptions.StemSynonymLookup), Synonyms, "Match other forms of a word", "\"notebooks\" also uses the synonyms of \"notebook\"."),
            new ToolboxSetting(nameof(ToolboxOptions.MaxSynonymsPerPhrase), Synonyms, "Most synonyms per word or phrase", null, 1, 100),
            new ToolboxSetting(nameof(ToolboxOptions.MaxExpandedPhrases), Synonyms, "Most words or phrases given synonyms per search", null, 0, 50),
            new ToolboxSetting(nameof(ToolboxOptions.MaxSynonymPhraseTerms), Synonyms, "Longest synonym phrase, in words", null, 1, 50),

            new ToolboxSetting(nameof(ToolboxOptions.PhraseBoost), Ranking, "Field contains the phrase", "Weight in UsingRelevanceImproved().", 0, 1000),
            new ToolboxSetting(nameof(ToolboxOptions.PhrasePrefixBoost), Ranking, "Field starts with the phrase", "Weight in UsingRelevanceImproved().", 0, 1000),
            new ToolboxSetting(nameof(ToolboxOptions.PrefixBoost), Ranking, "Field starts with the word", "Weight in UsingRelevanceImproved(), for searches with one word.", 0, 1000),
            new ToolboxSetting(nameof(ToolboxOptions.SynonymVariationBoostFactor), Ranking, "Same matches through a synonym", "Multiplies the three weights above. 1 = the same as the visitor's own words.", 0, 10),
            new ToolboxSetting(nameof(ToolboxOptions.PhraseSlop), Ranking, "Extra words allowed inside a phrase", null, 0, 20),
            new ToolboxSetting(nameof(ToolboxOptions.MaxRelevanceTerms), Ranking, "Most words in a phrase", null, 1, 50),
            new ToolboxSetting(nameof(ToolboxOptions.MaxQueriesForMatch), Ranking, "Most variations of a search", "The search itself plus variations with synonyms.", 1, 20),
            new ToolboxSetting(nameof(ToolboxOptions.MinPrefixLength), Ranking, "Shortest word for \"starts with\"", "In characters.", 1, 20),

            new ToolboxSetting(nameof(ToolboxOptions.FuzzyBoost), Fuzzy, "Typo match weight", "Used when FuzzyMatch() is called without a weight.", 0, 100),
            new ToolboxSetting(nameof(ToolboxOptions.WildcardBoost), Fuzzy, "Partial word weight", "Used when WildcardMatch() is called without a weight.", 0, 100),
            new ToolboxSetting(nameof(ToolboxOptions.FuzzyPrefixLength), Fuzzy, "First letters that must be right", "0 finds more typos but makes typo matching about twice as slow.", 0, 10),
            new ToolboxSetting(nameof(ToolboxOptions.MaxFuzzyWildcardTerms), Fuzzy, "Most words checked per search", "More words make searches slower.", 0, 20),
            new ToolboxSetting(nameof(ToolboxOptions.MinFuzzyWildcardTermLength), Fuzzy, "Shortest word checked", "In characters.", 1, 50),
            new ToolboxSetting(nameof(ToolboxOptions.MaxFuzzyWildcardTermLength), Fuzzy, "Longest word checked", "In characters.", 1, 100),
            new ToolboxSetting(nameof(ToolboxOptions.FuzzyMatchSynonyms), Fuzzy, "Typos: also use synonyms", "\"televisoin\" also finds the synonyms of \"television\"."),
            new ToolboxSetting(nameof(ToolboxOptions.FuzzyUseLanguageField), Fuzzy, "Typos: also use the language's word forms", "Finds typos inside compound words, for example in Swedish."),
            new ToolboxSetting(nameof(ToolboxOptions.WildcardUseLanguageField), Fuzzy, "Partial words: also use the language's word forms", null),

            new ToolboxSetting(nameof(ToolboxOptions.SearchProviderMinimumShouldMatch), EditView, "Words that must match", "A MinimumShouldMatch value such as 1, 100% or 2<-25%. Empty = any word."),
            new ToolboxSetting(nameof(ToolboxOptions.SearchProviderMaxResults), EditView, "Results per search", "For each of pages, media and blocks.", 1, 200),
            new ToolboxSetting(nameof(ToolboxOptions.SearchProviderCacheDuration), EditView, "Keep results for (seconds)", "0 = editors see new content immediately.", 0, 86400, TimeSpan.FromSeconds(1)),

            new ToolboxSetting(nameof(ToolboxOptions.SynonymCacheDuration), Loading, "Keep synonyms for (minutes)", "How long it can take before synonym changes in Find are used.", 0, 10080, TimeSpan.FromMinutes(1)),
            new ToolboxSetting(nameof(ToolboxOptions.SynonymFailureCacheDuration), Loading, "Try again after a failed load (seconds)", null, 0, 86400, TimeSpan.FromSeconds(1)),
            new ToolboxSetting(nameof(ToolboxOptions.SynonymLoadAttempts), Loading, "Attempts per load", null, 1, 10),
            new ToolboxSetting(nameof(ToolboxOptions.SynonymRetryDelay), Loading, "Wait between attempts (milliseconds)", null, 0, 10000, TimeSpan.FromMilliseconds(1)),
        };

        private readonly PropertyInfo _property;
        private readonly TimeSpan _unit;

        private ToolboxSetting(string name, string group, string label, string? help, double min = 0, double max = 0, TimeSpan unit = default)
        {
            _property = typeof(ToolboxOptions).GetProperty(name)!;
            _unit = unit;
            Group = group;
            Label = label;
            Help = help;
            Min = min;
            Max = max;
        }

        public string Name => _property.Name;
        public string Group { get; }
        public string Label { get; }
        public string? Help { get; }
        public double Min { get; }
        public double Max { get; }

        public bool IsBool => _property.PropertyType == typeof(bool);
        public bool IsText => _property.PropertyType == typeof(string);
        public bool IsDecimal => _property.PropertyType == typeof(double);
        public string[]? Choices => _property.PropertyType.IsEnum ? Enum.GetNames(_property.PropertyType) : null;

        /// <summary>The value of <paramref name="options"/> as form text (invariant culture, time spans in the unit of the label).</summary>
        public string Get(ToolboxOptions options)
        {
            switch (_property.GetValue(options))
            {
                case null: return string.Empty;
                case bool value: return value ? "true" : "false";
                case TimeSpan value: return (value.TotalMilliseconds / _unit.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
                case object value: return Convert.ToString(value, CultureInfo.InvariantCulture)!;
            }
        }

        /// <summary>Sets the value from form text; returns an error message, or null when it was set.</summary>
        public string? Set(ToolboxOptions options, string? text)
        {
            text = (text ?? string.Empty).Trim();
            if (IsBool)
            {
                if (!bool.TryParse(text, out var value)) return "Choose on or off.";
                _property.SetValue(options, value);
                return null;
            }

            if (IsText)
            {
                if (!MinimumShouldMatchSyntax.IsMatch(text)) return "Use a number, a percentage or a value like 2<-25%.";
                _property.SetValue(options, text);
                return null;
            }

            if (Choices != null)
            {
                if (!Choices.Contains(text)) return "Choose one of: " + string.Join(", ", Choices) + ".";
                _property.SetValue(options, Enum.Parse(_property.PropertyType, text));
                return null;
            }

            // A comma is accepted as decimal separator: "0,5" is what many editors type
            var valid = double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number);
            var whole = _property.PropertyType == typeof(int);
            if (!valid || !(number >= Min && number <= Max) || (whole && number != Math.Floor(number)))
            {
                return string.Format(CultureInfo.InvariantCulture, "Enter a {0} from {1} to {2}.", whole ? "whole number" : "number", Min, Max);
            }

            _property.SetValue(options, whole ? (int)number : _unit == default ? (object)number : TimeSpan.FromMilliseconds(number * _unit.TotalMilliseconds));
            return null;
        }
    }
}
