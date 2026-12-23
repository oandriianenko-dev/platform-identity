# CLAUDE.md

@README.md

## Context for AI agents

- This repo (`platform-identity`) is one part of the Quorum ecosystem described in the README above. Sibling repos are expected to be checked out next to this one.
- **The design lives in `docs/`:** [architecture.md](docs/architecture.md) for decisions that apply to the whole repo, and [features/](docs/features/) for one spec per feature. When `docs/` and the README disagree, `docs/` wins.
- **The detailed design is being written by the developer**, both for this service and for how services communicate. Until it's in `docs/`, don't invent APIs, data models, event shapes or caching schemes. Ask instead.
- An AI-generated draft design exists locally in `../_reference-design/`. It's there **for comparison only** and isn't a decision. Don't follow it unless the developer asks.
- This is a learning project. Prefer explaining, hinting and reviewing over writing large pieces of code unasked.
- Event and data-format changes land in `quorum-contracts` first.
- If code and docs disagree, point it out instead of silently following either one.
