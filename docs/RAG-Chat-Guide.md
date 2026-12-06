# RAG Chat — External Integration Guide - SILO

This document is for **external clients** integrating with SiloAI's Retrieval-Augmented
Generation (RAG) chat feature (text questions, **optionally with file attachments**) and its companion AI endpoints (image OCR, image analysis and image generation).
It explains how the features work end-to-end and describes every public HTTP endpoint,
including the input payloads and the responses each one returns.

---

## 1. What is RAG Chat?

RAG (Retrieval-Augmented Generation) lets the AI assistant answer questions using your own
uploaded knowledge documents instead of (or in addition to) its general knowledge. The
answer is generated only from the most relevant pieces ("chunks") of text retrieved from the
documents you uploaded, plus any active instructions configured for that document type.

The feature is made of two cooperating pipelines:

1. **Indexing pipeline** — turns an uploaded document into searchable vector data.
2. **Chat pipeline** — turns a user question into a grounded, cited answer.

---

## 2. Indexing pipeline (how documents become searchable)

1. **Upload** — the client sends a file (`.txt` or `.md` by default, configurable) to
   `POST /api/rag/documents`.
2. **Storage** — the API computes a SHA-256 hash of the file and stores document metadata
   (`RagDocument` record) with `ProcessingStatus = Pending`.
3. **Text extraction** — the raw bytes are converted to plain text (extractor is chosen by
   content type/extension, e.g. Markdown or plain text extractor).
4. **Chunking** — the extracted text is split into overlapping chunks sized in tokens
   (default target ≈ 800 tokens per chunk, ≈ 100 tokens overlap between adjacent chunks),
   splitting on paragraph/sentence boundaries so meaning isn't cut mid-sentence.
5. **Embedding** — each chunk's text is sent to the embedding model (OpenAI
   `text-embedding-3-small` by default) to produce a numeric vector.
6. **Persistence** — chunks and their vectors are stored (`RagDocumentChunk` rows, vector
   stored in a SQL Server `VECTOR` column) and the document's `ProcessingStatus` is updated to
   `Completed` (or `Failed`, with the error message recorded, if any step throws).

Re-uploading new content for an existing document is done via the **rebuild** endpoint, which
deletes the old chunks/embeddings first and re-runs the same pipeline.

---

## 3. Chat pipeline (how a question becomes an answer)

1. **Start or resume a conversation.** A client either starts a new conversation
   (`POST /api/rag/chat/new-session`) or reuses a previously returned `conversationId` on
   subsequent calls to `send`.
2. **Retrieve relevant chunks.** For every message sent, the server:
   - Generates an embedding for the user's question.
   - Runs a cosine-similarity vector search (`VECTOR_DISTANCE`) against the stored chunks,
     optionally filtered by `docType` and/or `key`, returning the top `K` most similar chunks
     (`topK`, default 5, clamped between 1 and 20).
3. **Load active instructions.** Any active `RagInstruction` records matching the requested
   `docType` are appended to the system prompt, letting you customize behavior per document
   type without code changes.
4. **Augment the prompt.** The retrieved chunks (with file name, chunk index and similarity
   score) and the user's question are merged into a single augmented message using a template.
   - When `isMainChat` is `true`, source markers/file names are omitted from the message sent
     to the model and no citations are returned — useful for a "general assistant" experience
     that quietly uses the knowledge base without exposing document references.
   - When `isMainChat` is `false` (default), each retrieved chunk is labeled (e.g. `[1]`,
     `[2]`, …) and the model is instructed to cite sources.
5. **Call the AI model.** The augmented message is sent to the configured RAG chat model
   (`OpenAI:RagModel`) through the conversation session (previous turns are restored from the
   stored session state so the model retains context across calls).
6. **Persist conversation state.** The updated session state is saved to the database, keyed
   by conversation id and an owner key derived from the caller's identity (customer id, user
   id, or username claim from the JWT/API key), so only the owning caller can continue that
   conversation.
7. **Return the answer.** The response text, conversation id, citations (empty when
   `isMainChat` is `true`), and token usage are returned to the client.

**Optional file attachments.** A message can carry up to 5 files (images, PDFs and plain-text
files) when it is sent to `POST /api/rag/chat/send-with-files` (section 5.1). Only the message
text is required; the files are optional. The retrieval, instructions and answer steps above work
exactly the same way, and the model additionally reads the attached files **for that one turn**:

- Text files (`.txt`, `.md`, `.csv`, `.json`, ...) are decoded and added to the message.
- Images and PDFs are passed to the model as image/file inputs. This needs a chat model that
  supports image input / file input (set on the AI Models page); otherwise the call fails with `400`.
- Attachments are **not stored**. The saved conversation keeps your message text plus the names of the
  files (`[Attached files: a.pdf, b.png]`), so later turns know files were sent but cannot re-read
  them. Attach the file again if a later question needs its content.
- Retrieval searches the knowledge base with the question text only; the attached files are
  context for the answer, not search input.

If a client passes a `conversationId` that doesn't exist or doesn't belong to the caller, the
API returns `404 Not Found`.

---

## 4. Authentication

All endpoints below require one of:

- **JWT authentication** — standard HTTP `Authorization` header using the JWT scheme
  (scheme name followed by the access token).
- **API key** — `X-Api-Key: <key>` header. The key is hashed (SHA-256) and validated against
  active, non-expired keys; if the key is linked to a customer, the call is scoped to that
  customer and **billed to that customer's credit**.

