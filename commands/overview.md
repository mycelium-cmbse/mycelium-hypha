---
description: "Overview of Hypha: its SysML v2 / KerML skills, how to use them, and example prompts"
disable-model-invocation: true
---

Show the user the following overview of the Hypha plugin, verbatim.

# Hypha: SysML v2 / KerML assistant

Hypha grounds answers about the OMG **SysML v2 / KerML** metamodel, specification, and textual
notation in a built-in knowledge base. Just ask in natural language; the right skill is
selected automatically. Five capabilities:

- **Metamodel lookup**: how a metaclass is defined: features, supertypes, subtypes, redefinitions,
  multiplicities, constraints (and enumerations / primitive types).
  - *"What features does `PartUsage` own and inherit?"*
  - *"How does `ConnectionUsage` relate to `ConnectionDefinition`?"*
  - *"Which metaclasses specialize `Feature`?"*
- **Spec citation**: the exact normative wording, with a clause reference. (Needs the OMG spec PDFs
  fetched locally; see below.)
  - *"What does the SysML v2 spec say about conformance?"*
  - *"Quote the normative rule for redefinition."*
- **API lookup**: the Systems Modeling API & Services: PIM types and service operations, the
  REST/HTTP (OpenAPI) schemas and endpoints, and how the two line up. Versioned apart from the
  language releases: ask to install an API version, or `hypha api fetch` and `hypha api generate`
  from the command line.
  - *"Is `CommitReference.deleted` optional in the PIM, and is it in the response model?"*
  - *"Which endpoint does `ProjectService.createProject` map to?"*
- **Validation**: check SysML v2 / KerML textual notation against the grammar and metamodel, and
  explain any issues with fixes.
  - *"Is this valid SysML v2? `part def Vehicle { attribute mass : Real[2..1]; }`"*
- **Release comparison**: what changed between two installed releases, or two versions of the Systems
  Modeling API: metamodel, grammar, keywords, model library, examples and specification clauses.
  - *"What changed between 2026-04 and 2026-07, and does it affect my model?"*

## Spec citation needs the OMG PDFs

The specification text is **not shipped** (the OMG license forbids redistributing it), but nothing
needs downloading or running by hand any more: installing a release (`hypha_install_release`, or ask
to install one) downloads the PDFs by default and extracts the clause text from them automatically. It fetches and caches [`uv`](https://docs.astral.sh/uv/), which
resolves or fetches a matching Python itself and runs `tools/spec-extract` through it, so no
pre-installed Python or maintainer source checkout is needed. The source documents:

- https://github.com/Systems-Modeling/SysML-v2-Release/blob/master/doc/1-Kernel_Modeling_Language.pdf
- https://github.com/Systems-Modeling/SysML-v2-Release/blob/master/doc/2a-OMG_Systems_Modeling_Language.pdf
- https://github.com/Systems-Modeling/SysML-v2-Release/blob/master/doc/3-Systems_Modeling_API_and_Services.pdf

Metamodel lookup and validation work without them.
