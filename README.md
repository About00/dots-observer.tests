# DotsObserver.Tests

[Russian version](README.ru.md)

## Contents

- [Description](#description)
- [Links](#links)
- [License](#license)

---

## Description

The **DotsObserver.Tests** package contains a complete set of unit tests for the **DotsObserver** and **DotsObserver.MVVM** libraries.

- **Framework**: NUnit + Unity Test Framework.
- **Test count**: **161** (covering core, MVVM layer, and integration scenarios).
- **Structure**:
  - `Core/` — tests for `EntityObserver`, `BufferObserver`, `ChangeEvent`, `ObserverConfig`, `EntityScopeGroup`.
  - `MVVM/` — tests for `DotsViewModel`, `DotsBinding`, `PresentationEntityScope`, `PresentationBufferScope`, `ObserverPresentationSystem`, `PresentationEntityScopeBuilder`, `PresentationEntityScopeGroup`.
  - `Integration/` — end-to-end scenarios: full entity lifecycle, stress tests (100+ entities), MVVM ViewModel + Binding.
  - `Utils/` — tests for `BufferHashUtility` and `EventCapacityUtility`.

---

## Links

- **[DotsObserver](https://github.com/About00/dots-observer)** — core library.
- **[DotsObserver.MVVM](https://github.com/About00/dots-observer.mvvm)** — MVVM wrapper and Presentation System.

---

## License

MIT License.