Which scheme each endpoint accepts:

| Endpoint group                                   | JWT | API key |
|--------------------------------------------------|:---:|:-------:|
| RAG chat (`/api/rag/chat/*`)                     | yes | yes     |
| Image generation (`/api/image-generation`)       | yes | yes     |
| Image analysis (`/api/image-analysis`)           | yes | yes     |
| Speech-to-text / text-to-speech (`/api/speech/*`)| yes | no      |
| Image OCR (`/api/image/ocr`)                     | no  | yes     |

### Document types (`docType`)

Wherever an endpoint takes `docType`: in **JSON bodies send the number** (e.g. `"docType": 5`); in **`multipart/form-data` fields** either the name (`ImageGeneration`) or the number works. Responses return the number.

| Name              | Number | Used for                                                               |
|-------------------|:------:|------------------------------------------------------------------------|
| `GeneralChat`     | 0      | General RAG chat.                                                      |
| `Report`          | 1      | Report generation.                                                     |
| `ImageOCR`        | 2      | Image text extraction (`/api/image/ocr`).                              |
| `PageAgent`       | 3      | Page-oriented agent.                                                   |
| `Support`         | 4      | Support chat.                                                          |
| `ImageGeneration` | 5      | Image generation (`/api/image-generation`) — instructions only, no RAG.|
| `ImageAnalysis`   | 6      | Image analysis (`/api/image-analysis`) — instructions only, no RAG.    |

### Request price (`price`)

Every request that uses an AI model is billed to the calling customer, and **its response announces the
price of that request in both Toman and US dollars**, in a `price` object:

```json
"price": { "toman": 1250.5, "usd": 0.012505, "exchangeRate": 100000 }
```

