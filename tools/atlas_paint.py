#!/usr/bin/env python3
"""Deterministic procedural atlas painter shared by entity make_textures.py scripts."""
from __future__ import annotations

import json
import math
from pathlib import Path

import numpy as np
from PIL import Image


def rgb(color) -> np.ndarray:
    if isinstance(color, str):
        value = color.strip().lstrip("#")
        if len(value) == 3:
            value = "".join(ch * 2 for ch in value)
        if len(value) != 6:
            raise ValueError(f"Unsupported color string: {color!r}")
        return np.array([int(value[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)
    arr = np.asarray(color, dtype=np.float32)
    if arr.shape != (3,):
        raise ValueError(f"Expected RGB triple, got {arr.shape}")
    if arr.max() > 1.0:
        arr = arr / 255.0
    return np.clip(arr, 0.0, 1.0)


def _blend(canvas: np.ndarray, mask: np.ndarray, color, alpha: float = 1.0) -> None:
    color_arr = rgb(color) if not isinstance(color, np.ndarray) else color
    a = np.clip(mask.astype(np.float32) * alpha, 0.0, 1.0)[..., None]
    canvas[:] = canvas * (1.0 - a) + color_arr[None, None, :] * a


def _grid(canvas: np.ndarray):
    h, w = canvas.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    return xx / max(1, w - 1), yy / max(1, h - 1), h, w


def fill(canvas: np.ndarray, color, top=None, bottom=None, noise: float = 0.025, seed: int = 0) -> None:
    h, w = canvas.shape[:2]
    base = rgb(color)
    canvas[:] = base[None, None, :]
    if top is not None or bottom is not None:
        c0 = rgb(top if top is not None else base)
        c1 = rgb(bottom if bottom is not None else base)
        t = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
        canvas[:] = c0[None, None, :] * (1.0 - t) + c1[None, None, :] * t
    if noise > 0:
        rng = np.random.default_rng(seed)
        grain = rng.normal(0.0, noise, (h, w, 1)).astype(np.float32)
        canvas[:] = np.clip(canvas + grain, 0.0, 1.0)


def noise_grain(canvas: np.ndarray, amount: float, seed: int = 0) -> None:
    rng = np.random.default_rng(seed)
    canvas[:] = np.clip(canvas + rng.normal(0.0, amount, canvas.shape).astype(np.float32), 0.0, 1.0)


def horizontal_gradient(canvas: np.ndarray, left, right) -> None:
    w = canvas.shape[1]
    t = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :, None]
    c0 = rgb(left)
    c1 = rgb(right)
    canvas[:] = c0[None, None, :] * (1.0 - t) + c1[None, None, :] * t


def speckles(canvas: np.ndarray, color, count: int, seed: int = 0, size: int = 1, alpha: float = 0.35) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    col = rgb(color)
    for _ in range(count):
        x = int(rng.integers(0, w))
        y = int(rng.integers(0, h))
        r = max(1, int(rng.integers(1, size + 1)))
        y0, y1 = max(0, y - r), min(h, y + r)
        x0, x1 = max(0, x - r), min(w, x + r)
        a = alpha * float(rng.uniform(0.45, 1.0))
        canvas[y0:y1, x0:x1] = canvas[y0:y1, x0:x1] * (1 - a) + col * a


def brush_line(canvas: np.ndarray, p0, p1, color, width: float = 1.5, alpha: float = 0.8, rng=None) -> None:
    h, w = canvas.shape[:2]
    x0, y0 = p0
    x1, y1 = p1
    steps = max(2, int(math.hypot(x1 - x0, y1 - y0)))
    col = rgb(color)
    rad = max(0.5, width * 0.5)
    for i in range(steps + 1):
        t = i / steps
        px = x0 + (x1 - x0) * t
        py = y0 + (y1 - y0) * t
        cx, cy = int(round(px)), int(round(py))
        r = int(math.ceil(rad))
        for yy in range(max(0, cy - r), min(h, cy + r + 1)):
            for xx in range(max(0, cx - r), min(w, cx + r + 1)):
                d = math.hypot(xx - px, yy - py)
                if d <= rad + 0.35:
                    a = alpha * (1.0 - 0.5 * d / (rad + 0.35))
                    canvas[yy, xx] = canvas[yy, xx] * (1 - a) + col * a


def brush_polyline(canvas: np.ndarray, points, color, width: float = 1.5, alpha: float = 0.8) -> None:
    for a, b in zip(points[:-1], points[1:]):
        brush_line(canvas, a, b, color, width=width, alpha=alpha)


def bricks(canvas: np.ndarray, base, mortar, rows: int = 5, cols: int = 3, seed: int = 0,
           jitter: float = 0.08, mortar_px: int = 2, highlight: float = 0.08, alternate: bool = True) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    base_col = rgb(base)
    mortar_col = rgb(mortar)
    canvas[:] = mortar_col[None, None, :]
    noise = rng.normal(0.0, 0.02, (h, w, 1)).astype(np.float32)
    canvas[:] = np.clip(canvas + noise, 0.0, 1.0)
    for r in range(rows):
        y0 = int(round(r * h / rows))
        y1 = int(round((r + 1) * h / rows))
        by0, by1 = y0 + mortar_px // 2, max(y0 + 1, y1 - mortar_px // 2)
        offset = 0.5 if (alternate and r % 2 == 1) else 0.0
        span = cols * 2
        for c in range(-1, span + 1):
            bx0 = int(round((c + offset) * w / cols))
            bx1 = int(round((c + 1 + offset) * w / cols))
            x0, x1 = max(0, bx0 + mortar_px), min(w, bx1 - (mortar_px if c < span else 0))
            if x1 <= x0:
                continue
            tint = 1.0 + float(rng.uniform(-jitter, jitter))
            block = np.clip(base_col * tint, 0.0, 1.0)
            bh = max(1, by1 - by0)
            grad = np.linspace(1.04, 0.95, bh, dtype=np.float32)[:, None, None]
            region = block[None, None, :] * grad
            region = np.clip(region + rng.normal(0.0, 0.018, (bh, x1 - x0, 1)).astype(np.float32), 0.0, 1.0)
            canvas[by0:by1, x0:x1] = region
            if by1 - by0 > 3:
                hi = np.clip(block * (1.0 + highlight), 0.0, 1.0)
                canvas[by0:by0 + 1, x0:x1] = hi
                canvas[by0 + 1:by0 + 2, x0:x1] = canvas[by0 + 1:by0 + 2, x0:x1] * 0.5 + hi * 0.5
            if by1 - by0 > 5:
                lo = np.clip(block * 0.82, 0.0, 1.0)
                canvas[by1 - 1:by1, x0:x1] = lo
                canvas[by0:by1, x1 - 1:x1] = np.clip(canvas[by0:by1, x1 - 1:x1] * 0.85, 0.0, 1.0)


def stripes(canvas: np.ndarray, color_a, color_b, period: int = 8, vertical: bool = True,
            duty: float = 0.5, seed: int = 0, noise: float = 0.015) -> None:
    h, w = canvas.shape[:2]
    a = rgb(color_a)
    b = rgb(color_b)
    gx, gy, _, _ = _grid(canvas)
    coord = gx if vertical else gy
    mask = ((coord * (w if vertical else h) / max(1, period)) % 1.0) < duty
    canvas[:] = np.where(mask[..., None], a[None, None, :], b[None, None, :]).astype(np.float32)
    if noise > 0:
        noise_grain(canvas, noise, seed)


def lamellar_rows(canvas: np.ndarray, base, edge, highlight, rows: int = 5, cols: int = 7,
                  seed: int = 0, noise: float = 0.02) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    base_col = rgb(base)
    edge_col = rgb(edge)
    hi_col = rgb(highlight)
    canvas[:] = base_col[None, None, :]
    rh = h / rows
    cw = w / cols
    for r in range(rows):
        y0 = int(round(r * rh))
        y1 = int(round((r + 1) * rh))
        offset = 0.5 if r % 2 == 1 else 0.0
        for c in range(-1, cols + 1):
            cx = ((c + 0.5 + offset) * cw)
            x0 = max(0, int(round(cx - cw * 0.5)))
            x1 = min(w, int(round(cx + cw * 0.5)))
            if x1 <= x0:
                continue
            tint = 1.0 + float(rng.uniform(-0.04, 0.04))
            bh = max(1, y1 - y0)
            tone = np.clip(base_col * tint, 0.0, 1.0)
            canvas[y0:y1, x0:x1] = tone[None, None, :]
            # Rounded overlapping scale edge across the lower part of the row.
            for yy in range(y0, y1):
                v = (yy - y0) / max(1, bh - 1)
                for xx in range(x0, x1):
                    u = ((xx - cx) / max(1e-3, cw * 0.5))
                    if abs(u) > 1.0:
                        continue
                    arc = 1.0 - math.sqrt(max(0.0, 1.0 - u * u))
                    edge_v = 1.0 - 0.28 * arc
                    if v > edge_v - 0.08 and v <= edge_v:
                        canvas[yy, xx] = edge_col
                    elif v <= 0.16 and u < 0.15:
                        canvas[yy, xx] = canvas[yy, xx] * 0.35 + hi_col * 0.65
            # Vertical shadow gap on right side of each scale.
            if x1 - 1 > x0:
                canvas[y0:y1, x1 - 1:x1] = np.clip(canvas[y0:y1, x1 - 1:x1] * 0.86, 0.0, 1.0)
        # Row separation shadow line.
        if y1 < h:
            canvas[max(0, y1 - 1):y1, :] = np.clip(canvas[max(0, y1 - 1):y1, :] * 0.78, 0.0, 1.0)
    if noise > 0:
        noise_grain(canvas, noise, seed + 11)


def roof_tiles(canvas: np.ndarray, base, ridge, shadow, rows: int = 9, cols: int = 7,
               seed: int = 0, noise: float = 0.025) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    base_col = rgb(base)
    ridge_col = rgb(ridge)
    shadow_col = rgb(shadow)
    canvas[:] = base_col[None, None, :]
    cw = w / cols
    rh = h / rows
    for c in range(cols):
        cx = (c + 0.5) * cw
        x0 = max(0, int(round(cx - cw * 0.5)))
        x1 = min(w, int(round(cx + cw * 0.5)))
        tint = 1.0 + float(rng.uniform(-0.05, 0.05))
        canvas[:, x0:x1] = np.clip(base_col * tint, 0.0, 1.0)[None, None, :]
        # Left highlight / right shadow cylindrical rib shading.
        if x1 - x0 > 4:
            canvas[:, x0:x0 + 2] = np.clip(canvas[:, x0:x0 + 2] * 0.55 + ridge_col * 0.45, 0.0, 1.0)
            canvas[:, x1 - 2:x1] = np.clip(canvas[:, x1 - 2:x1] * 0.72 + shadow_col * 0.28, 0.0, 1.0)
    for r in range(rows):
        y_base = (r + 0.78) * rh
        for c in range(cols):
            cx = (c + 0.5) * cw
            for xx in range(max(0, int(cx - cw * 0.5)), min(w, int(cx + cw * 0.5))):
                u = (xx - cx) / max(1e-3, cw * 0.5)
                yy = int(round(y_base + (1.0 - math.sqrt(max(0.0, 1.0 - u * u))) * rh * 0.16))
                for off in (0, 1):
                    y = yy + off
                    if 0 <= y < h:
                        col = shadow_col if off == 0 else np.clip(rgb(base) * 0.92, 0, 1)
                        canvas[y, xx] = canvas[y, xx] * 0.35 + col * 0.65
        if r == 0:
            top = min(h - 1, int(rh * 0.12))
            canvas[top:top + 2, :] = np.clip(canvas[top:top + 2, :] * 0.5 + ridge_col * 0.5, 0.0, 1.0)
    if noise > 0:
        noise_grain(canvas, noise, seed + 17)


def patina(canvas: np.ndarray, color, alpha: float = 0.18, seed: int = 0, blobs: int = 8, spread: float = 0.22) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    gx, gy, _, _ = _grid(canvas)
    mask = np.zeros((h, w), dtype=np.float32)
    for _ in range(blobs):
        cx, cy = rng.uniform(0.0, 1.0), rng.uniform(0.0, 1.0)
        s = float(rng.uniform(spread * 0.5, spread))
        strength = float(rng.uniform(0.5, 1.0))
        mask += strength * np.exp(-(((gx - cx) ** 2 + (gy - cy) ** 2) / (2 * s * s)))
    mask = np.clip(mask, 0.0, 1.0)
    _blend(canvas, mask, color, alpha)


def swirl(canvas: np.ndarray, center=(0.5, 0.5), radius: float = 0.34, color="#ffffff",
          turns: float = 2.4, width: float = 0.022, alpha: float = 0.65) -> None:
    h, w = canvas.shape[:2]
    gx, gy, _, _ = _grid(canvas)
    mask = np.zeros((h, w), dtype=np.float32)
    steps = 220
    w_norm = width
    for i in range(steps + 1):
        t = i / steps
        ang = t * turns * 2.0 * math.pi
        r = radius * t
        px = center[0] + r * math.cos(ang)
        py = center[1] + r * math.sin(ang)
        d2 = (gx - px) ** 2 + (gy - py) ** 2
        mask = np.maximum(mask, np.clip(1.0 - np.sqrt(d2) / w_norm, 0.0, 1.0))
    _blend(canvas, mask, color, alpha)


def polygon_mask(gx: np.ndarray, gy: np.ndarray, center, radius: float, sides: int, rotation: float = 0.0) -> np.ndarray:
    dx = gx - center[0]
    dy = gy - center[1]
    apothem = radius * math.cos(math.pi / sides)
    mask = np.ones_like(gx, dtype=bool)
    for i in range(sides):
        ang = rotation + (i + 0.5) * 2.0 * math.pi / sides
        nx, ny = math.cos(ang), math.sin(ang)
        mask &= (dx * nx + dy * ny) <= apothem
    return mask


def seal(canvas: np.ndarray, center=(0.5, 0.5), radius: float = 0.24, color="#f3d27a",
         bg=None, sides: int = 8, glyph_color=None, glyph: bool = True, alpha: float = 0.95) -> None:
    gx, gy, _, _ = _grid(canvas)
    outer = polygon_mask(gx, gy, center, radius, sides)
    if bg is not None:
        _blend(canvas, outer, bg, alpha)
    ring = outer & ~polygon_mask(gx, gy, center, radius * 0.80, sides)
    _blend(canvas, ring, color, alpha)
    if glyph:
        gc = glyph_color if glyph_color is not None else color
        inner = polygon_mask(gx, gy, center, radius * 0.68, sides)
        inner_ring = inner & ~polygon_mask(gx, gy, center, radius * 0.58, sides)
        _blend(canvas, inner_ring, gc, alpha * 0.8)
        # Vertical seal strokes and center lozenge.
        dx = (gx - center[0]) / radius
        dy = (gy - center[1]) / radius
        bar1 = inner & (np.abs(dx) < 0.10) & (np.abs(dy) < 0.45)
        bar2 = inner & (np.abs(dx - 0.20) < 0.055) & (np.abs(dy) < 0.30)
        bar3 = inner & (np.abs(dx + 0.20) < 0.055) & (np.abs(dy) < 0.30)
        diamonds = inner & ((np.abs(dx) + np.abs(dy)) < 0.20)
        for m in (bar1, bar2, bar3, diamonds):
            _blend(canvas, m, gc, alpha * 0.88)


def panel_grid(canvas: np.ndarray, base, line, cols: int = 3, rows: int = 4, seed: int = 0,
               stud_color=None, stud_px: int = 2, grain: float = 0.05) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    base_col = rgb(base)
    line_col = rgb(line)
    canvas[:] = base_col[None, None, :]
    wood_grain(canvas, base, line, seed=seed, vertical=True, grain=grain, overwrite=False)
    gap = 2
    for r in range(rows):
        y0 = int(round(r * h / rows))
        y1 = int(round((r + 1) * h / rows))
        for c in range(cols):
            x0 = int(round(c * w / cols))
            x1 = int(round((c + 1) * w / cols))
            inner = (x0 + gap, y0 + gap, x1 - gap, y1 - gap)
            if inner[2] - inner[0] < 3 or inner[3] - inner[1] < 3:
                continue
            ix0, iy0, ix1, iy1 = inner
            tone = np.clip(base_col * float(rng.uniform(0.88, 1.08)), 0.0, 1.0)
            canvas[iy0:iy1, ix0:ix1] = tone[None, None, :]
            canvas[iy0:iy0 + 1, ix0:ix1] = line_col
            canvas[iy1 - 1:iy1, ix0:ix1] = np.clip(tone * 0.72, 0.0, 1.0)
            canvas[iy0:iy1, ix0:ix0 + 1] = line_col
            canvas[iy0:iy1, ix1 - 1:ix1] = np.clip(tone * 0.78, 0.0, 1.0)
            if stud_color is not None:
                sc = rgb(stud_color)
                for sy in (iy0 + 3, (iy0 + iy1) // 2, iy1 - 4):
                    for sx in (ix0 + 3, ix1 - 4):
                        if 0 <= sy < h and 0 <= sx < w:
                            yy0, yy1 = max(0, sy - stud_px), min(h, sy + stud_px + 1)
                            xx0, xx1 = max(0, sx - stud_px), min(w, sx + stud_px + 1)
                            canvas[yy0:yy1, xx0:xx1] = sc


def wood_grain(canvas: np.ndarray, base, dark, seed: int = 0, vertical: bool = True,
               grain: float = 0.07, overwrite: bool = True) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    base_col = rgb(base)
    dark_col = rgb(dark)
    if overwrite:
        canvas[:] = base_col[None, None, :]
        noise_grain(canvas, grain * 0.35, seed)
    gx, gy, _, _ = _grid(canvas)
    coord_across = gx if vertical else gy
    coord_along = gy if vertical else gx
    mask = np.zeros((h, w), dtype=np.float32)
    for _ in range(14):
        offset = float(rng.uniform(0.0, 1.0))
        freq = float(rng.uniform(1.0, 4.0)) * 2 * math.pi
        phase = float(rng.uniform(0.0, 2 * math.pi))
        amp = float(rng.uniform(0.01, 0.035))
        width = float(rng.uniform(0.006, 0.018))
        line_pos = offset + amp * np.sin(coord_along * freq + phase)
        dist = np.abs(((coord_across - line_pos + 0.5) % 1.0) - 0.5)
        strength = float(rng.uniform(0.35, 0.9))
        mask = np.maximum(mask, np.clip(1.0 - dist / width, 0.0, 1.0) * strength)
    _blend(canvas, mask, dark_col, 0.42)


def veins(canvas: np.ndarray, color, count: int = 5, seed: int = 0, alpha: float = 0.35,
          vertical: bool = True, width: float = 2.0) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    col = rgb(color)
    for _ in range(count):
        start = (float(rng.uniform(0.05, 0.95)) * w, h - 1 if vertical else float(rng.uniform(0.05, 0.95)) * h)
        end = (float(rng.uniform(0.15, 0.85)) * w, 0 if vertical else start[1] + float(rng.uniform(-0.05, 0.05)) * h)
        if not vertical:
            start = (0, float(rng.uniform(0.05, 0.95)) * h)
            end = (w, start[1] + float(rng.uniform(-0.08, 0.08)) * h)
        mid = ((start[0] + end[0]) * 0.5 + float(rng.uniform(-0.05, 0.05)) * w,
               (start[1] + end[1]) * 0.5 + float(rng.uniform(-0.05, 0.05)) * h)
        brush_line(canvas, start, mid, col, width=width, alpha=alpha)
        brush_line(canvas, mid, end, col, width=width * 0.7, alpha=alpha * 0.85)
        for _b in range(2):
            t = float(rng.uniform(0.25, 0.75))
            bx = mid[0] + (end[0] - mid[0]) * t
            by = mid[1] + (end[1] - mid[1]) * t
            ex = bx + float(rng.uniform(-0.18, 0.18)) * w
            ey = by + float(rng.uniform(-0.10, 0.10)) * h
            brush_line(canvas, (bx, by), (ex, ey), col, width=max(1.0, width * 0.5), alpha=alpha * 0.75)


def strata(canvas: np.ndarray, colors, seed: int = 0, horizontal: bool = True, wobble: float = 0.05,
           noise: float = 0.03) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    gx, gy, _, _ = _grid(canvas)
    cols = [rgb(c) for c in colors]
    coord_across = gy if horizontal else gx
    coord_along = gx if horizontal else gy
    wave = np.zeros_like(coord_across)
    for k in range(2):
        freq = float(rng.uniform(1.0, 3.0)) * 2 * math.pi
        phase = float(rng.uniform(0.0, 2 * math.pi))
        wave += wobble * (0.6 if k == 0 else 0.3) * np.sin(coord_along * freq + phase)
    t = np.clip((coord_across + wave) % 1.0, 0.0, 0.999999)
    n = len(cols)
    layers = np.floor(t * n).astype(np.int32)
    palette = np.stack(cols)[layers]
    # Dark seam at each layer boundary.
    frac = t * n
    seam = (frac - np.floor(frac)) < 0.08
    palette = np.where(seam[..., None], palette * 0.72, palette)
    canvas[:] = np.clip(palette, 0.0, 1.0).astype(np.float32)
    if noise > 0:
        noise_grain(canvas, noise, seed + 5)


def crackle(canvas: np.ndarray, color, count: int = 12, seed: int = 0, alpha: float = 0.25,
            width: float = 1.0) -> None:
    h, w = canvas.shape[:2]
    rng = np.random.default_rng(seed)
    for _ in range(count):
        x = float(rng.uniform(0.05, 0.95)) * w
        y = float(rng.uniform(0.05, 0.95)) * h
        points = [(x, y)]
        for _seg in range(int(rng.integers(2, 5))):
            ang = float(rng.uniform(0, 2 * math.pi))
            length = float(rng.uniform(0.04, 0.12)) * min(w, h)
            x += math.cos(ang) * length
            y += math.sin(ang) * length
            points.append((x, y))
        brush_polyline(canvas, points, color, width=width, alpha=alpha)


def edge_frame(canvas: np.ndarray, color, width: int = 2, alpha: float = 0.35) -> None:
    col = rgb(color)
    w = max(1, width)
    a = alpha
    for sl in (np.s_[0:w, :], np.s_[-w:, :], np.s_[:, 0:w], np.s_[:, -w:]):
        canvas[sl] = canvas[sl] * (1 - a) + col * a


def scaled(canvas: np.ndarray, factor: float, offset: float = 0.0) -> None:
    canvas[:] = np.clip(canvas * factor + offset, 0.0, 1.0)


def save_png(image: np.ndarray, path: Path | str) -> None:
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    arr = np.clip(image * 255.0 + 0.5, 0, 255).astype(np.uint8)
    Image.fromarray(arr, mode="RGB").save(path, format="PNG", optimize=True)


class Atlas:
    """Uniform-grid texture atlas with deterministic cells and UV layout JSON."""

    def __init__(self, size: int, cells: dict[str, tuple[int, int]], cols: int = 8, rows: int = 8,
                 seed: int = 1, default_color=(0.08, 0.08, 0.09)):
        if size % cols != 0 or size % rows != 0:
            raise ValueError("Atlas size must be divisible by cols and rows.")
        self.size = size
        self.cols = cols
        self.rows = rows
        self.seed = seed
        self.cell_w = size // cols
        self.cell_h = size // rows
        self.cells = dict(cells)
        for name, (col, row) in self.cells.items():
            if not (0 <= col < cols and 0 <= row < rows):
                raise ValueError(f"Cell {name!r} at {(col, row)} is outside {cols}x{rows} grid.")
        self.image = np.zeros((size, size, 3), dtype=np.float32)
        self.image[:] = rgb(default_color)[None, None, :]
        rng = np.random.default_rng(seed)
        self.image[:] = np.clip(self.image + rng.normal(0.0, 0.015, self.image.shape).astype(np.float32), 0, 1)
        self._painted: set[str] = set()

    def blank_cell(self, color="#101010", noise: float = 0.015, seed: int = 0) -> np.ndarray:
        canvas = np.zeros((self.cell_h, self.cell_w, 3), dtype=np.float32)
        fill(canvas, color, noise=noise, seed=seed)
        return canvas

    def paint(self, name: str, painter, seed: int | None = None) -> np.ndarray:
        if name not in self.cells:
            raise KeyError(f"Unknown atlas cell {name!r}")
        cell_seed = self.seed + (seed if seed is not None else sum(ord(ch) for ch in name) + 101)
        canvas = self.blank_cell(seed=cell_seed)
        rng = np.random.default_rng(cell_seed)
        painter(canvas, rng)
        self.set_cell(name, canvas)
        return canvas

    def set_cell(self, name: str, canvas: np.ndarray) -> None:
        if name not in self.cells:
            raise KeyError(f"Unknown atlas cell {name!r}")
        if canvas.shape != (self.cell_h, self.cell_w, 3):
            raise ValueError(f"Cell canvas shape {canvas.shape} != {(self.cell_h, self.cell_w, 3)}")
        cell = np.clip(canvas.astype(np.float32).copy(), 0.0, 1.0)
        # Bleed-safe solid border (2px) using mean edge color to avoid neighbor bleed.
        border = 2
        edge = np.concatenate([
            cell[:border, :, :].reshape(-1, 3),
            cell[-border:, :, :].reshape(-1, 3),
            cell[:, :border, :].reshape(-1, 3),
            cell[:, -border:, :].reshape(-1, 3),
        ], axis=0)
        mean_edge = edge.mean(axis=0)
        cell[:border, :, :] = mean_edge
        cell[-border:, :, :] = mean_edge
        cell[:, :border, :] = mean_edge
        cell[:, -border:, :] = mean_edge
        col, row = self.cells[name]
        y0 = row * self.cell_h
        x0 = col * self.cell_w
        self.image[y0:y0 + self.cell_h, x0:x0 + self.cell_w] = cell
        self._painted.add(name)

    def layout(self, image_name: str = "atlas.png") -> dict:
        cells = {}
        for name in sorted(self.cells):
            col, row = self.cells[name]
            cells[name] = {
                "u0": round(col / self.cols, 6),
                "v0": round(1.0 - (row + 1) / self.rows, 6),
                "u1": round((col + 1) / self.cols, 6),
                "v1": round(1.0 - row / self.rows, 6),
            }
        return {
            "image": image_name,
            "size": [self.size, self.size],
            "columns": self.cols,
            "rows": self.rows,
            "cells": cells,
        }

    def save(self, out_dir: Path | str, image_name: str = "atlas.png", json_name: str = "atlas.json") -> None:
        out_dir = Path(out_dir)
        out_dir.mkdir(parents=True, exist_ok=True)
        save_png(self.image, out_dir / image_name)
        layout = self.layout(image_name=image_name)
        (out_dir / json_name).write_text(json.dumps(layout, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
