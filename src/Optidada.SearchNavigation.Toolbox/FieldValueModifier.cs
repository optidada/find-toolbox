namespace Optidada.SearchNavigation.Toolbox
{
    /// <summary>
    /// How <c>BoostByFieldValue()</c> turns <c>factor * value</c> into the number the score is multiplied by.
    /// </summary>
    public enum FieldValueModifier
    {
        /// <summary>The value itself: 1000 ranks 1000 times higher than 1, and 0 gives score 0.</summary>
        None,

        /// <summary>log10(value). Values must be above 0; below 1 the result is negative.</summary>
        Log,

        /// <summary>log10(value + 1). 0 gives score 0.</summary>
        Log1p,

        /// <summary>log10(value + 2).</summary>
        Log2p,

        /// <summary>ln(value). Values must be above 0; below 1 the result is negative.</summary>
        Ln,

        /// <summary>ln(value + 1). 0 gives score 0.</summary>
        Ln1p,

        /// <summary>ln(value + 2). The default: high values help, but do not drown the text relevance, and 0 is fine.</summary>
        Ln2p,

        /// <summary>value * value.</summary>
        Square,

        /// <summary>The square root. Values must not be negative.</summary>
        Sqrt,

        /// <summary>1 / value: low values rank higher. Values must not be 0.</summary>
        Reciprocal
    }
}
