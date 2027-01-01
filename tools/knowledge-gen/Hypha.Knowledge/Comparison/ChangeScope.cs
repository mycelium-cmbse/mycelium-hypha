// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Where a comparer records changes: one element, or one member of it.</summary>
    internal sealed class ChangeScope
    {
        /// <summary>The changes found so far.</summary>
        private readonly List<VersionChange> changes;

        /// <summary>The element's name.</summary>
        private readonly string element;

        /// <summary>The element's kind.</summary>
        private readonly string elementKind;

        /// <summary>The member's name, or <c>null</c> for the element itself.</summary>
        private readonly string? member;

        /// <summary>The member's kind, or <c>null</c> for the element itself.</summary>
        private readonly string? memberKind;

        /// <summary>Where the element is declared, or <c>null</c> when its name says so.</summary>
        private readonly string? scope;

        /// <summary>Initializes a new instance of the <see cref="ChangeScope"/> class, for an element.</summary>
        /// <param name="changes">The changes found so far, added to.</param>
        /// <param name="element">The element's name.</param>
        /// <param name="elementKind">The element's kind.</param>
        /// <param name="scope">Where the element is declared, or <c>null</c> when its name says so.</param>
        public ChangeScope(List<VersionChange> changes, string element, string elementKind, string? scope = null)
            : this(changes, element, elementKind, null, null, scope)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="ChangeScope"/> class.</summary>
        /// <param name="changes">The changes found so far, added to.</param>
        /// <param name="element">The element's name.</param>
        /// <param name="elementKind">The element's kind.</param>
        /// <param name="member">The member's name, or <c>null</c> for the element itself.</param>
        /// <param name="memberKind">The member's kind, or <c>null</c> for the element itself.</param>
        /// <param name="scope">Where the element is declared, or <c>null</c> when its name says so.</param>
        private ChangeScope(
            List<VersionChange> changes, string element, string elementKind, string? member, string? memberKind, string? scope)
        {
            this.changes = changes;
            this.element = element;
            this.elementKind = elementKind;
            this.member = member;
            this.memberKind = memberKind;
            this.scope = scope;
        }

        /// <summary>Puts changes in the order of the answer, which does not depend on the order they were found in.</summary>
        /// <param name="changes">The changes.</param>
        /// <returns>The changes, sorted ordinally by scope, element, element kind, member kind, member, kind and then field.</returns>
        public static IReadOnlyList<VersionChange> Sorted(IEnumerable<VersionChange> changes) =>
            changes
                .OrderBy(change => change.Scope ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(change => change.Element, StringComparer.Ordinal)
                .ThenBy(change => change.ElementKind, StringComparer.Ordinal)
                .ThenBy(change => change.MemberKind ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(change => change.Member ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(change => change.Kind, StringComparer.Ordinal)
                .ThenBy(change => change.Field ?? string.Empty, StringComparer.Ordinal)
                .ToList();

        /// <summary>The scope of one member of this scope's element.</summary>
        /// <param name="name">The member's name, as it is written in a change.</param>
        /// <param name="kind">The member's kind.</param>
        /// <returns>The member's scope.</returns>
        public ChangeScope Member(string name, string kind) => new(this.changes, this.element, this.elementKind, name, kind, this.scope);

        /// <summary>The scope of this scope's element, so a member's own parts are written beside it.</summary>
        /// <returns>The element's scope.</returns>
        public ChangeScope Parent() => new(this.changes, this.element, this.elementKind, this.scope);

        /// <summary>Records an addition, a removal or another change that no field describes.</summary>
        /// <param name="kind">The kind of change.</param>
        public void Add(string kind) => this.Add(kind, null, null, null);

        /// <summary>Records a change.</summary>
        /// <param name="kind">The kind of change.</param>
        /// <param name="field">The field, or <c>null</c> when none applies.</param>
        /// <param name="from">The older value, or <c>null</c> when there is none or it is left out.</param>
        /// <param name="to">The newer value, written the same way.</param>
        public void Add(string kind, string? field, string? from, string? to) =>
            this.changes.Add(new VersionChange(this.element, this.elementKind, this.member, this.memberKind, kind, field, from, to, this.scope));

        /// <summary>Records a field change when the two values differ.</summary>
        /// <param name="field">The field.</param>
        /// <param name="from">The older value.</param>
        /// <param name="to">The newer value.</param>
        public void Field(string field, string? from, string? to) => this.Field(VersionChange.Changed, field, from, to);

        /// <summary>Records a change of a given kind to a field when the two values differ.</summary>
        /// <param name="kind">The kind of change.</param>
        /// <param name="field">The field.</param>
        /// <param name="from">The older value.</param>
        /// <param name="to">The newer value.</param>
        public void Field(string kind, string field, string? from, string? to)
        {
            if (!string.Equals(from, to, StringComparison.Ordinal))
            {
                this.Add(kind, field, from, to);
            }
        }

        /// <summary>Records a documentation change, without the texts, when the two texts differ.</summary>
        /// <param name="from">The older text.</param>
        /// <param name="to">The newer text.</param>
        public void Documentation(string? from, string? to)
        {
            if (!string.Equals(from, to, StringComparison.Ordinal))
            {
                this.Add(VersionChange.Documentation);
            }
        }

        /// <summary>
        /// Compares the members of one kind, matched on a key: the ones added and removed, and the fields
        /// of the ones in both.
        /// </summary>
        /// <typeparam name="T">The kind of member.</typeparam>
        /// <param name="kind">The member kind, for the changes.</param>
        /// <param name="from">The older members.</param>
        /// <param name="to">The newer members.</param>
        /// <param name="key">What identifies a member, which is also the name a change gives it.</param>
        /// <param name="compare">Compares the fields of a member found in both.</param>
        public void Members<T>(
            string kind, IEnumerable<T> from, IEnumerable<T> to, Func<T, string> key, Action<ChangeScope, T, T> compare)
        {
            // A key is not expected twice; a queue per key pairs the members in order if it is.
            var newer = to
                .GroupBy(key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => new Queue<T>(group), StringComparer.Ordinal);

            foreach (var older in from)
            {
                var member = this.Member(key(older), kind);

                if (newer.TryGetValue(key(older), out var candidates) && candidates.Count > 0)
                {
                    compare(member, older, candidates.Dequeue());
                }
                else
                {
                    member.Add(VersionChange.Removed);
                }
            }

            foreach (var (name, remaining) in newer)
            {
                for (var count = remaining.Count; count > 0; count--)
                {
                    this.Member(name, kind).Add(VersionChange.Added);
                }
            }
        }
    }
}
