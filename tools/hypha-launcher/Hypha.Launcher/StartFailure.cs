// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.ComponentModel;

    /// <summary>
    /// Says why a <c>hypha</c> that is on the machine could not be started, and what to do about it.
    /// </summary>
    internal static class StartFailure
    {
        /// <summary>The documentation on running <c>hypha</c> where a security policy blocks it.</summary>
        internal const string Documentation = "https://github.com/mycelium-cmbse/mycelium-hypha/blob/development/docs/container.md";

        /// <summary>Describes the failure, for <c>hypha_status</c> and the server's instructions.</summary>
        /// <param name="what">The executable and how it got there, such as <c>C:\hypha.exe was downloaded but</c>.</param>
        /// <param name="exception">What starting it threw.</param>
        /// <param name="remedy">What to do when no security policy is the cause.</param>
        /// <param name="onWindows">Whether the error code is a Windows one.</param>
        /// <returns>The description.</returns>
        internal static string Describe(string what, Win32Exception exception, string remedy, bool onWindows)
        {
            var failure = $"{what} could not be started ({exception.Message}).";

            return onWindows && IsBlocked(exception.NativeErrorCode)
                ? $"{failure} A Windows security policy probably blocks it, which reinstalling does not change. "
                  + $"Ask your IT department to allow it, or, if your organisation's policy permits that, run hypha in a container, with this package's setting for it or with {ContainerEngine.Variable} set to on: {Documentation}"
                : $"{failure} {remedy}";
        }

        /// <summary>Whether Windows refuses a program with this error when a security policy blocks it.</summary>
        /// <param name="error">The Windows error code.</param>
        /// <returns><c>true</c> when it does.</returns>
        private static bool IsBlocked(int error) => error switch
        {
            // ERROR_ACCESS_DENIED: what Defender's attack surface reduction rules give.
            5 => true,

            // ERROR_VIRUS_INFECTED: the antivirus takes the file for malware or unwanted software.
            225 => true,

            // ERROR_ACCESS_DISABLED_BY_POLICY: AppLocker and software restriction policies.
            1260 => true,

            // ERROR_SYSTEM_INTEGRITY_POLICY_VIOLATION: App Control for Business.
            4551 => true,
            _ => false,
        };
    }
}
