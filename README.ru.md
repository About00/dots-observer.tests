# DotsObserver.Tests

[English version](README.md)

## Содержание

- [Описание](#описание)
- [Ссылки](#ссылки)
- [Лицензия](#лицензия)

---

## Описание

Пакет **DotsObserver.Tests** содержит полный набор unit-тестов для библиотек **DotsObserver** и **DotsObserver.MVVM**.

- **Фреймворк**: NUnit + Unity Test Framework.
- **Количество тестов**: **161** (покрытие ядра, MVVM-слоя и интеграционных сценариев).
- **Структура**:
  - `Core/` — тесты `EntityObserver`, `BufferObserver`, `ChangeEvent`, `ObserverConfig`, `EntityScopeGroup`.
  - `MVVM/` — тесты `DotsViewModel`, `DotsBinding`, `PresentationEntityScope`, `PresentationBufferScope`, `ObserverPresentationSystem`, `PresentationEntityScopeBuilder`, `PresentationEntityScopeGroup`.
  - `Integration/` — end-to-end сценарии: полный жизненный цикл entity, стресс-тесты (100+ entity), MVVM ViewModel + Binding.
  - `Utils/` — тесты `BufferHashUtility` и `EventCapacityUtility`.

---

## Ссылки

- **[DotsObserver](https://github.com/About00/dots-observer)** — ядро библиотеки.
- **[DotsObserver.MVVM](https://github.com/About00/dots-observer.mvvm)** — MVVM-обёртка и Presentation System.

---

## Лицензия

MIT License.
