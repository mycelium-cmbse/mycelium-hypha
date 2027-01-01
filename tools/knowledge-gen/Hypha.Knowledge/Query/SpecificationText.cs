// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using Hypha.Knowledge.Layout;

    /// <summary>What to say about specification text that was not generated, for the queries and the diff alike.</summary>
    internal static class SpecificationText
    {
        /// <summary>The command that generates a release's specification text.</summary>
        /// <param name="release">The release.</param>
        /// <returns>The command line.</returns>
        public static string Command(string release) => $"hypha generate spec --tag {release}";

        /// <summary>The command that generates an API version's specification text.</summary>
        /// <param name="version">The API version.</param>
        /// <returns>The command line.</returns>
        public static string ApiCommand(string version) => $"hypha api generate spec --tag {version}";

        /// <summary>Why a release has no specification text, and how to generate it.</summary>
        /// <param name="release">The release.</param>
        /// <param name="document">The specification asked for, or <c>null</c> for the language's.</param>
        /// <returns>The reason, naming the commands to run.</returns>
        public static string Unavailable(string release, string? document)
        {
            // A release can hold the language's text and not this one, so it is named. Such a release is in
            // use already, and adding this text to it must not make it the default.
            var (text, fetch) = document == ReleaseStatus.TransformationDocument
                ? ("text of the SysML v1 to v2 Transformation (SysML v2 Part 2)", $"hypha fetch --tag {release} --no-default")
                : ("specification text", $"hypha fetch --tag {release}");

            return $"The {text} of release {release} has not been generated. It needs the OMG specification "
                   + $"PDFs: run '{fetch}', then '{Command(release)}'.";
        }

        /// <summary>Why an API version has no specification text, and how to generate it.</summary>
        /// <param name="version">The API version.</param>
        /// <returns>The reason, naming the commands to run.</returns>
        public static string ApiUnavailable(string version) =>
            $"The specification text of API version {version} has not been generated. It needs the OMG "
            + $"specification PDF: run 'hypha api fetch --tag {version}', then '{ApiCommand(version)}'.";
    }
}
