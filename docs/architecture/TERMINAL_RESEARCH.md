# Терминал в AV Network Toolkit — исследование источников

2026-11-04, Asia/Tashkent. Только исследование и планирование. Продуктовая база: `main`, `b3b9b4d6164dd8a9b78031083398cf5fd1a30565`; Phase 07 AWAITING_REVIEW. [План внедрения](../spec/TERMINAL_IMPLEMENTATION_PLAN.md). Исходники сторонних проектов не добавлены, зависимости не установлены, приложения и сетевые подключения не запускались.

## Что подтверждено в нашем репозитории

| Область | Наблюдение и точка интеграции |
|---|---|
| Стек | [csproj](../../app/NetworkProfileManager.csproj): `net10.0-windows`, WPF, WPF-UI 4.2.0. WebView2, SSH.NET и терминального движка нет. |
| Каталог | [Модель](../../app/Models/NetworkProject.cs) содержит устройства с обязательным веб-адресом; терминальных соединений нет. [JSON](../../app/Services/ProjectJson.cs) принимает только v1/v2. Дополнительные поля запрещены схемами. |
| Открытие | [Команды устройств](../../app/ViewModels/ProjectViewModel.Devices.cs) отделяют Open от Apply & Open. [BrowserLauncher](../../app/Services/BrowserLauncher.cs) принимает только валидированный HTTP(S). Терминал не должен расширять эту URL-политику. |
| Сетевой источник | [DiagnosticTcpService](../../app/Services/DiagnosticTcpService.cs) уже использует выбранный source IP, проверки идентичности и прогноз маршрута. Это диагностический connect-only сервис, не готовая долговременная терминальная сессия. |
| Хранение | [ProjectStore](../../app/Services/ProjectStore.cs): ревизии, атомарное сохранение, резервная копия, отказ при конфликте. [AppPaths](../../app/Helpers/AppPaths.cs) использует выбранный storage root. Новые хранилища не должны обходить эти границы. |
| Жизненный цикл | [App](../../app/App.xaml.cs) скрывает главное окно в tray; [App.Updates](../../app/App.Updates.cs) отдельно проверяет выход/обновление. Терминал нужно включить в обе цепочки, не меняя close-to-tray. |
| Проверки | [DeviceDirectoryTests](../../test/DeviceDirectoryTests.cs), [ProjectStoreTests](../../test/ProjectStoreTests.cs), [ProjectJsonTests](../../test/ProjectJsonTests.cs) и [WPF harness](../../scripts/ProjectUiSmoke/Program.cs) дают существующие шаблоны fake-границ и UI-проверок. |

## Tabby: зафиксированная версия, а не общее впечатление

Через GitHub connector прочитаны файлы из публичного репозитория `Eugeny/tabby` по SHA **`467ce8ebfa467fb88cf6d154c9a5891e3d3647f0`** (на момент чтения `master`; сообщение коммита `xterm 6`). Это исследование исходников, не запуск и не аудит всего проекта.

