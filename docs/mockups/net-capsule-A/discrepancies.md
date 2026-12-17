# PR 65 (in test) vs approved mockup A (net-capsule-redesign/net-A.png) + user's pill (uploads 15a945f8…)

Important: PR 65 was only compiled on Linux and passed CI logic tests. Nobody looked at a real render of the WPF panels before merging. That is the main failure.

## Matches (by code, not verified visually)
- Service block removed from the Internet panel; moved to Settings > MayFinder > "Подсчёт трафика приложений".
- All connections shown at once (rows per adapter, VPN marked "уже в общем трафике"); list hidden when only one connection.
- Session pill exists as its own card: "{name} · за сеанс", ↓/↑ totals, "в сети" badge (user's photo).
- Big ↓ Получение / ↑ Отправка values, chart with teal download area and peach upload line.
- Idle background apps folded under "Фоновые службы без трафика · N".
- Capsule: ↓ first in teal, ↑ second in peach.

## Differs from mockup
1. Capsule: mockup has a small separate sparkline to the RIGHT of the two lines; code draws a faint full-width trace BEHIND the text (opacity .16).
2. App rows: mockup has 40px colored rounded-square icons, ~64px rows, share bar under the name, ↓ bold / ↑ small muted on the right. Code has 16px icons and 32px rows.
3. Memory panel: mockup has a ring "67% занято" beside "21,4 ГБ / из 32 ГБ / Свободно 10,6 ГБ / 2 × DDR5 · 6000 МГц". Code still uses the old linear ProgressBar and a separate "Модули RAM" card.
4. Memory processes: mockup rows have colored app icons; code rows have name + bar + value without icons.
5. Monitoring hub: mockup footer is one line "Показывать в Пуске · CPU · RAM · Интернет"; code shows a second card with a list of toggles. Panel title still not "Мониторинг".
6. Network footer: mockup puts "Учитывается TCP IPv4 · без UDP, QUIC и IPv6" under the cards; code keeps the status line inside the apps card.
7. Chart axis: mockup "1 мин назад … сейчас"; code shows "Собираю график…" / "N с назад" until full.
8. Disk, disk activity and PC health panels were not restyled at all (only CPU/GPU got colored meters).
9. Card corner radius / padding / font sizes were never checked against the mockup on a real render.

## Code locations
- src/MayBi/Features/MayFinder/MayFinderWidgetsNetwork.cs (panel, NetworkChart, NetworkTone colors)
- MayFinderWidgetsHub.cs (hub), MayFinderWidgetsDetail.cs (RAM/CPU/GPU), MayFinderCapsuleVisual.cs (capsule)
- UI/Settings/SettingsNetworkService.cs (service section)
- Mockup generator: net-capsule-redesign/mockup-scripts/net.py (exact sizes/colors used in A)
