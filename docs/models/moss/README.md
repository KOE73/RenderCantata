# MOSS Image SFT

[Назад к списку](../README.md) · [Источник по модели](https://huggingface.co/OpenMOSS-Team/MOSS-Image-SFT) · [Шаблон сайта](../../../src/RenderCantata.Web/Workflows/moss.api.json)

## Что уже подключено на 2026.12.17

Идентификатор `moss`. Вход — текст. Выход — один PNG через SaveImage (9). Настройки — 36, CFG 4, негатив, без рефов. Поле негативного промпта — да. Ветка загрузки изображений в графе отсутствует.

## Геометрия

Узел 16, шаг 16. Узел 11 сдвиг 5, техническая настройка. Начальное значение сайта — 768×1152 для генерации без референса.

## Что можно добавить и почему

Настроить шаги и CFG, компоновку текста и областей. Сравнить с 50 шагами и CFG 3 из примера автора. [LoRA редактора](https://huggingface.co/Comfy-Org/MOSS-Image) уже есть локально, нужно подключить отдельную схему. Это направления для проверки, без гарантии качества на текущих весах.

## Состав исходного графа

| Узел | Тип | Файл или параметры |
|---|---|---|
| 2 | UNETLoader | unet_name=moss_image_sft_int8_convrot.safetensors, weight_dtype=default |
| 3 | CLIPLoader | clip_name=qwen3.5_9b_w4a8_gptq.safetensors, type=moss_image, device=default |
| 4 | VAELoader | vae_name=flux2-vae_small.safetensors |
| 5 | CLIPTextEncode | — |
| 6 | CLIPTextEncode | — |
| 7 | KSampler | steps=36, cfg=4, sampler_name=euler, scheduler=simple, denoise=1 · seed из попытки |
| 8 | VAEDecode | — |
| 9 | SaveImage | — |
| 11 | ModelSamplingAuraFlow | shift=5 |
| 16 | EmptyFlux2LatentImage | width=768, height=1152, batch_size=1 |

## Повторная проверка

Сверить class_type и входы с /object_info, имена весов с вариантами соответствующих Loader. В истории одной контрольной попытки сверить seed, параметры сэмплера и размер результата с PNG. Изменять по одному параметру при фиксированных остальных. Личные промпты и файлы в эту папку не переносить.

## Активные сценарии после разделения

- [По тексту](../../../src/RenderCantata.Web/Workflows/moss.api.json) — `moss/generate`, версия 1, 36 шагов.

## Мини-гид · 2026.12.17

[Назначение по материалам разработчика](https://huggingface.co/OpenMOSS-Team/MOSS-Image-SFT) — Макеты, пространственная компоновка и текст внутри сцены.

Можно подробно описать расположение объектов, заголовков и подписей. На сайте нет визуального конструктора макета . Проверьте написание мелких слов.

Теги для выбора на сайте — Надписи, Дизайн, Композиция.

- [По тексту](../../../src/RenderCantata.Web/Workflows/moss.api.json) — Описать макет по областям, указать текст и исключить лишние элементы.

- [Правка](../../../src/RenderCantata.Web/Workflows/moss.edit.api.json) — один референс, MOSS Edit LoRA rank 64, Moss-Image-Edit, 30 шагов, CFG 4, два TextEncodeMOSSImageEdit, около 1 Мп. Проверено 2026.12.18 на локальном INT8, получен PNG 832×1248.

- По маске · Выделите прямоугольники и опишите правку. Граф возвращает изменённые области поверх исходника. Возможны швы на границах. moss.mask.api.json · ImageCompositeMasked после декодирования, без обучения или нативного inpaint.

- Макет · Нарисуйте рамки на чистом холсте. Впишите в каждую описание предмета или текст в кавычках.
