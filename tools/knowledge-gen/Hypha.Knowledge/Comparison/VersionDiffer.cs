// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// States what changed between two installed versions, by running the <see cref="IAreaComparer"/>s of
    /// the subject. An area that cannot be compared is reported as such and does not stop the others.
    /// </summary>
    public sealed class VersionDiffer : IVersionDiffer
    {
        /// <summary>Where each release's generated knowledge lives, and which releases are installed.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>Where each API version's generated knowledge lives, and which versions are installed.</summary>
        private readonly IApiLayout apiLayout;

        /// <summary>The comparers of every subject, in the order of their areas.</summary>
        private readonly IReadOnlyList<IAreaComparer> comparers;

        /// <summary>Initializes a new instance of the <see cref="VersionDiffer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives, and which releases are installed.</param>
        /// <param name="apiLayout">Where each API version's generated knowledge lives, and which versions are installed.</param>
        /// <param name="comparers">The comparers of every subject.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="layout"/>, <paramref name="apiLayout"/> or <paramref name="comparers"/> is <c>null</c>.
        /// </exception>
        public VersionDiffer(IKnowledgeLayout layout, IApiLayout apiLayout, IEnumerable<IAreaComparer> comparers)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(apiLayout);
            ArgumentNullException.ThrowIfNull(comparers);

            this.layout = layout;
            this.apiLayout = apiLayout;
            this.comparers = [.. comparers.OrderBy(comparer => comparer.Order)];
        }

        /// <summary>
        /// Compares two versions. Without an <paramref name="area"/> or an <paramref name="element"/> the
        /// answer is a summary: the status of every area of the subject, with the number of changes of each
        /// kind. With either, it also lists the changes.
        /// </summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <param name="subject">What to compare, one of <see cref="DiffSubjects.All"/>, or <c>null</c> for <see cref="DiffSubjects.Language"/>.</param>
        /// <param name="area">Only this area of the subject, or <c>null</c> for all of them.</param>
        /// <param name="element">
        /// Only what concerns this element, by its name in either version, or <c>null</c> for everything.
        /// </param>
        /// <param name="offset">How many changes of each area to skip, which is a <see cref="DiffArea.NextOffset"/> of an earlier answer.</param>
        /// <param name="limit">The most changes listed for each area, or <c>null</c> for all of them.</param>
        /// <returns>
        /// The diff, grounded as <see cref="Provenance.Derived"/> on <paramref name="to"/>. <c>null</c> when
        /// <paramref name="element"/> is in neither version, in any of the areas; when one of them could not
        /// be compared, the areas are returned instead, since it may be there.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space;
        /// <paramref name="element"/> is empty or white space; <paramref name="subject"/> is not a subject,
        /// or does not have <paramref name="area"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="offset"/> is negative, or <paramref name="limit"/> is less than 1.
        /// </exception>
        /// <exception cref="KnowledgeLookupException">Either version is not installed.</exception>
        public QueryResult<VersionDiff> Diff(string from, string to, string? subject = null, string? area = null, string? element = null, int offset = 0, int? limit = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            if (element is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(element);
            }

            ArgumentOutOfRangeException.ThrowIfNegative(offset);

            if (limit < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(limit), limit, "The limit has to be at least 1.");
            }

            subject ??= DiffSubjects.Language;

            var selected = this.Comparers(subject, area);

            this.CheckInstalled(from, subject);
            this.CheckInstalled(to, subject);

            var older = this.Side(from, subject);
            var newer = this.Side(to, subject);
            var grounding = new Grounding(Provenance.Derived, newer.Release, newer.Source);
            var listed = area is not null || element is not null;
            var areas = selected.Select(comparer => Compare(comparer, from, to, element)).ToList();

            return element is not null && areas.TrueForAll(compared => compared.Status == DiffArea.NotFound)
                ? new(null, grounding)
                : new(
                    new VersionDiff(
                        subject,
                        [.. DiffSubjects.All.Where(other => !string.Equals(other, subject, StringComparison.Ordinal))],
                        older,
                        newer,
                        [.. areas.Select(compared => listed ? Page(compared, offset, limit) : compared with { Changes = null })]),
                    grounding);
        }

        /// <summary>Compares one area.</summary>
        /// <param name="comparer">The area's comparer.</param>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <param name="element">Only what concerns this element, or <c>null</c> for everything.</param>
        /// <returns>The area's status and all of its changes.</returns>
        private static DiffArea Compare(IAreaComparer comparer, string from, string to, string? element)
        {
            AreaComparison comparison;

            try
            {
                comparison = comparer.Compare(from, to);
            }
            catch (KnowledgeLookupException exception)
            {
                // One area without usable data does not keep the others from being compared.
                return new DiffArea(comparer.Area, DiffArea.NotCompared, comparer.Source, exception.Message);
            }

            var changes = element is null ? comparison.Changes : comparison.Select(element);

            if (changes is null)
            {
                return new DiffArea(comparer.Area, DiffArea.NotFound, comparer.Source);
            }

            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);

            foreach (var kind in changes.Select(change => change.Kind))
            {
                counts[kind] = counts.GetValueOrDefault(kind) + 1;
            }

            return new DiffArea(
                comparer.Area,
                changes.Count == 0 ? DiffArea.Unchanged : DiffArea.Changed,
                comparer.Source,
                Note: comparison.Note,
                Counts: changes.Count == 0 ? null : counts,
                Changes: changes);
        }

        /// <summary>Keeps the changes of one page of an area's list.</summary>
        /// <param name="area">The area, with all of its changes.</param>
        /// <param name="offset">How many changes to skip.</param>
        /// <param name="limit">The most changes to keep, or <c>null</c> for all of them.</param>
        /// <returns>The area, saying where the next page starts when there is one.</returns>
        private static DiffArea Page(DiffArea area, int offset, int? limit)
        {
            if (area.Changes is not { } changes || (offset == 0 && limit is null))
            {
                return area;
            }

            IReadOnlyList<VersionChange> page = [.. changes.Skip(offset).Take(limit ?? changes.Count)];
            var next = offset + page.Count;

            return area with { Changes = page, NextOffset = page.Count > 0 && next < changes.Count ? next : null };
        }

        /// <summary>The comparers a diff runs.</summary>
        /// <param name="subject">The subject.</param>
        /// <param name="area">Only this area, or <c>null</c> for all of them.</param>
        /// <returns>The comparers, in the order of their areas.</returns>
        /// <exception cref="ArgumentException"><paramref name="subject"/> is not a subject, or does not have <paramref name="area"/>.</exception>
        private List<IAreaComparer> Comparers(string subject, string? area)
        {
            if (!DiffSubjects.All.Contains(subject, StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    $"'{subject}' is not a subject to compare; use one of {string.Join(", ", DiffSubjects.All)}.", nameof(subject));
            }

            var owned = this.comparers.Where(comparer => string.Equals(comparer.Subject, subject, StringComparison.Ordinal)).ToList();

            if (area is null)
            {
                return owned;
            }

            var selected = owned.FindAll(comparer => string.Equals(comparer.Area, area, StringComparison.Ordinal));

            return selected.Count > 0
                ? selected
                : throw new ArgumentException(
                    $"The subject '{subject}' has no area '{area}'; use one of {string.Join(", ", owned.Select(comparer => comparer.Area))}.",
                    nameof(area));
        }

        /// <summary>Checks that a version is installed on the axis of the subject.</summary>
        /// <param name="version">The release, or the API version.</param>
        /// <param name="subject">The subject.</param>
        /// <exception cref="KnowledgeLookupException">
        /// It is not installed; the message says how to install it, and whether it is installed on the other axis.
        /// </exception>
        private void CheckInstalled(string version, string subject)
        {
            var api = subject == DiffSubjects.Api;
            var installed = api ? this.apiLayout.InstalledTags : this.layout.InstalledTags;

            if (installed.Contains(version, StringComparer.Ordinal))
            {
                return;
            }

            var others = api ? this.layout.InstalledTags : this.apiLayout.InstalledTags;
            var (noun, other, install, command) = api
                ? ("an API version", $"a release, which the subjects '{DiffSubjects.Language}' and '{DiffSubjects.Transformation}' compare", "hypha_install_release (axis 'api', and makeDefault false to keep the default)", "hypha api")
                : ("a release", $"an API version, which the subject '{DiffSubjects.Api}' compares", "hypha_install_release (makeDefault false keeps the default)", "hypha");

            throw new KnowledgeLookupException(
                $"{version} is not installed as {noun}. "
                + (others.Contains(version, StringComparer.Ordinal) ? $"It is installed as {other}. " : string.Empty)
                + $"Installed: {(installed.Count == 0 ? "none" : string.Join(", ", installed))}. To compare it, install it with "
                + $"{install}, or run '{command} fetch --tag {version} --no-default' and '{command} generate --tag {version}'.");
        }

        /// <summary>One side of the diff.</summary>
        /// <param name="version">The release, or the API version.</param>
        /// <param name="subject">The subject.</param>
        /// <returns>The version and its knowledge folder, relative to the output root.</returns>
        private DiffSide Side(string version, string subject)
        {
            var folder = subject == DiffSubjects.Api ? this.apiLayout.Knowledge(version) : this.layout.Knowledge(version);

            return new(version, Path.GetRelativePath(this.layout.OutputRoot.FullName, folder.FullName).Replace('\\', '/'));
        }
    }
}
