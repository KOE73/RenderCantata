# Ideogram 4.6

[Назад к списку](../README.md) · [Источник по модели](https://github.com/ideogram-oss/ideogram4.6/blob/main/docs/prompting.md) · [Шаблон сайта](../../../src/RenderCantata.Web/Workflows/ideogram.api.json)

## Что уже подключено на 2026.12.17

Идентификатор `ideogram`. Вход — текст и правка по референсам. Выход — один PNG через SaveImage (9). Настройки — 12, BasicGuider, рефы, без негатива. Поле негативного промпта — нет. Лимит сайта — до четырёх PNG или JPEG по 10 МБ, порядок значим.

## Геометрия

Согласовать узлы 16 и 11 и соотношение в описании. Шаг 16. [Ограничения версии dev](https://huggingface.co/ideogram-ai/Ideogram-4.6-dev) не гарантируют работу на максимуме в нашей сборке. Начальное значение сайта — 768×1152 для генерации без референса.

## Что можно добавить и почему

Разделить текст, палитру, композицию и инструкцию правки. Сейчас даже для правки отправляется high_level_description. Для редактора предусмотрены target_canvas и instruction_caption с отдельными списками изменений и сохраняемых деталей. Установлен узел Snapback для сохранения неизменённых областей. Для локального Magic Prompt нужна отдельная LoRA, её наличие не подтверждено. Это направления для проверки, без гарантии качества на текущих весах.

## Состав исходного графа

| Узел | Тип | Файл или параметры |
|---|---|---|
| 30 | LoadImage | — |
| 2 | UNETLoader | unet_name=ideogram_4.6_int8_convrot.safetensors, weight_dtype=default |
| 3 | CLIPLoader | clip_name=qwen3vl_8b_int8_convrot.safetensors, type=ideogram4, device=default |
| 4 | VAELoader | vae_name=flux2-vae.safetensors |
| 5 | CLIPTextEncode | — |
| 6 | ReferenceMultiLatent | resolution=keep resolution |
| 16 | EmptyFlux2LatentImage | width=768, height=1152, batch_size=1 |
| 7 | SamplerCustomAdvanced | — |
| 8 | VAEDecode | — |
| 9 | SaveImage | — |
| 10 | BasicGuider | — |
| 11 | Ideogram4Scheduler | steps=12, width=768, height=1152, mu=0.5, std=1.75 |
| 12 | KSamplerSelect | sampler_name=euler |
| 13 | RandomNoise |  · seed из попытки |

## Повторная проверка

Сверить class_type и входы с /object_info, имена весов с вариантами соответствующих Loader. В истории одной контрольной попытки сверить seed, параметры сэмплера и размер результата с PNG. Изменять по одному параметру при фиксированных остальных. Личные промпты и файлы в эту папку не переносить.

Проверка расписания по nodes_ideogram4.py — для 4.6 узел рекомендует mu 1.25, std 2.25, alpha 0.25. В исходной схеме 0.5, 1.75 и значение alpha по умолчанию 0.5. Сначала сравнить при одинаковом seed.

## Активные сценарии после разделения

- [По тексту](../../../src/RenderCantata.Web/Workflows/ideogram.generate.api.json) — `ideogram/generate`, версия 1, 12 шагов.
- [Правка](../../../src/RenderCantata.Web/Workflows/ideogram.api.json) — `ideogram/edit`, версия 1, 12 шагов.

## Мини-гид · 2026.12.17

[Назначение по материалам разработчика](https://github.com/ideogram-oss/ideogram4.6/blob/main/docs/prompting.md) — Плакаты, обложки и графический дизайн с текстом.

Умеет совмещать надписи со сценой. Укажите точную фразу в кавычках и её положение. Длинные подписи требуют вычитки. Сайт передаёт общее описание без отдельных полей палитры и макета.

Теги для выбора на сайте — Надписи, Дизайн, Плакаты, Правка.

- [По тексту](../../../src/RenderCantata.Web/Workflows/ideogram.generate.api.json) — Собрать афишу с заголовком, цветами и сценой.
- [Правка](../../../src/RenderCantata.Web/Workflows/ideogram.api.json) — Изменить оформление по образцу. Перечислите, что нужно сохранить.

- Snapback · Вернуть исходные пиксели в неизменённых местах. Слабые изменения цвета могут пропасть.
