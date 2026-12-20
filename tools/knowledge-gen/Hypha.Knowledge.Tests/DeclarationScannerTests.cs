// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.ModelLibrary;
    using Hypha.Knowledge.TextualNotation;

    [TestFixture]
    public class DeclarationScannerTests
    {
        private static readonly string[] SysmlAttributeForms = ["attribute def", "attribute"];

        // Enough of the real reserved-keyword vocabulary to exercise the tests below, "def" above
        // all, since a bare keyword not registered as its own two-word phrase must never read it as
        // the name it declares.
        private static readonly string[] ReservedWords = ["def", "in", "out", "inout", "all", "from"];

        private readonly DeclarationScanner scanner = new();

        [Test]
        public void Nested_scopes_build_dotted_qualified_names()
        {
            const string text = """
                standard library package Outer {
                    package Inner {
                        attribute def Foo {
                            attribute bar: Integer;
                        }
                    }
                }
                """;

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[]
            {
                "Outer",
                "Outer::Inner",
                "Outer::Inner::Foo",
                "Outer::Inner::Foo::bar",
            }));
        }

        [Test]
        public void The_keyword_that_introduced_a_declaration_is_kept_verbatim()
        {
            const string text = "package P { attribute def LengthValue { attribute num: Real; } }";

            var declarations = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords);

            Assert.Multiple(() =>
            {
                Assert.That(
                    declarations.Single(d => d.QualifiedName == "P::LengthValue").Kind,
                    Is.EqualTo("attribute def"));
                Assert.That(
                    declarations.Single(d => d.QualifiedName == "P::LengthValue::num").Kind,
                    Is.EqualTo("attribute"));
            });
        }

        [Test]
        public void A_quoted_name_is_read_without_its_quotes()
        {
            const string text = "package P { attribute def 'Length Value' { } }";

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName);

            Assert.That(declared, Does.Contain("P::Length Value"));
        }

        [Test]
        public void A_redefinition_target_is_not_mistaken_for_a_new_declaration()
        {
            // Straight from ISQBase.sysml's shape: ":>>" separates the keyword from a reference to an
            // existing feature, not a fresh name.
            const string text = """
                package P {
                    attribute def LengthUnit {
                        attribute :>> quantityDimension { :>> quantityPowerFactors = lengthPF; }
                    }
                }
                """;

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[] { "P", "P::LengthUnit" }));
        }

        [Test]
        public void A_body_less_declaration_does_not_open_a_scope()
        {
            const string text =
                "package P { attribute length: LengthValue[*] nonunique :> scalarQuantities; " +
                "attribute def Next { } }";

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            // "length" must not have swallowed "Next" into its own (non-existent) body.
            Assert.That(declared, Is.EqualTo(new[] { "P", "P::length", "P::Next" }));
        }

        [Test]
        public void A_doc_comment_braces_and_all_does_not_perturb_nesting()
        {
            const string text = """
                package P {
                    attribute def Length {
                        doc
                        /*
                         * a set is written `{1, 2, 3}` in AsciiMath, and this one is unbalanced: {
                         */
                        attribute num: Real;
                    }
                }
                """;

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[] { "P", "P::Length", "P::Length::num" }));
        }

        [Test]
        public void A_keyword_immediately_followed_by_another_keyword_declares_nothing_for_the_first()
        {
            // "succession flow x": "succession" alone must not swallow "flow" as if it were the name;
            // "flow" gets its own turn and reports the real name.
            const string text = "package P { succession flow x { } }";

            var declarations = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords);

            Assert.Multiple(() =>
            {
                Assert.That(declarations.Select(d => d.QualifiedName), Does.Not.Contain("P::flow"));
                Assert.That(declarations.Select(d => d.QualifiedName), Does.Contain("P::x"));
                Assert.That(declarations.Single(d => d.QualifiedName == "P::x").Kind, Is.EqualTo("flow"));
            });
        }

        [Test]
        public void A_bare_keyword_never_reads_the_reserved_word_that_follows_as_its_name()
        {
            // The bug this guards: "flow def X" with "flow def" NOT registered as its own two-word
            // phrase (only bare "flow" is). Without the reserved-word check, bare "flow" would read
            // the literal word "def" as the name it declares.
            const string text = "package P { flow def X { } }";

            var declared = this.scanner.Scan(text, [], ["def"])
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[] { "P" }));
        }

        [Test]
        public void Core_kerml_keywords_are_recognised_without_any_surface_forms_supplied()
        {
            const string text = "standard library package ScalarValues { datatype Boolean; }";

            var declared = this.scanner.Scan(text, [], ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[] { "ScalarValues", "ScalarValues::Boolean" }));
        }

        [TestCase("analysis def", "analysis")]
        [TestCase("verification def", "verification")]
        public void A_case_kind_the_grammar_spells_with_one_word_declares_its_definition_and_usages(
            string definitionKeyword, string usageKeyword)
        {
            // The shape of AnalysisCases.sysml and VerificationCases.sysml.
            var text = $$"""
                standard library package Cases {
                    abstract {{definitionKeyword}} TheCase {
                        subject subj;
                        attribute result;
                        abstract {{usageKeyword}} subCases : TheCase[0..*] :> subcases;
                    }
                    abstract {{usageKeyword}} theCases : TheCase[0..*] nonunique :> cases;
                }
                """;

            var declarations = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .ToDictionary(declaration => declaration.QualifiedName, declaration => declaration.Kind);

            Assert.That(declarations, Is.EqualTo(new Dictionary<string, string>
            {
                ["Cases"] = "standard library package",
                ["Cases::TheCase"] = definitionKeyword,
                ["Cases::TheCase::subj"] = "subject",
                ["Cases::TheCase::result"] = "attribute",
                ["Cases::TheCase::subCases"] = usageKeyword,
                ["Cases::theCases"] = usageKeyword,
            }));
        }

        [Test]
        public void A_reference_and_a_message_are_declared_by_ref_and_message()
        {
            const string text = """
                package P {
                    part def Part {
                        ref self : Part :>> Item::self;
                        ref item carried;
                    }
                    abstract message messages : Message[0..*] nonunique :> transfers { }
                }
                """;

            var declarations = this.scanner.Scan(text, ["part def", "item"], ReservedWords)
                .ToDictionary(declaration => declaration.QualifiedName, declaration => declaration.Kind);

            Assert.That(declarations, Is.EqualTo(new Dictionary<string, string>
            {
                ["P"] = "package",
                ["P::Part"] = "part def",
                ["P::Part::self"] = "ref",
                ["P::Part::carried"] = "item",
                ["P::messages"] = "message",
            }));
        }

        [Test]
        public void An_end_declares_the_name_after_it_unless_a_keyword_further_on_declares_the_end()
        {
            // The first two from Connections.sysml and CausationConnections.sysml, the third from
            // Occurrences.kerml: a name followed by another declaring keyword is the end's cross
            // feature, and the keyword declares the end itself.
            const string text = """
                package P {
                    connection def C {
                        end source : Anything :>> BinaryLinkObject::source;
                        end theCauses [*] occurrence theCause :> causes :>> source {
                            attribute a;
                        }
                        end withinBoth subsets coincident feature thatOccurrence redefines largerOccurrence;
                        end feature plain;
                    }
                }
                """;

            var declarations = this.scanner.Scan(text, ["connection def", "occurrence", "attribute"], ReservedWords)
                .ToDictionary(declaration => declaration.QualifiedName, declaration => declaration.Kind);

            Assert.That(declarations, Is.EqualTo(new Dictionary<string, string>
            {
                ["P"] = "package",
                ["P::C"] = "connection def",
                ["P::C::source"] = "end",
                ["P::C::theCause"] = "occurrence",
                ["P::C::theCause::a"] = "attribute",
                ["P::C::thatOccurrence"] = "feature",
                ["P::C::plain"] = "feature",
            }));
        }

        [Test]
        public void What_an_expression_body_declares_is_not_a_member_of_the_scope_around_it()
        {
            // The shape of TradeStudies.sysml: the parameter of an anonymous expression, and a
            // redefinition inside it, belong to the expression, which has no name to index them under.
            const string text = """
                package P {
                    calc def T {
                        return chosen : Anything = alternatives->selectOne {in ref a { attribute inner; }
                            attribute :>> z { attribute q; }
                            ref b;
                        };
                        attribute after;
                    }
                }
                """;

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[] { "P", "P::T", "P::T::after" }));
        }

        [Test]
        public void A_redefinition_body_is_named_after_the_feature_it_redefines()
        {
            // From Ports.sysml and Interfaces.sysml: a redefinition without a name of its own takes the
            // name of the feature it redefines, the last segment of a qualified one.
            const string text = """
                package P {
                    port def Port {
                        ref :>> outgoingTransfersFromSelf : MessageTransfer [*] {
                            end ref source;
                        }
                        ref port :>> participant : Port [2..*] { ref thisParticipant :>> self; }
                        attribute redefines Item::self { attribute x; }
                        attribute after;
                    }
                }
                """;

            var declarations = this.scanner
                .Scan(text, ["port def", "port", "attribute"], [.. ReservedWords, "redefines"])
                .ToDictionary(declaration => declaration.QualifiedName, declaration => declaration.Kind);

            Assert.That(declarations, Is.EqualTo(new Dictionary<string, string>
            {
                ["P"] = "package",
                ["P::Port"] = "port def",
                ["P::Port::outgoingTransfersFromSelf::source"] = "ref",
                ["P::Port::participant::thisParticipant"] = "ref",
                ["P::Port::self::x"] = "attribute",
                ["P::Port::after"] = "attribute",
            }));
        }

        [Test]
        public void A_short_name_before_the_name_does_not_hide_the_declaration()
        {
            // From USCustomaryUnits.sysml, ISQBase.sysml and StandardViewDefinitions.sysml; a
            // declaration with only a short name is indexed under it.
            const string text = """
                standard library package <USCU> USCustomaryUnits {
                    attribute <ac> 'acre' : AreaUnit;
                    attribute <isq> 'International System of Quantities' : SystemOfQuantities {
                        attribute L : LengthValue[1];
                    }
                    attribute def <gv> GeneralView { }
                    attribute <only> { attribute member; }
                }
                """;

            var declared = this.scanner.Scan(text, SysmlAttributeForms, ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[]
            {
                "USCustomaryUnits",
                "USCustomaryUnits::acre",
                "USCustomaryUnits::International System of Quantities",
                "USCustomaryUnits::International System of Quantities::L",
                "USCustomaryUnits::GeneralView",
                "USCustomaryUnits::only",
                "USCustomaryUnits::only::member",
            }));
        }

        [Test]
        public void Every_keyword_the_real_sysml_grammar_declares_a_definition_or_usage_with_is_recognised()
        {
            const string tag = "2026-05";
            var layout = Repository.Layout!;
            var grammar = layout.Grammar(tag, "SysML-textual-bnf.kebnf");
            var index = layout.MetamodelIndex(tag);

            if (!grammar.Exists || !index.Exists)
            {
                Assert.Ignore($"the SysML grammar or the metamodel index of {tag} is not there");
                return;
            }

            var grammarText = File.ReadAllText(grammar.FullName);
            var parser = new GrammarParser();
            var reserved = parser.ReservedKeywords(grammarText);
            var forms = new SurfaceForms()
                .Index(new KnowledgeReader().ReadElements(index).Elements.Select(element => element.Name))
                .Forms.Values;

            // The keywords written directly before a production's declaration part. 'perform' names an
            // existing action rather than declaring one, and a bare 'def' only follows a prefix
            // (individual, or a #-extension), so neither declares the name after it.
            var notDeclaring = new HashSet<string>(StringComparer.Ordinal) { "perform", "def" };
            var keywordPhrases = parser.Parse(grammarText)
                .Where(production => (production.Produces ?? production.Name) is var built
                    && (built.EndsWith("Definition", StringComparison.Ordinal)
                        || built.EndsWith("Usage", StringComparison.Ordinal)))
                .SelectMany(production => Regex.Matches(
                    production.Body,
                    @"((?:'[a-z]+'\s*)+)\??\s*\(?\s*(?:[A-Z][A-Za-z]*Declaration|Usage|Definition)\b"))
                .Select(match => string.Join(' ', Regex
                    .Matches(match.Groups[1].Value, "'([a-z]+)'")
                    .Select(word => word.Groups[1].Value)))
                .Where(phrase => !notDeclaring.Contains(phrase))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            Assert.That(keywordPhrases, Has.Count.GreaterThan(30));

            var missed = keywordPhrases
                .Where(phrase => !this.scanner.Scan($"package P {{ {phrase} x {{ }} }}", forms, reserved)
                    .Any(declaration => declaration.QualifiedName == "P::x"))
                .ToList();

            Assert.That(missed, Is.Empty);
        }

        [Test]
        public void The_real_ScalarValues_file_declares_its_numeric_hierarchy()
        {
            var path = Path.Combine(
                Repository.Layout!.Root.FullName,
                "sources", "2026-05", "textual", "sysml.library",
                "Kernel Libraries", "Kernel Data Type Library", "ScalarValues.kerml");

            if (!File.Exists(path))
            {
                Assert.Ignore("the standard library has not been fetched for 2026-05");
                return;
            }

            var declared = this.scanner.Scan(File.ReadAllText(path), [], ReservedWords)
                .Select(declaration => declaration.QualifiedName)
                .ToList();

            Assert.That(declared, Is.EqualTo(new[]
            {
                "ScalarValues",
                "ScalarValues::ScalarValue",
                "ScalarValues::Boolean",
                "ScalarValues::String",
                "ScalarValues::NumericalValue",
                "ScalarValues::Number",
                "ScalarValues::Complex",
                "ScalarValues::Real",
                "ScalarValues::Rational",
                "ScalarValues::Integer",
                "ScalarValues::Natural",
                "ScalarValues::Positive",
            }));
        }

        [Test]
        [Explicit("a one-off sweep of the real corpus, not a repeatable assertion")]
        public void Diagnostic_sweep_of_the_real_2026_05_library()
        {
            var layout = Repository.Layout!;
            var root = layout.ModelLibrarySources("2026-05");

            if (!root.Exists)
            {
                Assert.Ignore("the standard library has not been fetched for 2026-05");
                return;
            }

            var reader = new KnowledgeReader();
            var index = layout.MetamodelIndex("2026-05");
            var forms = new SurfaceForms()
                .Index(reader.ReadElements(index).Elements.Select(element => element.Name))
                .Forms.Values;

            var parser = new GrammarParser();
            var reserved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var grammarFile in new[] { "KerML-textual-bnf.kebnf", "SysML-textual-bnf.kebnf" })
            {
                var file = layout.Grammar("2026-05", grammarFile);
                if (file.Exists)
                {
                    reserved.UnionWith(parser.ReservedKeywords(File.ReadAllText(file.FullName)));
                }
            }

            var byName = new Dictionary<string, string>();
            var duplicates = new List<string>();
            var total = 0;

            foreach (var file in root.EnumerateFiles("*.*", SearchOption.AllDirectories))
            {
                if (file.Extension is not (".sysml" or ".kerml"))
                {
                    continue;
                }

                var declarations = this.scanner.Scan(File.ReadAllText(file.FullName), forms, reserved);
                total += declarations.Count;

                foreach (var declaration in declarations)
                {
                    if (byName.TryGetValue(declaration.QualifiedName, out var existing))
                    {
                        duplicates.Add($"{declaration.QualifiedName}: {existing} vs {file.Name}");
                    }
                    else
                    {
                        byName[declaration.QualifiedName] = file.Name;
                    }
                }
            }

            TestContext.Out.WriteLine($"total declarations: {total}");
            TestContext.Out.WriteLine($"distinct qualified names: {byName.Count}");
            TestContext.Out.WriteLine($"duplicates: {duplicates.Count}");
            foreach (var duplicate in duplicates)
            {
                TestContext.Out.WriteLine(duplicate);
            }
        }
    }
}
