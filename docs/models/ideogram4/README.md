# Ideogram 4 NVFP4

[Назад к списку](../README.md) · [Источник по модели](https://huggingface.co/ideogram-ai/ideogram-4-nf4) · [Шаблон сайта](../../../src/RenderCantata.Web/Workflows/ideogram4.api.json)

## Что уже подключено на 2026.12.17

Идентификатор `ideogram4`. Вход — текст. Выход — один PNG через SaveImage (9). Настройки — 24, DualModelGuider 7, без рефов и негативного текста. Поле негативного промпта — нет. Ветка загрузки изображений в графе отсутствует.

## Геометрия

Узлы 16 и 13 плюс aspect_ratio, шаг 16. Начальное значение сайта — 768×1152 для генерации без референса.

## Что можно добавить и почему

Заголовок, подписи, палитра, расположение блоков через JSON. Отдельная безусловная модель не является полем негативного текста. Источник описывает семейство, квантование в ссылке отличается. Это направления для проверки, без гарантии качества на текущих весах.

## Состав исходного графа

| Узел | Тип | Файл или параметры |
|---|---|---|
| 2 | UNETLoader | weight_dtype=default, unet_name=ideogram4_nvfp4_mixed.safetensors |
| 3 | CLIPLoader | device=default, type=ideogram4, clip_name=qwen3vl_8b_int8_convrot.safetensors |
| 4 | VAELoader | vae_name=flux2-vae.safetensors |
| 5 | CLIPTextEncode | — |
| 7 | SamplerCustomAdvanced | — |
| 8 | VAEDecode | — |
| 9 | SaveImage | — |
| 10 | UNETLoader | weight_dtype=default, unet_name=ideogram4_unconditional_nvfp4_mixed.safetensors |
| 11 | DualModelGuider | cfg=7 |
| 13 | Ideogram4Scheduler | steps=24, width=768, height=1152, mu=0.5, std=1.75 |
| 15 | KSamplerSelect | sampler_name=euler |
| 16 | EmptyFlux2LatentImage | width=768, height=1152, batch_size=1 |
| 17 | RandomNoise |  · seed из попытки |

## Повторная проверка

Сверить class_type и входы с /object_info, имена весов с вариантами соответствующих Loader. В истории одной контрольной попытки сверить seed, параметры сэмплера и размер результата с PNG. Изменять по одному параметру при фиксированных остальных. Личные промпты и файлы в эту папку не переносить.

## Отключено в каталоге 2026.12.17

На общем постере и независимом бытовом запросе в самом выходном PNG видна заглушка фильтра. Причина ложного срабатывания внутри графа не установлена. Веса и сценарий оставлены для разбора, прежние попытки доступны только для просмотра и продолжения на другой модели. Ideogram 4.6 INT8 остаётся активной.

## Архивный сценарий

- [По тексту](../../../src/RenderCantata.Web/Workflows/ideogram4.api.json) — `ideogram4/generate`, версия 1, 24 шагов.
