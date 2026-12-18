# FLUX.2 Klein Base

[Назад к списку](../README.md) · [Источник по модели](https://huggingface.co/black-forest-labs/FLUX.2-klein-base-4B) · [Шаблон сайта](../../../src/RenderCantata.Web/Workflows/flux2-base.api.json)

## Что уже подключено на 2026.12.17

Идентификатор `flux2-base`. Вход — текст. Выход — один PNG через SaveImage (9). Настройки — 50, CFG 4, негатив, без рефов. Поле негативного промпта — да. Ветка загрузки изображений в графе отсутствует.

## Геометрия

Узлы 16 и 15 совместно, шаг 16. Начальное значение сайта — 768×1152 для генерации без референса.

## Что можно добавить и почему

Добавить рефы через схему редактирования, управление шагами и CFG, совместимые LoRA. Это направления для проверки, без гарантии качества на текущих весах.

## Состав исходного графа

| Узел | Тип | Файл или параметры |
|---|---|---|
| 2 | UNETLoader | unet_name=flux-2-klein-base-4b-fp8.safetensors, weight_dtype=default |
| 3 | CLIPLoader | clip_name=qwen_3_4b.safetensors, type=flux2, device=default |
| 4 | VAELoader | vae_name=flux2-vae.safetensors |
| 5 | CLIPTextEncode | — |
| 8 | ConditioningZeroOut | — |
| 9 | SaveImage | — |
| 12 | RandomNoise |  · seed из попытки |
| 13 | CFGGuider | cfg=4 |
| 14 | KSamplerSelect | sampler_name=euler |
| 15 | Flux2Scheduler | steps=50, width=768, height=1152 |
| 16 | EmptyFlux2LatentImage | width=768, height=1152, batch_size=1 |
| 17 | SamplerCustomAdvanced | — |
| 18 | VAEDecode | — |

## Повторная проверка

Сверить class_type и входы с /object_info, имена весов с вариантами соответствующих Loader. В истории одной контрольной попытки сверить seed, параметры сэмплера и размер результата с PNG. Изменять по одному параметру при фиксированных остальных. Личные промпты и файлы в эту папку не переносить.

## Активные сценарии после разделения

- [По тексту](../../../src/RenderCantata.Web/Workflows/flux2-base.api.json) — `flux2-base/generate`, версия 1, 50 шагов.

## Мини-гид · 2026.12.17

[Назначение по материалам разработчика](https://huggingface.co/black-forest-labs/FLUX.2-klein-base-4B) — Базовая версия для экспериментов, обучения и настройки.

На сайте можно менять число шагов и задавать нежелательные детали. По умолчанию 50 шагов. Для черновиков обычно удобнее Distilled. Правка и обучение здесь не подключены.

Теги для выбора на сайте — Композиция, Тонкая настройка.

- [По тексту](../../../src/RenderCantata.Web/Workflows/flux2-base.api.json) — Создать сцену с отдельным описанием нежелательных деталей.

## Текущие режимы сайта · FLUX.2 Klein Base

Правка принимает один исходник. При смене пропорций композиция может измениться.

- По тексту — Создать сцену с отдельным описанием нежелательных деталей. (flux2-base.api.json)
- Правка — Изменить одно изображение по инструкции с опорой на его визуальные признаки. (flux2-base.edit.api.json)

- Композиция · Добавьте два фото и укажите, какие детали взять с первого и второго. Два VAEEncode и две последовательные пары ReferenceLatent. flux2-base.pair.api.json
