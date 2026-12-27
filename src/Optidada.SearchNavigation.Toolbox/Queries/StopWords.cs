using System;
using System.Collections.Generic;
using System.Linq;

namespace Optidada.SearchNavigation.Toolbox.Queries
{
    /// <summary>
    /// Filler words (the, with, for) per language. Only articles, prepositions and the like: not words that change what is
    /// searched for (not, without, off).
    /// </summary>
    internal static class StopWords
    {
        private static readonly Dictionary<string, HashSet<string>> Languages = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = Words("a an and are as at be by for from in is of on or that the this to with"),
            ["sv"] = Words("att av den det en ett eller från för i med och om på som till är"),
            ["da"] = Words("af at de den der det en er et eller for fra i med og om på som til"),
            ["no"] = Words("at av de den det ei en er et eller for fra i med og om på som til"),
            ["de"] = Words("am an auf aus bei das dem den der des die ein eine einem einen einer eines für im in ist mit oder und von zu zum zur"),
            ["nl"] = Words("aan bij de een en het in is met of op te uit van voor"),
            ["fr"] = Words("à au aux avec dans de des du en est et la le les ou par pour sur un une"),
            ["es"] = Words("al con de del el en la las los o para por un una unas unos y"),
            ["it"] = Words("a al con da dei del della delle di e gli i il in la le lo o per su un una uno"),
            ["pt"] = Words("a as com da das de do dos e em na no o os ou para por um uma"),
            ["fi"] = Words("ja tai"),
        };

        /// <summary>
        /// The clauses that say what is searched for. All of them when there are only filler words (<c>the</c>) or the
        /// language has no list.
        /// </summary>
        /// <param name="clauses">The clauses of the query.</param>
        /// <param name="language">The language's field suffix (en, sv).</param>
        public static IReadOnlyList<QueryClause> Without(IReadOnlyList<QueryClause> clauses, string? language)
        {
            if (string.IsNullOrEmpty(language) || !Languages.TryGetValue(language!, out var words))
            {
                return clauses;
            }

            // Phrases, quoted text and words with synonyms are kept, and so is a letter at the end: vitamin a
            var kept = clauses.Where((c, i) => c.SynonymGroup != null || c.Words.Length != 1 || !words.Contains(c.Words[0])
                                               || (i == clauses.Count - 1 && c.Words[0].Length == 1)).ToList();
            return kept.Count == 0 ? clauses : kept;
        }

        private static HashSet<string> Words(string words) => new HashSet<string>(words.Split(' '), StringComparer.OrdinalIgnoreCase);
    }
}
