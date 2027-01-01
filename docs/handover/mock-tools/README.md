# Инструменты макетов (Python)

Этим кодом нарисованы все макеты настроек и все наброски плана. Нужны Python 3, Pillow, cairosvg и шрифт Inter (`/usr/share/fonts/opentype/inter/Inter-*.otf`).

Пути в скриптах были облачные. Перед запуском поменяй их на пути этой ветки (например, `sed -i` по всем `*.py`):

| В скриптах | Что это | Где теперь |
|---|---|---|
| `/home/user/mock` | эти скрипты | `docs/handover/mock-tools` |
| `/home/user/assets` | знак MayBi и обои превью | `docs/handover/mock-tools/assets` |
| `/home/claude/shots/after19` | снимки настоящей сборки PR 89 (боковое меню, превью, значки) | `docs/handover/shots` |
| `/home/claude/mk` | куда сохраняются готовые макеты | любая папка, например `docs/settings-focus/pages` |
| `/mnt/project-files/settings-v3/plan` | собранная страница плана | `docs/settings-plan-page` |
| `/mnt/project-files/maybi-map` | карта кода | `docs/handover/maybi-map` |
| `/home/claude/maybi/src/MayBi` | исходники MayBi (для слов и значков) | `src/MayBi` в этом репозитории |

Главное:
- `pg2.py` — шаблон страницы настроек версии 2 (карточки, капсула «Применить», шапка, превью с виньеткой, крупные переключатели). `pg.py` — шаблон первой версии.
- `p2_layout.py`, `p2_visibility.py`, `p2_controls.py`, `p2_pet.py` — макеты страниц 1–4 версии 2 (`docs/settings-focus/pages/v2-0*.png`).
- `rbadge.py` — цветные значки строк в стиле приложения (кэш на диске в `.badge_cache`, без него один значок рисуется ~45 с). Имена рисунков только из `rbadge.D['glyphs']`.
- `build_plan2.py` + `plan_template.html` — собирают страницу плана из всех решений (`docs/settings-plan-page/index.html`). `ideas5…15.py` — наброски кругов идей.
- Имена картинок должны быть уникальными: перед записью проверяй, что файла с таким именем ещё нет (`build_plan2.py` предупреждает о дублях и о повторах пунктов).
