using System.Text;

namespace Inventory_Management_System.Shared.Search
{
    /// <summary>
    /// One way of searching for every Catalog list (products, categories, sub-categories, brands,
    /// units): PostgreSQL full-text search over a GIN-indexed <c>tsvector</c> column.
    ///
    /// What the user types is split on spaces; every word must start a word of the record
    /// ("hp moni" finds "HP 24 Monitor", in any order), so a half-typed word already matches.
    /// </summary>
    public static class FullTextSearch
    {
        /// <summary>
        /// Lookup lists (brand, category, unit): names, codes and short names are identifiers, so
        /// they are indexed as written — no stemming and no stop words ("A", "T", "The One").
        /// </summary>
        public const string LookupConfig = "simple";

        /// <summary>Products: the configuration ProductVariants.SearchVector is built with.</summary>
        public const string ProductConfig = "english";

        public const int MaxTermLength = 200;
        private const int MaxWords = 8;

        /// <summary>The search text trimmed and capped, or null when there is nothing to search for.</summary>
        public static string? Normalize(string? term)
        {
            if (string.IsNullOrWhiteSpace(term)) return null;
            term = term.Trim();
            return term.Length > MaxTermLength ? term[..MaxTermLength] : term;
        }

        /// <summary>
        /// The text for <c>to_tsquery</c>: <c>'hp':* &amp; 'moni':*</c>. Each word is passed as a
        /// quoted literal, so PostgreSQL breaks it up exactly as it broke up the indexed text
        /// (an SKU such as "HP-M22F" included) and nothing the user types is read as an operator.
        /// Null when the text holds no searchable word.
        /// </summary>
        public static string? PrefixQuery(string? term)
        {
            term = Normalize(term);
            if (term is null) return null;

            var query = new StringBuilder();
            var words = 0;

            foreach (var raw in term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var word = new StringBuilder(raw.Length + 2);
                var searchable = false;

                foreach (var c in raw)
                {
                    if (char.IsControl(c)) continue;
                    if (char.IsLetterOrDigit(c)) searchable = true;
                    // Inside a quoted tsquery literal only the quote and the backslash are special.
                    if (c is '\'' or '\\') word.Append(c);
                    word.Append(c);
                }

                if (!searchable) continue;
                if (query.Length > 0) query.Append(" & ");
                query.Append('\'').Append(word).Append("':*");
                if (++words == MaxWords) break;
            }

            return query.Length == 0 ? null : query.ToString();
        }

        /// <summary><c>%term%</c> for ILIKE, with the user's own % and _ taken literally (escape <c>\</c>).</summary>
        public static string LikeContains(string term) => $"%{EscapeLike(term)}%";

        /// <summary><c>term%</c> for ILIKE, with the user's own % and _ taken literally (escape <c>\</c>).</summary>
        public static string LikePrefix(string term) => $"{EscapeLike(term)}%";

        public const string LikeEscape = @"\";

        private static string EscapeLike(string value) =>
            value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

        /// <summary>
        /// SQL of a stored generated <c>tsvector</c> column over a lookup table's own text columns.
        /// The first column (the name) carries weight A, the rest weight B, so a hit in the name
        /// ranks above a hit in the code or the description.
        /// </summary>
        public static string LookupVectorSql(string nameColumn, params string[] otherColumns)
        {
            static string Part(string column, char weight) =>
                $"setweight(to_tsvector('{LookupConfig}', coalesce(\"{column}\", '')), '{weight}')";

            return string.Join(" || ", new[] { Part(nameColumn, 'A') }.Concat(otherColumns.Select(c => Part(c, 'B'))));
        }
    }
}
