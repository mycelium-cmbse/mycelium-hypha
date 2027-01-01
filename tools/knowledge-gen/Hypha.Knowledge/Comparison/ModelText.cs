// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The text of a KerML or SysML model, split into its declarations and its documentation, so that the
    /// two are compared apart and without regard to whitespace.
    /// </summary>
    /// <remarks>
    /// A lexical scan, not a parser. Documentation is a <c>doc</c> or <c>comment</c> with its text, a
    /// <c>/* */</c> comment, and a <c>//</c> or <c>//* */</c> note. A quoted name or string is copied as it
    /// is, so that a <c>//</c> or <c>/*</c> inside one is not taken for the start of a comment.
    /// </remarks>
    internal sealed class ModelText
    {
        /// <summary>Opens a note of several lines.</summary>
        private const string OpenNote = "//*";

        /// <summary>Opens a note that runs to the end of the line.</summary>
        private const string LineNote = "//";

        /// <summary>Opens a comment.</summary>
        private const string OpenComment = "/*";

        /// <summary>Closes a comment, or a note of several lines.</summary>
        private const string CloseComment = "*/";

        /// <summary>The model's text, with LF line endings.</summary>
        private readonly string text;

        /// <summary>The lines of declarations finished so far.</summary>
        private readonly List<ModelLine> lines = [];

        /// <summary>All declarations as one key, so that a line broken elsewhere is not a change.</summary>
        private readonly StringBuilder declarations = new();

        /// <summary>The documentation found so far, one text to a line.</summary>
        private readonly StringBuilder documentation = new();

        /// <summary>How much of the declarations comes before each documentation text.</summary>
        private readonly List<int> positions = [];

        /// <summary>The key of the line being read.</summary>
        private readonly StringBuilder lineKey = new();

        /// <summary>The text of the line being read.</summary>
        private readonly StringBuilder lineText = new();

        /// <summary>Initializes a new instance of the <see cref="ModelText"/> class, reading the whole text.</summary>
        /// <param name="text">The model's text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        public ModelText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);

            this.text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            this.Read();
        }

        /// <summary>Gets the lines that hold a declaration or a part of one.</summary>
        public IReadOnlyList<ModelLine> Lines => this.lines;

        /// <summary>Gets a text that is the same for two models that differ only in whitespace.</summary>
        public string Fingerprint => $"{this.declarations}\n\n{this.documentation}\n{string.Join(',', this.positions)}";

        /// <summary>Whether the declarations differ from another model's.</summary>
        /// <param name="other">The other model.</param>
        /// <returns><c>true</c> when they differ in more than whitespace.</returns>
        public bool DeclaresOtherThan(ModelText other) => !this.declarations.Equals(other.declarations);

        /// <summary>Whether the documentation differs from another model's.</summary>
        /// <param name="other">The other model.</param>
        /// <returns>
        /// <c>true</c> when the texts differ in more than whitespace, or when the same texts stand at
        /// other places in the same declarations.
        /// </returns>
        public bool DocumentsOtherThan(ModelText other) =>
            !this.documentation.Equals(other.documentation)
            || (!this.DeclaresOtherThan(other) && !this.positions.SequenceEqual(other.positions));

        /// <summary>Whether a character can be part of a word, so that the space between two words counts.</summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for a letter, a digit or an underscore.</returns>
        private static bool IsWord(char character) => char.IsLetterOrDigit(character) || character == '_';

        /// <summary>Adds text to a key, writing a space only where it keeps two words apart.</summary>
        /// <param name="key">The key.</param>
        /// <param name="added">The text, which holds no whitespace outside a quoted name or string.</param>
        /// <param name="separated">Whether whitespace comes before it.</param>
        private static void Append(StringBuilder key, string added, bool separated)
        {
            if (separated && key.Length > 0 && IsWord(key[^1]) && IsWord(added[0]))
            {
                key.Append(' ');
            }

            key.Append(added);
        }

        /// <summary>Reads the text from start to end.</summary>
        private void Read()
        {
            var at = 0;
            var separated = false;

            while (at < this.text.Length)
            {
                var end = this.DocumentationEnd(at);

                if (end > at)
                {
                    this.Document(this.text[at..end]);
                    this.lineText.Append(' ');
                    separated = true;
                    at = end;
                    continue;
                }

                var character = this.text[at];

                if (char.IsWhiteSpace(character))
                {
                    if (character == '\n')
                    {
                        this.EndLine();
                    }
                    else
                    {
                        this.lineText.Append(character);
                    }

                    separated = true;
                    at++;
                    continue;
                }

                end = this.TokenEnd(at);

                var token = this.text[at..end];

                Append(this.lineKey, token, separated);
                Append(this.declarations, token, separated);
                this.lineText.Append(token);
                separated = false;
                at = end;
            }

            this.EndLine();
        }

        /// <summary>Finishes the line being read; a line without a declaration is left out.</summary>
        private void EndLine()
        {
            if (this.lineKey.Length > 0)
            {
                this.lines.Add(new ModelLine(this.lineKey.ToString(), this.lineText.ToString().Trim()));
            }

            this.lineKey.Clear();
            this.lineText.Clear();
        }

        /// <summary>Records a documentation text.</summary>
        /// <param name="found">The text, its delimiters included.</param>
        private void Document(string found)
        {
            this.positions.Add(this.declarations.Length);
            this.documentation.AppendJoin(' ', found.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Append('\n');
        }

        /// <summary>Where the documentation that starts at a position ends.</summary>
        /// <param name="at">The position, which is not inside a word or a quoted text.</param>
        /// <returns>The position after it, or <paramref name="at"/> when no documentation starts there.</returns>
        private int DocumentationEnd(int at)
        {
            if (this.StartsWith(OpenNote, at))
            {
                var close = this.text.IndexOf(CloseComment, at + OpenNote.Length, StringComparison.Ordinal);

                return close < 0 ? this.LineEnd(at) : close + CloseComment.Length;
            }

            if (this.StartsWith(LineNote, at))
            {
                return this.LineEnd(at);
            }

            if (this.StartsWith(OpenComment, at))
            {
                var close = this.text.IndexOf(CloseComment, at + OpenComment.Length, StringComparison.Ordinal);

                return close < 0 ? this.text.Length : close + CloseComment.Length;
            }

            if (!IsWord(this.text[at]))
            {
                return at;
            }

            var end = this.TokenEnd(at);

            return this.text.AsSpan(at, end - at) is "doc" or "comment" ? this.AnnotationEnd(at, end) : at;
        }

        /// <summary>
        /// Where a <c>doc</c> or <c>comment</c> ends: after its comment text, which only its
        /// identification, what it is <c>about</c> and its locale can come before.
        /// </summary>
        /// <param name="start">The position of the keyword.</param>
        /// <param name="at">The position after the keyword.</param>
        /// <returns>The position after the text, or <paramref name="start"/> when none follows.</returns>
        private int AnnotationEnd(int start, int at)
        {
            while (at < this.text.Length)
            {
                if (this.StartsWith(OpenComment, at))
                {
                    return this.DocumentationEnd(at);
                }

                if (this.StartsWith(LineNote, at))
                {
                    at = this.DocumentationEnd(at);
                }
                else if (char.IsWhiteSpace(this.text[at]) || "<>,:.".Contains(this.text[at]))
                {
                    at++;
                }
                else if (IsWord(this.text[at]) || this.text[at] is '\'' or '"')
                {
                    at = this.TokenEnd(at);
                }
                else
                {
                    return start;
                }
            }

            return start;
        }

        /// <summary>Where the token that starts at a position ends: a word, a quoted name or string, or one character.</summary>
        /// <param name="at">The position, which does not hold whitespace.</param>
        /// <returns>The position after the token.</returns>
        private int TokenEnd(int at)
        {
            var first = this.text[at];
            var end = at + 1;

            if (first is '\'' or '"')
            {
                // A quoted text ends on its line; one that does not is not taken to hold the rest of the model.
                while (end < this.text.Length && this.text[end] != '\n')
                {
                    if (this.text[end] == first)
                    {
                        return end + 1;
                    }

                    end += this.text[end] == '\\' && end + 1 < this.text.Length && this.text[end + 1] != '\n' ? 2 : 1;
                }

                return at + 1;
            }

            while (IsWord(first) && end < this.text.Length && IsWord(this.text[end]))
            {
                end++;
            }

            return end;
        }

        /// <summary>Where the line of a position ends.</summary>
        /// <param name="at">The position.</param>
        /// <returns>The position of its line ending, or the end of the text.</returns>
        private int LineEnd(int at)
        {
            var end = this.text.IndexOf('\n', at);

            return end < 0 ? this.text.Length : end;
        }

        /// <summary>Whether the text holds a sequence at a position.</summary>
        /// <param name="sequence">The sequence.</param>
        /// <param name="at">The position.</param>
        /// <returns><c>true</c> when it does.</returns>
        private bool StartsWith(string sequence, int at) => this.text.AsSpan(at).StartsWith(sequence, StringComparison.Ordinal);
    }
}
