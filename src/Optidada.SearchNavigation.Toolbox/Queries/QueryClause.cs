namespace Optidada.SearchNavigation.Toolbox.Queries
{
    /// <summary>One top level clause of the main query: a word, a quoted phrase, or a phrase with its synonyms.</summary>
    internal sealed class QueryClause
    {
        public QueryClause(string[] words, string? synonymGroup = null, string? correctedGroup = null)
        {
            Words = words;
            SynonymGroup = synonymGroup;
            CorrectedGroup = correctedGroup;
        }

        /// <summary>The user's word(s), not escaped.</summary>
        public string[] Words { get; }

        /// <summary>The words with their synonyms in query string syntax, <c>(tv OR television^0.1)</c>; null without synonyms.</summary>
        public string? SynonymGroup { get; }

        /// <summary>
        /// For a word that is one typo away from a word with synonyms: that word with its synonyms (televisoin:
        /// <c>(television OR tv^0.1)</c>). Only for FuzzyMatch(), never in the main query.
        /// </summary>
        public string? CorrectedGroup { get; }
    }
}
