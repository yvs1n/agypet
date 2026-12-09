(() => {
  'use strict';

  // ---- 1. 1.55x Antigravity (30x27) & Gemini Sparkle (28x28) Pixel Mascot Engine ----
  const ARCH_MASK = [
    ".............####.............",
    "...........########...........",
    "..........##########..........",
    "..........##########..........",
    ".........############.........",
    ".........############.........",
    "........##############........",
    "........##############........",
    "........##############........",
    "........##############........",
    ".......################.......",
    ".......################.......",
    ".......################.......",
    "......##################......",
    "......#######....#######......",
    "......######......######......",
    ".....######........######.....",
    ".....#####..........#####.....",
    ".....####............####.....",
    "....#####............#####....",
    "....####..............####....",
    "...#####..............#####...",
    "...####................####...",
    "..####..................####..",
    ".####....................####.",
    "####......................####",
    "###........................###",
  ];

  // Alternating leg-hop masks for Idle click dance (30x27)
  const DANCE_LEFT_MASK = [
    ...ARCH_MASK.slice(0, 22),
    "...####................######.",
    "..####..................#####.",
    ".####.........................",
    "####..........................",
    "###...........................",
  ];

  const DANCE_RIGHT_MASK = [
    ...ARCH_MASK.slice(0, 22),
    ".######................####...",
    ".#####..................####..",
    ".........................####.",
    "..........................####",
    "...........................###",
  ];

  const COMPACT_MASK = [
    ...Array(6).fill(".............................."),
    ".........############.........",
    "........##############........",
    ".......################.......",
    ...Array(9).fill("......##################......"),
    ".......################.......",
    "........##############........",
    ".........############.........",
    ...Array(6).fill(".............................."),
  ];

  const GEMINI_MASK = [
    ".............##.............",
    ".............##.............",
    ".............##.............",
    "............####............",
    "............####............",
    "...........######...........",
    "..........########..........",
    "..........########..........",
    ".........##########.........",
    "........############........",
    "......################......",
    ".....##################.....",
    "...######################...",
    "############################",
    "############################",
    "...######################...",
    ".....##################.....",
    "......################......",
    "........############........",
    ".........##########.........",
    "..........########..........",
    "..........########..........",
    "...........######...........",
    "............####............",
    "............####............",
    ".............##.............",
    ".............##.............",
    ".............##.............",
  ];

  const GEMINI_DANCE_LEFT = [
    "............##..............",
    "............##..............",
    "............##..............",
    "...........####.............",
    "...........####.............",
    "..........######............",
    ".........########...........",
    ".........########...........",
    "........##########..........",
    ".......############.........",
    "......################......",
    ".....##################.....",
    "...######################...",
    "############################",
    "############################",
    "...######################...",
    ".....##################.....",
    "......################......",
    ".........############.......",
    "..........##########........",
    "...........########.........",
    "...........########.........",
    "............######..........",
    "............####............",
    "............####............",
    "..............##............",
    "..............##............",
    "..............##............",
  ];

  const GEMINI_DANCE_RIGHT = GEMINI_DANCE_LEFT.map((r) => [...r].reverse().join(''));

  const GEMINI_COMPACT = [
    ...Array(4).fill("............................"),
    ".............##.............",
    "............####............",
    "...........######...........",
    "..........########..........",
    ".........##########.........",
    "........############........",
    "......################......",
    ".....##################.....",
    "....####################....",
    "...######################...",
    "...######################...",
    "....####################....",
    ".....##################.....",
    "......################......",
    "........############........",
    ".........##########.........",
    "..........########..........",
    "...........######...........",
    "............####............",
    ".............##.............",
    ...Array(4).fill("............................"),
  ];

  const MOODS = [
    { id: "Typing", sub: "Agent or you typing", cat: "coding", trig: "prompt / stream" },
    { id: "Thinking", sub: "Planning steps", cat: "coding", trig: "planner" },
    { id: "Working", sub: "Editing files", cat: "coding", trig: "edit_file" },
    { id: "Terminal", sub: "Running command", cat: "coding", trig: "run_command" },
    { id: "Browsing", sub: "Live browser agent", cat: "coding", trig: "browser" },
    { id: "Delegating", sub: "Subagents & swarms", cat: "agent", trig: "invoke_subagent" },
    { id: "Reading", sub: "Scanning code", cat: "coding", trig: "read_file" },
    { id: "Searching", sub: "Looking up", cat: "coding", trig: "search_web" },
    { id: "Listening", sub: "Voice & dictation", cat: "voice", trig: "mic / headphones" },
    { id: "Speaking", sub: "Voice reply", cat: "voice", trig: "voice output" },
    { id: "Multitasking", sub: "2+ active sessions", cat: "agent", trig: "2+ sessions" },
    { id: "Background", sub: "Done, server active", cat: "agent", trig: "dev server" },
    { id: "Alert", sub: "Needs approval", cat: "rest", trig: "permission" },
    { id: "Question", sub: "Asking a choice", cat: "rest", trig: "ask_question" },
    { id: "Done", sub: "Task complete", cat: "agent", trig: "turn complete" },
    { id: "LowUsage", sub: "5h / weekly quota low", cat: "rest", trig: "quota low" },
    { id: "QuotaExhausted", sub: "Usage finished · reset timer", cat: "rest", trig: "limit reached" },
    { id: "Error", sub: "Step hit error", cat: "rest", trig: "tool failure" },
    { id: "Idle", sub: "At rest", cat: "rest", trig: "ready" },
    { id: "Sleeping", sub: "Quiet", cat: "rest", trig: "extended idle" },
  ];

  const MOOD_TONES = {
    Done: 'done',
    Background: 'done',
    Alert: 'alert',
    Question: 'alert',
    LowUsage: 'alert',
    QuotaExhausted: 'error',
    Error: 'error',
    Listening: 'voice',
    Speaking: 'voice',
    Delegating: 'agent',
    Multitasking: 'agent',
  };

  function gauss(u, v, mu, mv, su, sv) {
    const du = (u - mu) / su;
    const dv = (v - mv) / sv;
    return Math.exp(-0.5 * (du * du + dv * dv));
  }

  function lerpRgb(a, b, t) {
    const k = Math.max(0, Math.min(1, t));
    return [
      Math.round(a[0] + (b[0] - a[0]) * k),
      Math.round(a[1] + (b[1] - a[1]) * k),
      Math.round(a[2] + (b[2] - a[2]) * k),
    ];
  }

  function shiftLight(c, d) {
    if (d >= 0) {
      return [
        Math.min(255, Math.round(c[0] + (255 - c[0]) * d)),
        Math.min(255, Math.round(c[1] + (255 - c[1]) * d)),
        Math.min(255, Math.round(c[2] + (255 - c[2]) * d)),
      ];
    }
    const k = 1 + d;
    return [Math.max(0, Math.round(c[0] * k)), Math.max(0, Math.round(c[1] * k)), Math.max(0, Math.round(c[2] * k))];
  }

  function rgbCss(c) {
    return `rgb(${c[0]} ${c[1]} ${c[2]})`;
  }

  // Exact premultiplied SVG color field matched to Google-Antigravity-Icon-Full-Color.svg
  function officialPixelColor(u, v, compact, topEdge, innerArch) {
    if (compact) v = Math.max(0.04, Math.min(0.96, (v - 0.16) / 0.68));
    const svgBlue = [0x31, 0x86, 0xFF];
    let c = svgBlue;
    c = lerpRgb(c, [0x00, 0xC4, 0x62], Math.min(0.92, gauss(u, v, 0.24, 0.36, 0.14, 0.21) * 0.92));
    c = lerpRgb(c, [0xF8, 0xCE, 0x16], Math.min(0.92, gauss(u, v, 0.34, 0.14, 0.15, 0.15) * 0.88));
    c = lerpRgb(c, [0xFB, 0xBC, 0x04], Math.min(0.95, gauss(u, v, 0.45, 0.04, 0.14, 0.14) * 0.90));
    c = lerpRgb(c, [0xFC, 0x41, 0x3D], Math.min(0.96, gauss(u, v, 0.64, 0.16, 0.15, 0.22) * 0.96));
    c = lerpRgb(c, [0x6D, 0x8A, 0xF8], Math.min(0.70, gauss(u, v, 0.72, 0.44, 0.11, 0.15) * 0.68));
    c = lerpRgb(c, svgBlue, Math.min(0.75, gauss(u, v, 0.50, 0.72, 0.38, 0.26) * 0.65));
    if (topEdge && u < 0.6) c = shiftLight(c, 0.05);
    return rgbCss(c);
  }

  // Exact Google Gemini SVG color distribution (google-gemini.svg)
  function geminiPixelColor(u, v, compact, topEdge, sideEdge, bottomEdge) {
    if (compact) v = Math.max(0.06, Math.min(0.94, (v - 0.14) / 0.72));
    let c = lerpRgb([0x41, 0x93, 0xE8], [0x32, 0x87, 0xFE], Math.max(0, Math.min(1, (u - 0.45) / 0.45)));
    c = lerpRgb(c, [0xEC, 0x7A, 0x45], Math.min(1, gauss(u, v, 0.30, 0.32, 0.12, 0.13) * 0.85));
    c = lerpRgb(c, [0x7E, 0xCA, 0x58], Math.min(1, gauss(u, v, 0.30, 0.68, 0.12, 0.13) * 0.85));
    c = lerpRgb(c, [0xFA, 0x44, 0x41], Math.min(1, gauss(u, v, 0.46, 0.04, 0.19, 0.18) * 1.12));
    c = lerpRgb(c, [0xF8, 0xBF, 0x12], Math.min(1, gauss(u, v, 0.04, 0.50, 0.22, 0.18) * 1.14));
    c = lerpRgb(c, [0x12, 0xBA, 0x62], Math.min(1, gauss(u, v, 0.46, 0.96, 0.19, 0.18) * 1.12));
    if (topEdge && u > 0.52) c = shiftLight(c, 0.05);
    else if (bottomEdge && v > 0.85) c = shiftLight(c, -0.04);
    return rgbCss(c);
  }

  function darkPixelRgb(u, v, compact, topEdge, sideEdge, bottomEdge) {
    if (compact) v = Math.max(0.05, Math.min(0.95, (v - 0.16) / 0.68));
    let c = v < 0.45 ? lerpRgb([68, 68, 74], [44, 44, 49], v / 0.45) : lerpRgb([44, 44, 49], [24, 24, 27], (v - 0.45) / 0.55);
    c = shiftLight(c, gauss(u, v, 0.52, 0.16, 0.22, 0.20) * 0.14);
    if (topEdge) c = lerpRgb(c, [110, 110, 120], 0.58);
    else if (sideEdge) c = lerpRgb(c, [110, 110, 120], 0.34);
    else if (bottomEdge && v < 0.72) c = shiftLight(c, -0.18);
    return c;
  }

  function darkPixelColor(u, v, compact, topEdge, sideEdge, bottomEdge) {
    return rgbCss(darkPixelRgb(u, v, compact, topEdge, sideEdge, bottomEdge));
  }

  // Exact luminance-inverted Light Remake mirroring Dark skin
  function lightPixelColor(u, v, compact, topEdge, sideEdge, bottomEdge) {
    const d = darkPixelRgb(u, v, compact, topEdge, sideEdge, bottomEdge);
    return rgbCss([255 - d[0], 255 - d[1], 255 - d[2]]);
  }

  function bodyColorAt(skin, x, y) {
    const u = Math.max(0.0, Math.min(1.0, (x - 0.5) / 9.5));
    const v = Math.max(0.0, Math.min(1.0, y / 8.5));
    if (skin === 'dark') return darkPixelColor(u, v, false, false, true, false);
    if (skin === 'light') return lightPixelColor(u, v, false, false, true, false);
    if (skin === 'gemini') return geminiPixelColor(u, v, false, false, false, false);
    return officialPixelColor(u, v, false, false, false);
  }

  function buildMaskCache(skin, variant) {
    const compact = variant === 'compact';
    const isGem = skin === 'gemini';
    const mask = isGem
      ? (compact ? GEMINI_COMPACT : (variant === 'danceL' ? GEMINI_DANCE_LEFT : (variant === 'danceR' ? GEMINI_DANCE_RIGHT : GEMINI_MASK)))
      : (compact ? COMPACT_MASK : (variant === 'danceL' ? DANCE_LEFT_MASK : (variant === 'danceR' ? DANCE_RIGHT_MASK : ARCH_MASK)));
    const rows = mask.length;
    const cols = mask[0].length;
    const originX = isGem ? 1.0 : 0.5;
    const cellW = (isGem ? 9.0 : 10.0) / cols;
    const cellH = 9.0 / rows;
    const cells = [];
    for (let r = 0; r < rows; r++) {
      const row = mask[r];
      for (let c = 0; c < cols; c++) {
        if (row[c] !== '#') continue;
        const hasLeft = c > 0 && row[c - 1] === '#';
        const hasRight = c + 1 < cols && row[c + 1] === '#';
        const hasTop = r > 0 && mask[r - 1][c] === '#';
        const hasBottom = r + 1 < rows && mask[r + 1][c] === '#';
        const u = cols > 1 ? c / (cols - 1) : 0.5;
        const v = rows > 1 ? r / (rows - 1) : 0.5;
        const innerArch = !hasBottom && v >= 0.44 && v <= 0.72 && u >= 0.30 && u <= 0.70;
        const fill = skin === 'dark'
          ? darkPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
          : (skin === 'light'
            ? lightPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
            : (isGem
              ? geminiPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
              : officialPixelColor(u, v, compact, !hasTop, innerArch)));
        cells.push({ x: originX + c * cellW, y: r * cellH, w: cellW, h: cellH, fill });
      }
    }
    return cells;
  }

  const HEADPHONES_MASK = [
    ".......OOOOOOOO.......",
    "......O........O......",
    ".....O..........O.....",
    ".....O..........O.....",
    "....OC..........CO....",
    "...OAC..........CAO...",
    "...OAC..........CAO...",
    "...OAC..........CAO...",
    "...OAC..........CAO...",
    "....OC..........CO....",
  ];

  const NEW_YEARS_CAP_MASK = [
    "........RRRRR.........",
    ".....SSRRRRRRR........",
    "...PPSSRRRRRRRRR......",
    "..PPP..RRRRRRRRRR.....",
    "...P...RRRRRRRRRR.....",
    ".....WWWWWGGWWWWW.....",
    ".....FFFFFFFFFFFF.....",
  ];

  const GEMINI_NEW_YEARS_CAP_MASK = [
    ".........RRRR.........",
    ".......SSRRRRR........",
    ".....PPSSRRRRRR.......",
    "....PPP..RRRRRRR......",
    ".....P...RRRRRRR......",
    ".......WWWGGWWW.......",
    "......FFFFFFFFFF......",
  ];

  function sampleSnowFlake(index, tSec) {
    const h = Math.imul(index + 1, 2654435761) >>> 0;
    const r1 = (h & 0xFF) / 255;
    const r2 = ((h >>> 8) & 0xFF) / 255;
    const r3 = ((h >>> 16) & 0xFF) / 255;
    const bg = (index % 2) === 1;
    const star = !bg && (index === 0 || index === 8);
    const slot = (index + 0.5) / 16;
    const baseX = -2.8 + slot * 16.6 + (r1 - 0.5) * 0.9;
    const speed = bg ? (0.11 + r2 * 0.06) : (0.16 + r2 * 0.08);
    let progress = (tSec * speed + r3) % 1;
    if (progress < 0) progress += 1;
    const y = -3.2 + progress * 11.8;
    const sway = Math.sin(tSec * (1.2 + r1 * 0.9) + r2 * 6.28318) * (bg ? 0.45 : 0.68);
    const fadeIn = Math.min(1, progress / 0.16);
    const fadeOut = Math.min(1, (1 - progress) / 0.20);
    const env = Math.max(0, Math.min(fadeIn, fadeOut));
    return {
      x: baseX + sway,
      y,
      size: bg ? 0.28 : (star ? 0.36 : 0.38 + r1 * 0.08),
      alpha: env * (bg ? 0.50 : 0.88),
      bg,
      star
    };
  }

  const CACHE = {
    classic: {
      normal: buildMaskCache('classic', 'normal'),
      compact: buildMaskCache('classic', 'compact'),
      danceL: buildMaskCache('classic', 'danceL'),
      danceR: buildMaskCache('classic', 'danceR'),
    },
    dark: {
      normal: buildMaskCache('dark', 'normal'),
      compact: buildMaskCache('dark', 'compact'),
      danceL: buildMaskCache('dark', 'danceL'),
      danceR: buildMaskCache('dark', 'danceR'),
    },
    light: {
      normal: buildMaskCache('light', 'normal'),
      compact: buildMaskCache('light', 'compact'),
      danceL: buildMaskCache('light', 'danceL'),
      danceR: buildMaskCache('light', 'danceR'),
    },
    gemini: {
      normal: buildMaskCache('gemini', 'normal'),
      compact: buildMaskCache('gemini', 'compact'),
      danceL: buildMaskCache('gemini', 'danceL'),
      danceR: buildMaskCache('gemini', 'danceR'),
    },
  };

  function setupHiDpiCanvas(canvas) {
    const logicalW = parseInt(canvas.getAttribute('width'), 10) || canvas.width;
    const logicalH = parseInt(canvas.getAttribute('height'), 10) || canvas.height;
    const dpr = Math.min(3, Math.max(1, window.devicePixelRatio || 1));
    canvas.style.width = `${logicalW}px`;
    canvas.style.height = `${logicalH}px`;
    canvas.width = Math.round(logicalW * dpr);
    canvas.height = Math.round(logicalH * dpr);
    const ctx = canvas.getContext('2d');
    ctx.imageSmoothingEnabled = false;
    return { ctx, w: logicalW, h: logicalH, dpr };
  }

  function drawMascot(ctx, w, h, px, skin, mood, tick, state = 0, dpr = 1, orbCount = 3, lookX = 0, lookY = 0) {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, Math.round(w * dpr), Math.round(h * dpr));
    const safeSkin = (skin === 'dark' || skin === 'light' || skin === 'gemini') ? skin : 'classic';
    const isDark = safeSkin === 'dark';
    const isLight = safeSkin === 'light';
    const isGemini = safeSkin === 'gemini';
    const compact = mood === 'Sleeping';
    const isIdle = mood === 'Idle';
    const hurt = !compact && (typeof state === 'object' ? (state.hurt > 0) : state > 0);
    const hurtT = !compact ? (typeof state === 'object' ? (state.hurt || 0) : (state || 0)) : 0;
    const pressed = !compact && !hurt && typeof state === 'object' && (state.press > 0);
    const pressT = pressed ? (state.press || 0) : 0;
    const dancing = isIdle && typeof state === 'object' && (state.dance > 0) && !hurt;

    const centerY = !!(state && typeof state === 'object' && state.centerY);
    const oyOffset = (state && typeof state === 'object' && typeof state.oyOffset === 'number') ? state.oyOffset : 0;
    const shiftLeftProp = (mood === 'Working' || mood === 'Terminal') ? 1.4 * px : 0;
    const ox = (w - 11 * px) * 0.5 + shiftLeftProp;
    const oy = (h - 9 * px) * 0.5 + (centerY ? 0 : 1.3 * px) + oyOffset;

    const hopStep = Math.floor(tick / 3) % 4;
    const danceBob = dancing ? ((hopStep === 1 || hopStep === 3) ? -0.48 * px : -0.1 * px) : 0;
    const doneHop = mood === 'Done' ? -Math.round(Math.abs(Math.sin(tick * 0.45)) * 1.1) * px : 0;
    const lowDip = mood === 'LowUsage' && (tick % 16 >= 8) ? 0.14 * px : 0;
    const baseBob = dancing ? danceBob : (doneHop !== 0 ? doneHop : lowDip);
    const wiggles = mood === 'Alert' || mood === 'Question' || mood === 'Error';
    const bobY = baseBob;
    const danceShift = dancing ? (hopStep === 0 ? -0.18 * px : (hopStep === 2 ? 0.18 * px : 0)) : 0;
    const wigX = hurt && hurtT >= 5 ? ((hurtT % 2 === 0 ? -0.26 : 0.26) * px)
      : (mood === 'Error' && tick % 6 < 2) ? ((tick % 2 === 0 ? -0.4 : 0.4) * px)
      : (wiggles && tick % 12 < 4 ? (tick % 2 === 0 ? -px * 0.4 : px * 0.4) : danceShift);

    let spriteSx = 1.0, spriteSy = 1.0;
    if (hurt) {
      spriteSx = hurtT >= 6 ? 1.07 : (hurtT >= 4 ? 0.98 : (hurtT >= 2 ? 1.02 : 1.0));
      spriteSy = hurtT >= 6 ? 0.90 : (hurtT >= 4 ? 1.03 : (hurtT >= 2 ? 0.98 : 1.0));
    } else if (pressed) {
      spriteSx = pressT >= 5 ? 1.07 : (pressT === 4 ? 0.97 : (pressT >= 2 ? 1.02 : 1.0));
      spriteSy = pressT >= 5 ? 0.89 : (pressT === 4 ? 1.05 : (pressT >= 2 ? 0.98 : 1.0));
    } else if (mood === 'QuotaExhausted') {
      spriteSx = 1.04;
      spriteSy = 0.90;
    }

    // Edge-to-edge physical pixel rounding guarantees zero transparent 1px seams through any mascot!
    const dot = (fill, x, y, dw = 1, dh = 1, inSprite = true, alpha = 1) => {
      if (alpha <= 0.02) return;
      ctx.save();
      if (alpha < 0.999) ctx.globalAlpha = alpha;
      ctx.fillStyle = fill;
      const rx = inSprite ? 5.5 + (x - 5.5) * spriteSx : x;
      const ry = inSprite ? 9.0 + (y - 9.0) * spriteSy : y;
      const rw = inSprite ? dw * spriteSx : dw;
      const rh = inSprite ? dh * spriteSy : dh;
      const bx = ox + (inSprite ? wigX : 0) + rx * px;
      const by = oy + (inSprite ? bobY : 0) + ry * px;
      const x1 = Math.round(bx * dpr);
      const y1 = Math.round(by * dpr);
      const x2 = Math.round((bx + rw * px) * dpr);
      const y2 = Math.round((by + rh * px) * dpr);
      ctx.fillRect(x1, y1, Math.max(1, x2 - x1), Math.max(1, y2 - y1));
      ctx.restore();
    };

    const shape = (fill, x, y, rows, inSprite = false) => {
      for (let r = 0; r < rows.length; r++) {
        for (let c = 0; c < rows[r].length; c++) {
          if (rows[r][c] === '#') dot(fill, x + c, y + r, 1, 1, inSprite);
        }
      }
    };

    const eyeMain = isLight ? '#0B1220' : '#F8FAFC';
    const eyePupil = isLight ? '#F8FAFC' : '#0B1220';
    const gemShiftY = isGemini ? 0.55 : 0;
    const isMono = isDark || isLight;
    const mWhite = isLight ? '#0B0B0A' : '#F4F4F5';
    const mSilver = isLight ? '#5E5E55' : '#A1A1AA';
    const mDim = isLight ? '#ADADA4' : '#52525B';
    const mCase = isLight ? '#D8D8D5' : '#27272A';
    const mScreen = isLight ? '#E7E7E4' : '#18181B';
    const armLU = bodyColorAt(safeSkin, 1.5, 4.8);
    const armLL = bodyColorAt(safeSkin, 1.1, 5.4);
    const armRU = bodyColorAt(safeSkin, 9.0, 4.8);
    const armRL = bodyColorAt(safeSkin, 9.4, 5.4);
    const armRaisedL = bodyColorAt(safeSkin, 2.0, 3.7);
    const armRaisedR = bodyColorAt(safeSkin, 9.0, 3.7);

    const capOn = !!(state && state.cap);
    const snowOn = !!(state && state.snow);
    const tSec = tick * 0.08;
    if (snowOn) {
      for (let i = 0; i < 16; i++) {
        const f = sampleSnowFlake(i, tSec);
        if (!f.bg || f.alpha <= 0.02) continue;
        const bCol = isLight ? '#94A3B8' : (isDark ? '#52525B' : '#94A3B8');
        dot(bCol, f.x, f.y, f.size, f.size, false, f.alpha);
      }
    }

    const maskKey = compact ? 'compact' : (dancing && hopStep === 0 ? 'danceL' : (dancing && hopStep === 2 ? 'danceR' : 'normal'));
    const cells = CACHE[safeSkin][maskKey];
    for (let i = 0; i < cells.length; i++) {
      const cell = cells[i];
      dot(cell.fill, cell.x, cell.y, cell.w, cell.h, true);
    }

    const closed = !hurt && (tick % 58 >= 56);
    const allowLowOverlay =
      mood === 'Idle' || mood === 'Listening' || mood === 'Thinking' || mood === 'Speaking' ||
      mood === 'Typing' || mood === 'Searching' || mood === 'Reading' || mood === 'Working' ||
      mood === 'Terminal' || mood === 'Browsing' || mood === 'Delegating' || mood === 'Multitasking';
    const lowUsageFace = !hurt && !!(state && state.lowUsage) && allowLowOverlay;
    const faceBlocked = hurt || lowUsageFace;
    if (mood === 'Idle') {
      if (dancing) {
        const leftHigh = hopStep === 0 || hopStep === 1;
        dot(leftHigh ? armRaisedL : armLU, leftHigh ? 1.1 : 1.5, leftHigh ? 3.8 : 4.8, 0.5, 1.0);
        if (!leftHigh) dot(armLL, 1.1, 5.4, 0.5, 0.5);
        const rightHigh = hopStep === 2 || hopStep === 3;
        dot(rightHigh ? armRaisedR : armRU, rightHigh ? 9.4 : 9.0, rightHigh ? 3.8 : 4.8, 0.5, 1.0);
        if (!rightHigh) dot(armRL, 9.4, 5.4, 0.5, 0.5);
      }
    } else if (mood === 'Listening' || mood === 'Speaking' || mood === 'Searching' || mood === 'Browsing' || mood === 'Background') {
      dot(armLU, 1.5, 4.8, 0.5, 1.0); dot(armLL, 1.1, 5.4, 0.5, 0.5);
      dot(armRU, 9.0, 4.8, 0.5, 1.0); dot(armRL, 9.4, 5.4, 0.5, 0.5);
    }

    const clampUnit = (v) => Math.max(-1, Math.min(1, v));
    const drawPupilDot = (ex, ey, ew, eh, gx, gy, pSize, padX, padY, pupilFill) => {
      const tx = Math.max(0, (ew - pSize) * 0.5 - padX);
      const ty = Math.max(0, (eh - pSize) * 0.5 - padY);
      const pxOff = (ew - pSize) * 0.5 + clampUnit(gx) * tx;
      const pyOff = (eh - pSize) * 0.5 + clampUnit(gy) * ty;
      dot(pupilFill, ex + pxOff, ey + pyOff, pSize, pSize);
    };

    const drawEyes = (lx, ly, rx, ry, isClosed, gx = 0, gy = 0, shortH = false) => {
      if (isClosed) {
        dot(eyeMain, lx, ly + gemShiftY + 0.36, 0.80, 0.32);
        dot(eyeMain, rx, ry + gemShiftY + 0.36, 0.80, 0.32);
        return;
      }
      const ew = 0.80;
      const eh = shortH ? 0.49 : 0.82;
      const pSize = shortH ? 0.25 : 0.32;
      const padY = shortH ? 0.04 : 0.05;
      dot(eyeMain, lx, ly + gemShiftY, ew, eh);
      dot(eyeMain, rx, ry + gemShiftY, ew, eh);
      drawPupilDot(lx, ly + gemShiftY, ew, eh, gx, gy, pSize, 0.05, padY, eyePupil);
      drawPupilDot(rx, ry + gemShiftY, ew, eh, gx, gy, pSize, 0.05, padY, eyePupil);
    };

    const drawHappyEyes = () => {
      dot(eyeMain, 3.75, 3.4 + gemShiftY, 0.36, 0.36); dot(eyeMain, 4.10, 3.04 + gemShiftY, 0.45, 0.36); dot(eyeMain, 4.55, 3.4 + gemShiftY, 0.36, 0.36);
      dot(eyeMain, 6.05, 3.4 + gemShiftY, 0.36, 0.36); dot(eyeMain, 6.40, 3.04 + gemShiftY, 0.45, 0.36); dot(eyeMain, 6.85, 3.4 + gemShiftY, 0.36, 0.36);
    };

    switch (mood) {
      case 'Idle':
        if (!faceBlocked) drawEyes(3.9, 3.2, 6.3, 3.2, closed, lookX, lookY);
      const drawEighthNote = (fill, x, y) => {
        dot(fill, x, y, 0.38, 1.25, false);
        dot(fill, x + 0.38, y, 0.55, 0.4, false);
        dot(fill, x - 0.32, y + 1.0, 0.72, 0.46, false);
      };
      if (dancing) {
        const nt = Math.floor(tick / 3) % 4;
        drawEighthNote(isMono ? mWhite : '#F8C618', 0.65, 0.9 - nt * 0.3);
        drawEighthNote(isMono ? mSilver : '#38BDF8', 9.25, 0.5 - ((nt + 2) % 4) * 0.3);
      } else if (tick % 24 < 14) {
          dot(isMono ? mWhite : '#FFF6D6', 8.9, 1.3, 0.5, 0.5, false);
          if (tick % 24 < 9) {
            const rCol = isMono ? mSilver : '#E2E8F0';
            dot(rCol, 8.4, 1.3, 0.5, 0.5, false); dot(rCol, 9.4, 1.3, 0.5, 0.5, false);
            dot(rCol, 8.9, 0.8, 0.5, 0.5, false); dot(rCol, 8.9, 1.8, 0.5, 0.5, false);
          }
        }
        break;
      case 'Sleeping':
        if (!faceBlocked) { dot(eyeMain, 4.0, 4.3 + gemShiftY, 0.80, 0.32); dot(eyeMain, 6.2, 4.3 + gemShiftY, 0.80, 0.32); }
        if ((Math.floor(tick / 10) % 4) >= 1) shape(isMono ? mDim : '#64748B', 8.6, -1.1, ["###", "..#", ".#.", "###"]);
        if ((Math.floor(tick / 10) % 4) >= 2) shape(isMono ? mWhite : '#38BDF8', 11.4, -2.5, ["####", "..#.", ".#..", "####"]);
        break;
      case 'Listening':
        if (!faceBlocked) drawEyes(3.9, 3.1, 6.3, 3.1, false, lookX * 0.65, lookY * 0.55);
        for (let i = 0; i <= Math.floor(tick / 3) % 3; i++) {
          const wh = 3.6 - i * 0.85, wt = 4.5 - wh / 2;
          const wc = i === (Math.floor(tick / 3) % 3) ? (isMono ? mWhite : '#38BDF8') : (isMono ? mSilver : '#1E78FF');
          dot(wc, -0.4 - i * 0.95, wt, 0.75, wh, false);
          dot(wc, 10.6 + i * 0.95, wt, 0.75, wh, false);
        }
        break;
      case 'Thinking': {
        if (!faceBlocked) {
          dot(eyeMain, 3.95, 2.80 + gemShiftY, 0.78, 0.54);
          dot(eyeMain, 6.25, 2.80 + gemShiftY, 0.78, 0.76);
          const tg = Math.sin(tick * 0.08) * 0.78;
          drawPupilDot(3.95, 2.80 + gemShiftY, 0.78, 0.54, tg, -0.72, 0.27, 0.05, 0.04, eyePupil);
          drawPupilDot(6.25, 2.80 + gemShiftY, 0.78, 0.76, tg, -0.72, 0.30, 0.05, 0.05, eyePupil);
        }
        dot(armLU, 1.5, 4.8, 0.5, 1.0); dot(armLL, 1.1, 5.4, 0.5, 0.5);
        dot(bodyColorAt(safeSkin, 8.5, 4.6), 8.6, 4.6, 0.55, 0.85); dot(bodyColorAt(safeSkin, 8.5, 4.2), 7.6, 4.2, 1.05, 0.5);
        const rim = isMono ? mSilver : '#1E78FF';
        const bg = isMono ? mCase : '#0F172A';
        dot(rim, 8.4, 0.6, 0.5, 0.5, false);
        dot(rim, 9.1, -0.2, 0.75, 0.75, false);
        dot(rim, 8.7, -2.6, 4.8, 2.2, false);
        dot(bg, 9.1, -2.25, 4.0, 1.5, false);
        const pulse = Math.floor(tick / 3) % 3;
        const sparks = isMono ? [mWhite, mSilver, mWhite] : ['#F8C618', '#4EC446', '#38BDF8'];
        for (let d = 0; d < 3; d++) {
          const lit = d === pulse;
          dot(lit ? sparks[d] : (isMono ? mDim : '#64748B'), 9.6 + d * 1.15, lit ? -1.85 : -1.65, 0.7, 0.7, false);
        }
        break;
      }
      case 'Speaking':
        if (!faceBlocked) {
          drawEyes(3.9, 3.1, 6.3, 3.1, closed, Math.sin(tick * 0.14) * 0.5, -0.18 * Math.abs(Math.sin(tick * 0.09)));
        }
        if (!hurt) {
          const wideMouth = tick % 4 < 2;
          dot(eyeMain, wideMouth ? 5.12 : 5.19, (wideMouth ? 4.24 : 4.34) + gemShiftY, wideMouth ? 0.86 : 0.72, wideMouth ? 0.42 : 0.24);
        }
        if ((Math.floor(tick / 3) % 4) >= 1) dot(isMono ? mWhite : '#F8FAFC', 10.3, 3.8, 0.9, 0.9, false);
        if ((Math.floor(tick / 3) % 4) >= 2) dot(isMono ? mSilver : '#38BDF8', 11.4, 2.9, 0.9, 0.9, false);
        if ((Math.floor(tick / 3) % 4) >= 3) dot(isMono ? mDim : '#38BDF8', 12.5, 2.0, 0.9, 0.9, false);
        break;
      case 'Typing': {
        if (!faceBlocked) drawEyes(3.9, 3.3, 6.3, 3.3, closed, Math.sin(tick * 0.15) * 0.55, 0.35);
        dot(isMono ? mCase : '#3F4A5C', 1.4, 6.2, 8.2, 1.4);
        const tap = Math.floor(tick / 2) % 4;
        for (let i = 0; i < 4; i++) {
          const down = i === tap;
          dot(down ? (isMono ? mWhite : '#38BDF8') : (isMono ? mSilver : '#E2E8F0'), 2.1 + i * 1.8, down ? 6.65 : 6.45, 1.1, 0.55);
        }
        const leftDown = tick % 4 < 2;
        dot(bodyColorAt(safeSkin, 2.0, leftDown ? 5.3 : 4.8), 1.6, leftDown ? 5.3 : 4.8, 0.65, 0.9);
        dot(bodyColorAt(safeSkin, 9.0, leftDown ? 4.8 : 5.3), 8.7, leftDown ? 4.8 : 5.3, 0.65, 0.9);
        dot(isMono ? mCase : '#0F172A', 8.7, -0.9, 4.2, 2.0, false);
        for (let d = 0; d < 3; d++) {
          const lift = ((Math.floor(tick / 3) + d) % 3 === 0) ? -0.3 : 0;
          const dc = d === 0 ? (isMono ? mWhite : '#F8C618') : (d === 1 ? (isMono ? mSilver : '#4EC446') : (isMono ? mWhite : '#38BDF8'));
          dot(dc, 9.35 + d * 1.15, -0.18 + lift, 0.62, 0.62, false);
        }
        break;
      }
      case 'Searching': {
        if (!faceBlocked) drawEyes(3.9, 3.2, 6.3, 3.2, false, Math.sin(tick * 0.14) * 0.9, -0.35);
        const gx = 3.5 + Math.round(Math.sin(tick * 0.14) * 2.8);
        shape(isMono ? mWhite : '#38BDF8', gx, -2.4, [".###.", "#...#", "#...#", ".###."]);
        dot(isMono ? mSilver : '#1E78FF', gx + 4, 1.4, 0.9, 0.9, false);
        dot(isMono ? mSilver : '#1E78FF', gx + 5, 2.3, 0.9, 0.9, false);
        if (tick % 8 < 4) dot(isMono ? mSilver : '#F8FAFC', gx + 2, -0.9, 0.9, 0.9, false);
        break;
      }
      case 'Reading': {
        const readSweep = -0.85 + ((tick % 16) / 15) * 1.7;
        if (!faceBlocked) drawEyes(3.9, 3.1, 6.3, 3.1, false, readSweep, 0.65, true);
        const bx = 0.25, by = 4.25;
        const cover = isMono ? mDim : '#3F4A5C';
        const page = isMono ? mScreen : '#F8FAFC';
        const pageShade = isMono ? mCase : '#E2E8F0';
        const spine = isMono ? mWhite : '#1E78FF';
        const ink = isMono ? mSilver : '#94A3B8';
        const activeInk = isMono ? mWhite : '#1E78FF';
        const ribbon = isMono ? mWhite : '#EF443A';
        dot(cover, bx, by + 0.15, 5.15, 3.35);
        dot(cover, bx + 5.35, by + 0.15, 5.15, 3.35);
        dot(cover, bx + 4.75, by + 0.35, 1.0, 3.25);
        dot(pageShade, bx + 0.45, by + 0.05, 4.45, 0.28);
        dot(pageShade, bx + 5.60, by + 0.05, 4.45, 0.28);
        dot(page, bx + 0.45, by + 0.25, 4.35, 2.95);
        dot(page, bx + 5.70, by + 0.25, 4.35, 2.95);
        dot(spine, bx + 4.95, by + 0.20, 0.60, 3.10);
        dot(ribbon, bx + 5.05, by + 3.30, 0.42, 0.78 + Math.sin(tick * 0.2) * 0.08);
        const activeLine = Math.floor(tick / 4) % 6;
        for (let r = 0; r < 3; r++) {
          const ly = by + 0.75 + r * 0.75;
          dot(activeLine === r ? activeInk : ink, bx + 0.95, ly, r === 2 ? 2.4 : 3.2, 0.30);
          dot(activeLine === r + 3 ? activeInk : ink, bx + 6.20, ly, r === 2 ? 2.5 : 3.2, 0.30);
        }
        dot(armLU, bx - 0.15, by + 1.05, 0.68, 1.25);
        dot(armRU, bx + 9.97, by + 1.05, 0.68, 1.25);
        const flipCycle = (tick * 0.04) % 1.0;
        if (flipCycle < 0.38) {
          const fp = flipCycle / 0.38;
          const leafX = bx + 8.3 - fp * 6.2;
          const leafLift = Math.sin(fp * Math.PI) * 1.05;
          dot(isMono ? mWhite : '#F8FAFC', leafX, by + 0.15 - leafLift, 0.85, 2.85);
          dot(ink, leafX + 0.2, by + 0.95 - leafLift, 0.45, 0.28);
        }
        break;
      }
      case 'Working': {
        if (!faceBlocked) {
          drawEyes(3.65, 3.45, 5.95, 3.45, false, -0.72 + Math.sin(tick * 0.22) * 0.28, Math.sin(tick * 0.11) * 0.45, true);
        }
        const ox = -4.2;
        const wTyping = (tick % 90) < 72;
        dot(isMono ? mSilver : '#94A3B8', ox, 1.8, 5.2, 6.2, false);
        dot(isMono ? mScreen : '#E2E8F0', ox + 0.85, 2.5, 3.5, 4.5, false);
        dot(isMono ? mCase : '#3F4A5C', ox, 8.0, 6.4, 0.9, false);
        const written = Math.floor(tick / 5);
        const codeCols = isMono ? [mWhite, mSilver, mDim, mWhite] : ['#1E78FF', '#EF443A', '#4EC446', '#F8C618'];
        for (let row = 0; row < 4; row++) {
          const line = written - 3 + row;
          if (line < 0) continue;
          const seed = line * 7 + 3;
          const indent = seed % 3 === 0 ? 1 : 0;
          let lw = Math.min(1 + (seed % 3.5), 3.5 - indent);
          if (row === 3 && wTyping) lw = Math.min(lw, 1 + ((tick % 4) % Math.max(1, Math.floor(lw))));
          dot(codeCols[seed % codeCols.length], ox + 1.0 + indent * 0.8, 2.8 + row * 0.95, lw, 0.45, false);
        }
        if (wTyping && tick % 8 < 4) dot(isMono ? mWhite : '#38BDF8', ox + 1.2, 6.3, 0.45, 0.45, false);
        const tap = Math.floor(tick / 2) % 2;
        dot(armLU, 0.4, 5.0, 2.0, 0.9, false);
        dot(armLL, 0.4, 5.9, 0.9, (wTyping && tap === 0) ? 1.8 : 0.9, false);
        dot(armLL, 1.4, 5.9, 0.9, (wTyping && tap === 1) ? 1.8 : 0.9, false);
        break;
      }
      case 'Terminal': {
        if (!faceBlocked) {
          drawEyes(3.65, 3.45, 5.95, 3.45, false, -0.72 + Math.sin(tick * 0.22) * 0.28, Math.sin(tick * 0.11) * 0.45, true);
        }
        const tx = -4.3;
        dot(isMono ? mSilver : '#3F4A5C', tx, 1.7, 5.4, 6.4, false);
        dot(isMono ? mScreen : '#18181B', tx + 0.45, 2.2, 4.5, 5.4, false);
        dot(isMono ? mWhite : '#EF443A', tx + 0.75, 2.45, 0.45, 0.45, false);
        dot(isMono ? mSilver : '#F8C618', tx + 1.4, 2.45, 0.45, 0.45, false);
        dot(isMono ? mDim : '#4EC446', tx + 2.05, 2.45, 0.45, 0.45, false);
        const prompt = isMono ? mWhite : '#4EC446';
        const tWritten = Math.floor(tick / 5);
        const tCols = isMono ? [mWhite, mSilver, mDim, mWhite] : [prompt, '#E2E8F0', '#38BDF8', '#F8C618'];
        for (let row = 0; row < 4; row++) {
          const line = tWritten - 3 + row;
          if (line < 0) continue;
          const seed = line * 5 + 7;
          const isCmd = seed % 3 === 0;
          const ry = 3.25 + row * 0.95;
          if (isCmd) dot(prompt, tx + 0.75, ry + 0.05, 0.36, 0.36, false);
          const sx = isCmd ? (tx + 1.35) : (tx + 0.85);
          let w = Math.min(1.0 + (seed % 4) * 0.65, isCmd ? 2.9 : 3.4);
          if (row === 3) w = Math.max(0.45, w * Math.min(1, ((tick % 5) / 3.5)));
          dot(tCols[seed % tCols.length], sx, ry, w, 0.42, false);
        }
        if (tick % 6 < 3) dot(prompt, tx + 3.9, 6.25, 0.52, 0.52, false);
        const tapT = Math.floor(tick / 2) % 2;
        dot(armLU, 0.5, 5.0, 1.8, 0.85, false);
        dot(armLL, 0.5, 5.85, 0.8, tapT === 0 ? 1.55 : 0.85, false);
        dot(armLL, 1.45, 5.85, 0.8, tapT === 1 ? 1.55 : 0.85, false);
        break;
      }
      case 'Browsing': {
        if (!faceBlocked) drawEyes(3.9, 3.1, 6.3, 3.1, false, 0.25 + Math.sin(tick * 0.16) * 0.65, -0.3 + Math.cos(tick * 0.22) * 0.3);
        shape(isMono ? mWhite : '#38BDF8', 8.6, -1.0, [".###.", "#...#", "#...#", ".###."]);
        dot(isMono ? mSilver : '#1E78FF', 9.6, 0.5, 3, 0.45, false);
        const sw = 1.2 + Math.round(Math.sin(tick * 0.25) * 0.9);
        dot(isMono ? mWhite : '#F8C618', 8.6 + sw, -0.5, 0.65, 3.0, false);
        break;
      }
      case 'Multitasking': {
        if (!faceBlocked) drawEyes(3.9, 3.1, 6.3, 3.1, false, Math.sin(tick * 0.32), -0.75 + Math.cos(tick * 0.32) * 0.25);
        const ph = tick % 6 < 3;
        dot(bodyColorAt(safeSkin, 2.0, ph ? 3.5 : 4.2), 1.0, ph ? 3.5 : 4.2, 0.55, 1.0); dot(bodyColorAt(safeSkin, 2.0, 4.4), 1.5, 4.4, 0.5, 0.6);
        dot(bodyColorAt(safeSkin, 9.0, ph ? 4.2 : 3.5), 9.45, ph ? 4.2 : 3.5, 0.55, 1.0); dot(bodyColorAt(safeSkin, 9.0, 4.4), 8.95, 4.4, 0.5, 0.6);
        const orbs = isMono ? [mWhite, mSilver] : ['#F8C618', '#4EC446', '#38BDF8', '#7B61EC', '#EF443A', '#1E78FF', '#1FA8D8', '#F8FAFC'];
        const nOrbs = Math.max(2, Math.min(8, orbCount || 3));
        const orbSize = nOrbs >= 6 ? 0.9 : 1.05;
        for (let i = 0; i < nOrbs; i++) {
          const a = tick * 0.24 + i * ((Math.PI * 2) / nOrbs);
          dot(orbs[i % orbs.length], 5.1 + Math.cos(a) * 3.9, -0.4 + Math.sin(a) * 1.55, orbSize, orbSize, false);
          const pa = a - 0.36;
          dot(isMono ? mDim : '#94A3B8', 5.2 + Math.cos(pa) * 3.9, -0.32 + Math.sin(pa) * 1.55, 0.45, 0.45, false);
        }
        break;
      }
      case 'Background': {
        if (!faceBlocked) drawHappyEyes();
        const beat = tick % 10 < 5;
        dot(isMono ? mCase : '#0F172A', 9.0, 0.6, 3.8, 4.6, false);
        dot(isMono ? mDim : '#3F4A5C', 9.35, 1.0, 3.1, 1.5, false);
        dot(isMono ? mDim : '#3F4A5C', 9.35, 3.1, 3.1, 1.5, false);
        dot(beat ? (isMono ? mWhite : '#4EC446') : (isMono ? mDim : '#1FA8D8'), 9.8, 1.45, 0.65, 0.65, false);
        dot(!beat ? (isMono ? mWhite : '#38BDF8') : (isMono ? mDim : '#1E78FF'), 9.8, 3.55, 0.65, 0.65, false);
        dot(isMono ? mWhite : '#E2E8F0', 10.9, 1.6, 1.2, 0.35, false);
        dot(isMono ? mSilver : '#E2E8F0', 10.9, 3.7, 1.2, 0.35, false);
        break;
      }
      case 'Alert':
        if (!faceBlocked) {
          const ax = Math.sin(tick * 0.65);
          const ay = Math.cos(tick * 0.45) * 0.65;
          dot(eyeMain, 3.65, 2.95 + gemShiftY, 1.12, 1.12); drawPupilDot(3.65, 2.95 + gemShiftY, 1.12, 1.12, ax, ay, 0.48, 0.07, 0.07, eyePupil);
          dot(eyeMain, 6.12, 2.95 + gemShiftY, 1.12, 1.12); drawPupilDot(6.12, 2.95 + gemShiftY, 1.12, 1.12, ax, ay, 0.48, 0.07, 0.07, eyePupil);
        }
        dot(armRaisedL, 1.1, 3.7, 0.5, 1.0); dot(armRaisedR, 9.4, 3.7, 0.5, 1.0);
        if (tick % 10 >= 2) {
          const abx = capOn ? 8.6 : 5.0;
          const aby = capOn ? -2.0 : -2.3;
          dot(isMono ? mWhite : '#F59E0B', abx, aby, 1, 2.2, false);
          dot(isMono ? mWhite : '#F59E0B', abx, aby + 2.6, 1, 0.8, false);
        }
        break;
      case 'Question':
        if (!faceBlocked) {
          const qx = Math.sin(tick * 0.12) * 0.7;
          const qy = -0.45 + Math.cos(tick * 0.12) * 0.35;
          dot(eyeMain, 3.75, 3.22 + gemShiftY, 0.78, 0.78);
          drawPupilDot(3.75, 3.22 + gemShiftY, 0.78, 0.78, qx, qy, 0.30, 0.05, 0.05, eyePupil);
          dot(eyeMain, 6.02, 2.86 + gemShiftY, 1.24, 1.24);
          drawPupilDot(6.02, 2.86 + gemShiftY, 1.24, 1.24, qx, qy, 0.48, 0.09, 0.09, eyePupil);
        }
        dot(armLL, 1.5, 4.8, 0.5, 0.5); dot(armLU, 1.1, 5.3, 0.5, 0.5); dot(armLL, 1.5, 5.8, 0.5, 0.5);
        dot(bodyColorAt(safeSkin, 9.0, 4.7), 9.0, 4.7, 0.5, 0.6);
        dot(bodyColorAt(safeSkin, 9.0, 3.7), 9.5, 3.7, 0.5, 1.1);
        dot(bodyColorAt(safeSkin, 9.0, 3.3), 8.8, 3.3, 0.7, 0.5);
        if (tick % 16 >= 2) {
          const qbx = capOn ? 7.8 : 4.0;
          const qby = capOn ? -2.2 : -2.3;
          shape(isMono ? mWhite : '#38BDF8', qbx, qby, [".##.", "...#", "..#."]);
          dot(isMono ? mWhite : '#38BDF8', qbx + 2.0, qby + 2.8, 0.9, 0.9, false);
        }
        break;
      case 'Delegating': {
        if (!faceBlocked) drawEyes(3.9, 3.1, 6.3, 3.1, false, 0.75 + Math.sin(tick * 0.2) * 0.25, Math.sin(tick * 0.15) * 0.25);
        const dCycle = (tick * 0.14) % 2.0;
        const dUpper = dCycle < 1.0;
        const dFrac = dCycle - Math.floor(dCycle);
        const throwWave = Math.sin(dFrac * Math.PI);
        dot(armLU, 1.5, 4.8, 0.5, 1.0); dot(armLL, 1.1, 5.4, 0.5, 0.5);
        dot(bodyColorAt(safeSkin, 9.0, 4.2), 8.7, 4.2 - throwWave * 0.35, 1.1, 0.65, false);
        const frame = isMono ? mCase : '#0F172A';
        const slot = isMono ? mSilver : '#3F4A5C';
        for (let row = 0; row < 2; row++) {
          const ny = row === 0 ? 0.1 : 3.4;
          dot(slot, 9.5, ny, 4.1, 2.6, false);
          dot(frame, 9.85, ny + 0.35, 3.4, 1.9, false);
          const isTarget = (row === 0) === dUpper;
          const rec = isTarget && dFrac > 0.68;
          const badge = row === 0 ? (isMono ? mWhite : '#F8C618') : (isMono ? mSilver : '#7B61EC');
          dot(badge, 10.2, ny + 0.7, 0.65, 0.65, false);
          dot(rec ? (isMono ? mWhite : '#4EC446') : (isTarget ? (isMono ? mWhite : '#38BDF8') : (isMono ? mDim : '#64748B')), 11.1, ny + 0.8, 1.5, 0.45, false);
          dot(isMono ? mDim : '#4EC446', 10.2, ny + 1.55, 2.1, 0.38, false);
        }
        if (dFrac < 0.88) {
          const eu = 0.5 - 0.5 * Math.cos(Math.PI * (dFrac / 0.88));
          const arc = Math.sin((dFrac / 0.88) * Math.PI) * 0.95;
          dot(isMono ? mWhite : '#F8C618', 8.9 + eu * 1.45, 4.2 + (dUpper ? -2.85 : 0.25) * eu - arc, 0.62, 0.62, false);
        }
        break;
      }
      case 'Error': {
        if (!faceBlocked) {
          const xEye = isMono ? mWhite : '#F8FAFC';
          dot(xEye, 3.55, 2.95 + gemShiftY, 0.45, 0.35); dot(xEye, 4.0, 3.3 + gemShiftY, 0.45, 0.35); dot(xEye, 3.55, 3.65 + gemShiftY, 0.45, 0.35);
          dot(xEye, 6.85, 2.95 + gemShiftY, 0.45, 0.35); dot(xEye, 6.4, 3.3 + gemShiftY, 0.45, 0.35); dot(xEye, 6.85, 3.65 + gemShiftY, 0.45, 0.35);
        }
        dot(armRaisedL, 1.1, 3.7, 0.5, 1.0); dot(armRaisedR, 9.4, 3.7, 0.5, 1.0);
        if (tick % 8 >= 2) {
          const errCol = isMono ? mWhite : '#EF4444';
          const emx = capOn ? 8.8 : 5.0;
          const emy = capOn ? -2.2 : -3.4;
          dot(errCol, emx, emy, 1.0, 2.2, false);
          dot(errCol, emx, emy + 2.6, 1.0, 0.85, false);
        }
        break;
      }
      case 'Done': {
        if (!faceBlocked) drawHappyEyes();
        dot(armRaisedL, 1.1, 3.7, 0.5, 1.0); dot(armRaisedR, 9.4, 3.7, 0.5, 1.0);
        dot(isLight ? 'rgba(244, 244, 245, 0.4)' : 'rgba(7, 7, 9, 0.53)', 2.5, 8.7, 6.0, 0.4, false);
        const liftA = tick % 8 < 4 ? -0.25 : 0.15;
        const liftB = tick % 8 < 4 ? 0.15 : -0.25;
        const c1 = isMono ? mWhite : '#EF443A';
        const c2 = isMono ? mSilver : '#4EC446';
        const c3 = isMono ? mWhite : '#F8C618';
        const c4 = isMono ? mSilver : '#38BDF8';
        const c5 = isMono ? mDim : '#1E78FF';
        dot(c1, 0.2, 1.2 + liftA, 0.45, 0.85, false); dot(c1, 0.65, 1.6 + liftA, 0.45, 0.45, false);
        dot(c2, 1.3, -0.7 + liftB, 1.0, 0.36, false); dot(c2, 1.6, -1.0 + liftB, 0.36, 1.0, false);
        dot(c3, 3.1, -1.4 + liftA, 0.45, 0.45, false); dot(c3, 3.55, -1.0 + liftA, 0.45, 0.45, false);
        dot(c4, 5.4, -1.6 + liftB, 0.55, 0.55, false);
        dot(c5, 7.2, -1.1 + liftB, 0.45, 0.45, false); dot(c5, 7.65, -1.5 + liftB, 0.45, 0.45, false);
        dot(c3, 8.7, -0.6 + liftA, 0.9, 0.36, false); dot(c3, 9.0, -0.9 + liftA, 0.36, 0.9, false);
        dot(c1, 9.9, 0.8 + liftB, 0.45, 0.8, false); dot(c1, 10.3, 1.2 + liftB, 0.45, 0.45, false);
        break;
      }
      case 'LowUsage':
      case 'QuotaExhausted': {
        const miniGlyphs = {
          '5': ['###', '#..', '###', '..#', '###'],
          'H': ['#.#', '#.#', '###', '#.#', '#.#'],
          'W': ['#...#', '#...#', '#.#.#', '##.##', '#...#'],
          'K': ['#.#', '#.#', '##.', '#.#', '#.#'],
          '+': ['...', '.#.', '###', '.#.', '...']
        };
        const drawScope = (oxScope, oyScope) => {
          const eff = (Math.floor(tick / 16) % 3);
          const chars = eff === 0 ? ['5', 'H'] : (eff === 1 ? ['W', 'K'] : ['5', '+', 'W']);
          const col = isMono ? mWhite : (eff === 0 ? '#38BDF8' : (eff === 1 ? '#F8C618' : '#EF443A'));
          const s = 0.32;
          let curX = oxScope;
          for (const ch of chars) {
            const rows = miniGlyphs[ch] || ['###'];
            for (let r = 0; r < rows.length; r++)
              for (let c = 0; c < rows[r].length; c++)
                if (rows[r][c] === '#') dot(col, curX + c * s, oyScope + r * s, s, s, false);
            curX += (rows[0].length + 1) * s;
          }
        };
        const drawLowUsageFaceAndSweat = (shiftedLeft, drawMouth, gx, gy, isClosed) => {
          const eyeShiftX = shiftedLeft ? -0.25 : 0;
          const eyeY = (compact ? 4.15 : 3.45) + gemShiftY;
          const mouthY = (compact ? 5.05 : 4.45) + gemShiftY;
          if (isClosed) {
            dot(eyeMain, 3.90 + eyeShiftX, eyeY + 0.22, 0.80, 0.32);
            dot(eyeMain, 6.22 + eyeShiftX, eyeY + 0.22, 0.80, 0.32);
          } else {
            dot(eyeMain, 3.90 + eyeShiftX, eyeY, 0.82, 0.52);
            dot(eyeMain, 6.22 + eyeShiftX, eyeY, 0.82, 0.52);
            drawPupilDot(3.90 + eyeShiftX, eyeY, 0.82, 0.52, gx, gy, 0.27, 0.05, 0.04, eyePupil);
            drawPupilDot(6.22 + eyeShiftX, eyeY, 0.82, 0.52, gx, gy, 0.27, 0.05, 0.04, eyePupil);
          }
          if (drawMouth && !compact) dot(eyeMain, 5.15 + eyeShiftX, mouthY, 0.72, 0.25);
          const drop = tick % 12;
          if (drop < 9) {
            const sy = (compact ? 3.25 : 2.15) + drop * 0.14;
            dot(isMono ? mWhite : '#38BDF8', 7.45, sy, 0.36, 0.52, false);
            dot(isMono ? mSilver : '#E2E8F0', 7.45, sy - 0.16, 0.36, 0.22, false);
          }
        };
        if (mood === 'LowUsage') {
          dot(armLU, 1.5, 5.0, 0.5, 1.0); dot(armLL, 1.1, 5.6, 0.5, 0.5);
          dot(armRU, 9.0, 5.0, 0.5, 1.0); dot(armRL, 9.4, 5.6, 0.5, 0.5);
          if (!faceBlocked) drawLowUsageFaceAndSweat(false, true, lookX, lookY, closed);
          const bx = 9.8, by = -0.1;
          dot(isMono ? mSilver : '#94A3B8', bx, by, 4.0, 2.1, false);
          dot(isMono ? mSilver : '#94A3B8', bx + 4.0, by + 0.5, 0.42, 1.1, false);
          dot(isMono ? mScreen : '#0F172A', bx + 0.36, by + 0.36, 3.28, 1.38, false);
          if (tick % 8 < 5) dot(isMono ? mWhite : '#F59E0B', bx + 0.58, by + 0.56, 0.84, 0.98, false);
          dot(isMono ? mDim : '#3F4A5C', bx + 1.62, by + 0.56, 0.76, 0.98, false);
          dot(isMono ? mDim : '#3F4A5C', bx + 2.58, by + 0.56, 0.76, 0.98, false);
          drawScope(bx + 0.15, by - 2.05);
        } else {
          dot(armLU, 1.6, 5.4, 0.5, 0.9); dot(armLL, 1.2, 6.0, 0.5, 0.45);
          dot(armRU, 8.9, 5.4, 0.5, 0.9); dot(armRL, 9.3, 6.0, 0.5, 0.45);
          if (!faceBlocked) {
            if (tick % 14 < 12) { dot(eyeMain, 3.90, 3.72 + gemShiftY, 0.82, 0.28); dot(eyeMain, 6.22, 3.72 + gemShiftY, 0.82, 0.28); }
            dot(eyeMain, 5.2, 4.55 + gemShiftY, 0.62, 0.24);
          }
          dot(isLight ? 'rgba(244, 244, 245, 0.4)' : 'rgba(7, 7, 9, 0.53)', 2.4, 8.75, 6.2, 0.4, false);
          const bx = 9.8, by = 0.2;
          const pulseOn = tick % 8 < 5;
          const rimCol = pulseOn ? (isMono ? mWhite : '#EF4444') : (isMono ? mDim : '#3F4A5C');
          dot(rimCol, bx, by, 4.0, 2.1, false);
          dot(rimCol, bx + 4.0, by + 0.5, 0.42, 1.1, false);
          dot(isMono ? mScreen : '#0F172A', bx + 0.36, by + 0.36, 3.28, 1.38, false);
          if (pulseOn) {
            dot(rimCol, bx + 1.50, by + 0.66, 0.36, 0.36, false); dot(rimCol, bx + 2.10, by + 0.66, 0.36, 0.36, false);
            dot(rimCol, bx + 1.80, by + 0.92, 0.36, 0.36, false);
            dot(rimCol, bx + 1.50, by + 1.16, 0.36, 0.36, false); dot(rimCol, bx + 2.10, by + 1.16, 0.36, 0.36, false);
          }
          drawScope(bx + 0.15, by - 2.05);
          const hx = -2.5, hy = 0.8;
          const hCol = isMono ? mSilver : '#94A3B8';
          const sandCol = isMono ? mWhite : '#F8C618';
          dot(hCol, hx, hy, 2.0, 0.34, false); dot(hCol, hx + 0.32, hy + 0.34, 1.36, 0.55, false);
          dot(hCol, hx + 0.68, hy + 0.89, 0.64, 0.38, false); dot(hCol, hx + 0.32, hy + 1.27, 1.36, 0.55, false);
          dot(hCol, hx, hy + 1.82, 2.0, 0.34, false);
          if (tick % 6 < 3) dot(sandCol, hx + 0.65, hy + 0.42, 0.7, 0.38, false);
          else dot(sandCol, hx + 0.65, hy + 1.40, 0.7, 0.38, false);
        }
        break;
      }
    }

    if (lowUsageFace) {
      const shiftedLeft = mood === 'Working' || mood === 'Terminal';
      const eyeShiftX = shiftedLeft ? -0.25 : 0;
      const eyeY = (compact ? 4.15 : 3.45) + gemShiftY;
      const mouthY = (compact ? 5.05 : 4.45) + gemShiftY;
      let luGx = lookX, luGy = lookY, luClosed = false;
      if (mood === 'Idle') luClosed = closed;
      else if (mood === 'Listening') { luGx = lookX * 0.65; luGy = lookY * 0.55; }
      else if (mood === 'Thinking') { luGx = Math.sin(tick * 0.08) * 0.78; luGy = -0.72; }
      else if (mood === 'Speaking') { luGx = Math.sin(tick * 0.14) * 0.5; luGy = -0.18 * Math.abs(Math.sin(tick * 0.09)); luClosed = closed; }
      else if (mood === 'Typing') { luGx = Math.sin(tick * 0.15) * 0.55; luGy = 0.35; luClosed = closed; }
      else if (mood === 'Searching') { luGx = Math.sin(tick * 0.14) * 0.9; luGy = -0.35; }
      else if (mood === 'Reading') { luGx = -0.85 + ((tick % 16) / 15) * 1.7; luGy = 0.65; }
      else if (mood === 'Working' || mood === 'Terminal') { luGx = -0.72 + Math.sin(tick * 0.22) * 0.28; luGy = Math.sin(tick * 0.11) * 0.45; }
      else if (mood === 'Browsing') { luGx = 0.25 + Math.sin(tick * 0.16) * 0.65; luGy = -0.3 + Math.cos(tick * 0.22) * 0.3; }
      else if (mood === 'Delegating') { luGx = 0.75 + Math.sin(tick * 0.2) * 0.25; luGy = Math.sin(tick * 0.15) * 0.25; }
      else if (mood === 'Multitasking') { luGx = Math.sin(tick * 0.32); luGy = -0.75 + Math.cos(tick * 0.32) * 0.25; }
      else if (mood === 'Sleeping') { luClosed = true; }
      if (luClosed) {
        dot(eyeMain, 3.90 + eyeShiftX, eyeY + 0.22, 0.80, 0.32);
        dot(eyeMain, 6.22 + eyeShiftX, eyeY + 0.22, 0.80, 0.32);
      } else {
        dot(eyeMain, 3.90 + eyeShiftX, eyeY, 0.82, 0.52);
        dot(eyeMain, 6.22 + eyeShiftX, eyeY, 0.82, 0.52);
        drawPupilDot(3.90 + eyeShiftX, eyeY, 0.82, 0.52, luGx, luGy, 0.27, 0.05, 0.04, eyePupil);
        drawPupilDot(6.22 + eyeShiftX, eyeY, 0.82, 0.52, luGx, luGy, 0.27, 0.05, 0.04, eyePupil);
      }
      if (mood !== 'Speaking' && !compact) dot(eyeMain, 5.15 + eyeShiftX, mouthY, 0.72, 0.25);
      const drop = tick % 12;
      if (drop < 9) {
        const sy = (compact ? 3.25 : 2.15) + drop * 0.14;
        dot(isMono ? mWhite : '#38BDF8', 7.45, sy, 0.36, 0.52, false);
        dot(isMono ? mSilver : '#E2E8F0', 7.45, sy - 0.16, 0.36, 0.22, false);
      }
    }

    if (state && state.headphones) {
      const yBase = compact ? 1.4 : (isGemini ? 1.25 : -0.45);
      const frameCol = isMono ? mSilver : '#94A3B8';
      const cushionCol = isMono ? mScreen : '#0F172A';
      const accentCol = isMono ? mWhite : '#38BDF8';
      for (let r = 0; r < HEADPHONES_MASK.length; r++) {
        const row = HEADPHONES_MASK[r];
        for (let c = 0; c < row.length; c++) {
          const ch = row[c];
          if (ch === '.') continue;
          const fill = ch === 'A' ? accentCol : (ch === 'C' ? cushionCol : frameCol);
          const bleedR = c + 1 < row.length && row[c + 1] === ch ? 0.03 : 0;
          const bleedB = r + 1 < HEADPHONES_MASK.length && HEADPHONES_MASK[r + 1][c] === ch ? 0.03 : 0;
          dot(fill, c * 0.5, yBase + r * 0.5, 0.5 + bleedR, 0.5 + bleedB);
        }
      }
      if ((isIdle && !dancing) || compact) {
        const t1 = Math.floor(tick / 3) % 6;
        const t2 = (Math.floor(tick / 3) + 3) % 6;
        const liftScale = compact ? 0.20 : 0.28;
        const lift1 = (t1 <= 3 ? t1 : 6 - t1) * liftScale;
        const lift2 = (t2 <= 3 ? t2 : 6 - t2) * liftScale;
        const c1 = isMono ? mWhite : '#38BDF8';
        const c2 = isMono ? mSilver : '#F8C618';
        const lx = (compact ? -0.25 : 0.25) - (capOn && !compact ? 0.55 : 0);
        const ly = (compact ? 0.95 : -0.05) - lift1;
        dot(c1, lx, ly, 1.75, 0.38, false);
        dot(c1, lx, ly + 0.38, 0.38, 0.95, false);
        dot(c1, lx + 1.37, ly + 0.38, 0.38, 0.95, false);
        dot(c1, lx - 0.32, ly + 1.1, 0.72, 0.46, false);
        dot(c1, lx + 1.05, ly + 1.1, 0.72, 0.46, false);
        if (!compact) {
          dot(c2, 9.15, -0.25 - lift2, 0.38, 1.25, false);
          dot(c2, 9.15 + 0.38, -0.25 - lift2, 0.55, 0.4, false);
          dot(c2, 9.15 - 0.32, -0.25 - lift2 + 1.0, 0.72, 0.46, false);
        }
      }
    }

    if (capOn) {
      const capMask = isGemini ? GEMINI_NEW_YEARS_CAP_MASK : NEW_YEARS_CAP_MASK;
      const capX = dancing ? (hopStep === 0 ? -0.18 : (hopStep === 2 ? 0.18 : 0)) : 0;
      const capY = isGemini ? (compact ? 0.05 : -0.45) : (compact ? 0.15 : -1.45);
      const lively = dancing || mood === 'Done';
      const tipDx = Math.sin(tSec * (lively ? 6.0 : 2.1)) * (lively ? 0.16 : 0.06);
      const pomDy = lively ? -Math.abs(Math.sin(tSec * 5.5)) * 0.20 : Math.cos(tSec * 2.1) * 0.05;
      const cRed = isMono ? mSilver : '#DC2626';
      const cShade = isMono ? mDim : '#991B1B';
      const cTop = isMono ? mWhite : '#F8FAFC';
      const cBot = isMono ? mSilver : '#CBD5E1';
      const cGold = isMono ? mWhite : '#F8C618';
      for (let r = 0; r < capMask.length; r++) {
        const row = capMask[r];
        for (let c = 0; c < row.length; c++) {
          const ch = row[c];
          if (ch === '.') continue;
          const fill = ch === 'R' ? cRed : (ch === 'S' ? cShade : (ch === 'W' ? cTop : (ch === 'F' ? cBot : (ch === 'G' ? cGold : cTop))));
          const co = ch === 'P' ? tipDx * 1.35 : (r <= 1 ? tipDx * (1 - r * 0.4) : 0);
          const cyo = ch === 'P' ? pomDy : (r === 0 ? pomDy * 0.35 : 0);
          const bleedR = c + 1 < row.length && row[c + 1] === ch ? 0.03 : 0;
          const bleedB = r + 1 < capMask.length && capMask[r + 1][c] === ch ? 0.03 : 0;
          dot(fill, capX + c * 0.5 + co, capY + r * 0.5 + cyo, 0.5 + bleedR, 0.5 + bleedB);
        }
      }
    }

    if (snowOn) {
      const soften = mood !== 'Idle' && mood !== 'Sleeping' && mood !== 'Done';
      for (let i = 0; i < 16; i++) {
        const f = sampleSnowFlake(i, tSec);
        if (f.bg || f.alpha <= 0.02) continue;
        const a = soften ? f.alpha * 0.72 : f.alpha;
        const sCol = isLight ? '#CBD5E1' : (isDark ? (f.star ? '#F4F4F5' : '#A1A1AA') : (f.star ? '#F8FAFC' : '#BAE6FD'));
        if (f.star) {
          dot(sCol, f.x - f.size * 0.55, f.y, f.size * 1.75, f.size * 0.55, false, a);
          dot(sCol, f.x + f.size * 0.05, f.y - f.size * 0.55, f.size * 0.55, f.size * 1.75, false, a);
        } else {
          dot(sCol, f.x, f.y, f.size, f.size, false, a);
        }
      }
    }

    if (hurt) {
      const ey = (compact ? 3.85 : 3.05) + gemShiftY;
      dot(eyeMain, 3.65, ey, 0.4, 0.35); dot(eyeMain, 4.05, ey + 0.32, 0.45, 0.35); dot(eyeMain, 3.65, ey + 0.64, 0.4, 0.35);
      dot(eyeMain, 6.75, ey, 0.4, 0.35); dot(eyeMain, 6.3, ey + 0.32, 0.45, 0.35); dot(eyeMain, 6.75, ey + 0.64, 0.4, 0.35);
    }
    if (pressed) {
      const dy = (6 - Math.min(6, pressT)) * 0.16;
      const leftStar = isDark ? '#F4F4F5' : (isLight ? '#202124' : '#FFF6D6');
      const rightStar = isDark ? '#A1A1AA' : (isLight ? '#5E5E55' : '#38BDF8');
      const slx = capOn ? 0.55 : 1.55;
      dot(leftStar, slx, -0.75 - dy, 0.38, 1.08, false);
      dot(leftStar, slx - 0.35, -0.40 - dy, 1.08, 0.38, false);
      dot(rightStar, 9.05, -0.85 - dy, 0.38, 1.08, false);
      dot(rightStar, 8.70, -0.50 - dy, 1.08, 0.38, false);
      if (pressT >= 4) {
        dot(isMono ? mSilver : '#F8C618', slx + 0.80, 0.15 - dy * 0.5, 0.35, 0.35, false);
        dot(isMono ? mWhite : '#FFF6D6', 8.15, 0.05 - dy * 0.5, 0.35, 0.35, false);
      }
    }
  }

  // ---- 2. OS-Screen Desktop Simulation (Windows / macOS / Linux + Centered 3-App Taskbar) ----
  const CHATS = {
    overlay: {
      heading: 'AgyPet Overlay',
      status: 'Auto-reacting to active Antigravity session',
      userMsg: 'Add skin-themed blurred glass menus and SVG color matching.',
      agentMsg: 'Matching OfficialArchPixel to the Antigravity SVG gradient field and theming all menus…',
      mood: 'Typing',
      voice: false,
      settings: false,
    },
    server: {
      heading: 'Live Dev Server',
      status: 'Done · Background server active on :4173',
      userMsg: 'Start the local preview server for the showcase.',
      agentMsg: 'Server is live at http://127.0.0.1:4173/site/ and humming in the background.',
      mood: 'Background',
      voice: false,
      settings: false,
    },
    sandbox: {
      heading: 'Idle Sandbox',
      status: 'Agent idle — start typing below to trigger Typing mood',
      userMsg: 'Let me write my prompt here.',
      agentMsg: 'Ready whenever you are. Start typing in the composer below!',
      mood: 'Idle',
      voice: false,
      settings: false,
    },
    voice: {
      heading: 'Voice Mode',
      status: 'Syncs live to who is speaking vs listening',
      userMsg: 'Live voice session active.',
      agentMsg: 'Toggle who is speaking below to watch AgyPet flip between Listening and Speaking.',
      mood: 'Listening',
      voice: true,
      settings: false,
    },
    settings: {
      heading: 'Settings',
      status: 'No chatbox on screen — mascot parks calmly in the corner',
      userMsg: '',
      agentMsg: '',
      mood: 'Idle',
      voice: false,
      settings: true,
    },
  };

  const MOCK_SESSIONS = [
    { name: 'AgyPet Overlay', act: 'Editing PetWindow.cs', pct: 75, steps: '3/4 steps' },
    { name: 'Antigravity IDE', act: 'Updating MascotCore ratios', pct: 64, steps: '' },
    { name: 'agy CLI', act: 'Running test suite', pct: 50, steps: '2/4 steps' },
  ];

  const APP_ROTATIONS = {
    app: [
      { mood: 'Thinking', msg: 'Planning OS-screen simulator & skin-themed blurred glass menus…', status: 'Planning steps' },
      { mood: 'Reading', msg: 'Inspecting MascotCore.cs & Google-Antigravity-Icon-Full-Color.svg…', status: 'Scanning files' },
      { mood: 'Working', msg: 'Syncing 1.55x pixel art, Light Frost eyes & reversible transitions…', status: 'Editing code' },
      { mood: 'Done', msg: '28 Windows & 12 Cross tests passed cleanly!', status: 'Task complete!' },
    ],
    ide: [
      { mood: 'Reading', msg: 'Scanning MascotCore.OfficialArchPixel and Theme.cs palette tokens…', status: 'Reading MascotCore.cs' },
      { mood: 'Working', msg: 'Editing OfficialArchPixel 30x27 mask & linear size interpolation…', status: 'Editing MascotCore.cs' },
      { mood: 'Terminal', msg: 'Running .\\build.ps1 -Test && dotnet run CrossTests…', status: 'Running tests in IDE' },
      { mood: 'Done', msg: 'Build & all tests passed!', status: 'Task complete!' },
    ],
    cli: [
      { mood: 'Reading', msg: 'Reading WindowTracker.cs and PlatformWindowTracker.cs…', status: 'agy · read_file' },
      { mood: 'Terminal', msg: 'Running .\\build.ps1 -Test', status: 'agy · run_command' },
      { mood: 'Done', msg: 'Tests passed!', status: 'agy · complete' },
    ],
    gemini: [
      { mood: 'Thinking', msg: 'Thinking in Google Gemini Desktop…', status: 'Thinking · Auto-skin synced' },
      { mood: 'Searching', msg: 'Searching sources across the web…', status: 'Searching web · Sapphire menu' },
      { mood: 'Working', msg: 'Writing Canvas summary & code blocks…', status: 'Canvas / Code active' },
      { mood: 'Idle', msg: 'Done — Gemini Sparkle stays perched cleanly above composer.', status: 'Ready' },
    ],
  };

  let currentSkin = 'classic';
  let userPreferredSkin = 'classic';
  let simTransitionStyle = 'hop';
  let activeOsScreen = 'win'; // 'win' | 'mac' | 'linux'
  let activeDesktopApp = 'app'; // 'app' | 'ide' | 'cli' | 'gemini'
  let activeChat = 'overlay';
  let isMinimized = false;
  let heroMood = 'Working';
  let heroPx = 4.2;
  let renderHeroPx = 4.2;
  let targetHeroPx = 4.2;
  let dictationOn = false;
  let headphonesOn = false;
  let capOn = false;
  let snowOn = false;
  let manualHoldUntil = 0;
  let userTypingTimer = 0;
  let motionPaused = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  let globalTick = 0;
  let hurtTicks = 0;
  let pressTicks = 0;
  let danceTicks = 0;
  let clickStreak = 0;
  let lastClickMs = 0;
  let lastClickMood = 'Idle';
  let simLookX = 0;
  let simLookY = 0;
  let autoStep = 0;
  let celebrateUntilMs = 0;
  let bentoVisMode = 'perched';
  let lastTickAt = 0;

  const navCanvas = document.getElementById('nav-mascot');
  const tbAppCanvas = document.getElementById('tb-app-logo');
  const tbGemCanvas = document.getElementById('tb-gem-logo');
  const macTrayCanvas = document.getElementById('mac-tray-mascot');
  const heroCanvas = document.getElementById('hero-mascot');
  const bentoVisCanvas = document.getElementById('bento-vis-canvas');
  const bentoAudioCanvas = document.getElementById('bento-audio-canvas');
  const bentoCliCanvas = document.getElementById('bento-cli-canvas');
  const navMeta = setupHiDpiCanvas(navCanvas);
  const tbAppMeta = tbAppCanvas ? setupHiDpiCanvas(tbAppCanvas) : null;
  const tbGemMeta = tbGemCanvas ? setupHiDpiCanvas(tbGemCanvas) : null;
  const macTrayMeta = macTrayCanvas ? setupHiDpiCanvas(macTrayCanvas) : null;
  const heroMeta = setupHiDpiCanvas(heroCanvas);
  const bentoVisMeta = bentoVisCanvas ? setupHiDpiCanvas(bentoVisCanvas) : null;
  const bentoAudioMeta = bentoAudioCanvas ? setupHiDpiCanvas(bentoAudioCanvas) : null;
  const bentoCliMeta = bentoCliCanvas ? setupHiDpiCanvas(bentoCliCanvas) : null;
  const simFrame = document.getElementById('sim-frame');
  const stagePet = document.getElementById('stage-pet');
  const stageViewport = document.getElementById('stage-viewport');
  const mockApp = document.getElementById('mock-app');
  const simContextPill = document.getElementById('sim-context-pill');
  const winTitleLabel = document.getElementById('win-title-label');
  const macMenuApp = document.getElementById('mac-menu-app');
  const btnMinimize = document.getElementById('btn-toggle-minimize');
  const awayBanner = document.getElementById('away-banner');
  const awayCopy = document.getElementById('away-copy');
  const hoverCard = document.getElementById('stage-hover-card');
  const hoverScroll = document.getElementById('hover-scroll');
  const hoverCount = document.getElementById('hover-count');
  const hoverNowPlaying = document.getElementById('hover-nowplaying');

  const paneApp = document.getElementById('pane-app');
  const paneIde = document.getElementById('pane-ide');
  const paneCli = document.getElementById('pane-cli');
  const paneGemini = document.getElementById('pane-gemini');
  const geminiComposer = document.getElementById('gemini-composer');
  const geminiComposerInput = document.getElementById('gemini-composer-input');
  const geminiAgentMsg = document.getElementById('gemini-agent-msg');
  const geminiStatus = document.getElementById('gemini-status');
  const composerCard = document.getElementById('composer-card');
  const ideComposer = document.getElementById('ide-composer');
  const ideComposerInput = document.getElementById('ide-composer-input');
  const ideAgentMsg = document.getElementById('ide-agent-msg');
  const chatHeading = document.getElementById('chat-heading');
  const chatStatus = document.getElementById('chat-status');
  const msgUser = document.getElementById('msg-user');
  const msgAgent = document.getElementById('msg-agent');
  const agyTopbar = document.getElementById('agy-topbar');
  const agyThread = document.getElementById('agy-thread');
  const voiceBar = document.getElementById('voice-bar');
  const settingsPane = document.getElementById('settings-pane');

  const cliBadge = document.getElementById('cli-badge');
  const cliPromptPrefix = document.getElementById('cli-prompt-prefix');
  const cliLog = document.getElementById('cli-log');
  const cliForm = document.getElementById('cli-form');
  const cliInput = document.getElementById('cli-input');
  const cliPrompt = cliForm;
  const cliFootStatus = document.querySelector('.cli-welcome-info');
  const dictationBtn = document.getElementById('dictation-btn');
  const stageLive = document.getElementById('stage-live');
  const osTaskbar = document.getElementById('os-taskbar');

  const simToastEl = (() => {
    if (!stageViewport) return null;
    const t = document.createElement('div');
    t.className = 'sim-toast';
    t.setAttribute('role', 'status');
    stageViewport.appendChild(t);
    return t;
  })();
  let simToastTimer = 0;
  function showSimToast(text, durationMs = 2400) {
    if (!simToastEl) return;
    simToastEl.textContent = text;
    simToastEl.classList.add('is-shown');
    clearTimeout(simToastTimer);
    simToastTimer = setTimeout(() => simToastEl.classList.remove('is-shown'), durationMs);
  }

  let cliEdge = 'bottom-right';
  let cliRunTimer = 0;

  function syncDesktopLabels() {
    const osName = activeOsScreen === 'mac' ? 'macOS' : (activeOsScreen === 'linux' ? 'Linux' : 'Windows 11');
    const appName = activeDesktopApp === 'ide' ? 'Antigravity IDE'
      : (activeDesktopApp === 'cli' ? 'agy CLI'
        : (activeDesktopApp === 'gemini' ? 'Google Gemini' : 'Antigravity App'));
    if (simFrame) simFrame.dataset.osScreen = activeOsScreen;
    if (simContextPill) simContextPill.textContent = `${osName} · ${appName}${isMinimized ? ' (Minimized)' : ''}`;
    if (winTitleLabel) winTitleLabel.textContent = appName === 'agy CLI' ? (activeOsScreen === 'win' ? 'Windows Terminal · agy' : (activeOsScreen === 'mac' ? 'iTerm2 · agy' : 'Terminal · agy')) : appName;
    if (macMenuApp) macMenuApp.textContent = appName;
    if (cliBadge) cliBadge.textContent = activeOsScreen === 'win' ? '>_ agy · pwsh' : (activeOsScreen === 'mac' ? '>_ agy · zsh' : '>_ agy · bash');
    if (cliPromptPrefix) cliPromptPrefix.textContent = activeOsScreen === 'win' ? 'PS C:\\Projects\\AgyPet> agy' : (activeOsScreen === 'mac' ? 'yassin@MacBook ~/AgyPet % agy' : 'yassin@linux:~/AgyPet$ agy');
    if (btnMinimize) {
      btnMinimize.setAttribute('aria-pressed', String(isMinimized));
      btnMinimize.textContent = isMinimized ? 'Restore window' : 'Minimize window';
    }
    const dockTerm = activeOsScreen === 'win' ? 'taskbar' : 'dock';
    if (awayCopy) awayCopy.textContent = `Minimized to ${dockTerm}: AgyPet glides above the ${dockTerm} and juggles all 3 active sessions.`;
  }

  function renderHoverSessions(count) {
    const list = MOCK_SESSIONS.slice(0, count);
    if (hoverCount) hoverCount.textContent = count > 1 ? `${count} active sessions` : '1 active session';
    if (hoverNowPlaying) {
      hoverNowPlaying.hidden = !headphonesOn;
      hoverNowPlaying.textContent = '♪ Midnight Lo-Fi';
    }
    if (!hoverScroll) return;
    hoverScroll.innerHTML = list.map((s) => `
      <div class="session-item">
        <div class="session-name">${s.name}</div>
        <div class="session-act">${s.act}</div>
        <div class="bar-track"><div class="bar-fill" style="transform: scaleX(${s.pct / 100});"></div></div>
        <div class="session-pct">${s.pct}% done · ${100 - s.pct}% left${s.steps ? ` · ${s.steps}` : ''}</div>
      </div>
    `).join('');
  }

  function selectDesktopApp(appId, keepMinimize = false) {
    activeDesktopApp = appId;
    if (!keepMinimize && isMinimized) setMinimized(false);
    document.querySelectorAll('.os-tb-app').forEach((b) => b.setAttribute('aria-selected', String(b.dataset.desktopApp === appId)));
    if (paneApp) paneApp.classList.toggle('is-active', appId === 'app');
    if (paneIde) paneIde.classList.toggle('is-active', appId === 'ide');
    if (paneCli) paneCli.classList.toggle('is-active', appId === 'cli');
    if (paneGemini) paneGemini.classList.toggle('is-active', appId === 'gemini');
    // Auto-switch skin & menu to Gemini Sparkle in Gemini App and back seamlessly
    const desiredSkin = appId === 'gemini' ? 'gemini' : userPreferredSkin;
    if (currentSkin !== desiredSkin) applySkin(desiredSkin, false);
    syncDesktopLabels();
    if (!isMinimized) {
      if (appId === 'app') setHeroMood(CHATS[activeChat].mood);
      else if (appId === 'ide') setHeroMood('Working');
      else if (appId === 'gemini') setHeroMood('Thinking');
      else setHeroMood('Terminal');
    }
    computeStageTarget();
    renderAllOnce();
  }

  function setMinimized(next) {
    isMinimized = Boolean(next);
    if (mockApp) mockApp.classList.toggle('is-minimized', isMinimized);
    if (awayBanner) awayBanner.classList.toggle('is-shown', isMinimized);
    targetHeroPx = isMinimized ? Math.min(heroPx, 3.6) : heroPx;
    if (isMinimized) {
      renderHoverSessions(3);
      setHeroMood('Multitasking');
      if (hoverCard) hoverCard.classList.add('is-open');
    } else {
      if (hoverCard) hoverCard.classList.remove('is-open');
      if (activeDesktopApp === 'app') setHeroMood(CHATS[activeChat].mood);
      else if (activeDesktopApp === 'ide') setHeroMood('Working');
      else if (activeDesktopApp === 'gemini') setHeroMood('Thinking');
      else setHeroMood('Terminal');
    }
    syncDesktopLabels();
    computeStageTarget();
  }

  document.querySelectorAll('.os-tb-app').forEach((btn) => {
    btn.addEventListener('click', () => {
      if (isMinimized && activeDesktopApp === btn.dataset.desktopApp) setMinimized(false);
      else selectDesktopApp(btn.dataset.desktopApp);
    });
  });
  if (btnMinimize) btnMinimize.addEventListener('click', () => setMinimized(!isMinimized));
  const winMinWin = document.getElementById('win-min-win');
  const winMinMac = document.getElementById('win-min-mac');
  if (winMinWin) winMinWin.addEventListener('click', () => setMinimized(true));
  if (winMinMac) winMinMac.addEventListener('click', () => setMinimized(true));
  const btnRestoreApp = document.getElementById('btn-restore-app');
  if (btnRestoreApp) btnRestoreApp.addEventListener('click', () => setMinimized(false));

  function tickAutoRotation() {
    if (motionPaused || isMinimized || performance.now() < manualHoldUntil || performance.now() < celebrateUntilMs) return;
    if (activeDesktopApp === 'app' && activeChat !== 'overlay') return;
    const seq = APP_ROTATIONS[activeDesktopApp] || APP_ROTATIONS.app;
    const beat = seq[autoStep % seq.length];
    autoStep++;
    if (activeDesktopApp === 'app' && msgAgent && chatStatus) {
      msgAgent.textContent = beat.msg;
      chatStatus.textContent = beat.status;
    } else if (activeDesktopApp === 'ide' && ideAgentMsg) {
      ideAgentMsg.textContent = beat.msg;
    } else if (activeDesktopApp === 'gemini' && geminiAgentMsg && geminiStatus) {
      geminiAgentMsg.textContent = beat.msg;
      geminiStatus.textContent = beat.status;
    }
    setHeroMood(beat.mood);
  }
  setInterval(tickAutoRotation, 2900);

  // Build 18-reaction carousel + mouse drag-to-scroll & prev/next controls
  const stripEl = document.getElementById('mood-strip');
  const moodPrevBtn = document.getElementById('mood-prev');
  const moodNextBtn = document.getElementById('mood-next');
  const moodTiles = [];
  let suppressTileClickUntil = 0;

  MOODS.forEach((m) => {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'mood-tile';
    btn.setAttribute('aria-pressed', String(m.id === heroMood));
    const c = document.createElement('canvas');
    c.width = 90;
    c.height = 66;
    c.setAttribute('aria-hidden', 'true');
    const setup = setupHiDpiCanvas(c);
    const name = document.createElement('span');
    name.className = 'mood-name';
    name.textContent = m.id;
    const sub = document.createElement('span');
    sub.className = 'mood-sub';
    sub.textContent = m.sub;
    const trig = document.createElement('span');
    trig.className = 'mood-trigger';
    trig.textContent = m.trig;
    btn.append(c, name, sub, trig);
    btn.addEventListener('click', () => {
      if (performance.now() < suppressTileClickUntil) return;
      manualHoldUntil = performance.now() + 9000;
      if (isMinimized) setMinimized(false);
      if (activeDesktopApp === 'app' && activeChat === 'settings') selectChat('overlay');
      setHeroMood(m.id);
      document.getElementById('demo').scrollIntoView({ behavior: motionPaused ? 'auto' : 'smooth' });
    });
    stripEl.appendChild(btn);
    moodTiles.push({ mood: m.id, cat: m.cat, canvas: c, ctx: setup.ctx, w: setup.w, h: setup.h, dpr: setup.dpr, btn });
  });

  // Category filter buttons for 18-reaction gallery
  const carouselControls = document.getElementById('carousel-controls');
  document.querySelectorAll('.mood-filter-btn').forEach((fBtn) => {
    fBtn.addEventListener('click', () => {
      const cat = fBtn.dataset.cat;
      document.querySelectorAll('.mood-filter-btn').forEach((b) => b.setAttribute('aria-pressed', String(b === fBtn)));
      const filtered = cat !== 'all';
      stripEl.classList.toggle('is-filtered', filtered);
      if (carouselControls) carouselControls.style.visibility = filtered ? 'hidden' : 'visible';
      moodTiles.forEach((t) => { t.btn.hidden = filtered && t.cat !== cat; });
      if (!filtered) syncCarouselArrows();
      renderAllOnce();
    });
  });

  // Mouse drag-to-scroll on 18-reaction strip
  let stripDragging = false, stripDidMove = false, stripStartX = 0, stripStartScroll = 0;
  stripEl.addEventListener('pointerdown', (e) => {
    if (e.pointerType !== 'mouse' || e.button !== 0) return;
    stripDragging = true;
    stripDidMove = false;
    stripStartX = e.clientX;
    stripStartScroll = stripEl.scrollLeft;
  });
  window.addEventListener('pointermove', (e) => {
    if (!stripDragging) return;
    const dx = e.clientX - stripStartX;
    if (!stripDidMove && Math.abs(dx) > 5) {
      stripDidMove = true;
      stripEl.classList.add('is-dragging');
    }
    if (stripDidMove) {
      stripEl.scrollLeft = stripStartScroll - dx;
    }
  });
  const endStripDrag = () => {
    if (!stripDragging) return;
    stripDragging = false;
    stripEl.classList.remove('is-dragging');
    if (stripDidMove) suppressTileClickUntil = performance.now() + 90;
  };
  window.addEventListener('pointerup', endStripDrag);
  window.addEventListener('pointercancel', endStripDrag);

  function syncCarouselArrows() {
    if (!moodPrevBtn || !moodNextBtn) return;
    const maxScroll = stripEl.scrollWidth - stripEl.clientWidth;
    moodPrevBtn.disabled = stripEl.scrollLeft <= 4;
    moodNextBtn.disabled = stripEl.scrollLeft >= maxScroll - 4;
  }
  if (moodPrevBtn && moodNextBtn) {
    moodPrevBtn.addEventListener('click', () => stripEl.scrollBy({ left: -360, behavior: motionPaused ? 'auto' : 'smooth' }));
    moodNextBtn.addEventListener('click', () => stripEl.scrollBy({ left: 360, behavior: motionPaused ? 'auto' : 'smooth' }));
    stripEl.addEventListener('scroll', syncCarouselArrows, { passive: true });
    window.addEventListener('resize', syncCarouselArrows);
    requestAnimationFrame(syncCarouselArrows);
  }

  const skinSamples = Array.from(document.querySelectorAll('.skin-sample')).map((c) => {
    const s = setupHiDpiCanvas(c);
    return { canvas: c, ctx: s.ctx, w: s.w, h: s.h, dpr: s.dpr, skin: c.dataset.skin, mood: c.dataset.mood };
  });

  function setHeroMood(m) {
    heroMood = m;
    if (m !== 'Idle') danceTicks = 0;
    if (m === 'Sleeping') {
      clickStreak = 0;
      hurtTicks = 0;
    }
    const info = MOODS.find((item) => item.id === m);
    const sub = info ? info.sub : '';
    const wakeHint = m === 'Sleeping' ? ' — press to wake' : ' — press to poke';
    stagePet.setAttribute('aria-label', `AgyPet mascot: ${m}${sub ? ` (${sub})` : ''}${wakeHint}`);
    if (stageLive) stageLive.textContent = `Mascot state: ${m}${sub ? `, ${sub}` : ''}`;
    moodTiles.forEach((t) => t.btn.setAttribute('aria-pressed', String(t.mood === heroMood)));
    computeStageTarget();
    renderAllOnce();
  }

  renderHoverSessions(3);

  function selectChat(id, holdAuto = false) {
    if (holdAuto) manualHoldUntil = performance.now() + 6000;
    activeChat = id;
    dictationOn = false;
    clearTimeout(cliRunTimer);
    if (dictationBtn) dictationBtn.setAttribute('aria-pressed', 'false');
    const c = CHATS[id] || CHATS.overlay;
    document.querySelectorAll('.chat-tab').forEach((tab) => {
      tab.setAttribute('aria-selected', String(tab.dataset.chat === id));
    });
    if (chatHeading) chatHeading.textContent = c.heading;
    if (chatStatus) chatStatus.textContent = c.status;
    if (agyTopbar) agyTopbar.hidden = false;
    if (agyThread) agyThread.hidden = false;
    if (msgUser) msgUser.hidden = c.settings;
    if (msgAgent) msgAgent.hidden = c.settings;
    if (!c.settings) {
      if (msgUser) msgUser.textContent = c.userMsg;
      if (msgAgent) msgAgent.textContent = c.agentMsg;
    }
    if (voiceBar) voiceBar.classList.toggle('is-active', c.voice);
    if (settingsPane) settingsPane.classList.toggle('is-active', c.settings);
    if (composerCard) composerCard.hidden = c.settings;
    setHeroMood(c.mood);
    computeStageTarget();
  }

  const chatTabs = Array.from(document.querySelectorAll('.chat-tab'));
  chatTabs.forEach((tab, idx) => {
    tab.addEventListener('click', () => {
      if (isMinimized) setMinimized(false);
      if (activeDesktopApp !== 'app') selectDesktopApp('app');
      selectChat(tab.dataset.chat, tab.dataset.chat !== 'overlay');
    });
    tab.addEventListener('keydown', (e) => {
      let next = -1;
      if (e.key === 'ArrowDown' || e.key === 'ArrowRight') next = (idx + 1) % chatTabs.length;
      else if (e.key === 'ArrowUp' || e.key === 'ArrowLeft') next = (idx - 1 + chatTabs.length) % chatTabs.length;
      else if (e.key === 'Home') next = 0;
      else if (e.key === 'End') next = chatTabs.length - 1;
      if (next >= 0) {
        e.preventDefault();
        if (isMinimized) setMinimized(false);
        chatTabs[next].focus();
        selectChat(chatTabs[next].dataset.chat, true);
      }
    });
  });

  // Voice Mode speaker switcher
  const voiceUserBtn = document.getElementById('voice-user-btn');
  const voiceAgentBtn = document.getElementById('voice-agent-btn');
  if (voiceUserBtn && voiceAgentBtn) {
    voiceUserBtn.addEventListener('click', () => {
      voiceUserBtn.setAttribute('aria-pressed', 'true');
      voiceAgentBtn.setAttribute('aria-pressed', 'false');
      manualHoldUntil = performance.now() + 8000;
      setHeroMood('Listening');
    });
    voiceAgentBtn.addEventListener('click', () => {
      voiceUserBtn.setAttribute('aria-pressed', 'false');
      voiceAgentBtn.setAttribute('aria-pressed', 'true');
      manualHoldUntil = performance.now() + 8000;
      setHeroMood('Speaking');
    });
  }

  // Dictation mic button
  if (dictationBtn) {
    dictationBtn.addEventListener('click', () => {
      dictationOn = !dictationOn;
      dictationBtn.setAttribute('aria-pressed', String(dictationOn));
      manualHoldUntil = dictationOn ? performance.now() + 12000 : 0;
      setHeroMood(dictationOn ? 'Listening' : CHATS[activeChat].mood);
    });
  }

  // Smooth compositor positioning of mascot above chatbox, IDE agent box, CLI terminal, or taskbar/dock
  let petX = 0, petY = 0, targetX = 0, targetY = 0, posReady = false;

  function computeStageTarget() {
    if (!stageViewport || !heroMeta) return;
    const vp = stageViewport.getBoundingClientRect();
    const spriteW = 11 * heroPx;
    const spriteH = 9 * heroPx;
    const shiftLeftProp = (heroMood === 'Working' || heroMood === 'Terminal') ? 1.4 * heroPx : 0;
    const canvasOffsetX = (heroMeta.w - spriteW) * 0.5 + shiftLeftProp;
    const canvasOffsetY = (heroMeta.h - spriteH) * 0.5 + 1.3 * heroPx;

    if (isMinimized) {
      const tbRect = osTaskbar ? osTaskbar.getBoundingClientRect() : null;
      const tbTop = tbRect ? (tbRect.top - vp.top) : (vp.height - 48);
      targetX = (vp.width * 0.5) - (spriteW * 0.5) - canvasOffsetX - 8;
      targetY = (tbTop - 2) - spriteH - canvasOffsetY - 8;
    } else if (activeDesktopApp === 'cli' && paneCli && paneCli.classList.contains('is-active')) {
      const shellRect = paneCli.getBoundingClientRect();
      const promptRect = cliPrompt ? cliPrompt.getBoundingClientRect() : shellRect;
      const relLeft = shellRect.left - vp.left;
      const relRight = shellRect.right - vp.left;
      const relTop = shellRect.top - vp.top;
      const relPromptTop = promptRect.top - vp.top;

      if (cliEdge === 'top-left') {
        targetX = (relLeft + 22) - canvasOffsetX - 8;
        targetY = (relTop + 2) - spriteH - canvasOffsetY - 8;
      } else if (cliEdge === 'top-right') {
        targetX = (relRight - 22) - spriteW - canvasOffsetX - 8;
        targetY = (relTop + 2) - spriteH - canvasOffsetY - 8;
      } else if (cliEdge === 'bottom-left') {
        targetX = (relLeft + 22) - canvasOffsetX - 8;
        targetY = (relPromptTop + 1) - spriteH - canvasOffsetY - 8;
      } else if (cliEdge === 'bottom-center') {
        targetX = (relLeft + shellRect.width * 0.5) - (spriteW * 0.5) - canvasOffsetX - 8;
        targetY = (relPromptTop + 1) - spriteH - canvasOffsetY - 8;
      } else {
        targetX = (relRight - 22) - spriteW - canvasOffsetX - 8;
        targetY = (relPromptTop + 1) - spriteH - canvasOffsetY - 8;
      }
      targetX = Math.max(4, Math.min(vp.width - heroMeta.w - 4, targetX));
    } else if (activeDesktopApp === 'ide' && ideComposer) {
      const box = ideComposer.getBoundingClientRect();
      targetX = (box.right - vp.left - 18) - spriteW - canvasOffsetX - 8;
      targetY = (box.top - vp.top + 1) - spriteH - canvasOffsetY - 8;
    } else if (activeDesktopApp === 'gemini' && geminiComposer) {
      const box = geminiComposer.getBoundingClientRect();
      targetX = (box.right - vp.left - 24) - spriteW - canvasOffsetX - 8;
      targetY = (box.top - vp.top + 1) - spriteH - canvasOffsetY - 8;
    } else if (activeDesktopApp === 'app' && activeChat !== 'settings' && composerCard && !composerCard.hidden) {
      const box = composerCard.getBoundingClientRect();
      targetX = (box.right - vp.left - 24) - spriteW - canvasOffsetX - 8;
      targetY = (box.top - vp.top + 1) - spriteH - canvasOffsetY - 8;
    } else {
      targetX = vp.width - heroMeta.w - 22;
      targetY = 38;
    }
    if (!posReady) {
      petX = targetX;
      petY = targetY;
      posReady = true;
    }
  }

  stagePet.addEventListener('click', () => {
    manualHoldUntil = performance.now() + 5000;
    if (heroMood === 'Sleeping') {
      setHeroMood('Idle');
      clickStreak = 0;
      danceTicks = 0;
      pressTicks = 0;
      hurtTicks = 8;
      lastClickMood = 'Idle';
      if (chatStatus) chatStatus.textContent = 'Woke up · Ready';
      showSimToast('Woke up from nap!');
      renderAllOnce();
      return;
    }
    const nowMs = performance.now();
    if (nowMs - lastClickMs > 1100 || lastClickMood !== heroMood) clickStreak = 0;
    clickStreak++;
    lastClickMs = nowMs;
    lastClickMood = heroMood;
    if (clickStreak >= 3) {
      clickStreak = 0;
      pressTicks = 0;
      if (heroMood === 'Idle') {
        hurtTicks = 0;
        danceTicks = 24;
        showSimToast('Dancing!');
      } else {
        danceTicks = 0;
        hurtTicks = 8;
      }
    } else {
      hurtTicks = 0;
      pressTicks = 6;
      if (heroMood === 'Idle' && clickStreak === 1) showSimToast('Tapping Agy (click 3× to dance)', 1800);
    }
    renderAllOnce();
  });

  window.addEventListener('pointermove', (e) => {
    const r = stagePet.getBoundingClientRect();
    if (r.width <= 0) return;
    const cx = r.left + r.width * 0.5;
    const cy = r.top + r.height * 0.45;
    simLookX = Math.tanh((e.clientX - cx) / 200);
    simLookY = Math.tanh((e.clientY - cy) / 140);
  }, { passive: true });

  // Hover card when minimized / away
  let hoverLeave = 0;
  const openHover = () => {
    clearTimeout(hoverLeave);
    if (isMinimized) hoverCard.classList.add('is-open');
  };
  const closeHover = () => {
    clearTimeout(hoverLeave);
    hoverLeave = setTimeout(() => hoverCard.classList.remove('is-open'), 180);
  };
  stagePet.addEventListener('mouseenter', openHover);
  stagePet.addEventListener('mouseleave', closeHover);
  hoverCard.addEventListener('mouseenter', openHover);
  hoverCard.addEventListener('mouseleave', closeHover);

  // Precise continuous size slider & Appearance preview toggles
  const btnHeadphones = document.getElementById('btn-headphones');
  if (btnHeadphones) {
    btnHeadphones.addEventListener('click', () => {
      headphonesOn = !headphonesOn;
      btnHeadphones.setAttribute('aria-pressed', String(headphonesOn));
      renderHoverSessions(3);
      renderAllOnce();
    });
  }
  const btnCap = document.getElementById('btn-cap');
  if (btnCap) {
    btnCap.addEventListener('click', () => {
      capOn = !capOn;
      btnCap.setAttribute('aria-pressed', String(capOn));
      renderAllOnce();
    });
  }
  const btnSnow = document.getElementById('btn-snow');
  if (btnSnow) {
    btnSnow.addEventListener('click', () => {
      snowOn = !snowOn;
      btnSnow.setAttribute('aria-pressed', String(snowOn));
      renderAllOnce();
    });
  }
  const sizeSlider = document.getElementById('size-slider');
  const sizeReadout = document.getElementById('size-readout');
  if (sizeSlider) {
    const syncSlider = () => {
      heroPx = Math.max(2.4, Math.min(7.2, parseFloat(sizeSlider.value) || 4.2));
      targetHeroPx = isMinimized ? Math.min(heroPx, 3.6) : heroPx;
      renderHeroPx = targetHeroPx;
      if (sizeReadout) sizeReadout.textContent = `${Math.round((heroPx / 4.2) * 100)}%`;
      computeStageTarget();
      renderAllOnce();
    };
    sizeSlider.addEventListener('input', syncSlider);
  }

  // Attachments & real user typing trigger
  const attachRow = document.getElementById('attachment-row');
  const sampleFiles = ['PetWindow.cs', 'screenshot.png', 'Mascot.cs'];
  let fileIdx = 0;
  document.getElementById('add-attachment').addEventListener('click', () => {
    if (attachRow.children.length >= 3) {
      attachRow.innerHTML = '';
      attachRow.classList.remove('has-items');
    } else {
      const chip = document.createElement('span');
      chip.className = 'file-chip';
      chip.textContent = sampleFiles[fileIdx++ % sampleFiles.length];
      attachRow.appendChild(chip);
      attachRow.classList.add('has-items');
    }
    computeStageTarget();
  });

  const composerInput = document.getElementById('composer-input');
  composerInput.addEventListener('input', () => {
    composerInput.rows = Math.min(4, Math.max(1, composerInput.value.split('\n').length + (composerInput.value.length > 52 ? 1 : 0)));
    computeStageTarget();
    if (activeDesktopApp === 'app' && !dictationOn && !isMinimized) {
      manualHoldUntil = performance.now() + 2600;
      setHeroMood('Typing');
      clearTimeout(userTypingTimer);
      userTypingTimer = setTimeout(() => {
        if (activeDesktopApp === 'app' && activeChat === 'sandbox' && !dictationOn && !isMinimized) setHeroMood('Idle');
      }, 1500);
    }
  });
  if (ideComposerInput) {
    ideComposerInput.addEventListener('input', () => {
      if (activeDesktopApp === 'ide' && !isMinimized) {
        manualHoldUntil = performance.now() + 2400;
        setHeroMood('Typing');
      }
    });
  }

  // Antigravity CLI (agy) interactive terminal simulator + 5-edge perch switcher
  function appendCliLine(cls, html) {
    const row = document.createElement('div');
    row.className = `cli-entry ${cls}`;
    row.innerHTML = html;
    cliLog.appendChild(row);
    while (cliLog.children.length > 8) cliLog.removeChild(cliLog.firstElementChild);
    cliLog.scrollTop = cliLog.scrollHeight;
  }

  function escHtml(s) {
    return s.replace(/[&<>"']/g, (ch) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[ch]));
  }

  function runCliCommand(rawCmd) {
    const cmd = rawCmd.trim();
    if (!cmd) return;
    clearTimeout(userTypingTimer);
    clearTimeout(cliRunTimer);
    manualHoldUntil = performance.now() + 5500;
    if (isMinimized) setMinimized(false);
    if (activeDesktopApp !== 'cli') selectDesktopApp('cli');

    appendCliLine('cli-user', `<span class="cli-sigil">&gt;</span> <span>${escHtml(cmd)}</span>`);
    const lower = cmd.toLowerCase();

    if (lower === 'clear' || lower === 'cls') {
      cliLog.innerHTML = '';
      setHeroMood('Idle');
      if (cliFootStatus) cliFootStatus.textContent = 'gemini-3-pro [accept-edits]';
      return;
    }

    if (lower === '/help' || lower === 'help' || lower === 'agy --help') {
      setHeroMood('Reading');
      appendCliLine('cli-tool', `<span class="cli-ok">&#10003;</span> <span class="cli-tool-name">agy commands</span> <span class="cli-dim">/model · /approval · tests · clear</span>`);
      appendCliLine('cli-out', '  --model  --mode (accept-edits|auto|plan)  --continue');
      setTimeout(() => { if (activeDesktopApp === 'cli') setHeroMood('Terminal'); }, 800);
      return;
    }

    if (lower === '/model' || lower === 'agy models') {
      setHeroMood('Reading');
      if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (inspecting models)';
      cliRunTimer = setTimeout(() => {
        if (activeDesktopApp !== 'cli') return;
        appendCliLine('cli-tool', `<span class="cli-ok">&#10003;</span> <span class="cli-tool-name">/model</span> <span class="cli-dim">gemini-3-pro [high]</span>`);
        if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (accept-edits)';
        setHeroMood('Terminal');
      }, 900);
      return;
    }

    if (lower === '/approval' || lower === 'approval') {
      setHeroMood('Alert');
      appendCliLine('cli-warn', `<span class="cli-warn">!</span> <span>allow run_command "dotnet test"? [y/N]</span>`);
      if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (awaiting approval [y/N])';
      return;
    }

    if (lower === 'y' || lower === 'yes') {
      setHeroMood('Terminal');
      if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (running tool)';
      appendCliLine('cli-tool', `<span class="cli-dot">&#9679;</span> <span class="cli-tool-name">run_command</span> <span class="cli-dim">dotnet test</span>`);
      cliRunTimer = setTimeout(() => {
        if (activeDesktopApp !== 'cli') return;
        appendCliLine('cli-done', `<span class="cli-ok">&#10003;</span> <span>Approved (8/8 cross passed)</span>`);
        if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (accept-edits)';
        setHeroMood('Done');
        cliRunTimer = setTimeout(() => { if (activeDesktopApp === 'cli') setHeroMood('Terminal'); }, 1800);
      }, 1100);
      return;
    }

    setHeroMood('Terminal');
    if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (running agy)';
    appendCliLine('cli-tool', `<span class="cli-dot">&#9679;</span> <span class="cli-tool-name">run_command</span> <span class="cli-dim">${escHtml(cmd)}</span>`);
    cliRunTimer = setTimeout(() => {
      if (activeDesktopApp !== 'cli') return;
      appendCliLine('cli-done', `<span class="cli-ok">&#10003;</span> <span>22 Windows &amp; 8 Cross passed</span>`);
      if (cliFootStatus) cliFootStatus.textContent = '~/AgyPet (accept-edits)';
      setHeroMood('Done');
      cliRunTimer = setTimeout(() => { if (activeDesktopApp === 'cli') setHeroMood('Terminal'); }, 1800);
    }, 1200);
  }

  if (cliInput) {
    cliInput.addEventListener('input', () => {
      if (activeDesktopApp === 'cli' && !isMinimized) {
        manualHoldUntil = performance.now() + 2600;
        setHeroMood('Typing');
        clearTimeout(userTypingTimer);
        userTypingTimer = setTimeout(() => {
          if (activeDesktopApp === 'cli' && !isMinimized) setHeroMood('Terminal');
        }, 1500);
      }
    });
  }

  if (cliForm) {
    cliForm.addEventListener('submit', (e) => {
      e.preventDefault();
      const val = cliInput.value;
      cliInput.value = '';
      runCliCommand(val);
    });
  }

  document.querySelectorAll('.cli-mini-btn').forEach((btn) => {
    btn.addEventListener('click', () => runCliCommand(btn.dataset.cliCmd));
  });

  document.querySelectorAll('.cli-edge-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      cliEdge = btn.dataset.edge;
      document.querySelectorAll('.cli-edge-btn').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
      if (activeDesktopApp === 'cli') {
        computeStageTarget();
      }
    });
  });

  function applySkin(skin, persistPreferred = true) {
    currentSkin = (skin === 'dark' || skin === 'light' || skin === 'gemini') ? skin : 'classic';
    if (persistPreferred && currentSkin !== 'gemini') userPreferredSkin = currentSkin;
    else if (persistPreferred) userPreferredSkin = currentSkin;
    try { localStorage.setItem('agypet-skin', userPreferredSkin); } catch {}
    document.querySelectorAll('.skin-btn').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.skin === currentSkin)));
    if (hoverCard) hoverCard.dataset.skin = currentSkin;
    renderAllOnce();
  }
  try {
    const savedSkin = localStorage.getItem('agypet-skin');
    if (savedSkin === 'classic' || savedSkin === 'dark' || savedSkin === 'light' || savedSkin === 'gemini') applySkin(savedSkin, true);
    else applySkin('classic', true);
  } catch { applySkin('classic', true); }
  document.querySelectorAll('.skin-btn').forEach((b) => b.addEventListener('click', () => applySkin(b.dataset.skin, true)));
  function scrollToSection(sectionId) {
    const target = sectionId ? document.getElementById(sectionId) : null;
    const navWrap = document.querySelector('.nav-wrap');
    const offset = navWrap ? navWrap.getBoundingClientRect().height + 12 : 76;
    const y = target ? Math.max(0, target.getBoundingClientRect().top + window.scrollY - offset) : 0;
    if (window.location.hash) history.replaceState(null, '', window.location.pathname + window.location.search);
    window.scrollTo({ top: y, behavior: motionPaused ? 'auto' : 'smooth' });
  }

  document.querySelectorAll('.try-skin-btn').forEach((b) => b.addEventListener('click', () => {
    applySkin(b.dataset.trySkin, true);
    scrollToSection('demo');
  }));
  document.querySelectorAll('.trans-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      simTransitionStyle = btn.dataset.trans || 'hop';
      document.querySelectorAll('.trans-btn').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
    });
  });
  document.querySelectorAll('.gem-act-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      const m = btn.dataset.gemMood || 'Thinking';
      manualHoldUntil = performance.now() + 7000;
      document.querySelectorAll('.gem-act-btn').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
      if (isMinimized) setMinimized(false);
      if (activeDesktopApp !== 'gemini') selectDesktopApp('gemini');
      setHeroMood(m);
      if (geminiAgentMsg) {
        geminiAgentMsg.textContent = m === 'Searching' ? 'Searching sources across the web…'
          : (m === 'Working' ? 'Writing Canvas summary & code blocks…'
            : (m === 'Listening' ? 'Gemini Live listening…' : 'Thinking in Google Gemini Desktop…'));
      }
    });
  });
  if (geminiComposerInput) {
    geminiComposerInput.addEventListener('input', () => {
      if (activeDesktopApp === 'gemini' && !isMinimized) {
        manualHoldUntil = performance.now() + 2400;
        setHeroMood('Typing');
      }
    });
  }

  // Pause / Play motion toggle (WCAG 2.2.2)
  const motionBtn = document.getElementById('motion-toggle');
  const motionLabel = document.getElementById('motion-label');
  const iconPause = document.getElementById('icon-pause');
  const iconPlay = document.getElementById('icon-play');
  function syncMotionUi() {
    const label = motionPaused ? 'Play motion' : 'Pause motion';
    motionBtn.title = label;
    motionLabel.textContent = label;
    iconPause.classList.toggle('is-hidden', motionPaused);
    iconPlay.classList.toggle('is-hidden', !motionPaused);
  }
  syncMotionUi();
  motionBtn.addEventListener('click', () => {
    motionPaused = !motionPaused;
    syncMotionUi();
  });

  const bentoVisStage = document.getElementById('bento-vis-stage');
  const bentoVisLabel = document.getElementById('bento-vis-label');
  document.querySelectorAll('.vis-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      bentoVisMode = btn.dataset.vis;
      document.querySelectorAll('.vis-btn').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
      if (bentoVisStage) bentoVisStage.classList.toggle('is-fs', bentoVisMode === 'fullscreen');
      if (bentoVisLabel) {
        bentoVisLabel.textContent = bentoVisMode === 'fullscreen'
          ? 'Another app fullscreen · AgyPet auto-hidden'
          : (bentoVisMode === 'docked' ? 'Minimized · Glides to taskbar gap' : 'Perched on prompt bar · visible');
      }
      renderAllOnce();
    });
  });

  function renderAllOnce() {
    const navMood = performance.now() < celebrateUntilMs ? 'Done' : 'Idle';
    drawMascot(navMeta.ctx, navMeta.w, navMeta.h, 2.0, currentSkin, navMood, globalTick, { centerY: true, oyOffset: 0 }, navMeta.dpr, 3, simLookX, simLookY);
    if (tbAppMeta) drawMascot(tbAppMeta.ctx, tbAppMeta.w, tbAppMeta.h, 1.35, currentSkin === 'gemini' ? userPreferredSkin : currentSkin, 'Idle', globalTick, { centerY: true }, tbAppMeta.dpr);
    if (tbGemMeta) drawMascot(tbGemMeta.ctx, tbGemMeta.w, tbGemMeta.h, 1.35, 'gemini', 'Idle', globalTick, { centerY: true }, tbGemMeta.dpr);
    if (macTrayMeta) drawMascot(macTrayMeta.ctx, macTrayMeta.w, macTrayMeta.h, 1.15, 'light', 'Idle', 0, { centerY: true }, macTrayMeta.dpr);
    drawMascot(heroMeta.ctx, heroMeta.w, heroMeta.h, renderHeroPx, currentSkin, heroMood, globalTick, { hurt: hurtTicks, press: pressTicks, dance: danceTicks, headphones: headphonesOn, cap: capOn, snow: snowOn }, heroMeta.dpr, 3, simLookX, simLookY);
    moodTiles.forEach((t, i) => {
      const trackEyes = t.mood === 'Idle' || t.mood === 'LowUsage';
      if (!t.btn.hidden) drawMascot(t.ctx, t.w, t.h, 3.6, currentSkin, t.mood, globalTick + i * 3, 0, t.dpr, 3, trackEyes ? simLookX : 0, trackEyes ? simLookY : 0);
    });
    skinSamples.forEach((s, i) => drawMascot(s.ctx, s.w, s.h, 4.2, s.skin, s.mood, globalTick + i * 5, 0, s.dpr));
    if (bentoVisMeta) {
      const bm = bentoVisMode === 'docked' ? 'Multitasking' : (bentoVisMode === 'fullscreen' ? 'Sleeping' : 'Working');
      drawMascot(bentoVisMeta.ctx, bentoVisMeta.w, bentoVisMeta.h, 3.4, currentSkin, bm, globalTick, 0, bentoVisMeta.dpr);
    }
    if (bentoAudioMeta) {
      drawMascot(bentoAudioMeta.ctx, bentoAudioMeta.w, bentoAudioMeta.h, 3.8, currentSkin, 'Listening', globalTick, { headphones: true }, bentoAudioMeta.dpr, 3, simLookX, simLookY);
    }
    if (bentoCliMeta) {
      drawMascot(bentoCliMeta.ctx, bentoCliMeta.w, bentoCliMeta.h, 3.4, currentSkin, 'Terminal', globalTick + 7, 0, bentoCliMeta.dpr);
    }
  }

  // Zero-glitch reversible placement transitions (Arc Hop / Sky Swoop / Playful Skips / Sonic Dash / Portal Warp / Spring / Glide)
  let simHop = { active: false, sx: 0, sy: 0, ex: 0, ey: 0, spx: 4.2, epx: 4.2, dir: 1, t: 0, dur: 0.72, vx: 0, vy: 0, lastTs: 0 };

  function frame(now) {
    const dt = simHop.lastTs > 0 ? Math.min(0.05, Math.max(0.001, (now - simHop.lastTs) / 1000)) : 0.016;
    simHop.lastTs = now;
    computeStageTarget();

    let dispX = targetX, dispY = targetY;
    let scX = 1.0, scY = 1.0;
    const isChoreo = simTransitionStyle === 'hop' || simTransitionStyle === 'swoop' ||
      simTransitionStyle === 'skip' || simTransitionStyle === 'dash' || simTransitionStyle === 'warp';
    if (motionPaused || !posReady) {
      petX = targetX;
      petY = targetY;
      renderHeroPx = targetHeroPx;
      simHop.active = false;
      posReady = true;
    } else if (isChoreo) {
      const distToTarget = Math.hypot(targetX - petX, targetY - petY);
      if (simHop.active) {
        const curGoal = simHop.dir > 0 ? [simHop.ex, simHop.ey] : [simHop.sx, simHop.sy];
        const altGoal = simHop.dir > 0 ? [simHop.sx, simHop.sy] : [simHop.ex, simHop.ey];
        if (Math.hypot(targetX - altGoal[0], targetY - altGoal[1]) < 48) {
          simHop.dir = -simHop.dir;
        } else if (Math.hypot(targetX - curGoal[0], targetY - curGoal[1]) > 48) {
          simHop.sx = petX; simHop.sy = petY; simHop.ex = targetX; simHop.ey = targetY;
          simHop.spx = renderHeroPx; simHop.epx = targetHeroPx; simHop.dir = 1; simHop.t = 0;
        }
        simHop.t += dt * simHop.dir;
        const p = Math.max(0, Math.min(1, simHop.t / simHop.dur));
        if ((simHop.dir > 0 && p >= 1) || (simHop.dir < 0 && p <= 0)) {
          petX = targetX; petY = targetY; renderHeroPx = targetHeroPx;
          simHop.active = false;
        } else {
          const jx = simHop.ex - simHop.sx, jy = simHop.ey - simHop.sy;
          const jDist = Math.hypot(jx, jy);
          let travel = 0.5 - 0.5 * Math.cos(Math.PI * p);
          if (simTransitionStyle === 'swoop') {
            travel = p * p * p * (10 + p * (-15 + 6 * p));
            petX = simHop.sx + jx * travel;
            petY = simHop.sy + jy * travel;
            const arcH = Math.min(96, Math.max(36, jDist * 0.28));
            const stretch = Math.pow(Math.sin(Math.PI * p), 2) * 0.09;
            scX = 1.0 - stretch * 0.55; scY = 1.0 + stretch;
            dispX = petX; dispY = petY - Math.sin(Math.PI * Math.pow(p, 0.72)) * arcH;
          } else if (simTransitionStyle === 'skip') {
            const hops = jDist >= 260 ? 3 : 2;
            const wave = Math.abs(Math.sin(hops * Math.PI * p));
            const arcH = Math.min(48, Math.max(20, jDist * 0.14)) * (1 - 0.3 * p);
            petX = simHop.sx + jx * travel;
            petY = simHop.sy + jy * travel;
            if (wave > 0.14) {
              const st = Math.pow((wave - 0.14) / 0.86, 0.85) * 0.08;
              scX = 1.0 - st * 0.55; scY = 1.0 + st;
            }
            dispX = petX; dispY = petY - wave * arcH;
          } else if (simTransitionStyle === 'warp') {
            if (p < 0.32) {
              const u = p / 0.32; const s = Math.sin(u * Math.PI * 0.5);
              travel = 0; petX = simHop.sx; petY = simHop.sy;
              scX = 1 - 0.85 * s; scY = 1 - 0.78 * s; dispX = petX; dispY = petY - s * 8;
            } else if (p < 0.68) {
              const u = (p - 0.32) / 0.36; travel = 0.5 - 0.5 * Math.cos(Math.PI * u);
              petX = simHop.sx + jx * travel; petY = simHop.sy + jy * travel;
              const zip = Math.sin(u * Math.PI);
              scX = 0.15 + 0.16 * zip; scY = 0.22 - 0.06 * zip;
              dispX = petX; dispY = petY - 8 - zip * 10;
            } else {
              const u = (p - 0.68) / 0.32; const g = Math.sin(u * Math.PI * 0.5);
              travel = 1; petX = simHop.ex; petY = simHop.ey;
              scX = 0.15 + 0.85 * g; scY = 0.22 + 0.78 * g;
              dispX = petX; dispY = petY - (1 - g) * 8;
            }
          } else if (simTransitionStyle === 'dash') {
            const dxu = jDist > 1 ? jx / jDist : 1, dyu = jDist > 1 ? jy / jDist : 0;
            const coilD = Math.min(14, jDist * 0.05);
            if (p < 0.22) {
              const u = p / 0.22; const c = Math.sin(u * Math.PI * 0.5);
              travel = 0; petX = simHop.sx; petY = simHop.sy;
              dispX = petX - dxu * coilD * c; dispY = petY - dyu * coilD * c;
              scX = 1 + 0.13 * c; scY = 1 - 0.15 * c;
            } else {
              const u = (p - 0.22) / 0.78; const v = 1 - Math.pow(1 - u, 3);
              travel = v; petX = simHop.sx + jx * travel; petY = simHop.sy + jy * travel;
              const blur = Math.sin(Math.PI * u); const tail = 1 - Math.pow(u, 3);
              scX = 1 + ((1 - u) * 0.13 + blur * 0.12) * tail;
              scY = 1 - ((1 - u) * 0.15 + blur * 0.06) * tail;
              const sxO = simHop.sx - dxu * coilD, syO = simHop.sy - dyu * coilD;
              dispX = sxO + (simHop.ex - sxO) * v;
              dispY = syO + (simHop.ey - syO) * v - blur * 5;
            }
          } else {
            const arcH = Math.min(82, Math.max(28, jDist * 0.24));
            petX = simHop.sx + jx * travel;
            petY = simHop.sy + jy * travel;
            const st = Math.pow(Math.sin(2 * Math.PI * p), 2) * 0.085;
            scX = 1.0 - st * 0.65; scY = 1.0 + st;
            dispX = petX;
            dispY = petY - Math.sin(Math.PI * p) * arcH;
          }
          renderHeroPx = simHop.spx + (simHop.epx - simHop.spx) * travel;
        }
      } else if (distToTarget > 32) {
        simHop.active = true;
        simHop.sx = petX; simHop.sy = petY;
        simHop.ex = targetX; simHop.ey = targetY;
        simHop.spx = renderHeroPx; simHop.epx = targetHeroPx;
        simHop.dir = 1; simHop.t = 0;
        simHop.dur = simTransitionStyle === 'warp' ? 0.44
          : (simTransitionStyle === 'dash' ? Math.max(0.42, Math.min(0.60, 0.38 + distToTarget / 1800))
          : Math.max(0.56, Math.min(0.95, 0.48 + distToTarget / 1100)));
        dispX = petX; dispY = petY;
      } else {
        petX += (targetX - petX) * 0.28;
        petY += (targetY - petY) * 0.28;
        renderHeroPx += (targetHeroPx - renderHeroPx) * 0.28;
        dispX = petX; dispY = petY;
      }
    } else if (simTransitionStyle === 'spring') {
      simHop.active = false;
      const dx = targetX - petX, dy = targetY - petY;
      const damp = Math.exp(-10 * dt);
      simHop.vx = (simHop.vx + dx * 180 * dt) * damp;
      simHop.vy = (simHop.vy + dy * 180 * dt) * damp;
      petX += simHop.vx * dt;
      petY += simHop.vy * dt;
      renderHeroPx += (targetHeroPx - renderHeroPx) * 0.22;
      dispX = petX; dispY = petY;
    } else {
      simHop.active = false;
      petX += (targetX - petX) * 0.22;
      petY += (targetY - petY) * 0.22;
      renderHeroPx += (targetHeroPx - renderHeroPx) * 0.22;
      dispX = petX; dispY = petY;
    }
    stagePet.style.transformOrigin = '50% 100%';
    stagePet.style.transform = `translate3d(${dispX.toFixed(1)}px, ${dispY.toFixed(1)}px, 0) scale(${scX.toFixed(3)}, ${scY.toFixed(3)})`;

    if (!motionPaused && now - lastTickAt >= 85) {
      lastTickAt = now;
      globalTick++;
      if (hurtTicks > 0) hurtTicks--;
      if (pressTicks > 0) pressTicks--;
      if (danceTicks > 0) danceTicks--;
      renderAllOnce();
    }
    requestAnimationFrame(frame);
  }

  window.addEventListener('resize', () => {
    posReady = false;
    computeStageTarget();
  });
  renderAllOnce();
  requestAnimationFrame(frame);

  document.querySelectorAll('a[href^="#"]').forEach((anchor) => {
    anchor.addEventListener('click', (e) => {
      const href = anchor.getAttribute('href') || '';
      if (!href.startsWith('#')) return;
      e.preventDefault();
      if (drawer && !drawer.hidden) setDrawerOpen(false);
      const id = (href === '#' || href === '#top') ? '' : href.slice(1);
      scrollToSection(id);
    });
  });

  // ---- 3. Distortion-Free Fixed-Width Sliding Navbar Bar ----
  const navLinksWrap = document.getElementById('pill-nav-links');
  const navBar = document.getElementById('nav-bar');
  if (navLinksWrap && navBar) {
    navLinksWrap.querySelectorAll('.nav-item').forEach((item) => {
      const move = () => {
        const ir = item.getBoundingClientRect();
        const nr = navLinksWrap.getBoundingClientRect();
        const centerX = (ir.left - nr.left) + (ir.width * 0.5) - 10;
        navBar.style.transform = `translateX(${centerX.toFixed(1)}px)`;
        navBar.style.opacity = '1';
      };
      item.addEventListener('mouseenter', move);
      item.addEventListener('focus', move);
    });
    navLinksWrap.addEventListener('mouseleave', () => {
      navBar.style.opacity = '0';
    });
  }

  // ---- 4. Mobile Navigation Drawer (100dvh, Escape close, optical blur icon swap) ----
  const menuBtn = document.getElementById('menu-toggle');
  const drawer = document.getElementById('mobile-drawer');
  const iconMenu = document.getElementById('icon-menu');
  const iconClose = document.getElementById('icon-close');

  function setDrawerOpen(open) {
    drawer.hidden = !open;
    menuBtn.setAttribute('aria-expanded', String(open));
    iconMenu.classList.toggle('is-hidden', open);
    iconClose.classList.toggle('is-hidden', !open);
  }

  menuBtn.addEventListener('click', () => setDrawerOpen(drawer.hidden));
  drawer.querySelectorAll('a').forEach((a) => a.addEventListener('click', () => setDrawerOpen(false)));
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && !drawer.hidden) setDrawerOpen(false);
  });

  // ---- 5. Modern Web Guidance 2-State Dark Mode Override ----
  const metaScheme = document.querySelector('meta[name="color-scheme"]');
  const themeBtn = document.getElementById('theme-toggle');
  const iconSun = document.getElementById('icon-sun');
  const iconMoon = document.getElementById('icon-moon');
  const themeLabel = document.getElementById('theme-label');
  const darkMql = window.matchMedia('(prefers-color-scheme: dark)');

  function getRenderedScheme() {
    let stored = null;
    try { stored = localStorage.getItem('color-scheme'); } catch {}
    if (stored === 'dark' || stored === 'light') return stored;
    return darkMql.matches ? 'dark' : 'light';
  }

  function syncThemeIcons() {
    const isDark = getRenderedScheme() === 'dark';
    iconSun.classList.toggle('is-hidden', !isDark);
    iconMoon.classList.toggle('is-hidden', isDark);
    themeLabel.textContent = isDark ? 'Switch to light theme' : 'Switch to dark theme';
  }

  themeBtn.addEventListener('click', () => {
    const target = getRenderedScheme() === 'dark' ? 'light' : 'dark';
    const sys = darkMql.matches ? 'dark' : 'light';
    if (target === sys) {
      try { localStorage.removeItem('color-scheme'); } catch {}
      metaScheme.content = 'light dark';
    } else {
      try { localStorage.setItem('color-scheme', target); } catch {}
      metaScheme.content = target;
    }
    syncThemeIcons();
  });

  darkMql.addEventListener('change', syncThemeIcons);
  window.addEventListener('storage', (e) => {
    if (e.key === 'color-scheme') {
      metaScheme.content = e.newValue ?? 'light dark';
      syncThemeIcons();
    }
  });
  syncThemeIcons();

  // ---- 6. OS-Smart Download Selector + Copy Snippet ----
  const OS_BUILDS = {
    'win': {
      label: 'Download AgyPet.exe',
      url: 'https://github.com/yvs1n/agypet/releases/latest/download/AgyPet.exe',
      cmd: '.\\build.ps1',
    },
    'mac': {
      label: 'Download AgyPet-macOS.dmg',
      url: 'https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-macOS.dmg',
      cmd: 'open AgyPet-macOS.dmg',
    },
    'linux-x64': {
      label: 'Download AgyPet-linux-x64',
      url: 'https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-x64',
      cmd: 'chmod +x AgyPet-linux-x64 && ./AgyPet-linux-x64',
    },
    'linux-arm64': {
      label: 'Download AgyPet-linux-arm64',
      url: 'https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-arm64',
      cmd: 'chmod +x AgyPet-linux-arm64 && ./AgyPet-linux-arm64',
    },
  };
  let activeOsCmd = '.\\build.ps1';
  const heroDlBtn = document.getElementById('hero-download-btn');
  const heroDlLabel = document.getElementById('hero-download-label');
  const navDlBtn = document.getElementById('nav-download-btn');
  const installCmdEl = document.getElementById('install-cmd');
  const osBtns = Array.from(document.querySelectorAll('.os-btn'));
  const mobileDlBtn = document.querySelector('.mobile-dl-btn');

  function triggerDownloadCelebration(fileName) {
    celebrateUntilMs = performance.now() + 3600;
    const prevMood = heroMood;
    if (isMinimized) setMinimized(false);
    if (activeDesktopApp === 'app' && activeChat === 'settings') selectChat('overlay');
    setHeroMood('Done');
    showSimToast(`Downloading ${fileName || 'AgyPet'} — see you above your prompt box!`, 3600);
    setTimeout(() => {
      if (performance.now() >= celebrateUntilMs && heroMood === 'Done' && prevMood && prevMood !== 'Done') {
        setHeroMood(prevMood);
      }
      renderAllOnce();
    }, 3650);
  }

  if (heroDlBtn) {
    heroDlBtn.addEventListener('click', () => triggerDownloadCelebration(heroDlLabel ? heroDlLabel.textContent.replace('Download ', '') : 'AgyPet'));
  }
  if (navDlBtn) {
    navDlBtn.addEventListener('click', () => triggerDownloadCelebration(heroDlLabel ? heroDlLabel.textContent.replace('Download ', '') : 'AgyPet'));
  }
  if (mobileDlBtn) {
    mobileDlBtn.addEventListener('click', () => triggerDownloadCelebration('AgyPet'));
  }

  function selectOsBuild(osKey) {
    const info = OS_BUILDS[osKey] || OS_BUILDS.win;
    if (heroDlBtn) heroDlBtn.href = info.url;
    if (heroDlLabel) heroDlLabel.textContent = info.label;
    if (navDlBtn) {
      navDlBtn.href = info.url;
      navDlBtn.setAttribute('aria-label', info.label);
    }
    if (mobileDlBtn) { mobileDlBtn.href = info.url; mobileDlBtn.textContent = info.label; }
    if (installCmdEl) installCmdEl.textContent = info.cmd;
    activeOsCmd = info.cmd;
    osBtns.forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.os === osKey)));

    activeOsScreen = osKey === 'mac' ? 'mac' : (osKey.startsWith('linux') ? 'linux' : 'win');
    syncDesktopLabels();
    computeStageTarget();
    renderAllOnce();
  }

  osBtns.forEach((b) => b.addEventListener('click', () => selectOsBuild(b.dataset.os)));
  try {
    const plat = ((navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || navigator.userAgent || '').toLowerCase();
    const ua = (navigator.userAgent || '').toLowerCase();
    if (plat.includes('mac')) selectOsBuild('mac');
    else if (plat.includes('linux') && (ua.includes('aarch64') || ua.includes('arm64'))) selectOsBuild('linux-arm64');
    else if (plat.includes('linux')) selectOsBuild('linux-x64');
    else selectOsBuild('win');
  } catch {}

  const copyBtn = document.getElementById('copy-cmd');
  const iconCopy = document.getElementById('icon-copy');
  const iconCheck = document.getElementById('icon-check');
  let copyReset = 0;
  copyBtn.addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(activeOsCmd); } catch {}
    iconCopy.classList.add('is-hidden');
    iconCheck.classList.remove('is-hidden');
    clearTimeout(copyReset);
    copyReset = setTimeout(() => {
      iconCheck.classList.add('is-hidden');
      iconCopy.classList.remove('is-hidden');
    }, 1400);
  });

  // ---- 7. Feedback Form (GitHub Issue + Clipboard + Draft Restore) ----
  const fbForm = document.getElementById('feedback-form');
  const fbMsg = document.getElementById('feedback-msg');
  const fbStatus = document.getElementById('feedback-status');
  const fbCopy = document.getElementById('feedback-copy');
  let fbCategory = 'Reaction Idea';

  try {
    const savedDraft = localStorage.getItem('agypet-feedback-draft');
    if (savedDraft) fbMsg.value = savedDraft;
  } catch {}

  fbMsg.addEventListener('input', () => {
    try { localStorage.setItem('agypet-feedback-draft', fbMsg.value); } catch {}
  });
  fbMsg.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
      e.preventDefault();
      fbForm.requestSubmit();
    }
  });

  document.querySelectorAll('.fb-cat').forEach((btn) => {
    btn.addEventListener('click', () => {
      fbCategory = btn.dataset.cat;
      document.querySelectorAll('.fb-cat').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
    });
  });

  fbForm.addEventListener('submit', (e) => {
    e.preventDefault();
    const text = fbMsg.value.trim();
    if (!text) {
      fbStatus.textContent = 'Please write a short note first.';
      fbMsg.focus();
      return;
    }
    const label = fbCategory === 'Bug Report' ? 'bug' : (fbCategory === 'Reaction Idea' || fbCategory === 'Feature Request' ? 'enhancement' : '');
    const title = encodeURIComponent(`[AgyPet ${fbCategory}] ${text.slice(0, 56)}${text.length > 56 ? '…' : ''}`);
    const body = encodeURIComponent(`${text}\n\n---\nSubmitted from AgyPet website (Skin: ${currentSkin})`);
    const labelParam = label ? `&labels=${label}` : '';
    window.open(`https://github.com/yvs1n/agypet/issues/new?title=${title}&body=${body}${labelParam}`, '_blank', 'noopener,noreferrer');
    fbStatus.textContent = 'Opened pre-filled GitHub issue.';
    try { localStorage.removeItem('agypet-feedback-draft'); } catch {}
  });

  fbCopy.addEventListener('click', async () => {
    const text = fbMsg.value.trim();
    if (!text) {
      fbStatus.textContent = 'Please write a short note first.';
      fbMsg.focus();
      return;
    }
    const formatted = `[AgyPet ${fbCategory}]\n${text}\n\n-- Skin: ${currentSkin}`;
    try { await navigator.clipboard.writeText(formatted); } catch {}
    fbStatus.textContent = 'Copied feedback to clipboard.';
  });

  // ---- 8. IntersectionObserver Fallback for Scroll-Driven Entry Effects ----
  if (!CSS.supports('(animation-timeline: view()) and (animation-range: entry)') &&
      window.matchMedia('(prefers-reduced-motion: no-preference)').matches) {
    const items = document.querySelectorAll('.reveal-on-scroll');
    items.forEach((el) => el.classList.add('reveal-fallback-hidden'));
    const io = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) {
          entry.target.classList.remove('reveal-fallback-hidden');
          entry.target.classList.add('reveal-fallback-shown');
          io.unobserve(entry.target);
        }
      });
    }, { threshold: 0.15 });
    items.forEach((el) => io.observe(el));
  }
})();
