# Video generation

A user sends a **text prompt** and, as far as the model entry allows, a **reference image**, a **reference
video** or an **earlier video to remix**; the AI model renders a video; the user **plays it and downloads
it**. It works from the admin panel (`/video-generation`) and from the API (`api/video-generation`, JWT or
API key). Billing, API keys and the ledger stay with the customer, exactly like every other AI feature.

**Liara mode is an exception:** only admin prompt-only requests are supported, and the provider chooses the
output settings. Customer submissions and per-second estimates are disabled. See section 6.

## 1. Why it is a job

Rendering a video takes minutes, far longer than a web request (a reverse proxy cuts requests after ~100 s).
So a request becomes a **job** (`tbl_VideoGenerationJobs`):

```
submit ──► Queued ──► InProgress ──► Completed   (video stored, customer billed)
                           └──────► Failed       (provider refused / timed out / not payable; nothing billed)
```

A **background worker** (`VideoGenerationWorker`, a hosted service in the API) wakes every
`VideoGeneration:PollIntervalSeconds` and advances every unfinished job one step (`VideoJobProcessor`):

| Job is | Step |
|---|---|
| `Queued` | send to the provider (`POST videos`, or `POST videos/{id}/remix`), keep the provider's video id, delete the stored inputs |
| `InProgress` | ask the provider (`GET videos/{id}`); update the progress; when completed → stream `GET videos/{id}/content` to disk, check the bytes really are a video, **bill**, mark `Completed` |
| any | older than 60 minutes, or 5 failed checks in a row → `Failed` with the reason |

Jobs live in the database, so a restart resumes them. Every step is repeatable: the charge has the
idempotency key `videogen:{jobId}` and a video that is already stored is not downloaded again.
**Run one instance of the API** (two workers would both poll the same jobs).

## 2. The model entry decides what is allowed

Create a model with kind **تولید ویدئو** (`AiModelKind.VideoGeneration`) on the *AI Models* page and assign it
to the feature **تولید ویدئو** (`UsageFeature.VideoGeneration`), globally or per customer (like every other
feature). The entry declares:

| Field | Meaning |
|---|---|
| Accepts image input (`SupportsImageInput`) | a reference image may be sent (PNG/JPEG/WebP, ≤ 10 MB) |
| Accepts video input (`SupportsVideoInput`) | a reference video (MP4/WebM/MOV, ≤ 100 MB) or **remix of an earlier video** may be sent |
| Durations (`VideoDurations`) | seconds the model offers, e.g. `4,8,12` (empty = 4, 8, 12) |
| Sizes (`VideoSizes`) | e.g. `1280x720,720x1280` (empty = 1280x720, 720x1280, 1792x1024, 1024x1792) |
| Price per second, **per resolution** (`VideoPrices`) | e.g. `480p=0.02,1080p=0.14` (USD per generated second). A key is a resolution (the shorter side of the size + `p`: `1280x720` and `720x1280` are both `720p`) or an exact size (`1792x1024=0.2`, which wins) |
| Default price per second (`PricePerVideoSecondUsd`) | USD per second for every size that has no entry in the table above |

The prompt is always required and the output is always a video. A request outside the entry is refused
with `400` (`VideoGenerationRules.ValidateRequest`): a duration or size the model does not offer, an input
it does not accept, or more than one reference (an image, a video and a remix are mutually exclusive).
The page shows only the choices the assigned model allows (`GET api/video-generation/options`).

## 3. Billing

`chargeToman` comes from the normal pricing engine with `VideoSeconds` as one more bucket:
`costUsd += seconds × (the price of the job's resolution)`, then × FX × the customer multiplier (see
`docs/Financial-Ledger.md`). The price of a job is looked up from its size: an entry for the exact size,
else for its resolution (`1920x1080` → `1080p`), else the model's default price per second. With
`480p=0.02,1080p=0.14` an 8-second video costs 0.16 USD at 480p and 1.12 USD at 1080p. The billed seconds
are what the provider reports it produced, else the requested duration. The page shows the price of every
size and an estimate for the chosen size and duration.

- **Before rendering** the credit is checked (`EnsureCreditAsync`; honours *stop on insufficient credit*).
- **After rendering**, when the video is stored, the customer is charged once and the job records
  `costUsd` / `chargeToman` / `actualSeconds`. A `UsageRecord` with `VideoSeconds` is written.
- A failed or expired job costs nothing. If the balance can no longer pay when the video is ready, the job
  fails and the video is not kept.
- An **admin's own** jobs have no customer and are **not billed**.

## 4. API (`api/video-generation`, JWT or API key)

| Route | Purpose |
|---|---|
| `GET options` | what the assigned model accepts and offers (durations, sizes, inputs, price) |
| `POST` (multipart) | queue a job → `202 Accepted` with the job |
| `GET` | the jobs (admin: all; a customer: its own), newest first |
| `GET {id}` | one job (status, progress, error, cost) |
| `GET {id}/content?download=true` | the finished video; supports `Range` so it can be played and seeked; `download=false` = inline |
| `DELETE {id}` | delete the job and its files |