| Field          | Type    | Description                                                                                                  |
|----------------|---------|----------------------------------------------------------------------------------------------------------------|
| `toman`        | decimal | The amount debited from the customer's credit for this request, in Toman (rounded to 2 decimals like the ledger). |
| `usd`          | decimal | The same amount in US dollars: `toman ÷ exchangeRate` (6 decimals, so very small requests don't show as 0).      |
| `exchangeRate` | decimal | The global exchange rate (Toman per 1 USD) used for this request.                                             |

- The price is what was **actually charged**: the model cost computed from the real token / image / audio /
  character usage, × the global exchange rate, × the customer's multiplier (ضریب).
- `price` is `null` (or absent) when nothing was billed: calls made with an admin JWT that has no customer are never metered.
- A request that makes no model call is free: `new-session` returns a `price` of `0` for a customer.
- Re-sending a request with the same `requestId` (idempotent retry) is charged only once.
- Endpoints that return a **binary body** (voice chat, speech synthesis) carry the price in response headers instead: `X-Price-Toman`, `X-Price-Usd`, `X-Exchange-Rate`.
- Not billed, so no price: the document endpoints (`/api/rag/documents*`) and the instruction endpoints (`/api/rag/instructions*`).

| Endpoint                                  | Where the price is                                  |
|-------------------------------------------|-----------------------------------------------------|
| `POST /api/rag/chat/new-session`          | `price` (always 0 for a customer)                   |
| `POST /api/rag/chat/send`                 | `price`                                             |
| `POST /api/rag/chat/send-with-files`      | `price`                                             |
| `POST /api/rag/chat/voice`                | headers — speech-to-text + chat + text-to-speech added together |
| `POST /api/image-generation`              | `price`                                             |
| `POST /api/image/ocr`                     | `price`                                             |
| `POST /api/image-analysis`                | `price`                                             |
| `POST /api/speech/transcribe`             | `price` (admin panel: null)                         |
| `POST /api/speech/synthesize`             | headers (admin panel: absent)                       |

### Common error responses

| Status | Meaning                                                                                   |
|-------:|-------------------------------------------------------------------------------------------|
| 400    | Invalid input (the body is `{ "message": "..." }` on the image endpoints and on `send-with-files`). |
| 401    | Missing/invalid credentials.                                                              |
| 402    | The customer's credit is exhausted (`{ "message": "..." }`).                              |
| 422    | Server-side configuration or model problem (image generation), message explains why.      |

---

## 5. Endpoints

### 5.1 RAG Chat

Base route: `api/rag/chat`

#### `POST /api/rag/chat/new-session`

Starts a brand-new RAG conversation without sending a message yet.

**Input** (`RagChatNewSessionCommand`, JSON body — send `{}` for the defaults):

| Field     | Type | Required | Default       | Description                                                                                  |
|-----------|------|----------|---------------|------------------------------------------------------------------------------------------------|
| `docType` | enum | no       | `GeneralChat` | Document type whose active instructions apply to this conversation.                          |
| `useRag`  | bool | no       | `true`        | `false` = chat on the `docType`'s instructions only (no retrieval). Fixed for the conversation. |

**Output** (`RagChatResponse`):

| Field            | Type              | Description                                  |
|------------------|-------------------|-----------------------------------------------|
| `responseText`   | string            | Empty for a new session.                      |
| `conversationId` | guid              | Id to reuse on subsequent `send` calls.       |
| `citations`      | array             | Empty for a new session.                      |
| `tokenUsage`     | object \| null    | Not populated for a new session.              |
| `price`          | object \| null    | `0` Toman / `0` USD for a customer (no model call is made); `null` for admin calls. See *Request price*. |

#### `POST /api/rag/chat/send`

Sends a user message, retrieves relevant knowledge, and returns the AI's grounded answer.

**Input** (`RagChatRequest`, JSON body):

| Field            | Type      | Required | Default          | Description                                                                 |
|------------------|-----------|----------|------------------|-------------------------------------------------------------------------------|
| `conversationId` | guid?     | no       | `null`           | Existing conversation to continue. Omit to start a new one implicitly.       |
| `message`        | string    | **yes**  | —                | The user's question.                                                          |
| `topK`           | int       | no       | `5`              | Number of chunks to retrieve (clamped 1–20).                                  |
| `isMainChat`     | bool      | no       | `false`          | `true` hides citations/source markers for a general-assistant style answer.  |
| `docType`        | enum      | no       | `GeneralChat`    | One of `GeneralChat`, `Report`, `ImageOCR`, `PageAgent`, `Support` (see *Document types*; the image types have their own endpoints). Filters retrieval and active instructions. |
| `key`            | string?   | no       | `null`           | Optional additional partition/tenant key to filter which documents are searched. |
| `useRag`         | bool      | no       | `true`           | `false` = instructions-only chat: no retrieval, no citations, no search tool. Only read when this call **creates** the conversation; an existing conversation keeps the mode it started with. |

**Output** (`RagChatResponse`):

| Field            | Type                     | Description                                                                 |
|------------------|--------------------------|-------------------------------------------------------------------------------|
| `responseText`   | string                   | The AI-generated answer.                                                      |
| `conversationId` | guid                     | Conversation id (new or continued) — store it to continue the chat.          |
| `citations`      | array of citation object | Sources used (empty when `isMainChat` is `true`). See below.                  |
| `tokenUsage`     | object \| null           | Token accounting for the model call. See below.                              |
| `price`          | object \| null           | What this request cost, in Toman and USD (`toman`, `usd`, `exchangeRate`). See *Request price*. |

Citation object (`RagChatCitationDto`):

| Field         | Type   | Description                                   |
|---------------|--------|-------------------------------------------------|
| `chunkId`     | guid   | Id of the retrieved chunk.                      |
| `documentId`  | guid   | Id of the source document.                      |
| `fileName`    | string | Original uploaded file name.                    |
| `category`    | string?| Document category, if set.                      |
| `chunkIndex`  | int    | Position of the chunk within the document.      |
| `similarity`  | double | Cosine similarity score (`1 - distance`), higher is more relevant. |
| `snippet`     | string | Truncated excerpt of the chunk content (max 280 chars). |

Token usage object (`ChatTokenUsageDto`):

| Field                    | Type | Description                          |
|--------------------------|------|----------------------------------------|
| `inputTokenCount`        | long | Tokens consumed by the prompt.        |
| `outputTokenCount`       | long | Tokens consumed by the completion.    |
| `cachedInputTokenCount`  | long | Tokens served from prompt cache.      |
| `totalTokenCount`        | long | Sum of input and output tokens.       |

**Error responses:**

- `400 Bad Request` — `message` is missing/blank.
- `404 Not Found` — `conversationId` does not exist or does not belong to the caller.

> This JSON endpoint is text-only. Any `attachments` field in the JSON body is ignored; to send
> files use `send-with-files` below.

#### `POST /api/rag/chat/send-with-files`

Same as `send`, but the message can carry **optional file attachments**. The user's text is the only
required field. Use this endpoint whenever you want to attach files; for text-only chat the plain
`send` endpoint keeps working unchanged.

**Input** (`multipart/form-data`, max request size 26 MB):

| Field            | Type    | Required | Default       | Description                                                                 |
|------------------|---------|----------|---------------|-------------------------------------------------------------------------------|
| `message`        | string  | **yes**  | —             | The user's question / request.                                                |
| `files`          | file[]  | no       | none          | Attachments. Repeat the `files` field once per file (rules below).            |
| `conversationId` | guid?   | no       | `null`        | Existing conversation to continue.                                            |
| `topK`           | int     | no       | `5`           | Same as `send`.                                                               |
| `isMainChat`     | bool    | no       | `false`       | Same as `send`.                                                               |
| `docType`        | enum    | no       | `GeneralChat` | Same as `send` (name or number in multipart fields).                          |
| `key`            | string? | no       | `null`        | Same as `send`.                                                               |
| `useRag`         | bool    | no       | `true`        | Same as `send` (only read when the call creates the conversation).            |

**Attachment rules** (enforced by the server; the Chat page reads the same limits):

| Rule                     | Value                                                                                 |
|--------------------------|---------------------------------------------------------------------------------------|
| Files per message        | at most **5**                                                                         |
| Size of one file         | at most **10 MB** (and not empty)                                                     |
| Combined size            | at most **25 MB**                                                                     |
| Images                   | `.png`, `.jpg`, `.jpeg`, `.webp` — the real format is detected from the bytes         |
| PDF                      | `.pdf` — must really be a PDF                                                         |
| Text                     | `.txt`, `.md`, `.csv`, `.json`, `.xml`, `.yaml`, `.yml`, `.log` — must be valid UTF-8 text; a file longer than 100,000 characters is cut and the model is told |
| Anything else            | rejected (`.docx`, `.xlsx`, `.zip`, `.exe`, ...)                                      |

A file whose content does not match its extension (for example a text file renamed to `.png`) is rejected.

**How the model receives them:** text files are added to your message; images and PDFs are passed as
image/file inputs and need a chat model that supports them. When the chat model cannot read images
(or PDFs), the request fails with `400` and a message naming the model. Text files work with every model.

**Output:** the same `RagChatResponse` as `send`, including `price`. The call is priced from the
provider's real token usage (files and images included) and debited from the customer's credit.

**Error responses:**

- `400 Bad Request` — `message` missing/blank; more than 5 files; a file is empty, too large, of an unsupported type, or its content does not match its type; the combined size is over the limit; or the chat model cannot read the attached image/PDF. Body: `{ "message": "..." }`.
- `402 Payment Required` — insufficient credit.
- `404 Not Found` — `conversationId` does not exist.

**Example (curl):**

```bash
curl -X POST https://<host>/api/rag/chat/send-with-files \
  -H "X-Api-Key: <key>" \
  -F "message=Summarize the attached report and compare it with our policy" \
  -F "files=@report.pdf" \
  -F "files=@figures.png" \
  -F "files=@notes.md"
```

#### `POST /api/rag/chat/voice`

Voice version of `send`: the user speaks, the server answers with both text and speech.

**How it works:** the uploaded audio is transcribed (speech-to-text), the transcript is
processed by the same chat pipeline as `send` (retrieval, instructions, session state,
pricing), and the answer text is converted to speech (text-to-speech).

**Input** (`multipart/form-data`, max request size 25 MB):

| Field            | Type      | Required | Default       | Description                                                              |
|------------------|-----------|----------|---------------|----------------------------------------------------------------------------|
| `audio`          | file      | **yes**  | —             | Recorded user speech (e.g. `webm`, `mp3`, `wav`, `m4a`).                   |
| `conversationId` | guid?     | no       | `null`        | Existing conversation to continue.                                         |
| `docType`        | enum      | no       | `GeneralChat` | Same as `send`.                                                            |
| `key`            | string?   | no       | `null`        | Same as `send`.                                                            |
| `isMainChat`     | bool      | no       | `false`       | Same as `send`.                                                            |
| `useRag`         | bool      | no       | `true`        | Same as `send` (instructions-only voice chat when `false`).                |
| `language`       | string?   | no       | `null`        | Optional language hint for transcription (e.g. `fa`, `en`).                |
| `voice`          | string?   | no       | model default | A voice offered by the text-to-speech model (see AI Models page); unknown voice → `400`. |
| `sttModelId` / `ttsModelId` | guid? | no | assigned | **Admin (no customer) only**; customers sending these get `403`. Must be active models of kind STT / TTS. |

**Output:** the spoken answer as a binary audio file (`Content-Type: audio/mpeg`).
The text data is returned in response headers:

| Header              | Description                                                                   |
|---------------------|---------------------------------------------------------------------------------|
| `X-Transcript`      | Text recognized from the user's audio (URL-encoded).                            |
| `X-Response-Text`   | The AI-generated answer as text (URL-encoded).                                  |
| `X-Conversation-Id` | Conversation id — store it to continue the chat.                                |
| `X-Price-Toman`     | Price of the whole voice request in Toman (speech-to-text + chat + text-to-speech). Absent when not billed. |
| `X-Price-Usd`       | The same price in US dollars.                                                   |
| `X-Exchange-Rate`   | Global exchange rate used (Toman per USD).                                      |

Header values containing text are encoded with `encodeURIComponent` semantics; decode them
with `decodeURIComponent` (or equivalent). Very long answers may exceed server/proxy header
size limits.
**Error responses:**

- `400 Bad Request` — `audio` is missing/empty, or no speech could be recognized.
- `402 Payment Required` — insufficient credit.

**Client tip (browser):** record with `MediaRecorder`, upload as `audio`, then play the
response using `new Audio(URL.createObjectURL(await response.blob()))` and read the text
from `response.headers`.

---

### 5.2 RAG Documents

Base route: `api/rag/documents` (JWT only).

#### `GET /api/rag/documents`

Lists all uploaded documents.

**Input:** none.

**Output:** array of `RagDocumentDto`:

| Field               | Type      | Description                                             |
|---------------------|-----------|-----------------------------------------------------------|
| `id`                | guid      | Document id.                                              |
| `fileName`          | string    | Internal stored file name (randomized).                   |
| `originalFileName`  | string    | Name as uploaded by the client.                            |
| `customerId`        | int?      | Owning customer; `null` = legacy shared document.          |
| `customerName`      | string?   | Name of the owning customer (list/get endpoints).           |
| `contentType`       | string    | MIME type.                                                 |
| `docType`           | enum      | Document type (see *Document types*, numbers 0–6 except `ImageGeneration` and `ImageAnalysis`, which have no documents). |
| `key`               | string?   | Optional partition/tenant key.                              |
| `category`          | string?   | Optional free-text category.                                |
| `tags`              | string?   | Optional free-text tags.                                    |
| `fileHash`          | string    | SHA-256 hash of the file content.                           |
| `fileSize`          | long      | File size in bytes.                                         |
| `processingStatus`  | string    | `Pending` / `Processing` / `Completed` / `Failed`.          |
| `processingError`   | string?   | Error message if processing failed.                         |
| `chunkCount`        | int       | Number of chunks generated.                                 |
| `createDateTime`    | datetime  | Upload time (UTC).                                          |
| `creatorUserId`     | string?   | Uploader's identity.                                         |
| `lastUpdateDateTime`| datetime? | Last processing/update time (UTC).                          |

#### `GET /api/rag/documents/{id}`

Gets full details for one document, including its chunks.

**Input:** `id` (guid, route parameter).

**Output:** `RagDocumentDetailsDto` — all fields of `RagDocumentDto` above, plus:

| Field    | Type                        | Description                    |
|----------|-----------------------------|----------------------------------|
| `chunks` | array of `RagDocumentChunkDto` | The document's indexed chunks. |

Returns `404 Not Found` if the document doesn't exist.

#### `POST /api/rag/documents`

Uploads and indexes a new document (`multipart/form-data`).

**Input (form fields):**

| Field      | Type    | Required | Description                                                     |
|------------|---------|----------|-------------------------------------------------------------------|
| `file`     | file    | **yes**  | The document to upload. Must not exceed the configured max size (default 25 MB) and must use a supported extension (default `.txt`, `.md`). |
| `docType`  | enum?   | no       | Document type (see *Document types*). Defaults to `GeneralChat`. |
| `key`      | string? | no       | Optional partition/tenant key used to scope retrieval later.      |
| `category` | string? | no       | Optional free-text category.                                       |
| `tags`     | string? | no       | Optional free-text tags.                                            |

**Output:** `RagUploadResponseDto`:

| Field              | Type    | Description                                    |
|--------------------|---------|--------------------------------------------------|
| `documentId`       | guid    | Id of the newly created document.                |
| `chunkCount`        | int     | Number of chunks generated during indexing.      |
| `processingStatus` | string  | Final status after indexing (`Completed`/`Failed`). |
| `processingError`  | string? | Error message if indexing failed.                |

**Error responses:** `400 Bad Request` if the file is missing/empty, exceeds the max size, or has an unsupported extension.

#### `PUT /api/rag/documents/{id}`

Edits a document's descriptive data and, for an admin, moves it to another customer. **Body (JSON):**
`customerId` (int, optional: omit to keep the owner), `docType` (optional: omit to keep it), `key`,
`category`, `tags`. **Output:** the updated `RagDocumentDto`. The file's content is not changed here (use
`rebuild`). Moving a document sets its new owner on the document **and on all of its chunks** in one
transaction and drops its related account (an account belongs to one customer), so it becomes the new
customer's shared document. `400` when a text exceeds its limit (key 200, category 150, tags 1000), the
customer does not exist, or a non-admin asks to change the customer; `404` when the document does not
exist or is not reachable by the caller.

