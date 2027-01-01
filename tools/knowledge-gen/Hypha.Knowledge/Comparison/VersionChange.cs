// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One change between two versions: to an element such as a metaclass, a grammar production or a
    /// specification clause, or to a part of it. It states what the two versions say; whether the change
    /// breaks a model is for the caller to judge. A property that does not apply is left out of the JSON.
    /// </summary>
    /// <param name="Element">
    /// What changed, named as in the newer version, or as in the older one for a removal: a metaclass, a
    /// qualified library name, a production, a keyword, a clause number, or the upstream path of a file.
    /// </param>
    /// <param name="ElementKind">
    /// The element's kind: <c>class</c>, <c>enumeration</c>, <c>production</c>, <c>clause</c>,
    /// <c>example</c> or <c>endpoint</c>, for example. For a library declaration it is the keyword that
    /// declares it, and <c>file</c> marks a change to the text of a whole library file.
    /// </param>
    /// <param name="Member">
    /// The part of the element that changed: an attribute, operation, constraint, property or parameter,
    /// or the clause, production, feature or example a cross-reference links to. An operation's parameter
    /// is written as <c>operation(parameter)</c>. <c>null</c> for a change to the element itself.
    /// </param>
    /// <param name="MemberKind">The part's kind; <c>null</c> for a change to the element itself.</param>
    /// <param name="Kind">
    /// <see cref="Added"/>, <see cref="Removed"/>, <see cref="Renamed"/> (the same XMI id under another
    /// name), <see cref="Renumbered"/> (a clause under another number), <see cref="Changed"/> (one field has
    /// another value) or <see cref="Documentation"/> (the documentation or comments were rewritten; the
    /// texts themselves are left out).
    /// </param>
    /// <param name="Field">
    /// The field that changed, named as in the generated document (<c>lower</c>, <c>redefines</c>), plus
    /// <c>name</c> for a rename, <c>number</c> for a renumbered clause, <c>package</c> for a move,
    /// <c>position</c> for a reordered parameter and <c>text</c> for the text of a production, file, example or clause; <c>null</c> when no one field did.
    /// </param>
    /// <param name="From">
    /// The value in the older version, as text: a list is sorted and joined by <c>, </c>, and the lines of
    /// a library file are the ones only the older version has. <c>null</c> when there is none, or when it
    /// is left out: a specification or example text is never copied here.
    /// </param>
    /// <param name="To">The value in the newer version, written the same way.</param>
    /// <param name="Scope">
    /// Where the element is declared, when its name alone does not say so: the grammar (<c>kerml</c>,
    /// <c>sysml</c> or <c>graphical</c>), the specification document, or the library's source file.
    /// </param>
    public sealed record VersionChange(
        string Element,
        string ElementKind,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Member,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MemberKind,
        string Kind,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? From,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? To,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope = null)
    {
        /// <summary>The <see cref="Kind"/> of a change that adds an element or a part of it.</summary>
        public const string Added = "added";

        /// <summary>The <see cref="Kind"/> of a change that removes an element or a part of it.</summary>
        public const string Removed = "removed";

        /// <summary>The <see cref="Kind"/> of a change that renames an element or a part of it.</summary>
        public const string Renamed = "renamed";

        /// <summary>The <see cref="Kind"/> of a change that gives a specification clause another number.</summary>
        public const string Renumbered = "renumbered";

        /// <summary>The <see cref="Kind"/> of a change to one field.</summary>
        public const string Changed = "changed";

        /// <summary>The <see cref="Kind"/> of a change to the documentation or comments.</summary>
        public const string Documentation = "documentation";
    }
}
