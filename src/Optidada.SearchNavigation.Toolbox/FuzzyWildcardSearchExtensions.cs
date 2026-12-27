using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using EPiServer.Find;
using EPiServer.Find.Api.Querying.Queries;
using EPiServer.Find.Helpers.Text;
using EPiServer.Logging;
using Optidada.SearchNavigation.Toolbox.Queries;
using Optidada.SearchNavigation.Toolbox.Synonyms;

namespace Optidada.SearchNavigation.Toolbox
{
    /// <summary><c>FuzzyMatch()</c> and <c>WildcardMatch()</c>: words with typos and partial words.</summary>
    public static class FuzzyWildcardSearchExtensions
    {
        private static readonly ILogger Log = LogManager.GetLogger(typeof(FuzzyWildcardSearchExtensions));
        private static readonly char[] BoostOrFuzzy = { '^', '~' };

        /// <summary>Finds words with typos (default boost <see cref="ToolboxOptions.FuzzyBoost"/>).</summary>
        public static IQueriedSearch<TSource, QueryStringQuery> FuzzyMatch<TSource>(this IQueriedSearch<TSource> search, params Expression<Func<TSource, string>>[] fieldSelectors)
            => search.FuzzyMatch(ToolboxServices.Options.FuzzyBoost, fieldSelectors);

        /// <summary>Finds words with typos.</summary>
        public static IQueriedSearch<TSource, QueryStringQuery> FuzzyMatch<TSource>(this IQueriedSearch<TSource> search, double boost, params Expression<Func<TSource, string>>[] fieldSelectors)
            => search.TermVariantMatch("FuzzyMatch()", fieldSelectors, boost,
                term => term.Quote() + "~",
                options => options.FuzzyUseLanguageField,
                (query, options) => query.FuzzyPrefixLength = options.FuzzyPrefixLength,
                corrections: true);

        /// <summary>Finds partial words, right side wildcard (default boost <see cref="ToolboxOptions.WildcardBoost"/>).</summary>
        public static IQueriedSearch<TSource, QueryStringQuery> WildcardMatch<TSource>(this IQueriedSearch<TSource> search, params Expression<Func<TSource, string>>[] fieldSelectors)
            => search.WildcardMatch(ToolboxServices.Options.WildcardBoost, doubleSided: false, fieldSelectors);

        /// <summary>Finds partial words. <paramref name="doubleSided"/> adds a leading wildcard too: 15-40x slower (see docs/measurements.md).</summary>
        public static IQueriedSearch<TSource, QueryStringQuery> WildcardMatch<TSource>(this IQueriedSearch<TSource> search, double boost, bool doubleSided, params Expression<Func<TSource, string>>[] fieldSelectors)
            => search.TermVariantMatch("WildcardMatch()", fieldSelectors, boost,
                term => doubleSided ? "*" + term.Quote() + "*" : term.Quote() + "*",
                options => options.WildcardUseLanguageField,
                configure: null);

        /// <summary>
        /// An optional query_string with a variant (term~ / term*) of the user's words, on the given fields, with the main
        /// query's operator and minimum_should_match.
        /// </summary>
        private static IQueriedSearch<TSource, QueryStringQuery> TermVariantMatch<TSource>(this IQueriedSearch<TSource> search, string extension,
            Expression<Func<TSource, string>>[] fieldSelectors, double boost, Func<string, string> variant,
            Func<ToolboxOptions, bool> useLanguageField, Action<ToolboxQueryStringQuery, ToolboxOptions>? configure, bool corrections = false)
        {
            return new Search<TSource, QueryStringQuery>(search, context =>
            {
                var main = MainQuery.Find(search, context, extension);
                var options = ToolboxServices.Options;
                if (main == null || main.LeaveToFind(options))
                {
                    return;
                }

                // Not on quoted searches (exact phrase wanted)
                var rawQuery = main.RawQuery;
                if (string.IsNullOrEmpty(rawQuery) || QueryText.IsQuoted(rawQuery) || QueryText.IsParenthesized(rawQuery))
                {
                    return;
                }

                // With MinimumShouldMatch or AND every clause of the main query counts, also the ones without a variant
                // (short words, more than MaxFuzzyWildcardTerms): leaving them out would return documents without them.
                var allClausesCount = !string.IsNullOrEmpty(main.MinimumShouldMatch) || main.Query.DefaultOperator == BooleanOperator.And;
                var clauses = Clauses(main, rawQuery, options);
                var text = VariantQuery(clauses, variant, allClausesCount, corrections, options);
                if (text == null)
                {
                    return;
                }

                var query = new ToolboxQueryStringQuery(text)
                {
                    Fields = SearchFieldNames(search.Client, context, fieldSelectors, useLanguageField(options)),
                    DefaultOperator = main.Query.DefaultOperator,
                    MinimumShouldMatch = main.MinimumShouldMatch,
                    // The words without a variant are analyzed like in the main query (stop words, stemming)
                    Analyzer = main.Query.Analyzer,
                    Boost = boost,
                };
                // One (televisoin~ OR television OR tv): minimum_should_match would count the alternatives
                query.Toolbox.IsSingleClause = clauses.Length == 1 && text.StartsWith("(");
                configure?.Invoke(query, options);

                main.AddOptional(query);
                Log.Debug("{0}: {1}", extension, query.Query);
            });
        }

