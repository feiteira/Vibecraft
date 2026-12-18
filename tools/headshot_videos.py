#!/usr/bin/env python3
"""Generate and publish animated headshot videos through OpenRouter's Video API.

Each selectable portrait (units, buildings, resources) gets a short 8-second
image-to-video clip generated from its approved portrait master. Raw outputs stay
in art_source/_staging/headshot_video/ until explicitly approved; approval copies
the MP4 + a 16x12 (24 fps) runtime flipbook atlas into the entity's 2d/ folder and records
provenance/cost in approval.json. tools/bake_assets.py publishes the atlases into
data/assets/portraits/videos/ and links them from the portrait manifest entries.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import os
import shutil
import subprocess
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor, as_completed
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "art_source"
STAGING = ART / "_staging"
VIDEO_STAGING = STAGING / "headshot_video"
COST_LOG = STAGING / "cost_log.jsonl"
SPEND_SUMMARY = STAGING / "spend_summary.json"
MANIFEST = ROOT / "data/assets/manifest.json"
DEFAULT_MODEL = "heygen/heygen-video-1"
DEFAULT_DURATION = 8
DEFAULT_RESOLUTION = "480p"
DEFAULT_ASPECT = "1:1"
ATLAS_FPS = 24
ATLAS_FRAMES = 192
ATLAS_COLUMNS = 16
ATLAS_ROWS = 12
ATLAS_FRAME_SIZE = 128
ATLAS_JPEG_QUALITY = 82
ATLAS_JPEG_SUBSAMPLING = 2
MIN_HEADROOM_USD = 0.02
_STATE_LOCK = threading.Lock()


def utc_now() -> str:
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def load_json(path: Path, default: Any = None) -> Any:
    if not path.exists():
        return default
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, data: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def api_key() -> str:
    env = os.environ.get("OPENROUTER_API_KEY", "").strip()
    if env:
        return env
    for candidate in (ROOT / ".opencode/openrouter.key", Path.home() / ".opencode/openrouter.key"):
        if candidate.exists():
            key = candidate.read_text(encoding="utf-8").strip()
            if key:
                return key
    raise SystemExit("error: OPENROUTER_API_KEY is not set and .opencode/openrouter.key was not found")


def api_origin() -> str:
    return os.environ.get("OPENROUTER_API_ORIGIN", "https://openrouter.ai").rstrip("/")


def api_request(method: str, url: str, key: str, payload: dict | None = None, timeout: int = 120):
    if url.startswith("/"):
        url = api_origin() + url
    headers = {"Authorization": f"Bearer {key}", "Content-Type": "application/json"}
    data = json.dumps(payload).encode("utf-8") if payload is not None else None
    request = urllib.request.Request(url, data=data, headers=headers, method=method)
    with urllib.request.urlopen(request, timeout=timeout) as response:
        raw = response.read()
        content_type = response.headers.get("Content-Type", "")
        if "application/json" in content_type or raw[:1] in (b"{", b"["):
            return response.status, json.loads(raw.decode("utf-8"))
        return response.status, raw


def key_budget(key: str) -> dict[str, Any]:
    status, data = api_request("GET", "/api/v1/auth/key", key, timeout=30)
    if status != 200:
        raise SystemExit(f"error: could not read OpenRouter key budget (HTTP {status})")
    payload = data.get("data", {})
    remaining = payload.get("limit_remaining")
    if remaining is None and payload.get("limit") is not None:
        remaining = float(payload["limit"]) - float(payload.get("usage") or 0.0)
    return {
        "usage": float(payload.get("usage") or 0.0),
        "limit": payload.get("limit"),
        "limit_remaining": None if remaining is None else float(remaining),
    }


def load_targets() -> list[dict[str, Any]]:
    manifest = load_json(MANIFEST, {})
    targets: list[dict[str, Any]] = []
    for entry in manifest.get("portraits", []):
        kind = entry.get("kind")
        if kind not in ("unit", "building", "resource"):
            continue
        provenance = entry.get("provenance") or {}
        source = provenance.get("source")
        if not source:
            continue
        source_path = ROOT / source
        entity_dir = source_path.parent.parent
        if not entity_dir.exists():
            continue
        game_id = entry.get("gameId") or entry.get("id")
        base_slug = entity_dir.name
        targets.append({
            "portrait_id": entry["id"],
            "kind": kind,
            "gameId": game_id,
            "race": entry.get("race", "curator"),
            "entity_dir": entity_dir,
            "entity_slug": base_slug,
            "portrait_file": entry["file"],
            "portrait_master": source_path if source_path.exists() else ROOT / "data/assets" / entry["file"],
            "approval_path": entity_dir / "approval.json",
            "staging_dir": VIDEO_STAGING / entry["id"] / "headshot_video",
        })
    targets.sort(key=lambda item: ({"unit": 0, "building": 1, "resource": 2}.get(item["kind"], 9), item["portrait_id"]))
    return targets


def find_target(targets: list[dict[str, Any]], query: str) -> dict[str, Any]:
    matches = [
        t for t in targets
        if query in (t["portrait_id"], t["gameId"], t["entity_slug"], f"{t['kind']}:{t['gameId']}")
    ]
    if len(matches) != 1:
        raise SystemExit(f"error: target '{query}' matched {len(matches)} entries")
    return matches[0]


def model_costs(key: str) -> dict[str, Any]:
    _, data = api_request("GET", "/api/v1/videos/models", key, timeout=30)
    return {item["id"]: item for item in data.get("data", [])}


def estimate_cost(model: dict[str, Any], duration: int, resolution: str) -> float:
    skus = model.get("pricing_skus") or {}
    duration_sku = f"duration_seconds_{resolution}"
    if duration_sku in skus:
        return round(float(skus[duration_sku]) * duration, 4)
    if "duration_seconds" in skus and resolution in ("480p", "720p"):
        # Some models publish one base duration rate; use it only if no tiered SKU exists.
        if not any(k.startswith("duration_seconds_") and k != "duration_seconds" for k in skus):
            return round(float(skus["duration_seconds"]) * duration, 4)
    image_cents_key = "cents_per_image_input"
    second_cents_key = f"cents_per_video_output_second_{resolution}"
    if second_cents_key in skus:
        total = float(skus[second_cents_key]) * duration
        if image_cents_key in skus:
            total += float(skus[image_cents_key])
        return round(total / 100.0, 4)
    # Token-based models (Seedance): conservative estimate from published per-second floor.
    if model.get("id", "").startswith("bytedance/seedance"):
        return round(0.27 * duration / 8.0, 4)
    raise SystemExit(
        f"error: cannot estimate cost for model '{model.get('id')}'; "
        f"pricing SKUs: {sorted(skus)}"
    )


def prompt_for(target: dict[str, Any]) -> str:
    if target["kind"] == "building":
        return (
            "Subtle looping animated establishing portrait of this structure, gentle living idle motion: "
            "warm lanterns and windows flicker softly, banners and flags ripple gently in a light breeze, "
            "tiny embers and dust motes drift, subtle atmospheric light shimmer. Keep the architecture, "
            "framing, colors, materials and background nearly identical to the reference image. "
            "Static camera, no zoom, no text, no watermark."
        )
    if target["kind"] == "resource":
        return (
            "Subtle looping animated nature portrait, gentle living idle motion: soft inner glow pulses "
            "warmly, tiny glowing motes drift upward, leaves and shoots sway slightly in a light breeze, "
            "delicate highlights shimmer. Keep the composition, framing, colors and background nearly "
            "identical to the reference image. Static camera, no zoom, no text, no watermark."
        )
    return (
        "Subtle looping animated character portrait, gentle idle animation: the character breathes softly, "
        "blinks naturally, a slight warm expression shift, hair, cloth and ribbons sway slightly in a soft "
        "breeze, ambient light flickers, a few floating dust motes drift. Keep the composition, framing, "
        "face, costume, colors and background nearly identical to the reference image. "
        "Static camera, no zoom, no text, no watermark."
    )


def deterministic_seed(portrait_id: str) -> int:
    digest = hashlib.sha256(portrait_id.encode("utf-8")).hexdigest()
    return 4000 + (int(digest[:8], 16) % 9000)


def append_cost_log(entry: dict[str, Any]) -> None:
    with _STATE_LOCK:
        STAGING.mkdir(parents=True, exist_ok=True)
        with COST_LOG.open("a", encoding="utf-8") as handle:
            handle.write(json.dumps(entry, ensure_ascii=False) + "\n")
        summary = load_json(SPEND_SUMMARY, {"totalSpendUsd": 0.0, "entries": 0})
        summary["updatedAtUtc"] = entry["timestampUtc"]
        summary["totalSpendUsd"] = round(float(summary.get("totalSpendUsd") or 0.0) + float(entry.get("costUsd") or 0.0), 6)
        summary["entries"] = int(summary.get("entries") or 0) + 1
        write_json(SPEND_SUMMARY, summary)


def ffprobe_duration(path: Path) -> float:
    result = subprocess.run(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1:nk=1", str(path)],
        check=True, capture_output=True, text=True)
    return float(result.stdout.strip())


def extract_video_atlas(video_path: Path, atlas_path: Path) -> tuple[int, int]:
    tmp_png = atlas_path.with_suffix(".tmp.png")
    atlas_path.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            "ffmpeg", "-y", "-loglevel", "error", "-i", str(video_path),
            "-vf", f"fps={ATLAS_FPS},scale={ATLAS_FRAME_SIZE}:{ATLAS_FRAME_SIZE}:flags=lanczos,"
                   f"tile={ATLAS_COLUMNS}x{ATLAS_ROWS}",
            "-frames:v", "1", "-update", "1", str(tmp_png),
        ],
        check=True,
    )
    expected_size = (ATLAS_COLUMNS * ATLAS_FRAME_SIZE, ATLAS_ROWS * ATLAS_FRAME_SIZE)
    with Image.open(tmp_png) as image:
        rgb = image.convert("RGB")
        if rgb.size != expected_size:
            raise RuntimeError(
                f"unexpected atlas size {rgb.size} for {video_path} (expected {expected_size})"
            )
        rgb.save(
            atlas_path,
            format="JPEG",
            quality=ATLAS_JPEG_QUALITY,
            optimize=True,
            subsampling=ATLAS_JPEG_SUBSAMPLING,
        )
        size = rgb.size
    tmp_png.unlink(missing_ok=True)
    return size


def generate_one(target: dict[str, Any], key: str, model_id: str, model_info: dict[str, Any],
                 duration: int, resolution: str, aspect: str, force: bool, dry_run: bool,
                 budget: dict[str, Any]) -> dict[str, Any]:
    staging_dir = target["staging_dir"]
    candidate_mp4 = staging_dir / "candidate_1.mp4"
    candidate_json = staging_dir / "candidate_1.json"
    if candidate_mp4.exists() and candidate_json.exists() and not force:
        return {"status": "skipped", "reason": "candidate already exists"}

    cost_estimate = estimate_cost(model_info, duration, resolution)
    if dry_run:
        return {
            "status": "dry-run",
            "target": target["portrait_id"],
            "model": model_id,
            "estimateUsd": cost_estimate,
            "remainingUsd": budget["limit_remaining"],
        }
    with _STATE_LOCK:
        remaining = budget["limit_remaining"]
        if remaining is not None and remaining < cost_estimate + MIN_HEADROOM_USD:
            raise BudgetBlocked(
                f"remaining key budget ${remaining:.2f} cannot cover ${cost_estimate:.2f} for {target['portrait_id']}"
            )

    prompt = prompt_for(target)
    seed = deterministic_seed(target["portrait_id"])
    raw = target["portrait_master"].read_bytes()
    mime = "image/jpeg" if target["portrait_master"].suffix.lower() in (".jpg", ".jpeg") else "image/png"
    data_url = f"data:{mime};base64," + base64.b64encode(raw).decode("ascii")
    payload: dict[str, Any] = {
        "model": model_id,
        "prompt": prompt,
        "duration": duration,
        "resolution": resolution,
        "aspect_ratio": aspect,
        "seed": seed,
        "frame_images": [{
            "type": "image_url",
            "image_url": {"url": data_url},
            "frame_type": "first_frame",
        }],
    }
    if model_id.startswith(("bytedance/", "alibaba/", "x-ai/")):
        payload["generate_audio"] = False
    try:
        _, job = api_request("POST", "/api/v1/videos", key, payload, timeout=90)
    except urllib.error.HTTPError as exc:
        body = exc.read().decode("utf-8", "replace")[:1000]
        if exc.code in (402, 403):
            transient = (
                "Key limit exceeded" in body
                or "in_flight_budget" in body
                or "Retry-After" in str(exc.headers or "")
            )
            if transient:
                fresh = key_budget(key)
                with _STATE_LOCK:
                    budget["limit_remaining"] = fresh["limit_remaining"]
                if fresh["limit_remaining"] is None or fresh["limit_remaining"] >= cost_estimate + MIN_HEADROOM_USD:
                    raise TransientBlocked(f"temporary hold limit for {target['portrait_id']}: {body[:180]}")
            raise BudgetBlocked(f"OpenRouter rejected {target['portrait_id']} with HTTP {exc.code}: {body}")
        raise SystemExit(f"error: submit failed for {target['portrait_id']} (HTTP {exc.code}): {body}")

    job_id = job.get("id")
    polling_url = job.get("polling_url")
    if not job_id or not polling_url:
        raise SystemExit(f"error: unexpected video submit response for {target['portrait_id']}: {job}")
    print(f"submitted {target['portrait_id']} -> {job_id} (est ${cost_estimate:.2f})", flush=True)

    deadline = time.time() + 600
    last_status = None
    status = None
    while time.time() < deadline:
        time.sleep(10)
        try:
            _, poll = api_request("GET", polling_url, key, timeout=60)
        except urllib.error.HTTPError as exc:
            if exc.code in (429, 500, 502, 503, 504):
                continue
            raise SystemExit(f"error: poll failed for {target['portrait_id']} (HTTP {exc.code})")
        status = poll.get("status")
        detail = poll.get("status_detail")
        if (status, detail) != last_status:
            print(f"  {target['portrait_id']}: {status}/{detail or '-'}", flush=True)
            last_status = (status, detail)
        if status == "completed":
            urls = poll.get("unsigned_urls") or []
            if not urls:
                raise SystemExit(f"error: completed job {job_id} has no unsigned_urls")
            try:
                _, content = api_request("GET", urls[0], key, timeout=180)
            except urllib.error.HTTPError as exc:
                raise SystemExit(f"error: download failed for {target['portrait_id']} (HTTP {exc.code})")
            if not isinstance(content, (bytes, bytearray)):
                raise SystemExit("error: unexpected video download payload")
            staging_dir.mkdir(parents=True, exist_ok=True)
            candidate_mp4.write_bytes(content)
            try:
                duration_actual = ffprobe_duration(candidate_mp4)
            except Exception as exc:  # noqa: BLE001
                raise SystemExit(f"error: downloaded video could not be probed: {exc}")
            usage = poll.get("usage") or {}
            cost = float(usage.get("cost") or cost_estimate)
            timestamp = utc_now()
            meta = {
                "schemaVersion": 1,
                "gameId": target["gameId"],
                "portraitId": target["portrait_id"],
                "kind": "headshot_video",
                "entityKind": target["kind"],
                "artifact": "headshot_video",
                "candidate": 1,
                "model": model_id,
                "seed": seed,
                "prompt": prompt,
                "durationSeconds": duration,
                "durationActual": round(duration_actual, 3),
                "resolution": resolution,
                "aspectRatio": aspect,
                "costUsd": cost,
                "usage": usage,
                "jobId": job_id,
                "inputImage": str(target["portrait_master"].relative_to(ROOT)),
                "inputReferences": [str(target["portrait_master"].relative_to(ROOT))],
                "file": str(candidate_mp4.relative_to(ROOT)),
                "sha256": sha256_file(candidate_mp4),
                "createdAtUtc": timestamp,
            }
            write_json(candidate_json, meta)
            append_cost_log({
                "timestampUtc": timestamp,
                "gameId": target["gameId"],
                "kind": "headshot_video",
                "artifact": "headshot_video",
                "candidate": 1,
                "model": model_id,
                "costUsd": cost,
                "usage": usage,
                "jobId": job_id,
                "file": str(candidate_mp4.relative_to(ROOT)),
            })
            with _STATE_LOCK:
                budget["usage"] = float(budget["usage"]) + cost
                if budget.get("limit_remaining") is not None:
                    budget["limit_remaining"] = float(budget["limit_remaining"]) - cost
            print(f"downloaded {target['portrait_id']} cost=${cost:.4f} duration={duration_actual:.2f}s", flush=True)
            return {"status": "generated", "costUsd": cost, "jobId": job_id}
        if status in ("failed", "cancelled", "expired"):
            raise SystemExit(f"error: video job for {target['portrait_id']} ended {status}: {poll.get('error')}")
    raise SystemExit(f"error: timed out waiting for {target['portrait_id']} job {job_id}")


class BudgetBlocked(Exception):
    pass


class TransientBlocked(Exception):
    """Temporary key-limit hit from unsettled in-flight holds; safe to retry."""


def approve_one(target: dict[str, Any], pick: int = 1, note: str | None = None) -> dict[str, Any]:
    staging_dir = target["staging_dir"]
    candidate_mp4 = staging_dir / f"candidate_{pick}.mp4"
    candidate_json = staging_dir / f"candidate_{pick}.json"
    if not candidate_mp4.exists() or not candidate_json.exists():
        raise SystemExit(f"error: candidate #{pick} not found for {target['portrait_id']} in {staging_dir.relative_to(ROOT)}")
    meta = load_json(candidate_json, {})
    dest_mp4 = target["entity_dir"] / "2d/headshot_video.mp4"
    dest_atlas = target["entity_dir"] / "2d/headshot_video_atlas.jpg"
    dest_mp4.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(candidate_mp4, dest_mp4)
    atlas_w, atlas_h = extract_video_atlas(dest_mp4, dest_atlas)
    approval_path = target["approval_path"]
    approval = load_json(approval_path, {"schemaVersion": 1, "gameId": target["gameId"], "artifacts": {}})
    artifacts = approval.setdefault("artifacts", {})
    entry = {
        "path": "2d/headshot_video.mp4",
        "atlasPath": "2d/headshot_video_atlas.jpg",
        "status": "approved",
        "model": meta.get("model"),
        "seed": meta.get("seed"),
        "jobId": meta.get("jobId"),
        "durationSeconds": meta.get("durationSeconds", DEFAULT_DURATION),
        "fps": ATLAS_FPS,
        "frames": ATLAS_FRAMES,
        "columns": ATLAS_COLUMNS,
        "rows": ATLAS_ROWS,
        "frameSize": ATLAS_FRAME_SIZE,
        "atlasWidth": atlas_w,
        "atlasHeight": atlas_h,
        "inputReferences": meta.get("inputReferences", []),
        "approvedAt": utc_now(),
        "costUsd": meta.get("costUsd"),
        "sourceCandidate": str(candidate_json.relative_to(ROOT)),
        "sha256": sha256_file(dest_mp4),
        "atlasSha256": sha256_file(dest_atlas),
        "license": "CC-BY-SA-4.0",
        "reviewerNotes": note or "Approved 8s OpenRouter image-to-video headshot after source video + frame-atlas visual review.",
    }
    artifacts["headshot_video"] = entry
    write_json(approval_path, approval)
    print(
        f"approved headshot_video for {target['portrait_id']}: video={dest_mp4.relative_to(ROOT)} "
        f"atlas={atlas_w}x{atlas_h} cost=${float(meta.get('costUsd') or 0):.4f}"
    )
    return entry


def cmd_list(args) -> int:
    targets = load_targets()
    for target in targets:
        approval = load_json(target["approval_path"], {})
        approved = (approval.get("artifacts", {}).get("headshot_video") or {}).get("status") == "approved"
        candidate = (target["staging_dir"] / "candidate_1.mp4").exists()
        state = "approved" if approved else "candidate" if candidate else "pending"
        print(f"{state:9s} {target['kind']:8s} {target['gameId']:28s} {target['portrait_id']}")
    print(f"total={len(targets)}")
    return 0


def cmd_plan(args) -> int:
    key = api_key()
    targets = load_targets()
    selected = [find_target(targets, query) for query in args.target] if args.target else targets
    models = model_costs(key)
    if args.model not in models:
        raise SystemExit(f"error: unknown video model '{args.model}'")
    model_info = models[args.model]
    estimate = estimate_cost(model_info, args.duration, args.resolution)
    budget = key_budget(key)
    pending = [t for t in selected if not (
        (load_json(t["approval_path"], {}).get("artifacts", {}).get("headshot_video") or {}).get("status") == "approved"
    )]
    total = round(estimate * len(pending), 4)
    print(f"model={args.model} duration={args.duration}s resolution={args.resolution} aspect={args.aspect}")
    print(f"pending={len(pending)} estimatePerClip=${estimate:.2f} estimatedTotal=${total:.2f}")
    print(
        f"keyUsage=${budget['usage']:.2f} keyLimit={budget['limit']} "
        f"remaining=${0.0 if budget['limit_remaining'] is None else budget['limit_remaining']:.2f}"
    )
    return 0


def cmd_generate(args) -> int:
    key = api_key()
    targets = load_targets()
    selected = [find_target(targets, query) for query in args.target] if args.target else targets
    models = model_costs(key)
    if args.model not in models:
        raise SystemExit(f"error: unknown video model '{args.model}'")
    model_info = models[args.model]
    budget = key_budget(key)

    work: list[dict[str, Any]] = []
    skipped_approved = 0
    for target in selected:
        approval = load_json(target["approval_path"], {})
        if (approval.get("artifacts", {}).get("headshot_video") or {}).get("status") == "approved" and not args.force:
            skipped_approved += 1
            continue
        work.append(target)
    if args.limit is not None:
        work = work[:args.limit]
    if skipped_approved:
        print(f"skipping {skipped_approved} already-approved headshot videos")
    if not work:
        print("nothing to generate")
        return 0
    if args.dry_run:
        estimate = estimate_cost(model_info, args.duration, args.resolution)
        print(f"dry-run pending={len(work)} estimatePerClip=${estimate:.2f} total=${estimate * len(work):.2f} remaining=${budget['limit_remaining']:.2f}")
        return 0

    print(f"generating {len(work)} headshot clips with {args.model} at concurrency {args.jobs} (remaining ${budget['limit_remaining']:.2f})", flush=True)

    def run_one(target: dict[str, Any]) -> dict[str, Any]:
        deadline = time.time() + 1800
        while True:
            try:
                result = generate_one(
                    target, key, args.model, model_info, args.duration, args.resolution, args.aspect,
                    args.force, False, budget,
                )
                break
            except TransientBlocked as exc:
                if time.time() >= deadline:
                    raise BudgetBlocked(str(exc))
                print(f"  waiting for in-flight holds to settle: {target['portrait_id']} ({exc})", flush=True)
                time.sleep(args.retry_wait)
        if result["status"] == "generated" and args.approve:
            approve_one(target, 1, args.note)
        return result

    generated = 0
    failed: list[str] = []
    batch_size = max(1, args.jobs)
    for offset in range(0, len(work), batch_size):
        batch = work[offset:offset + batch_size]
        try:
            with ThreadPoolExecutor(max_workers=batch_size) as executor:
                futures = {executor.submit(run_one, target): target for target in batch}
                for future in as_completed(futures):
                    target = futures[future]
                    try:
                        result = future.result()
                        if result["status"] == "generated":
                            generated += 1
                        print(f"[{generated + len(failed)}/{len(work)}] {target['portrait_id']} -> {result['status']}", flush=True)
                    except BudgetBlocked as exc:
                        print(f"BUDGET BLOCKED: {exc}", file=sys.stderr, flush=True)
                        print(
                            f"Generated this run: {generated}; key remaining=${0.0 if budget['limit_remaining'] is None else budget['limit_remaining']:.2f}",
                            file=sys.stderr, flush=True,
                        )
                        return 2
                    except SystemExit as exc:
                        failed.append(target["portrait_id"])
                        print(f"FAILED {target['portrait_id']}: {exc}", file=sys.stderr, flush=True)
        except Exception as exc:  # noqa: BLE001
            failed.append(batch[0]["portrait_id"])
            print(f"batch error near {batch[0]['portrait_id']}: {exc}", file=sys.stderr, flush=True)
    print(f"done: generated={generated} failed={len(failed)} remaining=${0.0 if budget['limit_remaining'] is None else budget['limit_remaining']:.2f}", flush=True)
    return 1 if failed else 0


def cmd_approve(args) -> int:
    targets = load_targets()
    selected = [find_target(targets, query) for query in args.target]
    for target in selected:
        approve_one(target, args.pick, args.note)
    return 0


def rebuild_one_atlas(target: dict[str, Any]) -> tuple[str, tuple[int, int], int] | None:
    approval_path = target["approval_path"]
    approval = load_json(approval_path, {})
    entry = (approval.get("artifacts") or {}).get("headshot_video")
    if not isinstance(entry, dict) or entry.get("status") != "approved":
        return None
    video_rel = entry.get("path") or "2d/headshot_video.mp4"
    atlas_rel = entry.get("atlasPath") or "2d/headshot_video_atlas.jpg"
    video_path = target["entity_dir"] / video_rel
    atlas_path = target["entity_dir"] / atlas_rel
    if not video_path.exists():
        raise SystemExit(f"error: approved video missing for {target['portrait_id']}: {video_path}")
    atlas_w, atlas_h = extract_video_atlas(video_path, atlas_path)
    entry["fps"] = ATLAS_FPS
    entry["frames"] = ATLAS_FRAMES
    entry["columns"] = ATLAS_COLUMNS
    entry["rows"] = ATLAS_ROWS
    entry["frameSize"] = ATLAS_FRAME_SIZE
    entry["atlasWidth"] = atlas_w
    entry["atlasHeight"] = atlas_h
    entry["atlasSha256"] = sha256_file(atlas_path)
    write_json(approval_path, approval)
    return target["portrait_id"], (atlas_w, atlas_h), atlas_path.stat().st_size


def cmd_rebuild_atlases(args) -> int:
    targets = load_targets()
    selected = [find_target(targets, query) for query in args.target] if args.target else targets
    rebuilt = 0
    total_bytes = 0
    workers = max(1, args.jobs)
    with ThreadPoolExecutor(max_workers=workers) as executor:
        futures = {executor.submit(rebuild_one_atlas, target): target for target in selected}
        for future in as_completed(futures):
            result = future.result()
            if result is None:
                continue
            portrait_id, (w, h), size_bytes = result
            rebuilt += 1
            total_bytes += size_bytes
            if args.verbose:
                print(f"rebuilt {portrait_id}: {w}x{h} {size_bytes / 1024:.0f}KB")
    print(
        f"rebuilt {rebuilt} headshot video atlases: {ATLAS_COLUMNS}x{ATLAS_ROWS} "
        f"{ATLAS_FRAMES}f @ {ATLAS_FPS}fps ({ATLAS_FRAME_SIZE}px) total={total_bytes / (1024 * 1024):.1f}MB"
    )
    return 0


def cmd_status(args) -> int:
    targets = load_targets()
    counts = {"pending": 0, "candidate": 0, "approved": 0}
    for target in targets:
        approval = load_json(target["approval_path"], {})
        approved = (approval.get("artifacts", {}).get("headshot_video") or {}).get("status") == "approved"
        candidate = (target["staging_dir"] / "candidate_1.mp4").exists()
        counts["approved" if approved else "candidate" if candidate else "pending"] += 1
    print(f"headshot videos: approved={counts['approved']} candidates={counts['candidate']} pending={counts['pending']} total={len(targets)}")
    if args.budget:
        budget = key_budget(api_key())
        print(f"key usage=${budget['usage']:.2f} limit={budget['limit']} remaining=${budget['limit_remaining']:.2f}")
    return 0


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    p_list = sub.add_parser("list", help="List selectable headshot video targets")
    p_list.set_defaults(func=cmd_list)

    p_plan = sub.add_parser("plan", help="Estimate cost and budget for pending headshot videos")
    p_plan.add_argument("--target", action="append", default=[])
    p_plan.add_argument("--model", default=DEFAULT_MODEL)
    p_plan.add_argument("--duration", type=int, default=DEFAULT_DURATION)
    p_plan.add_argument("--resolution", default=DEFAULT_RESOLUTION)
    p_plan.add_argument("--aspect", default=DEFAULT_ASPECT)
    p_plan.set_defaults(func=cmd_plan)

    p_gen = sub.add_parser("generate", help="Generate 8s image-to-video clips through OpenRouter")
    p_gen.add_argument("--target", action="append", default=[], help="Portrait id or gameId (repeatable)")
    p_gen.add_argument("--limit", type=int, default=None)
    p_gen.add_argument("--jobs", type=int, default=1, help="Parallel generation workers")
    p_gen.add_argument("--retry-wait", type=int, default=20, help="Seconds to wait before retrying a temporary key-hold limit")
    p_gen.add_argument("--model", default=DEFAULT_MODEL)
    p_gen.add_argument("--duration", type=int, default=DEFAULT_DURATION)
    p_gen.add_argument("--resolution", default=DEFAULT_RESOLUTION)
    p_gen.add_argument("--aspect", default=DEFAULT_ASPECT)
    p_gen.add_argument("--force", action="store_true")
    p_gen.add_argument("--dry-run", action="store_true")
    p_gen.add_argument("--approve", action="store_true")
    p_gen.add_argument("--note", default=None)
    p_gen.set_defaults(func=cmd_generate)

    p_app = sub.add_parser("approve", help="Approve staged candidates and build runtime atlases")
    p_app.add_argument("--target", action="append", required=True)
    p_app.add_argument("--pick", type=int, default=1)
    p_app.add_argument("--note", default=None)
    p_app.set_defaults(func=cmd_approve)

    p_reb = sub.add_parser("rebuild-atlases", help="Rebuild runtime flipbook atlases from approved MP4 clips")
    p_reb.add_argument("--target", action="append", default=[], help="Portrait id or gameId (repeatable)")
    p_reb.add_argument("--jobs", type=int, default=max(1, (os.cpu_count() or 4) // 2))
    p_reb.add_argument("--verbose", action="store_true")
    p_reb.set_defaults(func=cmd_rebuild_atlases)

    p_status = sub.add_parser("status", help="Summarize generation/approval progress")
    p_status.add_argument("--budget", action="store_true")
    p_status.set_defaults(func=cmd_status)

    args = parser.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    raise SystemExit(main())
