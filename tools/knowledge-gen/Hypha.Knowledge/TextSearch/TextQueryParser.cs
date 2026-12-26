// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads the text a search is asked for: what stands between double quotes, straight or
    /// curly, is an exact phrase, and the rest is words. A quote that is never closed is ignored.
    /// </summary>
    public sealed partial class TextQueryParser : ITextQueryParser
    {
        /// <summary>Cuts the text into words.</summary>
        private readonly ITextTokenizer tokenizer;

        /// <summary>Initializes a new instance of the <see cref="TextQueryParser"/> class.</summary>
        /// <param name="tokenizer">Cuts the text into words, as it does the texts searched.</param>
        /// <exception cref="ArgumentNullException"><paramref name="tokenizer"/> is <c>null</c>.</exception>
        public TextQueryParser(ITextTokenizer tokenizer)
        {
            ArgumentNullException.ThrowIfNull(tokenizer);

            this.tokenizer = tokenizer;
        }

        /// <summary>Reads the text asked for.</summary>
        /// <param name="text">Words, and exact phrases in double quotes.</param>
        /// <returns>
        /// What to look for. A text without any word to search on, such as <c>is a</c> or <c>{ }</c>, is
        /// one exact phrase.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        public TextQuery Parse(string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);

            var phrases = Quoted().Matches(text)
                .Select(match => this.tokenizer.Collapse(match.Groups["phrase"].Value))
                .Where(phrase => phrase.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var unquoted = this.tokenizer.Collapse(Quote().Replace(Quoted().Replace(text, " "), " "));
            var words = this.tokenizer.Words(unquoted)
                .DistinctBy(word => word.Terms[0], StringComparer.Ordinal)
                .ToList();

            if (words.Count > 0 || phrases.Count > 0)
            {
                return new TextQuery(
                    words,
                    phrases,
                    [.. unquoted.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Where(part => this.tokenizer.Words(part).Count == 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)]);
            }

            return unquoted.Length > 0
                ? new TextQuery([], [unquoted], [])
                : throw new ArgumentException("There is nothing between the double quotes to look for.", nameof(text));
        }

        /// <summary>A double quote, straight or curly.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("[\"\\u201C\\u201D]", RegexOptions.CultureInvariant)]
        private static partial Regex Quote();

        /// <summary>A text between two double quotes, straight or curly.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("[\"\\u201C\\u201D](?<phrase>[^\"\\u201C\\u201D]*)[\"\\u201C\\u201D]", RegexOptions.CultureInvariant)]
        private static partial Regex Quoted();
    }
}
