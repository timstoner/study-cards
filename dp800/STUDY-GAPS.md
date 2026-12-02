# DP-800 study gaps

This review uses the [Microsoft DP-800 study guide](https://learn.microsoft.com/en-us/credentials/certifications/resources/study-guides/dp-800) and its March 12, 2026 skills outline. A gap means the cards do not test a skill directly or do not cover the steps needed to use it. A folder name or a passing mention does not count as coverage.

## Study these first

The AI capabilities domain accounts for 25–30% of the exam. All 72 notes in that domain sit in the models and embeddings deck. The intelligent search and retrieval-augmented generation folders contain no CSV files. Other decks introduce both topics but do not cover how to implement them.

| Exam objective | What the cards cover | What to study next |
| --- | --- | --- |
| Design and implement intelligent search | The embeddings cards introduce vectors and hybrid search. | Choose between keyword, vector, and hybrid search. Build a full-text index and rank results. Practice `VECTOR_NORMALIZE`, `VECTORPROPERTY`, `VECTOR_DISTANCE`, and `VECTOR_SEARCH`. Compare exact and approximate nearest-neighbor search, index types, and distance metrics. Combine keyword and vector rankings with reciprocal rank fusion. Compare result quality and response time. Use [Design and implement intelligent search with SQL](https://learn.microsoft.com/en-us/training/modules/design-implement-intelligent-search-with-sql/). |
| Design and implement retrieval-augmented generation (RAG) | One card defines RAG. Other decks cover `FOR JSON PATH` and the mechanics of direct REST calls. | Choose a RAG use case. Retrieve relevant rows, shape them as JSON, and build a prompt with the retrieved context. Send the prompt through `sys.sp_invoke_external_rest_endpoint`. Distinguish the procedure's HTTP metadata from the model's answer when parsing the response. Use [Design and implement RAG with SQL](https://learn.microsoft.com/en-us/training/modules/design-implement-rag-with-sql/). |

## Fill gaps in existing decks

| Exam objective | Gap and suggested practice |
| --- | --- |
| AI-assisted SQL development | The cards cover SQL MCP configuration and published Fabric data agents. Practice creating `.github/copilot-instructions.md` and path-specific instructions. Study model and tool configuration in Fabric chat separately from GitHub Copilot. Practice an MCP connection to a Fabric lakehouse and distinguish it from the data agent workflow. See [GitHub repository instructions](https://docs.github.com/en/copilot/how-tos/copilot-on-github/customize-copilot/add-custom-instructions/add-repository-instructions) and the official study guide. |
| Models and embeddings | The cards cover fixed-size chunks and overlap. Add practice that orders chunks by `chunk_order` and links each chunk to its source row. Practice rebuilding stored embeddings after a model change so that queries and stored vectors use the same model. See [`AI_GENERATE_CHUNKS`](https://learn.microsoft.com/en-us/sql/t-sql/functions/ai-generate-chunks-transact-sql?view=sql-server-ver17) and [Vector search query patterns](https://learn.microsoft.com/en-us/training/modules/design-implement-intelligent-search-with-sql/05-implement-vector-search-query-patterns). |
| Change-driven workflows | The cards distinguish several change detection methods. Add a Change Tracking exercise that persists the last synchronization version, keeps delete events, and rebuilds when that version expires. See [Work with Change Tracking](https://learn.microsoft.com/en-us/sql/relational-databases/track-changes/work-with-change-tracking-sql-server?view=sql-server-ver17). |
| Passwordless database access | The cards focus on managed identity. Practice choosing interactive Microsoft Entra sign-in for a developer and noninteractive credentials for an application. Distinguish obtaining a token from granting database access. See [Microsoft Entra authentication with SqlClient](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/azure-active-directory-authentication?view=sql-server-ver17). |
| SQL project changes and deployment | The cards cover build, publish, and approval as separate topics. Practice changing a SQL project, building it, reviewing the deployment script, and publishing to a test database. The exam guide also lists authentication tables under pipeline controls. The cards do not address that item directly. Keep it separate from the covered topics of deployment approvals and GitHub identities. See [Get started with SQL Database Projects](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/get-started?view=sql-server-ver17). |

After you study these topics, complete the exercises in the search and RAG modules. Use the practice assessment linked from the official study guide to find gaps that flashcards alone do not reveal.

If you already imported these decks, preview the next import in Anki. For notes without a GUID, [Anki uses the first field for matching](https://docs.ankiweb.net/importing/text-files.html#duplicates-and-updating). A revised question or cloze prompt can appear as a new note rather than an update.