#### `DELETE /api/rag/documents/{id}`

Deletes a document and its chunks.

**Input:** `id` (guid, route parameter).

**Output:** `204 No Content` on success, `404 Not Found` if the document doesn't exist.

#### `POST /api/rag/documents/{id}/rebuild`

Replaces a document's content and re-runs indexing (deletes existing chunks first).

**Input:** `id` (guid, route parameter) + `multipart/form-data` with a required `file` field.

**Output:** `RagUploadResponseDto` (same shape as upload).

**Error responses:** `400 Bad Request` if the file is missing/empty or exceeds the max size; `404 Not Found` if the document doesn't exist.

#### `POST /api/rag/documents/search`

Runs a raw similarity search without invoking the chat model — useful for previewing what the
chat pipeline would retrieve.

**Input** (`RagSearchRequest`, JSON body):

| Field     | Type    | Required | Default | Description                                   |
|-----------|---------|----------|---------|--------------------------------------------------|
| `query`   | string  | **yes**  | —       | Text to search for.                              |
| `topK`    | int     | no       | `10`    | Number of results to return.                     |
| `docType` | enum?   | no       | `null`  | Optional filter by document type.                |
| `key`     | string? | no       | `null`  | Optional filter by partition/tenant key.         |

**Output:** array of `RagSearchHitDto`:

