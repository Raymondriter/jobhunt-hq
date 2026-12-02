# JOBHUNT-11 — Paper spike: transcription + diarization

**Status:** Paper research only (no Azure API calls, no Azure resources created, no product code, no infra/secrets changes).  
**Jira:** [JOBHUNT-11](https://rpr2998.atlassian.net/browse/JOBHUNT-11) (sub-task of [JOBHUNT-7](https://rpr2998.atlassian.net/browse/JOBHUNT-7) M6)  
**Authoring date:** 2026-12-02  
**Audience:** Raymond — review recommendation before any paid hands-on test

---

## 1. Purpose and hard constraints

Compare options for turning user-captured interview recordings into timed, speaker-labeled transcripts that M6 can extract and debrief from. Target cost is **cents per interview**, not dollars. The subscription \$5 budget alert stands; **nothing paid is created or called in this spike**.

This document uses:

- Public Microsoft Learn / Azure pricing pages and the public Azure Retail Prices API
- Repo context (Interview Vault / Functions / F1 web tier)
- JOBHUNT-8 reference-run notes already recorded on Jira

It does **not** measure accuracy on the IRIS recording against Azure Speech or Azure OpenAI. Those numbers remain an open question for a later, Raymond-approved hands-on test.

---

## 2. Product context (repo + prior spikes)

| Fact | Source |
| --- | --- |
| M6 pipeline: capture → shrink → **transcribe (+ diarize)** → extract → debrief → coach → retain/purge | JOBHUNT-7 |
| Reference interview ~**26 minutes** (1572 s); raw **2.17 GB** MP4 → **~105 MB** at CRF 28; STT track target **16 kHz mono** | JOBHUNT-8 / JOBHUNT-7 |
| Local **faster-whisper-small** (CTranslate2) produced a usable interviewer-side transcript; status `needs_review` | JOBHUNT-8 |
| Capture was **system-audio-only** (candidate mic off) → candidate turns are silence / reconstructed, not verbatim | JOBHUNT-8 |
| Proper-noun miss: **“Libby / TS team”** was really **Louis Strudwick (TA team)** | JOBHUNT-8 → lesson for this spike |
| Interview Vault ([JOBHUNT-10](https://rpr2998.atlassian.net/browse/JOBHUNT-10)) is merged: private `recordings` container, attach to application + round, purge coverage, consent copy says recording is **never used to train AI** | `Models/InterviewRecording.cs`, PR #5 |
| Default upload cap **125 MB** (fits CRF-28 reference) | `BlobStorageOptions.DefaultMaxRecordingBytes` |
| Round already stores **`Interviewers`** (and company lives on the application) — usable proper-noun context | `Models/InterviewRound.cs` |
| Web tier is **App Service F1**; heavy work must run on **Functions Consumption**, never on F1 | README / JOBHUNT-7 / `JobHuntHQ.Functions` |

---

## 3. Options compared

### A. Azure AI Speech — batch transcription (S0)

| Dimension | Finding |
| --- | --- |
| **Flow** | Async job: point at audio URL / blob (SAS or BYOS), poll for results. Jobs are best-effort; at peak, start can take ~30 minutes and completion up to ~24 hours; Microsoft cites **p90 end-to-end under ~6 hours** under normal load. |
| **Max size / duration** | Audio input up to **1 GB**; with **diarization enabled**, max **240 minutes** per file (S0). |
| **Diarization** | First-class: `properties.diarization.enabled` + `maxSpeakers`. Use **mono** audio (stereo not supported for diarization). Speaker labels are guest-1/guest-2 style within one file — not cross-file identity enrollment. |
| **Proper nouns** | **Phrase lists are not supported on batch.** Phrase lists work on real-time / **Fast Transcription** / LLM Speech. For batch vocabulary boost, the documented path is **Custom Speech** (trained language model), which raises cost (see pricing). |
| **Latency fit for M6** | Acceptable for post-interview debrief (minutes-to-hours OK). Not for live cheat-sheet. |
| **Functions fit** | Strong: submit job from Consumption Function, store job id, poll / webhook-style continue-on-complete. F1 never holds the audio decode. Vault blob can be the input via short-lived SAS. |
| **Free tier** | **F0 includes 5 audio hours/month of real-time STT only; batch is not supported on F0.** |

### B. Azure OpenAI Whisper (`whisper-1`)

| Dimension | Finding |
| --- | --- |
| **Flow** | Synchronous file upload to `/audio/transcriptions` (deployment- or v1-style endpoint). |
| **Max size** | **25 MB per request.** Interview Vault accepts up to ~125 MB video; even a 26-minute 16 kHz mono WAV/MP3 often needs **chunking** (or aggressive audio-only compress). Microsoft explicitly points files **> 25 MB** to Speech batch. |
| **Diarization** | **Native Whisper via Azure OpenAI does not support diarization.** Adjacent Foundry model `gpt-4o-transcribe-diarize` exists (still ~25 MB class limits; different token/audio pricing) — out of scope as the primary JOBHUNT-11 comparison pair, noted only as a later alternative. |
| **Proper nouns** | Optional **prompt** can bias spelling; not a durable vocabulary list. Still needs post-STT QA (see §7). |
| **Latency** | Typically faster than batch for a single short file; chunking a 30–60 min interview multiplies requests and merge logic. |
| **Functions fit** | Possible but awkward: extract audio → split under 25 MB → parallel/serial calls → stitch timestamps → separate diarizer if wanted. Heavier glue than Speech batch. |
| **Free tier** | **No free Whisper allowance** on Azure OpenAI pay-as-you-go. |

### C. Free / local — faster-whisper / whisper.cpp + pyannote

| Dimension | Finding |
| --- | --- |
| **Proven** | JOBHUNT-8 already ran **faster-whisper-small** end-to-end on the reference recording (local Mac). |
| **Diarization** | Not built into Whisper; pair with **pyannote** (or similar) locally. Extra model download / GPU-or-CPU cost on the operator machine. |
| **F1 / Functions** | **Cannot run on App Service F1** (CPU/memory/time). Consumption Functions are a poor home for multi-GB models and long CPU jobs (cold start, execution limits, package size). Treat as **BYO / operator laptop**, not hosted product STT. |
| **Cost** | **\$0 Azure** if Raymond runs locally. No per-interview Azure meter. |
| **Accuracy** | Adequate for interviewer-side draft; **proper-noun errors are real** (Libby/TS). Smaller models need QA most. |

---

## 4. Pricing snapshot (public; West US 2 where applicable)

**Access date for Retail Prices API pulls: 2026-12-02.**  
Azure portal pricing tables often render meters client-side as `$-`; the public [Azure Retail Prices API](https://prices.azure.com/api/retail/prices) and Microsoft docs/pricing pages are the cited sources.

| Meter (West US 2 unless noted) | Retail price | Notes |
| --- | --- | --- |
| Azure Speech **S1 Speech to Text Batch** | **\$0.18 / audio hour** | Standard batch; billed per second of audio sent |
| Azure Speech **S1 Custom Speech to Text Batch** | **\$0.225 / audio hour** | If Custom Speech is used for vocabulary |
| Azure Speech **S1 Speech to Text** (real-time) | **\$1.00 / audio hour** | F0 free hours apply only here |
| Azure Speech **Fast Transcription** | **\$0.36 / audio hour** | Synchronous file API; phrase lists supported |
| Azure Speech **Enhanced Feature Audio** (real-time add-on) | **\$0.30 / audio hour** | Pricing footnote: Continuous LID / Diarization / Pronunciation Assessment for **real-time**; **diarization is included with batch** (no separate batch diarization line item on the commitment-tier footnote) |
| Azure Speech **F0** | **\$0** for up to **5 real-time hours/month** | **Batch not supported** |
| Azure OpenAI **Whisper** (Global) | **\$0.36 / audio hour** | Meter `Speech-to-Text-Batch-Whisper-glbl` |
| Azure OpenAI **Whisper** (Regional, West US 2) | **\$0.396 / audio hour** | Meter `Speech-to-Text-Batch-Whisper-regnl` |

### Cost estimate for a 30–60 minute interview (audio duration)

Assumes billable audio ≈ interview length (16 kHz mono STT track), list price, no Custom Speech, no commitment tier.

| Path | 30 min (0.5 h) | 60 min (1.0 h) | Cents target? |
| --- | --- | --- | --- |
| Speech **batch** standard | **~\$0.09** | **~\$0.18** | Yes |
| Speech **Fast Transcription** | **~\$0.18** | **~\$0.36** | Borderline / yes |
| AOAI Whisper (Global) | **~\$0.18** | **~\$0.36** | Borderline / yes |
| AOAI Whisper (West US 2 regional) | **~\$0.20** | **~\$0.40** | Borderline |
| Local faster-whisper | **\$0 Azure** | **\$0 Azure** | Yes (operator compute only) |

Reference IRIS length (~26 min ≈ 0.44 h): Speech batch ≈ **\$0.08**; Whisper Global ≈ **\$0.16**. Still cents.

**Caveat:** Creating/using any paid Speech S0 or Azure OpenAI resource requires Raymond’s approval. This paper spike did not create either.

---

## 5. Free tiers and “is there a \$0 hosted path?”

| Claim | Verdict |
| --- | --- |
| Speech **F0** = 5 free real-time hours/month | True — but **batch unsupported**; concurrent real-time limit is **1**; not a clean fit for 25–60 min vault files with diarization + async Functions orchestration. |
| Hosted **batch + diarization** at \$0 forever | **No.** Needs **S0** and pay-as-you-go (or commitment). |
| Hosted **Whisper** at \$0 | **No** free allowance found. |
| **\$0 path that exists today** | **Local / BYO** (JOBHUNT-8 pattern): client-guided shrink → operator laptop STT → upload transcript artifacts later. Vault can still store the recording at blob cost only (existing storage). |
| Product promise “\$0/month free tiers” (README) | Keep hosted STT **off** until a pilot accepts cents-per-interview; or ship BYO-AI export of audio/transcript without calling Azure STT. |

---

## 6. Accuracy, diarization, and proper nouns (expectations without a paid bake-off)

| Expectation | Speech batch | AOAI Whisper | Local faster-whisper |
| --- | --- | --- | --- |
| Interviewer vs candidate labels | **Native** (enable diarization; mono) | **None** on whisper-1; need second tool or different model | Via **pyannote** (extra) |
| Large vault files (≤125 MB video / extracted audio) | **Fits** (≤1 GB audio) | **Must chunk** (25 MB) | Fits machine disk |
| Proper nouns (Louis Strudwick, IRIS, company jargon) | Phrase list **not** on batch; Custom Speech or **post-QA** | Prompt bias + **post-QA** | **Post-QA required** (proven miss) |
| Word-level timestamps | Supported on Speech batch path | Segment/word via verbose formats (no diarization) | Model-dependent |
| Capture quality dominates | If mic missing (JOBHUNT-8), **no engine recovers candidate speech** | Same | Same |

Without a paid A/B on the same dual-channel recording, do **not** claim Speech “wins” on WER. Architecture and limits already favor Speech batch for M6’s hosted path; Whisper loses on diarization + file size before accuracy is measured.

---

## 7. Proposed proper-noun QA step (engine-agnostic)

Required for every M6 transcript path (lesson from “Libby / TS team”).

1. **Build a lexicon** from JobHunt HQ records at job submit time:
   - Company / role from the application
   - `InterviewRound.Interviewers` (and titles)
   - Candidate’s own name from profile
   - Optional: known acronyms from prep notes
2. **Normalize** lexicon entries (casing, nicknames, “TA” vs “TS”).
3. **Post-process** the transcript (and diarized segments):
   - Exact and fuzzy replace on high-confidence near-misses (edit distance / phonetic)
   - Flag unresolved low-confidence tokens that look like names for user review
4. **Surface** a “Names to confirm” checklist in the debrief UI (human-in-the-loop), never silent rewrite of ambiguous matches.
5. **Optional later:** If using Speech **Fast Transcription** (not batch), feed the same lexicon as a **phrase list** at request time; still keep post-QA.

This QA layer is pure app/Functions logic against SQL + transcript JSON — **\$0** beyond existing hosting.

---

## 8. Privacy and retention (no training use)

| System | Commitment (public docs) |
| --- | --- |
| **Azure OpenAI** | Prompts/completions (including audio transcription inputs/outputs) are **not** used to train Microsoft, OpenAI, or third-party models; not available to OpenAI or other customers. |
| **Speech real-time / Fast Transcription** | **No data trace:** audio and transcripts not retained after the response (unless customer enables optional endpoint logging). |
| **Speech batch** | Customer controls input/output storage (prefer **customer blob** / vault). Microsoft-stored results honor `timeToLive` / delete APIs. Diarization voice features used only to label speakers in that job, then discarded. |
| **Speech general** | Microsoft states it **does not use customer data to improve Speech models** when endpoint logging is off and no customizations store training data. |
| **JobHunt HQ Vault** | Private blob; consent text already asserts recording is **never used to train AI**; purge deletes blobs + rows. |

Product rule: keep STT outputs in the user’s vault / SQL, set short `timeToLive` if any Microsoft-side batch output is used, leave endpoint logging **off**.

---

## 9. Architecture fit (Consumption Functions, not F1)

Recommended hosted shape when Raymond approves spend:

```
[F1 Web] upload recording → private recordings blob + InterviewRecording row
        → enqueue message / start orchestration
[Functions Consumption]
        → ffmpeg extract 16 kHz mono (or trust client-guided audio)
        → submit Azure Speech batch (diarization on, maxSpeakers≈4)
        → poll / complete → write transcript JSON beside vault metadata
        → proper-noun QA (§7) → mark needs_review / ready
[F1 Web] show transcript + debrief UI (read-only of results)
```

- **Never** decode long media or call STT on F1.
- Prefer **batch** over Fast Transcription for cost (\$0.18 vs \$0.36) unless phrase-list-at-request becomes a hard requirement and batch Custom Speech is rejected.
- Whisper remains a fallback only if Speech is unavailable in-region and chunking + external diarization are accepted.

---

## 10. Recommendation

1. **Do not spend yet.** No Speech S0, no Azure OpenAI Whisper deployment, no hands-on bake-off until Raymond explicitly approves.
2. **When a hosted engine is approved, prefer Azure AI Speech batch (standard) with diarization** for M6: cents-scale cost (~\$0.09–\$0.18 per 30–60 min), 1 GB / 240 min diarization limits, async Functions-friendly, mono STT track aligns with the JOBHUNT-8 method. Accept that phrase lists are not on batch — use §7 post-QA (and Custom Speech only if measured WER on names justifies +\$0.045/h).
3. **Do not choose Azure OpenAI Whisper as the primary hosted path** for interviews: 25 MB limit forces chunking of vault-sized media, **no native diarization**, and ~2× batch list price.
4. **Until approval, the only true \$0 STT path is local/BYO** (faster-whisper ± pyannote on Raymond’s machine), with Vault storing recordings and proper-noun QA still required. F0 real-time hours are not a substitute for batch interview processing.
5. **Always ship proper-noun QA** against application + round interviewer fields, regardless of engine.

---

## 11. Open questions

1. Will Raymond approve a **one-interview paid bake-off** (Speech batch vs Whisper) on a **dual-channel** recording (mic + system audio) so diarization and candidate WER are meaningful?
2. Region: keep Speech / OpenAI in **West US 2** next to `app-jobtracker-riter`, or accept Global Whisper pricing / data-zone tradeoffs?
3. Is **hours-scale batch latency** acceptable for auto-debrief, or is Fast Transcription (+ phrase list) worth 2× cost?
4. At what per-interview price does M6 become **BYO-AI-only** (JOBHUNT-7 open question)?
5. Should V1 expose “upload transcript JSON” without hosted STT to preserve the \$0/month story?

---

## 12. What a later hands-on test would need (approval gate)

**Requires Raymond’s explicit OK before any of the following:**

| Need | Why |
| --- | --- |
| Azure Speech **S0** resource (or Foundry Speech) in an agreed region | Batch is not on F0 |
| Optional Azure OpenAI resource with **whisper** deployment | Only if comparing Whisper |
| Short-lived access to a **dual-audio** reference file (or re-capture) | JOBHUNT-8 mic gap invalidates speaker A/B |
| Budget acknowledgement | Expect **< \$1** for a few half-hour runs at list price; still trips “something paid exists” |
| Success metrics written back to JOBHUNT-11 | WER/name accuracy sample, diarization confusion, wall-clock latency, **actual** \$ on the bill |

**Out of scope for that test unless separately approved:** Custom Speech training, commitment tiers, gpt-4o-transcribe-diarize, production Functions wiring.

---

## 13. Sources (with access dates)

| Source | URL | Accessed |
| --- | --- | --- |
| Batch transcription overview | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/batch-transcription | 2026-12-02 |
| Quotas and limits (batch 1 GB; diarization 240 min; F0 batch N/A) | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/speech-services-quotas-and-limits | 2026-12-02 |
| Diarization configuration (batch properties) | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/configure-language-identification-diarization | 2026-12-02 |
| Phrase list (not available for batch; Fast Transcription OK) | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/improve-accuracy-phrase-list | 2026-12-02 |
| Whisper / OpenAI transcription models overview (25 MB; diarization via Speech) | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/whisper-overview | 2026-12-02 |
| Azure OpenAI Whisper quickstart (25 MB → use Speech batch) | https://learn.microsoft.com/en-us/azure/ai-services/openai/whisper-quickstart | 2026-12-02 |
| Azure Speech pricing (F0 5 h real-time; batch not on F0) | https://azure.microsoft.com/en-us/pricing/details/cognitive-services/speech-services/ | 2026-12-02 |
| Azure OpenAI pricing (Whisper meter) | https://azure.microsoft.com/en-us/pricing/details/azure-openai/ | 2026-12-02 |
| Azure Retail Prices API (West US 2 batch \$0.18/h; Whisper Global \$0.36/h) | https://prices.azure.com/api/retail/prices | 2026-12-02 |
| Speech to text data privacy | https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/speech-service/speech-to-text/data-privacy-security | 2026-12-02 |
| Azure OpenAI data privacy (no training use) | https://learn.microsoft.com/en-us/legal/cognitive-services/openai/data-privacy | 2026-12-02 |
| JOBHUNT-7 / 8 / 10 / 11 | https://rpr2998.atlassian.net/browse/JOBHUNT-11 (and linked issues) | 2026-12-02 |
| Interview Vault implementation | `Models/InterviewRecording.cs`, `Services/BlobStorageOptions.cs`, README architecture table | 2026-12-02 (repo `main`) |

---

## 14. Explicit non-actions (this PR)

- No calls to Azure Speech, Azure OpenAI, Whisper, or other paid APIs  
- No Azure resources created (including no extra storage accounts or Speech/OpenAI resources)  
- No infra, app settings, Key Vault, or secret changes  
- No product/Functions implementation code  

Deliverable is this research document only, for Raymond’s review via PR against `main`.
