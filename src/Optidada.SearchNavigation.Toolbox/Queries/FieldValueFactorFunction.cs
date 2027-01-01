using System;
using EPiServer.Find.Api.Querying.Filters;
using EPiServer.Find.Api.Querying.Queries;
using EPiServer.Find.Json;
using Newtonsoft.Json;

namespace Optidada.SearchNavigation.Toolbox.Queries
{
    /// <summary>
    /// field_value_factor: a score from a numeric field. A function inside a <see cref="FunctionScoreQuery"/>, not a query:
    /// Find rejects it on its own.
    /// </summary>
    [JsonConverter(typeof(Converter))]
    internal sealed class FieldValueFactorFunction : ScoreFunction
    {
        public FieldValueFactorFunction(string field, double factor, FieldValueModifier modifier)
        {
            Field = field ?? throw new ArgumentNullException(nameof(field));
            Factor = factor;
            Modifier = modifier;
            // Without it, one document that has no value fails the search
            Filter = new ExistsFilter(field);
        }

        /// <summary>The field name (as indexed, e.g. <c>Price$$number</c>).</summary>
        public string Field { get; }

        public double Factor { get; }

        public FieldValueModifier Modifier { get; }

        private sealed class Converter : CustomWriteConverterBase<FieldValueFactorFunction>
        {
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                if (!(value is FieldValueFactorFunction function))
                {
                    writer.WriteNull();
                    return;
                }

                writer.WriteStartObject();
                writer.WritePropertyName("filter");
                serializer.Serialize(writer, function.Filter);
                writer.WritePropertyName("field_value_factor");
                writer.WriteStartObject();
                writer.WritePropertyName("field");
                writer.WriteValue(function.Field);
                writer.WritePropertyName("factor");
                writer.WriteValue(function.Factor);
                writer.WritePropertyName("modifier");
                writer.WriteValue(function.Modifier.ToString().ToLowerInvariant());
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
        }
    }
}