| Field        | Type   | Description                                     |
|--------------|--------|----------------------------------------------------|
| `chunkId`    | guid   | Id of the matched chunk.                          |
| `documentId` | guid   | Id of the source document.                        |
| `fileName`   | string | Original uploaded file name.                       |
| `category`   | string?| Document category, if set.                          |
| `chunkIndex` | int    | Position of the chunk within the document.          |
| `content`    | string | Full chunk text.                                    |
| `distance`   | double | Cosine distance (lower = more similar).             |
| `similarity` | double | `1 - distance` (higher = more similar).             |

**Error responses:** `400 Bad Request` if `query` is missing/blank.

---

### 5.3 RAG Instructions

Base route: `api/rag/instructions` (JWT admin, or `X-Api-Key` for a customer's own instructions). Instructions are extra system-prompt text
applied per document type (e.g. tone, formatting, or domain rules) and are automatically
merged into the RAG chat system prompt for matching `docType` when `isActive` is `true`.

#### `GET /api/rag/instructions`

Lists all instructions.

**Output:** array of `RagInstructionDto` (see fields below).

#### `GET /api/rag/instructions/{id}`

Gets one instruction by id. Returns `404 Not Found` (body `{ "message": ... }`) if it does not exist, or, for a customer key, belongs to another customer. An admin can open any instruction whichever customer is picked.

`RagInstructionDto` fields:

| Field               | Type      | Description                                    |
|---------------------|-----------|---------------------------------------------------|
| `id`                | guid      | Instruction id.                                    |
| `customerId`        | int?      | Owning customer; `null` = legacy shared instruction.|
| `customerName`      | string?   | Name of the owning customer (list/get endpoints).    |
| `docType`           | enum      | Document type this instruction applies to.         |
| `key`               | string?   | Optional partition/tenant key.                      |
| `category`          | string?   | Optional free-text category.                        |
| `tags`              | string?   | Optional free-text tags.                             |
| `content`           | string    | The instruction text merged into the system prompt.|
| `isActive`          | bool      | Whether it's currently applied.                     |
| `createDateTime`    | datetime  | Creation time (UTC).                                |
| `lastUpdateDateTime`| datetime? | Last update time (UTC).                             |

#### `POST /api/rag/instructions`

Creates a new instruction.

**Input** (`CreateRagInstructionCommand`, JSON body):

| Field      | Type    | Required | Description                              |
|------------|---------|----------|---------------------------------------------|
| `docType`  | enum?   | no       | Document type this instruction applies to.  |
| `key`      | string? | no       | Optional partition/tenant key.               |
| `category` | string? | no       | Optional free-text category.                  |
| `tags`     | string? | no       | Optional free-text tags.                        |
| `content`  | string  | **yes**  | The instruction text.                           |

**Output:** the created `RagInstructionDto`.

#### `PUT /api/rag/instructions/{id}`

Updates an existing instruction. **Input:** `id` (route) + same body shape as create, plus
`isActive`. **Output:** the updated `RagInstructionDto`, or `404 Not Found` if it doesn't exist (or is another customer's, for a customer key). `400` when the content is empty, a text exceeds its limit (key 200, category 150, tags 1000) or the instruction would become a second systematic one for its customer and document type. Blank `category`/`tags` are stored as empty. The document type of an instruction cannot be changed. Send `customerId` to move the instruction to another customer (admin only; omit it, or send the current one, to keep the owner). Moving a systematic instruction is refused when the target customer already has a systematic one for that document type.

