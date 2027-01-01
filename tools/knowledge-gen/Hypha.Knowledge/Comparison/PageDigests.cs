// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Runtime.ExceptionServices;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Digests of the texts an index lists, kept with the index they belong to, so that a second diff of
    /// the same version reads nothing again until the version is generated again.
    /// </summary>
    public sealed class PageDigests : IPageDigests
    {
        /// <summary>
        /// How many texts are read at the same time. Side by side, because the virus scanner of the machine
        /// may check each file the first time it is opened, which is slow one after the other.
        /// </summary>
        private const int Readers = 8;

        /// <summary>The digests, by the index they were computed for.</summary>
        private readonly ConditionalWeakTable<object, Slot> slots = [];

        /// <summary>The digest of every text of an index, computed once for as long as the index is held.</summary>
        /// <param name="index">The index the texts belong to, as the document cache holds it.</param>
        /// <param name="keys">What identifies each text in the index.</param>
        /// <param name="read">Reads one text, as it is to be compared. Called from several threads at once.</param>
        /// <returns>The digest of each text, by its key.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="index"/>, <paramref name="keys"/> or <paramref name="read"/> is <c>null</c>.</exception>
        public IReadOnlyDictionary<string, string> Of(object index, IReadOnlyCollection<string> keys, Func<string, string> read)
        {
            ArgumentNullException.ThrowIfNull(index);
            ArgumentNullException.ThrowIfNull(keys);
            ArgumentNullException.ThrowIfNull(read);

            var slot = this.slots.GetValue(index, _ => new Slot());

            lock (slot.Gate)
            {
                return slot.Digests ??= Compute([.. keys], read);
            }
        }

        /// <summary>Reads and digests every text.</summary>
        /// <param name="keys">What identifies each text.</param>
        /// <param name="read">Reads one text.</param>
        /// <returns>The digest of each text, by its key.</returns>
        private static Dictionary<string, string> Compute(string[] keys, Func<string, string> read)
        {
            // Each text has its own slot, and the first failure in the order of the keys is the one thrown,
            // so neither the digests nor the message depends on timing.
            var digests = new string[keys.Length];
            var failed = new ExceptionDispatchInfo?[keys.Length];

            Parallel.For(0, keys.Length, new ParallelOptions { MaxDegreeOfParallelism = Readers }, at =>
            {
                try
                {
                    digests[at] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(read(keys[at]))));
                }
                catch (Exception exception)
                {
                    failed[at] = ExceptionDispatchInfo.Capture(exception);
                }
            });

            Array.Find(failed, failure => failure is not null)?.Throw();

            return keys.Zip(digests).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        }

        /// <summary>The digests of one index, computed by the first caller while the others wait.</summary>
        private sealed class Slot
        {
            /// <summary>Gets the lock the digests are computed under.</summary>
            public Lock Gate { get; } = new();

            /// <summary>Gets or sets the digests, or <c>null</c> until they are computed.</summary>
            public IReadOnlyDictionary<string, string>? Digests { get; set; }
        }
    }
}
