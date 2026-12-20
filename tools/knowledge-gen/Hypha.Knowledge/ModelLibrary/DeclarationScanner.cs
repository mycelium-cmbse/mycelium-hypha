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
        /// The keywords after which a feature written without a name of its own is named after the
        /// feature they refer to: <c>require</c> and <c>assume</c> (<c>ConstraintUsage::namingFeature</c>
        /// in a requirement), <c>perform</c>, <c>exhibit</c> and <c>include</c>
        /// (<c>PerformActionUsage::namingFeature</c>, the performed action) and <c>variant</c>
        /// (<c>Usage::namingFeature</c>, a variant's referenced feature). Each of these overrides takes the
        /// referred feature before the redefined one, so a statement with both is named after the
        /// referred feature; and a variant written with a keyword (<c>variant part :&gt;&gt; y { ... }</c>)
        /// refers to nothing, so it has no name at all, even when it redefines a feature.
        /// </summary>
        private static readonly HashSet<string> ReferringKeywords =
            new(StringComparer.Ordinal) { "require", "assume", "perform", "exhibit", "include", "variant" };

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
            var keywordWords = new HashSet<string>(reserved, StringComparer.Ordinal);
            foreach (var (words, _) in keywords)
            {
                keywordWords.UnionWith(words);
            }

            var tokens = Tokenize(modelText);

            var declarations = new List<LibraryDeclaration>();
            // A body no declaration opened is named as the metamodel names a feature written without a
            // name (see BodyName). A null name marks any other such body (an expression's): what is
            // declared inside it is not a member of the scope around it, so nothing is recorded until
            // it closes.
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
                        var bodyName = insideUnnamed ? null : BodyName(tokens, index, keywordWords);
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
        /// after it is the one returned, and the short name only when no name follows it. That is the
        /// metamodel's qualified name: <c>Element::qualifiedName</c> is built from
        /// <c>escapedName()</c>, the name or, when there is none, the short name. A short name also
        /// keeps a feature from being named after a feature it redefines (<c>Feature::effectiveName</c>).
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
        /// opened it, the name the metamodel gives a feature written without one
        /// (<c>Feature::namingFeature</c> and its SysML redefinitions), the last segment of a qualified
        /// name or a feature chain:
        /// <list type="bullet">
        ///   <item>
        ///     the name the statement declares without a keyword (<c>in u :&gt;&gt; input { ... }</c>);
        ///   </item>
        ///   <item>
        ///     otherwise, the feature that <c>require</c> or <c>assume</c> (a constraint of a requirement),
        ///     <c>perform</c>, <c>exhibit</c> or <c>include</c> (the performed action) or <c>variant</c>
        ///     refers to (<c>perform providePower { ... }</c>);
        ///   </item>
        ///   <item>
        ///     otherwise, the feature the statement redefines (<c>ref port :&gt;&gt; participant { ... }</c>,
        ///     <c>attribute redefines Item::self { ... }</c>).
        ///   </item>
        /// </list>
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="brace">The index of the <c>{</c>.</param>
        /// <param name="reservedKeywords">
        /// This release's reserved words and the words of its keywords: one after a referring keyword
        /// (<c>require constraint { ... }</c>) is not the name of a feature it refers to, and one at the
        /// start of a statement (<c>ref :&gt;&gt; x { ... }</c>) is not a name the statement declares.
        /// </param>
        /// <returns>
        /// The name, or <c>null</c> for any other body, such as an expression's, whose declarations are
        /// not members of the scope around it.
        /// </returns>
        private static string? BodyName(IReadOnlyList<Token> tokens, int brace, HashSet<string> reservedKeywords)
        {
            if (IsExpressionBody(tokens, brace))
            {
                return null;
            }

            var statement = StatementBefore(tokens, brace);

            var named = DeclaredWithoutKeyword(tokens, statement, reservedKeywords);
            if (named is not null)
            {
                return named;
            }

            for (var at = 0; at < statement.Count; at++)
            {
                var position = statement[at];
                if (tokens[position] is not { Kind: TokenKind.Word } referring
                    || !ReferringKeywords.Contains(referring.Text)
                    || at + 1 >= statement.Count)
                {
                    continue;
                }

                if (!(tokens[statement[at + 1]].Kind == TokenKind.Word
                    && reservedKeywords.Contains(tokens[statement[at + 1]].Text)))
                {
                    return LastSegment(tokens, statement[at + 1], brace);
                }

                if (referring.Text == "variant")
                {
                    // A variant usage written with a keyword has no reference subsetting, so
                    // Usage::namingFeature gives it no name, whatever it redefines.
                    return null;
                }
            }

            for (var at = 0; at < statement.Count; at++)
            {
                var position = statement[at];
                if (tokens[position] is { Kind: TokenKind.Word, Text: "redefines" })
                {
                    return LastSegment(tokens, position + 1, brace);
                }

                if (position + 2 < brace
                    && tokens[position] is { Kind: TokenKind.Other, Text: ":" }
                    && tokens[position + 1] is { Kind: TokenKind.Other, Text: ">" }
                    && tokens[position + 2] is { Kind: TokenKind.Other, Text: ">" })
                {
                    return LastSegment(tokens, position + 3, brace);
                }
            }

            return null;
        }

        /// <summary>
        /// The tokens of the statement whose body the <c>{</c> at <paramref name="brace"/> opens, from the
        /// end of the previous statement, without the expression bodies in it
        /// (<c>= xs-&gt;select { ... }</c>), which may come before the statement's own body.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="brace">The index of the <c>{</c>.</param>
        /// <returns>The indexes of the statement's tokens, in order.</returns>
        private static List<int> StatementBefore(IReadOnlyList<Token> tokens, int brace)
        {
            var start = brace;
            while (start > 0)
            {
                var previous = tokens[start - 1];
                if (previous.Kind == TokenKind.CloseBrace)
                {
                    var open = MatchingOpenBrace(tokens, start - 1);
                    if (open < 0 || !IsExpressionBody(tokens, open))
                    {
                        break;
                    }

                    start = open;
                    continue;
                }

                if (previous.Kind is TokenKind.OpenBrace or TokenKind.Semicolon)
                {
                    break;
                }

                start--;
            }

            var statement = new List<int>();
            for (var position = start; position < brace; position++)
            {
                if (tokens[position].Kind == TokenKind.OpenBrace)
                {
                    position = PastMatchingBrace(tokens, position) - 1;
                    continue;
                }

                statement.Add(position);
            }

            return statement;
        }

        /// <summary>
        /// The name a statement declares without a keyword (SysML's <c>DefaultReferenceUsage</c>,
        /// <c>in u :&gt;&gt; input { ... }</c>): its first word after any reserved words and keywords (a
        /// direction, another prefix or <c>ref</c>), when what follows it can only follow a declared
        /// name: <c>:</c>, <c>:&gt;</c>, <c>:&gt;&gt;</c>, a multiplicity, or a relationship keyword.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="statement">The statement's tokens, from <see cref="StatementBefore"/>.</param>
        /// <param name="reservedKeywords">This release's reserved words and the words of its keywords.</param>
        /// <returns>The declared name, or <c>null</c> when the statement declares none.</returns>
        private static string? DeclaredWithoutKeyword(
            IReadOnlyList<Token> tokens, List<int> statement, HashSet<string> reservedKeywords)
        {
            var at = 0;
            while (at < statement.Count
                && tokens[statement[at]].Kind == TokenKind.Word
                && reservedKeywords.Contains(tokens[statement[at]].Text))
            {
                at++;
            }

            if (at + 1 >= statement.Count || tokens[statement[at]].Kind is not (TokenKind.Word or TokenKind.Quoted))
            {
                return null;
            }

            var name = tokens[statement[at]];
            var next = tokens[statement[at + 1]];
            var after = at + 2 < statement.Count ? tokens[statement[at + 2]] : default;

            var declares =
                (next is { Kind: TokenKind.Other, Text: ":" } && after is not { Kind: TokenKind.Other, Text: ":" })
                || next is { Kind: TokenKind.Other, Text: "[" }
                || next is { Kind: TokenKind.Word, Text: "redefines" or "subsets" or "references" or "typed" or "defined" };

            return declares ? name.Text : null;
        }

        /// <summary>The index of the <c>{</c> that the <c>}</c> at <paramref name="close"/> closes.</summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="close">The index of the <c>}</c>.</param>
        /// <returns>The index of the matching <c>{</c>, or <c>-1</c> when there is none.</returns>
        private static int MatchingOpenBrace(IReadOnlyList<Token> tokens, int close)
        {
            var open = 0;
            for (var index = close; index >= 0; index--)
            {
                if (tokens[index].Kind == TokenKind.CloseBrace)
                {
                    open++;
                }
                else if (tokens[index].Kind == TokenKind.OpenBrace && --open == 0)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The last segment of the qualified name or feature chain (<c>A::b</c>, <c>a.b</c>) that starts at
        /// <paramref name="index"/>.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="index">Where the name starts.</param>
        /// <param name="end">The index the name has to end before.</param>
        /// <returns>The last segment, or <c>null</c> when no name starts there.</returns>
        private static string? LastSegment(IReadOnlyList<Token> tokens, int index, int end)
        {
            string? name = null;
            while (index < end && tokens[index].Kind is TokenKind.Word or TokenKind.Quoted)
            {
                name = tokens[index].Text;

                if (index + 2 < end
                    && tokens[index + 1] is { Kind: TokenKind.Other, Text: ":" }
                    && tokens[index + 2] is { Kind: TokenKind.Other, Text: ":" })
                {
                    index += 3;
                    continue;
                }

                if (index + 1 < end && tokens[index + 1] is { Kind: TokenKind.Other, Text: "." })
                {
                    index += 2;
                    continue;
                }

                break;
            }

            return name;
        }

        /// <summary>
        /// Whether the <c>{</c> at <paramref name="brace"/> opens the body of an expression that is an
        /// argument (<c>xs-&gt;select { in x; ... }</c>, <c>xs-&gt;SequenceFunctions::select { ... }</c>,
        /// the grammar's <c>BodyArgumentValue</c>) or a select shorthand (<c>xs.?{ ... }</c>), rather
        /// than the body of a feature.
        /// </summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="brace">The index of the <c>{</c>.</param>
        /// <returns><c>true</c> for an expression body.</returns>
        private static bool IsExpressionBody(IReadOnlyList<Token> tokens, int brace)
        {
            if (brace >= 2
                && tokens[brace - 1] is { Kind: TokenKind.Other, Text: "?" }
                && tokens[brace - 2] is { Kind: TokenKind.Other, Text: "." })
            {
                return true;
            }

            var name = brace - 1;
            if (name < 0 || tokens[name].Kind is not (TokenKind.Word or TokenKind.Quoted))
            {
                return false;
            }

            while (name >= 3
                && tokens[name - 1] is { Kind: TokenKind.Other, Text: ":" }
                && tokens[name - 2] is { Kind: TokenKind.Other, Text: ":" }
                && tokens[name - 3].Kind is TokenKind.Word or TokenKind.Quoted)
            {
                name -= 3;
            }

            return name >= 2
                && tokens[name - 1] is { Kind: TokenKind.Other, Text: ">" }
                && tokens[name - 2] is { Kind: TokenKind.Other, Text: "-" };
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
        /// current depth: the supertype list, multiplicity, modifiers and value a name can be followed
        /// by before its body (or the lack of one) is known. An expression body in the value
        /// (<c>= xs-&gt;minimize { in x; ... }</c>) is stepped over whole: it is not the feature's body,
        /// and what it declares is not a member of anything indexed.
        /// </summary>
        private static int SkipToBodyOrStatementEnd(IReadOnlyList<Token> tokens, int index, out bool opensBody)
        {
            while (index < tokens.Count
                && (tokens[index].Kind is not (TokenKind.OpenBrace or TokenKind.Semicolon)
                    || (tokens[index].Kind == TokenKind.OpenBrace && IsExpressionBody(tokens, index))))
            {
                if (tokens[index].Kind == TokenKind.OpenBrace)
                {
                    index = PastMatchingBrace(tokens, index);
                    continue;
                }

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

        /// <summary>The index just past the <c>}</c> that closes the <c>{</c> at <paramref name="brace"/>.</summary>
        /// <param name="tokens">The model's tokens.</param>
        /// <param name="brace">The index of the <c>{</c>.</param>
        /// <returns>The index after the matching <c>}</c>, or the token count when it is never closed.</returns>
        private static int PastMatchingBrace(IReadOnlyList<Token> tokens, int brace)
        {
            var open = 0;
            for (var index = brace; index < tokens.Count; index++)
            {
                if (tokens[index].Kind == TokenKind.OpenBrace)
                {
                    open++;
                }
                else if (tokens[index].Kind == TokenKind.CloseBrace && --open == 0)
                {
                    return index + 1;
                }
            }

            return tokens.Count;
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
