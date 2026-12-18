# MiniMax H3 Image

[Назад к списку](../README.md) · [Источник по модели](https://huggingface.co/MiniMaxAI/MiniMax-H3-Image) · [Шаблон сайта](../../../src/RenderCantata.Web/Workflows/minimax-image.api.json)

## Что уже подключено на 2026.12.17

Идентификатор `minimax-image`. Вход — текст и правка по референсам. Выход — один PNG через SaveImage (9). Настройки — 6, CFG 1, рефы, без негатива. Поле негативного промпта — нет. Лимит сайта — до четырёх PNG или JPEG по 10 МБ, порядок значим.

## Геометрия

Узел 5, шаг 32. При 0×0 ориентируется на масштабированный первый реф или 2048×2048 без него. Начальное значение сайта — 768×1152 для генерации без референса.

## Что можно добавить и почему

Перестановка и назначение ролей через <Picture 1>, <Picture 2>. Первое изображение редактируется. Лимит расширять только после замера памяти версии pruned W4A8. Это направления для проверки, без гарантии качества на текущих весах.

## Состав исходного графа

| Узел | Тип | Файл или параметры |
|---|---|---|
| 2 | UNETLoader | weight_dtype=default, unet_name=minimax_h3_image_pruned_w4a8.safetensors |
| 3 | CLIPLoader | device=default, type=minimax, clip_name=qwen3vl_32b_minimax_h3_nvfp4_awq.safetensors |
| 4 | VAELoader | vae_name=minimax_h3_image_vae_fp16.safetensors |
| 5 | MiniMaxH3ImageConditioning | width=768, height=1152 |
| 6 | ConditioningZeroOut | — |
| 7 | KSampler | steps=6, cfg=1, sampler_name=euler, scheduler=simple, denoise=1 · seed из попытки |
| 8 | VAEDecode | — |
| 9 | SaveImage | — |

## Повторная проверка

Сверить class_type и входы с /object_info, имена весов с вариантами соответствующих Loader. В истории одной контрольной попытки сверить seed, параметры сэмплера и размер результата с PNG. Изменять по одному параметру при фиксированных остальных. Личные промпты и файлы в эту папку не переносить.

## Активные сценарии после разделения

- [По тексту](../../../src/RenderCantata.Web/Workflows/minimax-image.generate.api.json) — `minimax-image/generate`, версия 1, 6 шагов.
- [Правка](../../../src/RenderCantata.Web/Workflows/minimax-image.api.json) — `minimax-image/edit`, версия 1, 6 шагов.

## Мини-гид · 2026.12.17

[Назначение по материалам разработчика](https://huggingface.co/MiniMaxAI/MiniMax-H3-Image) — Детальные сцены и редактирование по инструкциям.

Полезна для фактур, предметов и объединения нескольких фото. Первый кадр задаёт основу. При нескольких фото нужно указывать роли. Негативного поля нет.

Теги для выбора на сайте — Фотореализм, Правка, Несколько фото.

- [По тексту](../../../src/RenderCantata.Web/Workflows/minimax-image.generate.api.json) — Создать детализированную сцену со светом и фактурами.
- [Правка](../../../src/RenderCantata.Web/Workflows/minimax-image.api.json) — Изменить первое фото с опорой на остальные. Укажите номера изображений.