#### `DELETE /api/rag/instructions/{id}`

Deletes an instruction. **Output:** `204 No Content` on success, `404 Not Found` if missing.

### 5.4 Image generation

Instructions + a text request + optional input images in, a generated image out. There is no
retrieval: the model is driven only by the `ImageGeneration` instructions (managed with the
instructions endpoints, `docType = ImageGeneration`), your `prompt`, and your images.
Usage is priced and billed to the calling customer through the same credit ledger as chat.

#### `POST /api/image-generation`

Auth: JWT **or** `X-Api-Key`. Content type: `multipart/form-data`.

**Input (form fields):**

| Field       | Type          | Required | Description                                                                                                  |
|-------------|---------------|----------|----------------------------------------------------------------------------------------------------------------|
| `prompt`    | string        | **yes**  | What to generate or how to edit the input images.                                                              |
| `images`    | file (repeat) | no       | 0–8 input images; repeat the field once per file. **PNG, JPEG or WebP only**, max 10 MB each. With no images the call is text-to-image; with images it is an edit using them as references. |
| `key`       | string        | no       | Selects the instructions stored under this key. Omit to use instructions with no key.                          |
| `requestId` | guid          | no       | Idempotency token. Re-sending the same `requestId` after a timeout never charges the customer twice.          |

**Output** (`ImageGenerationResponse`, 200):

| Field                | Type           | Description                                                     |
|----------------------|----------------|-----------------------------------------------------------------|
| `images`             | array          | Generated image(s).                                             |
| `images[].dataBase64`| string         | Image bytes, base64-encoded (no `data:` prefix).                |
| `images[].mediaType` | string         | `image/png`, `image/jpeg` or `image/webp`.                      |
| `text`               | string \| null | Accompanying model text, if any.                                |
| `price`              | object \| null | What this request cost in Toman and USD. See *Request price*.   |

**Errors:** `400` (blank `prompt`, more than 8 images, empty/oversized image, or an image that is not
PNG/JPEG/WebP — the format is detected from the file bytes, not the declared content type),
`402` (credit exhausted), `422` (no image model configured for the feature, the assigned model is not
an image-generation model, or the model/gateway rejected the call — `message` has the reason).

**Example (text → image):**

```bash
curl -X POST https://<host>/api/image-generation \
  -H "X-Api-Key: $SILO_API_KEY" \
  -F prompt="A cute baby sea otter" \
  -F requestId="$(uuidgen)" \
| jq -r '.images[0].dataBase64' | base64 -d > otter.png
```

**Example (edit with reference images):**

```bash
curl -X POST https://<host>/api/image-generation \
  -H "X-Api-Key: $SILO_API_KEY" \
  -F prompt="Generate a photorealistic gift basket containing all the items in the reference pictures." \
  -F key="gift-baskets" \
  -F images=@body-lotion.png \
  -F images=@bath-bomb.png \
  -F images=@soap.png \
| jq -r '.images[0].dataBase64' | base64 -d > basket.png
```

### 5.5 Image OCR

Extracts text from an image using the `ImageOCR` instructions. Auth: **`X-Api-Key` only**.

#### `POST /api/image/ocr`

Content type: `multipart/form-data`.