`POST` form fields: `prompt` (required), `seconds`, `size`, `image` (file), `video` (file), `sourceJobId`
(remix an earlier, completed job of yours), `requestId` (a GUID; a retried submit with the same id returns
the same job instead of a second one). Another customer's job always answers `404`.

Job `status`: `1` Queued, `2` InProgress, `3` Completed, `4` Failed.

## 5. The admin page

`/video-generation` (admin only, in the sidebar for admins): prompt, duration, size, optional reference
(image / video / remix of a finished video, only the ones the model and the provider request allow), the
price of each size and an estimated cost for the chosen size, the player,
a download button and the grid of jobs with status and progress. While any job is unfinished the page
checks every 4 seconds. Because the API needs the admin's token, the page fetches the video through the UI
server and hands it to the browser as a stream (`siloUi.playVideo`, `siloUi.downloadFile`).

## 6. Configuration

```json
"VideoGeneration": {
  "StoragePath": "",          // empty = <app>/App_Data/videos; use a persistent volume in containers
  "PollIntervalSeconds": 5,
  "BatchSize": 20,
  "RequestFormat": "Liara",         // or "Json" / "Multipart" for OpenAI-style gateways
  "SecondsAsNumber": false,
  "ReferenceImageStyle": "ImageUrlObject"   // or "String"
}
```

For Liara, the configured request format sends only `model` and `prompt` to `POST videos` and waits for
`liara_video_url`. The path is persisted and downloaded with the API key, only from the configured gateway
origin, with redirects disabled. Duration, size, reference inputs and remix are not supported in this mode;
the provider chooses the output settings. The UI shows no cost estimate or fabricated duration. Customer
submissions are disabled because provider-default duration and resolution cannot be safely billed by the
per-second pricing rules. Admin jobs do not charge customer credit, but Liara can charge the provider account.

The synchronous call can take up to 15 minutes. Its submission is marked in progress before sending; if the
process stops or the result is lost before its URL is saved, the job fails without automatically resending,
because Liara may already have charged for it. Check the provider account before retrying. Once the URL is
saved, download can be retried after a restart. During a synchronous call the single worker waits before
processing other jobs.

For `Json` and `Multipart` formats, the provider is an OpenAI-style gateway (`OpenAI:Endpoint`, `OpenAI:ApiKey`).
`HttpVideoBackend` calls `POST {endpoint}/videos` (a **JSON** body: `model`, `prompt`, `seconds`, `size`
and optionally `input_reference`), `POST videos/{id}/remix` (`prompt`), `GET videos/{id}` (`status`,
`progress`, `seconds`, `error`) and `GET videos/{id}/content`. The create request is JSON because the
gateway does not parse a multipart create request (it answered
`"value" must be of type object`). In the JSON request a reference **image** is sent inside the body as a
data URL (`"input_reference": { "image_url": "data:image/png;base64,..." }`); an uploaded reference
**video** cannot travel in JSON, so the page then offers only *remix of an earlier video*.

Options (all in the `VideoGeneration` section, all optional):

| Option | Default | Meaning |
|---|---|---|
| `RequestFormat` | `Json` (the supplied appsettings selects `Liara`) | `Liara` uses the synchronous prompt-only API; `Multipart` sends the OpenAI multipart form (then an uploaded reference video is possible) |
| `SecondsAsNumber` | `false` | send `seconds` as a number (`8`) instead of the OpenAI string (`"8"`); if the gateway rejects the type, the other one is tried once automatically |
| `ReferenceImageStyle` | `ImageUrlObject` | `String` writes `"input_reference": "data:..."` instead of the `{ "image_url": ... }` object |

A gateway with other field names needs only `HttpVideoBackend` changed (the `IVideoBackend` interface
isolates it). Files are stored as
`{jobId}.mp4` (finished video) and `{jobId}.in-image.*` / `.in-video.*` (inputs, removed once sent). A
deleted customer's jobs and files are purged with it.

## 7. Code map

| Piece | Location |
|---|---|
| Rules (options, validation, status mapping, access, file type) | `SiloAI.Application.Shared/Features/VideoGeneration/VideoGenerationRules.cs` |
| DTOs / commands | `SiloAI.Application.Shared/Features/VideoGeneration/VideoGenerationContracts.cs` |
| Entity, enum | `SiloAI.Domains/Entities/VideoGenerationJob.cs`; model columns in `AiModel.cs` |
| Provider client | `SiloAI.Agent/VideoGeneration/HttpVideoBackend.cs` |
| Worker, processor, file store | `SiloAI.Application.Api/Services/Video*.cs` |
| Handlers | `SiloAI.Application.Api/Features/VideoGeneration/*` |
| Controller | `SiloAI.Api/Controllers/VideoGenerationController.cs` |
| Page | `SiloAI.UI/Pages/VideoGeneration.razor(.cs)`, helpers in `wwwroot/js/silo-ui.js` |
| Migrations | `SiloAI.Domains/Migrations/20261209120000_AddVideoGeneration*`, `20261210100000_AddVideoResolutionPrices*` (the per-resolution price column) |
| Tests | `SiloAI.Tests/VideoGenerationTests.cs` (+ enum and cost tests) |
