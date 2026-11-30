# Image originality audit

`AspireNext.Auditor` is a scheduled worker that checks that images don't closely match anything on the web.

**Flow:** scan `Audit:Folder` (new creations) + product images under `Audit:ProductImagesRoot` → reverse image search
(SerpAPI Google Lens) → download each candidate and compute a local match percent
(`Similarity/ImageSimilarity.cs`; 0 = unrelated, 100 = identical, mirrored copies included) → store results.

- Match >= `Audit:ThresholdPercent` (default 15) → result **Flagged**; the product becomes `Flagged`
  (hidden from `/api/products`, can't be added to a cart, paid orders containing it fail Gelato submission).
- Otherwise the product is `Verified` with `LastVerifiedUtc`. Re-checked every `Audit:RecheckAfter` (30 days).
- Admins can clear a false positive (`POST /api/admin/audits/products/{id}/clear`, reason logged); it stays
  `Cleared` until the image file changes.
- Tables: `ImageAssets`, `AuditRuns`, `AuditResults`, `AuditMatches`; `Products.OriginalityStatus/LastVerifiedUtc/FlaggedUtc/HighestMatchPercent`.
- Admin UI: `/admin/audits`; status badges on `/admin/products`.

**Config (AppHost parameters):** `serpapi-key`, `audit-folder`, `audit-public-base-url`.
SerpAPI must fetch each image, so `Audit:PublicBaseUrl` must serve product images at their `ImageUrl` path and
folder images at `/audit/<relative path>`.

**Known gaps:** hosting for unpublished folder images (e.g. blob upload) isn't built yet; no email alert on flag;
only one provider (add Bing/TinEye by implementing `IReverseImageSearchProvider`); the 15% threshold uses a
perceptual hash and should be calibrated on real data.