| Field       | Type   | Required | Description                                                         |
|-------------|--------|----------|-----------------------------------------------------------------------|
| `imageData` | file   | **yes**  | The image to read.                                                    |
| `mediaType` | string | **yes**  | The image's media type, e.g. `image/png`.                             |
| `docType`   | enum   | **yes**  | Normally `ImageOCR` — selects which instructions apply.               |
| `key`       | string | **yes**  | Instruction key to use (send an empty value if none).                 |

**Output** (200): `{ "extractedText": "...", "price": { "toman": ..., "usd": ..., "exchangeRate": ... } }` (see *Request price*). **Errors:** `400` (no image), `402` (credit exhausted).

```bash
curl -X POST https://<host>/api/image/ocr \
  -H "X-Api-Key: $SILO_API_KEY" \
  -F imageData=@receipt.png -F mediaType=image/png -F docType=ImageOCR -F key=""
```

### 5.6 Image analysis

Instructions + an optional text request + one or more images in, a **text analysis** out (not
limited to extracting text like OCR). There is no retrieval: the model is driven only by the
`ImageAnalysis` instructions (managed with the instructions endpoints, `docType = ImageAnalysis`,
selected with `key`), your optional `prompt`, and your images. It is billed to the calling
customer on the real token usage, through the same credit ledger as chat.

#### `POST /api/image-analysis`

Auth: JWT **or** `X-Api-Key`. Content type: `multipart/form-data`.

**Input (form fields):**

| Field       | Type          | Required | Description                                                                                                  |
|-------------|---------------|----------|----------------------------------------------------------------------------------------------------------------|
| `images`    | file (repeat) | **yes**  | 1–8 images; repeat the field once per file. **PNG, JPEG or WebP only**, max 10 MB each (format detected from the bytes). |
| `prompt`    | string        | no       | The question/task for this request, e.g. "list visible defects". May be omitted when the instructions already say what to do — but at least one of `prompt` or active instructions must exist. |
| `key`       | string        | no       | Selects the instructions stored under this key. Use different keys for different analysis jobs (defects, receipts, ...). |
| `requestId` | guid          | no       | Idempotency token. Re-sending the same `requestId` after a timeout never charges the customer twice.          |

**Output** (`ImageAnalysisResponse`, 200):

| Field                             | Type   | Description                              |
|-----------------------------------|--------|------------------------------------------|
| `text`                            | string | The analysis.                            |
| `tokenUsage.inputTokenCount`      | long   | Prompt tokens.                           |
| `tokenUsage.cachedInputTokenCount`| long   | Tokens served from prompt cache.         |
| `tokenUsage.outputTokenCount`     | long   | Completion tokens.                       |
| `tokenUsage.totalTokenCount`      | long   | Input + output.                          |
| `price`                           | object \| null | What this request cost in Toman and USD. See *Request price*. |

**Errors:** `400` (no image, more than 8, empty/oversized image, or not PNG/JPEG/WebP), `402` (credit
exhausted), `422` (no model assigned for the feature, the model lacks image-input/text-output support,
nothing tells the model what to analyze, or the model returned no text — `message` has the reason).

```bash
curl -X POST https://<host>/api/image-analysis \
  -H "X-Api-Key: $SILO_API_KEY" \
  -F prompt="List any visible defects and rate their severity." \
  -F key="qa-inspection" \
  -F requestId="$(uuidgen)" \
  -F images=@front.png -F images=@back.jpg \
| jq -r '.text'
```

### 5.7 Speech-to-text and text-to-speech (admin panel)

Standalone speech endpoints used by the admin panel's «گفتار و صدا» page. **JWT only** — they are not
exposed to customer API keys. A call made with an admin JWT (no customer) is not billed and has no price;
a call made on behalf of a customer is billed and carries the price. (For customers, use the voice-chat
endpoint in section 5.1, which runs speech-to-text → RAG chat → text-to-speech.)

#### `POST /api/speech/transcribe`

Content type: `multipart/form-data` (max 25 MB).

| Field      | Type   | Required | Description                                                              |
|------------|--------|----------|--------------------------------------------------------------------------|
| `audio`    | file   | **yes**  | `mp3`, `mpeg`, `mpga`, `wav`, `flac`, `m4a`, `mp4`, `ogg` or `webm`.     |
| `language` | string | no       | Language hint, e.g. `fa`, `en`.                                          |

**Output** (200): `{ "text": "...", "price": null }` (`price` is filled only when billed to a customer). **Errors:** `400` (no file / unsupported type), `422`, `502` (provider error).

#### `POST /api/speech/synthesize`

Content type: `application/json`.

```json
{ "text": "سلام دنیا", "voice": "alloy" }
```

| Field   | Type   | Required | Description                                                                                       |
|---------|--------|----------|---------------------------------------------------------------------------------------------------|
| `text`  | string | **yes**  | 1–4096 characters.                                                                                |
| `voice` | string | no       | A voice listed on the chosen TTS model (voices are per model, set on the AI Models page). Blank = the model's first voice. |
| `modelId` | guid | no | Admin-only TTS model override; default = model assigned to feature «متن به گفتار». Customers get `403`. |

**Output** (200): the spoken audio as `audio/mpeg` (binary); when billed to a customer, the price is in the `X-Price-Toman`, `X-Price-Usd` and `X-Exchange-Rate` headers. **Errors:** `400` (blank/too long text), `403` (model override by a customer), `422` (unknown voice for the model, wrong model kind, no model assigned), `502`.

