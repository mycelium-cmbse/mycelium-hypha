// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.ModelLibrary
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finds named declarations by walking the token stream once, tracking nesting depth and the
    /// enclosing scope's name, not by parsing to a syntax tree.
    /// </summary>
    /// <remarks>
    /// This deliberately stops well short of a real parser: it does not resolve <c>:&gt;</c>/<c>:&gt;&gt;</c>
    /// chains, does not know a feature's type, and cannot tell a public member from a private one. It
    /// only answers "what names does this file declare and under what path": enough to build a
    /// qualified-name index, nothing more.
    /// </remarks>
    public sealed class DeclarationScanner : IDeclarationScanner
    {
        /// <summary>
        /// KerML's own classifier/feature/package vocabulary (Clause 8.2.2, 8.2.4-8.2.6). None of the
        /// metaclasses these build (Classifier, DataType, Class, Structure, Association,
        /// AssociationStructure, Behavior, Function, Predicate, Interaction, Metaclass, Feature, Step,
        /// Expression, BooleanExpression, Invariant, Connector, BindingConnector, Succession, Package,
        /// LibraryPackage) end in "Definition"/"Usage", so <see cref="TextualNotation.ISurfaceForms"/>
        /// cannot derive them. Verified against <c>KerML-textual-bnf.kebnf</c>'s own concrete syntax
        /// productions (Clause 8.2.4.3, 8.2.5); longest phrases are listed first only for readability;
        /// <see cref="Scan"/> re-sorts regardless.
        /// </summary>
        private static readonly string[] CoreKeywords =
        [
            "standard library package",
            "library package",
            "package",
            "assoc struct",
            "assoc",
            "classifier",
            "datatype",
            "class",
            "struct",
            "behavior",
            "function",
            "predicate",
            "interaction",
            "metaclass",
            "feature",
            "step",
            "expr",
            "bool",
            "inv",
            "connector",
            "binding",
            "succession",
            "flow",
        ];

        /// <summary>
        /// SysML keywords the grammar spells differently than <see cref="TextualNotation.ISurfaceForms"/>'s
        /// mechanical CamelCase-word derivation would produce, so they are missed unless listed here
        /// too. Verified against <c>SysML-textual-bnf.kebnf</c>: <c>'calc' 'def'</c> builds
        /// <c>CalculationDefinition</c> (not "calculation def"), <c>'enum' 'def'</c>
        /// <c>EnumerationDefinition</c> (not "enumeration def"), <c>'analysis' 'def'</c>
        /// <c>AnalysisCaseDefinition</c> (not "analysis case def"), <c>'verification' 'def'</c>
        /// <c>VerificationCaseDefinition</c> (not "verification case def"), <c>'ref'</c>
        /// <c>ReferenceUsage</c> (not "reference") and <c>'message'</c> a <c>FlowUsage</c>; each usage
        /// is written with the first word alone.
        /// </summary>
        private static readonly string[] IrregularSysmlKeywords =
        [
            "calc def",
            "calc",
            "enum def",
            "enum",
            "analysis def",
            "analysis",
            "verification def",
            "verification",
            "ref",
            "message",
        ];

        /// <summary>
        /// The end keyword (KerML <c>EndFeaturePrefix</c>, SysML <c>EndUsagePrefix</c>), which both
        /// grammars allow in two shapes: <c>end source : Anything;</c> declares the end itself, while
        /// <c>end theCauses [*] occurrence theCause</c> names the end's cross feature first and lets the
        /// keyword that follows (<c>occurrence</c>, <c>feature</c>, ...) declare the end. Only the first
        /// shape declares the name right after <c>end</c>.
        /// </summary>
        private const string EndKeyword = "end";

        /// <summary>
        /// SysML's named-membership keywords (Clause 8.2.2.20-8.2.2.24: Requirements, Cases, Analysis
        /// Cases, Verification Cases): each wraps a specific <c>Usage</c> subtype
        /// (<c>SubjectUsage : ReferenceUsage</c>, <c>ActorUsage : PartUsage</c>, ...) rather than
        /// following the plain Definition/Usage convention, so neither <see cref="TextualNotation.ISurfaceForms"/>
        /// nor <see cref="CoreKeywords"/> covers them. Verified against <c>SysML-textual-bnf.kebnf</c>.
        /// </summary>
        private static readonly string[] MembershipKeywords =
        [
            "subject",
            "actor",
            "stakeholder",
            "objective",
            "frame",
            "verify",
        ];

        /// <summary>
        /// Connecting keywords whose body-less form links two <b>existing</b> features by reference
        /// (<c>succession source then self;</c>, from Transfers.kerml) rather than declaring a new
        /// one. The word right after the keyword is indistinguishable, at this scanner's level, from a
        /// fresh name in that form; every genuinely named connector/succession/binding/flow observed
        /// in the standard library carries a body, so a body is required before one of these is
        /// trusted as a declaration rather than discarded as a reference.
        /// </summary>
        private static readonly HashSet<string> RequiresBodyToDeclare =
            new(StringComparer.Ordinal) { "connector", "binding", "succession", "flow" };

        /// <summary>
        /// Every named declaration in <paramref name="modelText"/>, in the order it declares them, each
        /// qualified by the names of the bodies it is nested in.
        /// </summary>
        /// <param name="modelText">The verbatim KerML/SysML source.</param>
        /// <param name="surfaceForms">
        /// This release's SysML surface forms (e.g. <c>"part def"</c>, <c>"action"</c>). The KerML core,
        /// irregular SysML, membership and end keywords are always recognised in addition, and the longest
        /// phrase is tried first.
        /// </param>
        /// <param name="reservedKeywords">
        /// This release's reserved words, from both grammars. A reserved word is never read as the name a
        /// keyword declares.
        /// </param>
        /// <returns>The declarations; a keyword followed by no fresh name declares nothing.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="modelText"/>, <paramref name="surfaceForms"/> or <paramref name="reservedKeywords"/>
        /// is <c>null</c>.
        /// </exception>
        public IReadOnlyList<LibraryDeclaration> Scan(
            string modelText, IEnumerable<string> surfaceForms, IEnumerable<string> reservedKeywords)
        {
            ArgumentNullException.ThrowIfNull(modelText);
            ArgumentNullException.ThrowIfNull(surfaceForms);
            ArgumentNullException.ThrowIfNull(reservedKeywords);

            var keywords = BuildKeywordTable(surfaceForms);
            var reserved = new HashSet<string>(reservedKeywords, StringComparer.Ordinal);
            var tokens = Tokenize(modelText);

            var declarations = new List<LibraryDeclaration>();
            // A body no declaration opened is named after the feature its statement redefines. A
            // null name marks any other such body (an expression's): what is declared inside it is
            // not a member of the scope around it, so nothing is recorded until it closes.
            var scope = new List<(int Depth, string? Name)>();
            var depth = 0;
            var index = 0;

            while (index < tokens.Count)
            {
                var token = tokens[index];

                switch (token.Kind)
                {
                    case TokenKind.OpenBrace:
                        var insideUnnamed = scope.Count > 0 && scope[^1].Name is null;
                        var bodyName = insideUnnamed ? null : RedefinedName(tokens, index);
                        depth++;
                        scope.Add((depth, bodyName));
                        index++;
                        continue;

                    case TokenKind.CloseBrace:
                        if (scope.Count > 0 && scope[^1].Depth == depth)
                        {
                            scope.RemoveAt(scope.Count - 1);
                        }

                        depth = Math.Max(0, depth - 1);
                        index++;
                        continue;

                    case TokenKind.Word:
                        var match = MatchKeyword(tokens, index, keywords);
                        if (match is not null)
                        {
                            index += match.Value.Words;
                            var name = ReadDeclaredName(tokens, ref index, keywords, reserved);

                            if (name is not null)
                            {
                                if (string.Equals(match.Value.Keyword, EndKeyword, StringComparison.Ordinal))
                                {
                                    // A cross feature: the keyword further on declares the end.
                                    var declaring = FindKeywordBeforeStatementEnd(tokens, index, keywords);
                                    if (declaring >= 0)
                                    {
                                        index = declaring;
                                        continue;
                                    }
                                }

                                index = SkipToBodyOrStatementEnd(tokens, index, out var opensBody);
                                var unnamedBody = scope.Count > 0 && scope[^1].Name is null;

                                if (!unnamedBody
                                    && (opensBody || !RequiresBodyToDeclare.Contains(match.Value.Keyword)))
                                {
                                    var qualifiedName = scope.Count == 0
                                        ? name
                                        : string.Join("::", scope.Select(frame => frame.Name)) + "::" + name;

                                    declarations.Add(new LibraryDeclaration(qualifiedName, match.Value.Keyword));
                                }

                                if (opensBody)
                                {
                                    depth++;
                                    scope.Add((depth, unnamedBody ? null : name));
                                }

                                continue;
                            }

                            // No name followed: a redefinition target, or another keyword right
                            // behind this one. `index` already sits past the matched keyword; let
                            // whatever is there get its own turn at the top of the loop rather than
                            // skipping it with a further increment.
                            continue;
                        }

                        index++;
                        continue;

                    default:
                        index++;
                        continue;
                }
            }

            return declarations;
        }

        /// <summary>
        /// This release's surface forms plus the always-on keywords, split into words and
        /// ordered longest-first so e.g. "standard library package" is tried before "package".
        /// </summary>
        /// <param name="surfaceForms">This release's SysML surface forms.</param>
        /// <returns>Each distinct keyword phrase with its words, longest first.</returns>
        private static List<(string[] Words, string Keyword)> BuildKeywordTable(IEnumerable<string> surfaceForms)
        {
            return CoreKeywords
                .Concat(IrregularSysmlKeywords)
                .Concat(MembershipKeywords)
                .Append(EndKeyword)
                .Concat(surfaceForms)
                .Where(form => !string.IsNullOrWhiteSpace(form))
                .Distinct(StringComparer.Ordinal)
                .Select(form => (Words: form.Split(' ', StringSplitOptions.RemoveEmptyEntries), Keyword: form))
                .OrderByDescending(entry => entry.Words.Length)
                .ToList();
        }

        /// <summary>The longest keyword phrase starting exactly at <paramref name="index"/>, if any.</summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="index">Where the phrase must start.</param>
        /// <param name="keywords">The keyword table, longest phrase first.</param>
        /// <returns>The matched keyword and how many tokens it spans, or <c>null</c>.</returns>
        private static (string Keyword, int Words)? MatchKeyword(
            IReadOnlyList<Token> tokens, int index, List<(string[] Words, string Keyword)> keywords)
        {
            foreach (var (words, keyword) in keywords)
            {
                if (index + words.Length > tokens.Count)
                {
                    continue;
                }

                var matches = true;
                for (var offset = 0; offset < words.Length; offset++)
                {
                    var candidate = tokens[index + offset];
                    if (candidate.Kind != TokenKind.Word
                        || !string.Equals(candidate.Text, words[offset], StringComparison.Ordinal))
                    {
                        matches = false;
                        break;
                    }
                }

                if (matches)
                {
                    return (keyword, words.Length);
                }
            }

            return null;
        }

        /// <summary>
        /// The identifier or quoted name right after a matched keyword, or <c>null</c> when none
        /// follows: a redefinition-only declaration (<c>feature :&gt;&gt; mass;</c>), a keyword used
        /// only as a modifier before another keyword (<c>succession flow x { ... }</c>), or a bare
        /// <c>attribute</c> immediately followed by the reserved word <c>def</c> because "attribute
        /// def" was not registered as its own two-word phrase (a reserved word can never be an
        /// unquoted identifier, so seeing one here is proof this is not the name). <paramref
        /// name="index"/> is left unmoved when there is no name, so the token that stopped the search
        /// (very often another keyword) gets its own turn at the top of the scan.
        /// </summary>
        /// <remarks>
        /// One reserved word is skipped rather than treated as disqualifying: <c>all</c>, the
        /// <c>isSufficient</c> marker the grammar allows directly before a classifier's or feature's
        /// own identification (<c>(isSufficient ?= 'all')? Identification</c>, repeated across
        /// <c>ClassifierDeclaration</c>, <c>FeatureDeclaration</c> and the anonymous connector/binding/
        /// succession forms). Unlike every other reserved word, it is a prefix flag on the name that
        /// follows, not a sign that there is no name at all. A short name (<c>&lt;isq&gt;</c>, the
        /// grammar's <c>'&lt;' declaredShortName '&gt;' declaredName?</c>) is skipped too: the name
        /// after it is the one returned, and the short name only when no name follows it.
        /// </remarks>
        private static string? ReadDeclaredName(
            IReadOnlyList<Token> tokens,
            ref int index,
            List<(string[] Words, string Keyword)> keywords,
            HashSet<string> reservedKeywords)
        {
            if (index < tokens.Count
                && tokens[index] is { Kind: TokenKind.Word, Text: "all" })
            {
                index++;
            }

            string? shortName = null;
            if (index + 2 < tokens.Count
                && tokens[index] is { Kind: TokenKind.Other, Text: "<" }
                && tokens[index + 1].Kind is TokenKind.Word or TokenKind.Quoted
                && tokens[index + 2] is { Kind: TokenKind.Other, Text: ">" })
            {
                shortName = tokens[index + 1].Text;
                index += 3;
            }

            if (index >= tokens.Count)
            {
                return shortName;
            }

            var token = tokens[index];

            if (token.Kind == TokenKind.Quoted)
            {
                index++;
                return token.Text;
            }

            if (token.Kind == TokenKind.Word
                && !reservedKeywords.Contains(token.Text)
                && MatchKeyword(tokens, index, keywords) is null)
            {
                index++;
                return token.Text;
            }

            return shortName;
        }

        /// <summary>
        /// The name of the body that the <c>{</c> at <paramref name="brace"/> opens when no declaration
        /// opened it: the feature its statement redefines (<c>ref port :&gt;&gt; participant { ... }</c>,
        /// <c>attribute redefines Item::self { ... }</c>), since a redefinition without a name of its own
        /// takes the name of the feature it redefines, the last segment of a qualified one.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="brace">The index of the <c>{</c>.</param>
        /// <returns>
        /// The redefined feature's name, or <c>null</c> for any other body, such as an expression's,
        /// whose declarations are not members of the scope around it.
        /// </returns>
        private static string? RedefinedName(IReadOnlyList<Token> tokens, int brace)
        {
            var start = brace;
            while (start > 0
                && tokens[start - 1].Kind is not (TokenKind.OpenBrace or TokenKind.CloseBrace or TokenKind.Semicolon))
            {
                start--;
            }

            for (var position = start; position < brace; position++)
            {
                int target;
                if (tokens[position] is { Kind: TokenKind.Word, Text: "redefines" })
                {
                    target = position + 1;
                }
                else if (position + 2 < brace
                    && tokens[position] is { Kind: TokenKind.Other, Text: ":" }
                    && tokens[position + 1] is { Kind: TokenKind.Other, Text: ">" }
                    && tokens[position + 2] is { Kind: TokenKind.Other, Text: ">" })
                {
                    target = position + 3;
                }
                else
                {
                    continue;
                }

                string? name = null;
                while (target < brace && tokens[target].Kind is TokenKind.Word or TokenKind.Quoted)
                {
                    name = tokens[target].Text;

                    if (target + 2 < brace
                        && tokens[target + 1] is { Kind: TokenKind.Other, Text: ":" }
                        && tokens[target + 2] is { Kind: TokenKind.Other, Text: ":" })
                    {
                        target += 3;
                        continue;
                    }

                    break;
                }

                return name;
            }

            return null;
        }

        /// <summary>
        /// Where the first keyword between <paramref name="index"/> and the next <c>{</c> or <c>;</c>
        /// starts, if there is one.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="index">Where to start looking: just past a declared name.</param>
        /// <param name="keywords">The keyword table, longest phrase first.</param>
        /// <returns>The keyword's token index, or <c>-1</c> when the statement or body begins first.</returns>
        private static int FindKeywordBeforeStatementEnd(
            IReadOnlyList<Token> tokens, int index, List<(string[] Words, string Keyword)> keywords)
        {
            for (; index < tokens.Count; index++)
            {
                if (tokens[index].Kind is TokenKind.OpenBrace or TokenKind.Semicolon)
                {
                    return -1;
                }

                if (tokens[index].Kind == TokenKind.Word && MatchKeyword(tokens, index, keywords) is not null)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// Advances past everything between a declared name and its first <c>{</c> or <c>;</c> at the
        /// current depth: the supertype list, multiplicity and modifiers a name can be followed by
        /// before its body (or the lack of one) is known.
        /// </summary>
        private static int SkipToBodyOrStatementEnd(IReadOnlyList<Token> tokens, int index, out bool opensBody)
        {
            while (index < tokens.Count
                && tokens[index].Kind is not (TokenKind.OpenBrace or TokenKind.Semicolon))
            {
                index++;
            }

            if (index >= tokens.Count)
            {
                opensBody = false;
                return index;
            }

            opensBody = tokens[index].Kind == TokenKind.OpenBrace;

            return index + 1;
        }

        /// <summary>
        /// Cuts a model into words, quoted names, braces, semicolons and single-character other tokens,
        /// dropping white space and <c>//</c> and <c>/* */</c> comments.
        /// </summary>
        /// <param name="text">The model's content.</param>
        /// <returns>The tokens, in order.</returns>
        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            var length = text.Length;
            var position = 0;

            while (position < length)
            {
                var current = text[position];

                if (char.IsWhiteSpace(current))
                {
                    position++;
                    continue;
                }

                if (current == '/' && position + 1 < length && text[position + 1] == '/')
                {
                    while (position < length && text[position] != '\n')
                    {
                        position++;
                    }

                    continue;
                }

                if (current == '/' && position + 1 < length && text[position + 1] == '*')
                {
                    var end = text.IndexOf("*/", position + 2, StringComparison.Ordinal);
                    position = end < 0 ? length : end + 2;
                    continue;
                }

                if (current is '\'' or '"')
                {
                    var end = text.IndexOf(current, position + 1);
                    var content = end < 0
                        ? text[(position + 1)..]
                        : text[(position + 1)..end];

                    tokens.Add(new Token(TokenKind.Quoted, content));
                    position = end < 0 ? length : end + 1;
                    continue;
                }

                if (current == '{')
                {
                    tokens.Add(new Token(TokenKind.OpenBrace, "{"));
                    position++;
                    continue;
                }

                if (current == '}')
                {
                    tokens.Add(new Token(TokenKind.CloseBrace, "}"));
                    position++;
                    continue;
                }

                if (current == ';')
                {
                    tokens.Add(new Token(TokenKind.Semicolon, ";"));
                    position++;
                    continue;
                }

                if (char.IsAsciiLetter(current) || current == '_')
                {
                    var start = position;
                    while (position < length
                        && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_'))
                    {
                        position++;
                    }

                    tokens.Add(new Token(TokenKind.Word, text[start..position]));
                    continue;
                }

                // Everything else (':', '>', '=', '?', '[', ']', ',', digits, ...) becomes its own
                // token rather than being skipped. That is what lets ReadDeclaredName tell "attribute
                // def LengthUnit" (a fresh name, directly adjacent) from "attribute :>> quantityDimension"
                // (a redefinition target, separated by operator tokens) apart: silently skipping
                // punctuation would make the two indistinguishable.
                tokens.Add(new Token(TokenKind.Other, current.ToString()));
                position++;
            }

            return tokens;
        }

        /// <summary>What kind of token a <see cref="Token"/> is.</summary>
        private enum TokenKind
        {
            /// <summary>An unquoted identifier or keyword: an ASCII letter or <c>_</c>, then letters, digits or <c>_</c>.</summary>
            Word,
            /// <summary>A single- or double-quoted name, its quotes removed.</summary>
            Quoted,
            /// <summary><c>{</c>, which opens a body.</summary>
            OpenBrace,
            /// <summary><c>}</c>, which closes a body.</summary>
            CloseBrace,
            /// <summary><c>;</c>, which ends a statement without a body.</summary>
            Semicolon,
            /// <summary>Any other character, kept as its own token so operators separate a keyword from what follows.</summary>
            Other,
        }

        /// <summary>One token of a model.</summary>
        /// <param name="Kind">What kind of token it is.</param>
        /// <param name="Text">Its text; for a <see cref="TokenKind.Quoted"/> token, without the quotes.</param>
        private readonly record struct Token(TokenKind Kind, string Text);
    }
}
