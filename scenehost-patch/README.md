# Починка шейдера «Lost Landscape» в SceneHost

## Причина
glslang не принимает директиву препроцессора (`#if/#else/#endif`) внутри аргументов
вызова макроса-функции и падает с `'macro expansion' : unexpected '#' mix`.
В прологе SceneHost `mix` объявлен как макрос `#define mix(a,b,t) lerp((a),(b),(t))`,
а `genericparticle.frag` выбирает один из аргументов `mix(...)` через `#if`.
Ошибка воспроизведена на том же glslang из `.deps/glslang` (исходники
scenehost-2.1.2-maybi.1): с `mix(` ошибка, с `lerp(` шейдер собирается.

## Правка
`PreShaderHeader` перед glslang переименовывает в `lerp(` только те вызовы `mix(`,
у которых внутри скобок есть директива. Все остальные `mix` идут через макрос как
раньше, так что другие сцены не меняются. Пропускаются: строки `#define`,
обращения `.mix(`, комментарии, несбалансированные скобки.

Тесты в `engine/tests/tests/shader-parse/shader_parse_tests.cpp`:
- `PreShaderHeaderRenamesMixCallSpanningDirective`
- `CompileSceneShaderVariantAcceptsDirectiveInsideMixCall` (обе ветки `#if`)

## Как применить на ПК
В `D:\Coder\MayBi-SceneHost` (пути в патче от корня исходников, `engine/...`):

    git apply --check 0001-shader-mix-spanning-directive.patch
    git am 0001-shader-mix-spanning-directive.patch

Затем собрать и прогнать `shader-parse-tests`, открыть «Lost Landscape».

## Что не проверено в облаке
Полную сборку движка (Windows, LLVM-MinGW) и тесты из репозитория здесь не запускал.
Функция проверена отдельно (15 случаев, ASan/UBSan) и на glslangValidator.
Самого файла сцены у облака нет: если после этой ошибки в шейдере есть другие,
они проявятся при запуске.