---

## 6. Typical client workflow

1. Upload one or more knowledge documents: `POST /api/rag/documents`.
2. (Optional) Add per-`docType` instructions: `POST /api/rag/instructions`.
3. Start a conversation: `POST /api/rag/chat/new-session` → store `conversationId`.
4. Send messages: `POST /api/rag/chat/send` with the stored `conversationId`, reading
   `responseText`, `citations` and `price` (what the request cost, in Toman and USD) from each response.
5. (Optional) Use `POST /api/rag/documents/search` to debug/preview retrieval quality
   independent of the chat model.

### Generating an image (no RAG)

1. (Optional, one-time) Add `ImageGeneration` instructions: `POST /api/rag/instructions` with
   `docType = ImageGeneration` (and a `key` if you want several instruction sets).
2. Call `POST /api/image-generation` with `prompt` (+ `images`, `key`, `requestId`).
3. Base64-decode `images[0].dataBase64` and save/serve it using `images[0].mediaType`.
4. On a network timeout, retry with the **same** `requestId` to avoid a double charge.

### Analysing images (text out, no RAG)

1. (One-time) Add `ImageAnalysis` instructions: `POST /api/rag/instructions` with `docType = 6` and a `key`
   per analysis job (e.g. `qa-inspection`).
2. Call `POST /api/image-analysis` with `images` (+ `prompt`, `key`, `requestId`).
3. Read `text`; on a timeout retry with the **same** `requestId` to avoid a double charge.


### Speech models and voices

Speech models are ordinary entries on the AI Models page, with kind **Speech-to-text** or **Text-to-speech**.
Each is assigned to the features «گفتار به متن» / «متن به گفتار» (global default or per customer), like any other
model. A text-to-speech model carries its own comma-separated **voices** (first = default), because voice names are
provider/model specific and are not guaranteed to work across models. The migration `AddSpeechModelsAndVoices`
seeds the previously hard-coded models (`microsoft/mai-transcribe-2`, `openai/tts-1-hd` with the OpenAI voice set)
as global defaults, so behaviour is unchanged until an admin changes it. Speech calls made for a customer (including the voice-chat endpoint) are metered and priced like any other model call; admin-panel calls without a customer are not billed.


### Conversation history and retrieved chunks

For `send` (and the voice endpoint), the knowledge-base chunks retrieved for a message are shown to the model
**for that turn only**. The saved conversation history keeps the user's own message and the model's answers, so the
prompt does not grow by up to 20 chunks per turn. Follow-up questions are re-retrieved on their own text, and the
model can call its knowledge-base search tool when it needs more. Conversations created before this change keep the
chunks already stored in their history. An unknown `conversationId` now returns *conversation not found* instead of a
server error.

---

## 7. Customer-owned data and related accounts

Every RAG document and every instruction belongs to a **customer** (the account that owns the API key). The customer is always taken from the API key, never from the request body or a header. Documents and instructions that existed before this change have no customer; they stay available as shared (legacy) data that every customer's chats can still use.

A platform that serves many end users can keep each user's documents private with a **related account**: the platform's own id for that user. SiloAI does not manage related accounts (no sign-up, no admin page): the platform sends its id and SiloAI creates the record the first time it sees it.

### 7.1 Related accounts

Send `X-Related-Account-Id: <your user id>` with any request made with your API key (letters, digits and `_ . : @ -`, up to 200 characters).

| Request | What it works on |
|---|---|
| No header | The customer's shared data: documents without a related account |
| With the header | That account's own documents, plus the customer's shared ones when chatting |

- Upload with the header: the document belongs to that account and is visible to that account only (never to other accounts of the customer, never to other customers).
- Upload without it: the document is shared by all of the customer's accounts.
- Listing, opening, rebuilding and deleting documents only reach what the same header would reach.
- Instructions are customer-wide: they apply to all of the customer's accounts and are managed without the header.

### 7.2 Where the data is used

The same rules apply to every AI feature of a request: chat (with or without file attachments), voice chat, image generation, image analysis and file tasks; text-to-speech and speech-to-text retrieve no documents but are billed and attributed to the same customer and account. Retrieval (RAG) searches only: legacy shared documents, the customer's shared documents and the caller account's own documents. Conversations belong to the account that started them; another account cannot continue them (it receives the same answer as for an unknown conversation id).

Instructions: a customer's own instructions replace the shared ones of the same kind (regular instructions, and the systematic message template, are replaced separately); a kind the customer has not defined falls back to the shared one.

### 7.3 Billing

The credit balance stays with the customer, so the platform pays for all its accounts. Usage records carry the related account so usage can be reported per account. Uploading a document is billed as an embedding charge; the upload response contains `price`, and an upload the customer cannot afford is rejected and removed.

### 7.4 Admin panel

An admin chooses the customer (and, for documents and chat, optionally a related account) at the top of the Knowledge, Instructions and Chat pages (`X-Customer-Id` and `X-Related-Account-Id`). Every new document or instruction needs a customer. With no customer chosen the admin sees all data, including legacy shared data. Deleting a customer also removes its documents, instructions and related accounts.

### 7.5 Errors

| HTTP | Meaning |
|---|---|
| 400 | Invalid `X-Related-Account-Id`, or an upload/instruction without a customer |
| 404 | A document or conversation that does not exist for this customer/account |
