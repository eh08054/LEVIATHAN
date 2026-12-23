// shared by the lux mock-ups: line icons and asset paths
const ART = "../../../../Assets/Resources/Art/";
const I = {
  edu: '<path d="M3 6c3-1.5 6-1.5 9 0v13c-3-1.5-6-1.5-9 0zM21 6c-3-1.5-6-1.5-9 0v13c3-1.5 6-1.5 9 0z"/>',
  psy: '<path d="M9 4a4 4 0 0 0-4 4 3.5 3.5 0 0 0-1 6 4 4 0 0 0 5 5h1V4zM15 4a4 4 0 0 1 4 4 3.5 3.5 0 0 1 1 6 4 4 0 0 1-5 5h-1V4z"/>',
  tech: '<rect x="6" y="6" width="12" height="12" rx="1.5"/><rect x="9.5" y="9.5" width="5" height="5"/><path d="M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/>',
  life: '<path d="M7 3c0 6 10 6 10 12s-10 3-10 6M17 3c0 6-10 6-10 12M9 6h6M9 18h6M8.5 12h7"/>',
  board: '<rect x="3" y="4" width="18" height="13" rx="1.5"/><path d="M8 21h8M12 17v4M7 13l3-3 3 2 4-5"/>',
  shadow: '<rect x="6" y="6" width="12" height="12" rx="1.5"/><path d="M12 6v12M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/>',
  auto: '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9 7 7M17 17l2.1 2.1M4.9 19.1 7 17M17 7l2.1-2.1"/>',
  assist: '<path d="M4 5h16v11H9l-5 4z"/><path d="M8 10h.01M12 10h.01M16 10h.01"/>',
  twin: '<path d="M3 8l9-5 9 5-9 5z"/><path d="M3 13l9 5 9-5M3 17.5l9 5 9-5"/>',
  stop: '<path d="M12 3v8"/><path d="M6.3 6.3a8 8 0 1 0 11.4 0"/>',
  lock: '<rect x="6" y="11" width="12" height="9" rx="1"/><path d="M8.5 11V8a3.5 3.5 0 0 1 7 0v3"/>',
  unlock: '<rect x="6" y="11" width="12" height="9" rx="1"/><path d="M8.5 11V8a3.5 3.5 0 0 1 6.8-1.2"/>',
  event: '<path d="M5 4h14v16H5z"/><path d="M8 8h8M8 12h8M8 16h5"/>',
  fork: '<circle cx="6" cy="6" r="2"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="12" r="2"/><path d="M8 6h4l4 6M8 18h4l4-6"/>',
  flask: '<path d="M9 3h6M10 3v6l-5 9a2 2 0 0 0 1.8 3h10.4a2 2 0 0 0 1.8-3l-5-9V3"/><path d="M7.5 15h9"/>',
  clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  bolt: '<path d="M13 2 6 13h5l-1 9 7-11h-5z"/>',
  policy: '<path d="M6 3h9l4 4v14H6z"/><path d="M9 12l2 2 4-4"/>',
  hand: '<path d="M7 11V5.5a1.5 1.5 0 0 1 3 0V10M10 9.5V4a1.5 1.5 0 0 1 3 0v6M13 9.5V5.5a1.5 1.5 0 0 1 3 0V12M16 10a1.5 1.5 0 0 1 3 0v4a7 7 0 0 1-7 7h-1a6 6 0 0 1-5-2.7L3.5 14a1.5 1.5 0 0 1 2.5-1.7L7 14"/>',
  speed: '<path d="M4 16a8 8 0 1 1 16 0"/><path d="m12 16 4-5"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/>',
  power: '<path d="M12 3l7 4v6c0 4-3 7-7 8-4-1-7-4-7-8V7z"/><path d="M12 8v5M10 11h4"/>',
  check: '<path d="m5 12 5 5 9-10"/>',
  chart: '<path d="M4 20V4M4 20h16"/><path d="m7 15 4-4 3 3 5-6"/>',
  coin: '<circle cx="12" cy="12" r="8"/><path d="M14.5 9.5c-.5-1-1.5-1.5-2.5-1.5-1.5 0-2.5.8-2.5 2s1 1.6 2.5 2 2.5.8 2.5 2-1 2-2.5 2c-1 0-2-.5-2.5-1.5M12 6.5v1.5M12 16v1.5"/>',
  person: '<circle cx="12" cy="8" r="3.5"/><path d="M5 20a7 7 0 0 1 14 0"/>',
  eye: '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
  arrow: '<path d="M4 12h15M14 7l5 5-5 5"/>',
  map: '<path d="M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z"/><path d="M9 4v14M15 6v14"/>',
  cam: '<path d="M3 7h12v10H3z"/><path d="m15 10 6-3v10l-6-3"/>',
  warn: '<path d="M12 3 2 20h20z"/><path d="M12 10v4M12 17v.5"/>',
  mic: '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/>',
  route: '<circle cx="6" cy="18" r="2"/><circle cx="18" cy="6" r="2"/><path d="M8 18h6a4 4 0 0 0 0-8h-4a4 4 0 0 1 0-8h6"/>',
  face: '<circle cx="12" cy="12" r="9"/><path d="M9 10h.01M15 10h.01M8.5 15.5c2 1.5 5 1.5 7 0"/>',
  pulse: '<path d="M2 12h4l3-7 4 14 3-7h6"/>',
  shield: '<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
  chat: '<path d="M4 5h16v11H9l-5 4z"/>',
  stamp: '<path d="M9 3h6v6l3 3v3H6v-3l3-3z"/><path d="M4 20h16"/>',
  build: '<path d="M3 21h18M5 21V10l5-3v14M10 9l9-4v16"/><path d="M13 10h3M13 14h3"/>',
};
const svg = k => `<svg class="i" viewBox="0 0 24 24">${I[k] || ""}</svg>`;
const fill = root => (root || document).querySelectorAll("[data-i]").forEach(e => e.innerHTML = svg(e.dataset.i));
const el = (parent, cls, html, css) => { const e = document.createElement("div"); e.className = cls; if (html) e.innerHTML = html; if (css) Object.assign(e.style, css); parent.appendChild(e); return e; };

// the observation scene's people (x, y in a 1536x1024 picture shown at a given scale)
const PEOPLE = [
  [210, 300, "c03", "#C-03 박만수", 62], [360, 330, "s1", "", 55], [520, 300, "s2", "", 70], [640, 420, "s3", "", 48],
  [760, 380, "c10", "#C-10 류시온", 58], [900, 460, "s4", "", 66], [1010, 330, "s5", "", 52], [1100, 470, "s6", "", 74],
  [300, 480, "s2", "", 60], [470, 520, "s1", "", 57], [1180, 360, "s3", "", 61], [820, 540, "s5", "", 50],
];
const sprite = id => `${ART}Sim/Sprites/${id}_front0.png`;
const CAMS = [["culture", "문화·여가", ""], ["shop", "상업", "w"], ["admin", "관리", ""], ["home", "주거", "w"], ["edu", "교육", ""],
  ["logistics", "물류·산업", "b"], ["energy", "에너지·발전", ""], ["research", "연구·개발", ""], ["medical", "의료·생명", "w"], ["security", "치안·보안", ""]];
