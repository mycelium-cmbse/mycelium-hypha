// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Frozen;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Cuts text into words, ignoring case and common words, bringing plurals to their singular, and
    /// splitting camelCase names into their parts beside the whole name. The operators of the textual
    /// notation that tell clauses apart, such as <c>:&gt;&gt;</c>, are words too.
    /// </summary>
    /// <remarks>
    /// Rules, not a dictionary or a stemmer: <c>redefined</c> and <c>redefinition</c> stay two terms. The
    /// same text always gives the same words.
    /// </remarks>
    public sealed partial class SpecificationTokenizer : ISpecificationTokenizer
    {
        /// <summary>Words too common to tell one clause from another.</summary>
        private static readonly FrozenSet<string> Ignored = FrozenSet.Create(
            StringComparer.Ordinal,
            "a", "an", "and", "any", "are", "as", "at", "be", "been", "being", "but", "by", "can", "do", "does", "each", "for",
            "from", "has", "have", "how", "i", "if", "in", "into", "is", "it", "its", "may", "must", "no", "not", "of", "on", "or",
            "s", "shall", "should", "so", "such", "than", "that", "the", "their", "them", "then", "there", "these", "they", "this",
            "those", "to", "was", "were", "what", "when", "where", "which", "who", "will", "with", "would");

        /// <summary>The words whose singular the endings alone would get wrong.</summary>
        private static readonly FrozenDictionary<string, string> Irregular = new Dictionary<string, string>
        {
            ["alias"] = "alias",
            ["aliases"] = "alias",
            ["axes"] = "axis",
            ["indices"] = "index",
            ["matrices"] = "matrix",
            ["statuses"] = "status",
            ["vertices"] = "vertex",
        }.ToFrozenDictionary(StringComparer.Ordinal);

        /// <summary>
        /// Names written with an inner capital that are one word: split, the two languages would share the
        /// part <c>ml</c>, and a search for one would find the other.
        /// </summary>
        private static readonly FrozenSet<string> Unsplit = FrozenSet.Create(StringComparer.Ordinal, "KerML", "SysML");

        /// <summary>The words of a text, in the order it has them.</summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The words that say something, the operators of the textual notation among them; words as common as
        /// <c>the</c> and punctuation are left out.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        public IReadOnlyList<SpecificationWord> Words(string text)
        {
            ArgumentNullException.ThrowIfNull(text);

            var words = new List<SpecificationWord>();

            foreach (Match match in Word().Matches(text))
            {
                if (TermOf(match.Value) is not { } whole)
                {
                    continue;
                }

                words.Add(new SpecificationWord(match.Value, match.Index, IsCamelCase(match.Value) ? WithParts(whole, match.Value) : [whole]));
            }

            return words;
        }

        /// <summary>The text with every run of white space, line breaks included, made one space.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The collapsed, trimmed text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        public string Collapse(string text)
        {
            ArgumentNullException.ThrowIfNull(text);

            return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Whether a word has a capital after its first letter, as few of a specification's words do.</summary>
        /// <param name="word">The word.</param>
        /// <returns>Whether it can have parts.</returns>
        private static bool IsCamelCase(string word) =>
            word.AsSpan(1).ContainsAnyInRange('A', 'Z') && !Unsplit.Contains(word) && !IsPluralAbbreviation(word);

        /// <summary>Whether a word is an abbreviation in the plural, such as <c>IRIs</c>.</summary>
        /// <param name="word">The word.</param>
        /// <returns>Whether it is two or more capitals and an <c>s</c>.</returns>
        private static bool IsPluralAbbreviation(string word) =>
            word.Length > 2 && word[^1] == 's' && !word.AsSpan(0, word.Length - 1).ContainsAnyExceptInRange('A', 'Z');

        /// <summary>The terms of a camelCase name.</summary>
        /// <param name="whole">The term of the whole name.</param>
        /// <param name="name">The name.</param>
        /// <returns>The term of the whole name, then those of its parts when it has more than one.</returns>
        private static string[] WithParts(string whole, string name)
        {
            var parts = Part().Matches(name);

            return parts.Count < 2
                ? [whole]
                : [.. parts.Select(part => TermOf(part.Value)).OfType<string>().Prepend(whole).Distinct(StringComparer.Ordinal)];
        }

        /// <summary>The term of a word or of a part of one.</summary>
        /// <param name="word">The word.</param>
        /// <returns>The term, or <c>null</c> when the word is too common to be one.</returns>
        private static string? TermOf(string word)
        {
            if (IsPluralAbbreviation(word))
            {
                return word[..^1].ToLowerInvariant();
            }

            var lower = word.ToLowerInvariant();

            return Ignored.Contains(lower) ? null : Irregular.GetValueOrDefault(lower) ?? Singular(lower);
        }

        /// <summary>The singular of a word, by its ending.</summary>
        /// <param name="word">The word, in lower case.</param>
        /// <returns>The singular, or the word itself when it does not end as a plural does.</returns>
        private static string Singular(string word)
        {
            bool Ends(string ending) => word.EndsWith(ending, StringComparison.Ordinal);

            return word.Length <= 3 || !Ends("s") || Ends("ss") || Ends("us") || Ends("is") ? word
                : Ends("ies") ? $"{word[..^3]}y"
                : Ends("yses") || Ends("theses") ? $"{word[..^2]}is"
                : Ends("sses") || Ends("xes") || Ends("ches") || Ends("shes") ? word[..^2]
                : word[..^1];
        }

        /// <summary>
        /// A word: a dotted number such as <c>8.3.6.3</c>, a run of letters and digits, or an operator.
        /// </summary>
        /// <remarks>
        /// The operators are those of the KerML and SysML grammars with two or three characters, the longest
        /// first so that <c>:&gt;&gt;</c> is not read as <c>:&gt;</c>, and the single <c>~</c> and
        /// <c>@</c>. The other single characters are left out, being punctuation in prose, and so is
        /// <c>**</c>, which makes text bold in a clause page. An ellipsis, a rule of <c>=</c> or <c>-</c> and
        /// the <c>::</c> inside a qualified name are no operators either.
        /// </remarks>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"(?<![\p{L}\p{N}])[0-9]+(?:\.[0-9]+)+(?![\p{L}\p{N}])|[\p{L}\p{N}]+"
            + @"|!==|(?<!=)===?(?!=)|::>|:>>|!=|(?<!-)->|(?<!\.)\.\.(?!\.)|\.\?|:=|:>|<=|(?<!=)=>|>=|\?\?|@@|[~@]"
            + @"|(?<![\p{L}\p{N}_*])::(?![\p{L}\p{N}_*])",
            RegexOptions.CultureInvariant)]
        private static partial Regex Word();

        /// <summary>A part of a camelCase name: an abbreviation such as <c>ISQ</c>, or a word with or without its capital.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\p{Lu}+(?!\p{Ll})|\p{Lu}?\p{Ll}+", RegexOptions.CultureInvariant)]
        private static partial Regex Part();
    }
}
