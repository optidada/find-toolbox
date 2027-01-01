using System;
using System.Linq;
using System.Linq.Expressions;
using EPiServer.Find;
using EPiServer.Find.Api.Querying.Queries;
using EPiServer.Find.Helpers;
using Optidada.SearchNavigation.Toolbox.Queries;

namespace Optidada.SearchNavigation.Toolbox
{
    /// <summary><c>BoostByFieldValue()</c>: ranks by the value of a numeric field as well as by relevance.</summary>
    public static class FieldValueBoostSearchExtensions
    {
        /// <summary>
        /// Multiplies the score of each hit by <c>modifier(factor * value)</c> of a numeric field, e.g. popularity or rating.
        /// Like Find's BoostMatching(), but the boost comes from the document. Does not change which documents match;
        /// documents without a value keep their score. Several calls multiply.
        /// </summary>
        /// <remarks>
        /// The field must exist in every language index that is searched. Find leaves out the hits of an index where no
        /// document has the field, so use it in typed searches on the type that has the property, not for a property of one
        /// content type in UnifiedSearch.
        /// </remarks>
        /// <param name="search">The search.</param>
        /// <param name="fieldSelector">A numeric field.</param>
        /// <param name="factor">What the value is multiplied by before the modifier. Above 0.</param>
        /// <param name="modifier">Dampens (or strengthens) the effect of high values.</param>
        public static IQueriedSearch<TSource, FunctionScoreQuery> BoostByFieldValue<TSource, TValue>(
            this ITypeSearch<TSource> search,
            Expression<Func<TSource, TValue>> fieldSelector,
            double factor = 1,
            FieldValueModifier modifier = FieldValueModifier.Ln2p)
        {
            search.ValidateNotNullArgument(nameof(search));
            fieldSelector.ValidateNotNullArgument(nameof(fieldSelector));
            if (!IsNumeric(typeof(TValue)))
            {
                throw new ArgumentException($"BoostByFieldValue() needs a numeric field, not {typeof(TValue).Name}.", nameof(fieldSelector));
            }

            if (!(factor > 0) || double.IsInfinity(factor))
            {
                throw new ArgumentOutOfRangeException(nameof(factor), factor, "The factor must be above 0.");
            }

            if (!Enum.IsDefined(typeof(FieldValueModifier), modifier))
            {
                throw new ArgumentOutOfRangeException(nameof(modifier), modifier, "Unknown modifier.");
            }

            var field = search.Client.Conventions.FieldNameConvention.GetFieldName(fieldSelector);

            return new Search<TSource, FunctionScoreQuery>(search, context =>
            {
                if (!(context.RequestBody.Query is FunctionScoreQuery query) || !query.Functions.All(f => f is FieldValueFactorFunction))
                {
                    query = new FunctionScoreQuery(context.RequestBody.Query ?? new MatchAllQuery())
                    {
                        ScoreMode = ScoreMode.Multiply,
                        BoostMode = BoostMode.Multiply
                    };
                    context.RequestBody.Query = query;
                }

                query.Functions.Add(new FieldValueFactorFunction(field, factor, modifier));
            });
        }

        private static bool IsNumeric(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsEnum)
            {
                return false;
            }

            var code = Type.GetTypeCode(type);
            return code >= TypeCode.SByte && code <= TypeCode.Decimal;
        }
    }
}