        /// <summary>The clauses of the main query. A query that is one phrase with synonyms is taken word by word.</summary>
        private static QueryClause[] Clauses(MainQuery main, string rawQuery, ToolboxOptions options)
        {
            var clauses = (main.Query as ToolboxQueryStringQuery)?.Toolbox.Clauses;
            return clauses != null && (clauses.Length > 1 || clauses.Any(c => c.CorrectedGroup != null))
                ? clauses
                : QueryText.GetQueryPhrases(rawQuery, options.MaxQueryTerms).Select(word => new QueryClause(new[] { word })).ToArray();
        }

        /// <summary>
        /// The clauses with a variant of the first <see cref="ToolboxOptions.MaxFuzzyWildcardTerms"/> suitable words, or null
        /// when there is no such word. <c>northwnd tv</c>: <c>northwnd~ (tv OR television^0.1)</c>.
        /// </summary>
        private static string? VariantQuery(QueryClause[] clauses, Func<string, string> variant, bool allClauses, bool corrections, ToolboxOptions options)
        {
            var withVariant = clauses.Where(c => c.Words.Length == 1 && HasVariant(c.Words[0], options)).Take(Math.Max(0, options.MaxFuzzyWildcardTerms)).ToList();
            var withSynonyms = allClauses ? clauses.Where(c => c.SynonymGroup != null).ToList() : new List<QueryClause>();

            var withCorrection = corrections ? withVariant.Where(c => c.CorrectedGroup != null).ToList() : new List<QueryClause>();

            string Text(QueryClause clause)
            {
                var hasVariant = withVariant.Contains(clause);
                var word = hasVariant ? variant(clause.Words[0]) : null;
                if (withSynonyms.Contains(clause))
                {
                    return hasVariant ? "(" + word + " OR " + clause.SynonymGroup + ")" : clause.SynonymGroup!;
                }

                if (withCorrection.Contains(clause))
                {
                    return "(" + word + " OR " + clause.CorrectedGroup + ")";
                }

                return word ?? (allClauses ? string.Join(" ", clause.Words.Select(SynonymExpander.EscapeTerm)) : string.Empty);
            }

            while (withVariant.Count > 0)
            {
                var query = string.Join(" ", clauses.Select(Text).Where(x => x.Length > 0));
                // The Find service rejects query_string queries with ~ or ^ longer than MaxBoostedQueryLength (400)
                if (!IsTooLong(query, options))
                {
                    return query;
                }

                if (withCorrection.Count > 0)
                {
                    withCorrection.RemoveAt(withCorrection.Count - 1);
                }
                else if (withSynonyms.Count > 0)
                {
                    withSynonyms.RemoveAt(withSynonyms.Count - 1);
                }
                else
                {
                    withVariant.RemoveAt(withVariant.Count - 1);
                }
            }

            return null;
        }

        private static bool HasVariant(string word, ToolboxOptions options)
            => !QueryText.IsQuoted(word) && word.Length >= options.MinFuzzyWildcardTermLength && word.Length <= options.MaxFuzzyWildcardTermLength;

        private static bool IsTooLong(string query, ToolboxOptions options)
            => options.MaxBoostedQueryLength > 0 && query.Length > options.MaxBoostedQueryLength && query.IndexOfAny(BoostOrFuzzy) >= 0;

        /// <summary>
        /// The language neutral field (.standard) and, when the search has a language, the language field (.en, .sv, ...)
        /// whose analyzer stems and (for compounding languages) decompounds at index time - the same pair InField() uses.
        /// </summary>
        private static List<string> SearchFieldNames<TSource>(IClient client, ISearchContext context, IEnumerable<Expression<Func<TSource, string>>> fieldSelectors, bool useLanguageField)
        {
            var fieldNames = new List<string>();
            foreach (var fieldSelector in fieldSelectors)
            {
                if (useLanguageField && context.ContentLanguage != null && context.ContentLanguage != Language.None)
                {
                    fieldNames.Add(client.Conventions.FieldNameConvention.GetFieldNameForSearch(fieldSelector, context.ContentLanguage));
                }

                fieldNames.Add(client.Conventions.FieldNameConvention.GetFieldNameForAnalyzed(fieldSelector));
            }

            return fieldNames.Distinct().ToList();
        }
    }
}
