namespace Optidada.SearchNavigation.Toolbox.Queries
{
    /// <summary>One top level clause of the main query: a word, a quoted phrase, or a phrase with its synonyms.</summary>
    internal sealed class QueryClause
    {
        public QueryClause(string[] words, string? synonymGroup = null)
        {
            Words = words;
            SynonymGroup = synonymGroup;
        }

        /// <summary>The user's word(s), not escaped.</summary>
        public string[] Words { get; }

        /// <summary>The words with their synonyms in query string syntax, <c>(tv OR television^0.1)</c>; null without synonyms.</summary>
        public string? SynonymGroup { get; }
    }
}