| Источник по точному SHA | Подтверждённый приём | Как используем в плане |
|---|---|---|
| [terminal/package.json](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-terminal/package.json) | xterm `^6.0.0`, отдельные addons; Angular/RxJS peer dependencies. | Рассматриваем xterm отдельно от оболочки Tabby. Их диапазоны версий не являются нашими проверенными pins. |
| [session.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-terminal/src/session.ts) | Общая сессия отделена от UI; ограничивается начальный буфер; закрытие защищено от повторного входа. | Собственная небольшая C#-граница сессии, ограниченные очереди и идемпотентный stop/dispose. Не копируем их размер буфера как нашу норму. |
| [xtermFrontend.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-terminal/src/frontends/xtermFrontend.ts) | Flow control, resize, освобождение подписок, восстановление renderer; есть обращения к внутренним API xterm. | ACK/backpressure, coalesced resize и cleanup обязательны. Внутренние API и monkey patches в нашу архитектуру не закладываем. |
| [serial/api.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-serial/src/api.ts) | Отдельные параметры COM и обработка потока/ввода. | Отдельный Serial transport; порт выбирается явно, без переноса поведения выбора первого порта. |
| [telnet/session.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-telnet/src/session.ts) | Telnet имеет собственную обработку команд/опций поверх TCP. | Raw TCP и Telnet различаются; нужен свой проверяемый incremental parser, а не предположение о границах пакетов. |
| [sshKnownHosts.service.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-ssh/src/services/sshKnownHosts.service.ts), [ssh.ts](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/tabby-ssh/src/session/ssh.ts) | Known hosts индексируются host/port/type; проверка ключа вызывает отдельный modal. | Отдельное доверие SSH, host fingerprint вне удалённого потока; дополнительно учитываем разные AV-проекты на одном IP. Отключение проверки и автоматическое доверие не переносим. |
| [LICENSE](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/LICENSE), [root package.json](https://github.com/Eugeny/tabby/blob/467ce8ebfa467fb88cf6d154c9a5891e3d3647f0/package.json) | MIT для проекта; Electron/Angular/TypeScript сборка. | Опыт применим, но это не WPF SDK. Заимствование кода в будущем требует notices и проверки лицензии каждого включаемого компонента. Сейчас переноса кода/ресурсов нет. |

## Сравнение реальных альтернатив

| Вариант | Основание | Вывод для текущего продукта |
|---|---|---|
| Внешний PuTTY/Tabby | [PuTTY command line](https://the.earth.li/~sgtatham/putty/0.85/htmldoc/Chapter3.html), исходники Tabby выше. | Меньше собственного терминального UI, но отдельная программа/настройки. Не основной путь для цели «все инструменты в одной программе». |
| WPF + WebView2 + xterm + C# transports | [xterm](https://github.com/xtermjs/xterm.js), [MIT](https://github.com/xtermjs/xterm.js/blob/master/LICENSE), [SSH.NET](https://github.com/sshnet/SSH.NET). | Предпочтительная гипотеза. Готовая эмуляция без смены основного стека. Нужны безопасный bridge, Runtime и проверка реальной совместимости. |
| WPF wrapper над Windows Terminal | [EasyWindowsTerminalControl](https://github.com/mitchcapper/EasyWindowsTerminalControl), [WPF-UI.Terminal](https://github.com/emako/wpfui.terminal). | Запасной кандидат. Первый предупреждает о beta-зависимостях/изменяемом API; второй — сторонний проект, не гарантия поддержки от используемого нами WPF-UI. |
| Rebex SSH Shell | [Продукт](https://www.rebex.net/ssh-shell/), [TerminalControl](https://www.rebex.net/ssh-shell/features/terminal-emulation.aspx). | Коммерческий SSH/Telnet/terminal, возможен Serial. Визуальный контрол WinForms; нужны interop, отдельная проверка лицензии/распространения и согласование расходов. |

## Авторитетные ограничения рекомендуемого подхода

- [xterm flow control](https://xtermjs.org/docs/guides/flowcontrol/): асинхронный write не означает, что данные уже отрисованы; ограничение транспорта должно доходить до write callback. Просто ограничить scrollback недостаточно.
- [xterm security](https://xtermjs.org/docs/guides/security/): удалённый вывод — недоверенные данные; терминал не должен получать повышенные привилегии. Addons также нуждаются в оценке.
- [WebView2 security](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security): проверять origin и сообщения, избегать generic host proxies, использовать сериализованные сообщения. Эти требования включены в контракт bridge.
- [WebView2 distribution](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution): Runtime обязателен; браузер Edge не заменяет Runtime. Evergreen разделяется приложениями; Fixed Version поставляется отдельно, увеличивает пакет и требует наших обновлений.
- [SSH.NET](https://github.com/sshnet/SSH.NET): библиотека предоставляет SSH/shell/SFTP, не общий экран терминала и не реализацию Serial/Telnet. Конкретные поддерживаемые версии, auth/host-key/cancellation/source-bind API ещё предстоит закрепить в TERM-01.

## Границы доказательств

Рекомендуемая комбинация **UNVERIFIED в нашем приложении**. Не проверены реальные WPF/WebView2 focus/DPI, offline Runtime, скорость потока, SSH API для выбранного NIC, COM-драйверы, legacy Telnet/SSH серверы и оборудование владельца. Заявлений о полной совместимости PuTTY/Tabby нет. TERM-01 обязан получить воспроизводимое доказательство до необратимого выбора движка или изменения формата.

## Проверка проекта решения

Проведён один fresh-context adversarial review двух документов в рамках навыка `adversarial-decision-review`, без изменения кода/сети. Reviewer вернул три P2 contract gaps; все приняты и устранены в плане:

1. Широкое обещание отсутствия паролей в JS противоречило Telnet/`sudo` input. Гарантия сужена до WPF-managed SSH auth/private keys; для manual terminal input/remote echo/export явно записаны реальные границы конфиденциальности.
2. Неопределённое «drain» могло отправить остаток очереди команд после Disconnect. Теперь pending input отбрасывается, новые writes запрещаются, drain относится только к output/cleanup; уже отправленные байты неотзываемы. Добавлен partial-paste/disconnect test.
3. Telnet minimum не определял NVT CR-LF/CR-NUL и encoding. Добавлены [RFC 854](https://www.rfc-editor.org/rfc/rfc854)/[RFC 856](https://www.rfc-editor.org/rfc/rfc856), двунаправленное IAC escaping, directional BINARY и explicit UTF-8/ASCII policy с fragmentation fixtures.

Автор дополнительно уточнил атомарное admission sessions/apply/update через существующую NetworkMutationLease вместо check-then-connect race. Это предложение изменения shared state для отдельного pre-implementation contract review, не существующая функциональность.

Один цикл review/reconciliation завершён; повторный reviewer не запускался. Решение: документ пригоден для owner review как план с feasibility gate; WebView2/SSH/Serial/runtime support остаётся UNVERIFIED. Review не означает одобрение архитектуры владельцем или разрешение реализации.

## Проверки документации и ограничения запуска

Первый запуск системного `python -B scripts/validate_plan.py` завершился `ModuleNotFoundError: jsonschema`; системный `python -B -m unittest discover -s scripts -p test_validate_plan.py` дал 12 tests / 3 errors по той же причине. Product tests не запускались; это ошибка выбора окружения, не дефект продукта. Зависимости не устанавливались.

Повтор использует существующее проектное окружение `%LOCALAPPDATA%/AVNetworkToolkit.BuildTools/python/Scripts/python.exe`, с уже установленными validation dependencies из `scripts/requirements-validation.txt`. Итоговые числа links/tooling/whitespace и commit anchor записываются в handoff [STATUS.md](../../STATUS.md). App build/unit/WPF/native/network/COM/runtime/install проверки для planning-only задачи **NOT RUN**.
