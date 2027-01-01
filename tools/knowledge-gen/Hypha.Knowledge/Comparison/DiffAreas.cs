// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    /// <summary>The names of the areas a diff compares. The area of a subject is unique within it.</summary>
    public static class DiffAreas
    {
        /// <summary>The metaclasses, enumerations and primitive types.</summary>
        public const string Metamodel = "metamodel";

        /// <summary>Where elements are treated: clauses, productions and examples; for the API, clauses, schemas and endpoints.</summary>
        public const string CrossReferences = "cross-references";

        /// <summary>The productions of the KerML, SysML and graphical grammars.</summary>
        public const string Grammar = "grammar";

        /// <summary>The keywords and operators of the textual grammars.</summary>
        public const string Keywords = "keywords";

        /// <summary>The standard model library.</summary>
        public const string Library = "library";

        /// <summary>The example models a release ships.</summary>
        public const string Examples = "examples";

        /// <summary>The specification text, by clause.</summary>
        public const string Specification = "specification";

        /// <summary>The platform-independent model of the Systems Modeling API.</summary>
        public const string Pim = "pim";

        /// <summary>The endpoints and schemas of the Systems Modeling API.</summary>
        public const string OpenApi = "openapi";
    }
}
