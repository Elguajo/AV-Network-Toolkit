# Единый сетевой Toolkit: план встроенного терминала

2026-11-04, Asia/Tashkent. **DRAFT / OWNER_REVIEW_PENDING; разрешено планирование, реализация не начата.** Fork https://github.com/Elguajo/AV-Network-Toolkit, `main`, baseline `b3b9b4d6164dd8a9b78031083398cf5fd1a30565`. Phase 07 остаётся AWAITING_REVIEW. [Исследование кода и Tabby](../architecture/TERMINAL_RESEARCH.md), [текущий backlog](../../TASKS.md), [правила](../../AGENTS.md).

## 1. Продуктовая цель и место в roadmap

Владелец уточнил: **объединить все необходимые инструменты настройки сети и работы с AV-оборудованием в одной программе**. Один проект связывает устройства, подключения и сетевые профили; текущий выбранный адаптер остаётся явно видимым контекстом. Общая оболочка сохраняет [DESIGN.md](../../DESIGN.md), MVVM, English UI, tray и существующие команды.

| Задача пользователя | Уже существует | Планируемое дополнение |
|---|---|---|
| Подготовить сетевой интерфейс | Статические/DHCP профили, выбранный NIC, история/recovery, Link-Local с текущими ограничениями. | Терминал не меняет их поведение. |
| Найти и проверить оборудование | Сканер, mDNS, Ping/TCP, Ethernet/Hyper-V диагностика. | Позже отдельная явная команда открытия черновика соединения из результатов; не авто-connect. |
| Управлять устройством | Каталог и HTTP(S), отдельное Apply & Open. | Встроенные SSH, Telnet, Serial/COM и Raw TCP. |
| Сохранить рабочий объект | Проект JSON v1/v2, резервные копии и опциональный device password. | Версионированные настройки терминальных соединений без новых сохранённых credentials. |
| Раздать адреса в лаборатории | Phase 08 не начата. | Временный DHCP остаётся отдельной gated фазой, не запускается в рамках терминала. |

Это самостоятельный follow-up **TERM**, не Phase 08/10 и не изменение порядка девяти фаз. TERM-00 заканчивается проверяемым планом; начало TERM-01 требует решения владельца по конкретному плану. Реальная сеть, COM-оборудование, UAC, установка и публикация остаются отдельно разрешаемыми действиями. «Все инструменты» задаёт направление продукта, а не неограниченный scope одной реализации.

После терминального follow-up можно отдельно оценить пробелы единого набора: DNS lookup, traceroute, subnet calculator, просмотр ARP/маршрутов и UDP-команды для AV. Это кандидаты для будущего обзора потребностей, без новых task IDs/обещаний реализации сейчас. Каждому нужны свой результат для пользователя, границы read-only/mutation, сетевой source context и acceptance; модуль не должен автоматически открывать соединения или требовать смены текущего проекта.

## 2. Результат первой полной версии

Один Fluent terminal window с независимыми вкладками сессий. Открытие инструмента показывает пустое состояние/настройки и не создаёт соединение. Quick Connect работает без проекта; сохранённое соединение открывает черновик, а Connect начинает работу. Несколько протоколов одного устройства могут сосуществовать.

| Протокол | Обязательный минимум | Условия приёмки |
|---|---|---|
| Raw TCP | Host, port, Connect/Disconnect, непрерывный вывод; отдельный режим отправки строки/HEX, local echo, CR/LF/CRLF/none. | Байты не проходят Telnet negotiation; сохранение порядка и корректная обработка частичных read/write. |
| Serial/COM | Явный COM, baud, data bits, parity, stop bits, flow control; такой же ввод/вывод. | Нет открытия первого доступного порта; Busy/AccessDenied/unplug различаются; поддерживаемые комбинации проверяются до открытия. |
| SSH-2 | Host/port/username, интерактивный shell, fingerprint review, ручной пароль или явно выбранный локальный private key с запросом passphrase. | Ключ сервера проверяется до передачи auth-данных; никакого accept-any; resize/UTF-8/основные клавиши/alternate screen. |
| Telnet | Самостоятельный протокол, ECHO/SGA/terminal type/window size, предупреждение об отсутствии шифрования. | Incremental IAC/subnegotiation parser; поведение не зависит от разбиения TCP-пакетов; неподдерживаемые опции отклоняются без negotiation loop. |

Общее: копирование выделения, явная вставка, поиск по буферу, Clear screen, размер шрифта, Light/Dark, статус и причина завершения. Clear screen не отправляет команды устройству и не стирает файл записи. Вставка с CR/LF или управляющими байтами требует предпросмотра и подтверждения; bracketed paste используется при поддержке сервера, но не заменяет эту проверку. HEX send требует явного Send и проверки чётного количества hex digits; скрытые delimiters не добавляются.

На первом этапе текстовый режим — UTF-8 с инкрементальным decoder; Raw/Serial также имеют ASCII и HEX для диагностики байтов. Другие кодировки требуют отдельного тестируемого расширения. Telnet не переименовывается в Raw при неудаче negotiation. Сам факт TCP-connect не называется готовностью SSH/auth или доступностью веб-интерфейса.

Уточнение Telnet wire contract: default NVT — 7-bit ASCII, не общий UTF-8 режим. Входные CR-LF/CR-NUL и выходные newline/одиночный CR обрабатываются по [RFC 854](https://www.rfc-editor.org/rfc/rfc854); пользовательские Raw/Serial delimiters не обходят этот слой. IAC экранируется в обоих направлениях, включая BINARY; команды/опции и subnegotiation сохраняют состояние между любыми read chunks, subnegotiation ограничена 4 KiB. [BINARY](https://www.rfc-editor.org/rfc/rfc856) согласуется отдельно для каждого направления. UTF-8 для Telnet доступен только при явно выбранной совместимой кодировке сервера и принятом BINARY в обоих направлениях; BINARY сам по себе не доказывает кодировку. При отказе — видимая ошибка/возврат к явно подтверждённому ASCII, не silent encoding fallback. Не-ASCII ввод в NVT отклоняется с объяснением. Проверить inbound/outbound CR-LF/CR-NUL/FF и их разбиения, незавершённые negotiation/escape sequences и malformed input.

После обзора первой полной версии отдельно рассматриваются SFTP, SSH tunnels, split panes, импорт PuTTY/Tabby/OpenSSH, jump hosts, macros и vendor command templates. Они не требуются для первой версии. Локальный CMD/PowerShell, автоматический login/reconnect/send, широковещательная отправка по нескольким сессиям, agent forwarding, старые небезопасные SSH-алгоритмы и облачная синхронизация также вне минимального объёма. Ручные команды, отправленные пользователем удалённому устройству, могут менять его настройки; Toolkit не обещает их откат.

## 3. Архитектурная гипотеза и проверка альтернатив

Предпочтительная комбинация: **C# / .NET 10 / WPF + локальный xterm.js в WebView2 + C# transports; SSH.NET для SSH**. Она даёт терминальную эмуляцию внутри текущего приложения. Переписывание на Electron и встраивание целого Tabby не нужны. Сравнение с внешним клиентом, Windows Terminal wrappers и Rebex приведено в исследовании; окончательный выбор зависит от TERM-01.

Поток: WPF Connect → immutable session request → protocol transport → bounded byte queue → WebView2 message bridge → xterm. Ввод идёт обратно только в ту же сессию; resize — отдельное сообщение. Credentials и host trust UI обслуживаются в C#/WPF, вне удалённого вывода. Для SSH не нужен локальный shell или ConPTY. Node/npm, если выбран xterm, нужны только для воспроизводимой сборки локальных assets, не на компьютере пользователя.

Достаточны четыре небольшие границы, без plugin framework или локального HTTP/WebSocket-сервера:

1. **Session request/state**: protocol, endpoint/serial settings, source mode, immutable identity и generation. Состояния Idle → Connecting → AwaitingTrust/Authenticating → Connected → Disconnecting → Closed/Failed; cancel/close доступны на промежуточных состояниях.
2. **Session transport**: connect/read/write/resize/stop/dispose; реализация на каждый протокол. Обобщаются только реально общие операции. Resize у Raw/Serial не порождает сетевых команд; serial Break, если добавлен, требует отдельного явного действия.
3. **Terminal view/bridge**: вывод байтов, ввод, ACK, resize, focus и theme. Не имеет доступа к файловой системе, сетевым профилям, паролям или generic invocation C#.
4. **Workspace view model**: вкладки и статусы; не владеет реализацией SSH/COM и не вызывает worker применения сети.

Новые предполагаемые файлы: `Models/TerminalSession.cs`, `Services/Terminal/*`, `ViewModels/TerminalWorkspaceViewModel.cs`, `Views/TerminalWindow.xaml`, `Views/TerminalView.xaml`, локальные `Assets/Terminal/*`. Это карта ответственности, не требование создать каждый файл или новый проект. Вначале следовать текущим construction/injection/RelayCommand conventions.

## 4. Общий сетевой контекст и жизненный цикл

- Сетевые соединения показывают **явно выбранный** режим: System routing либо Selected adapter + source IPv4. Выбор NIC в главной форме сам не считается привязкой сокета. Предложение: оба режима для всех трёх сетевых протоколов, одинаковые подписи и ошибки.
- Selected adapter требует проверки GUID/index/MAC/source/маршрута перед соединением и контроля изменений во время сессии; при исчезновении источника — stop/Unverified без fallback. DNS может использовать OS resolver/другую NIC; это показывается отдельно. Ни bind, ни прогноз маршрута не являются доказательством физического egress.
- TERM-01 должен доказать поддерживаемый public API source-bind у выбранной SSH-библиотеки. Если его нет, решение/объём пересматриваются перед реализацией SSH; молчаливый переход на System routing запрещён. Доказательство точного физического egress остаётся изолированным packet-capture тестом.
- Редактирование/переключение проекта, устройства или NIC не переназначает активную сессию. Она хранит свой snapshot и подпись проекта. Закрытие проекта не закрывает чужие сессии; связанные с ним сессии остаются с исходной подписью, удалить/изменить связь можно только для будущих запусков.
- Любое применение локальных сетевых настроек из Toolkit при активных сетевых терминалах консервативно блокируется до явного Disconnect all network sessions. Нельзя объявлять разные NIC независимыми: маршруты/DNS могут быть общими. Serial не блокирует сетевое применение. Проверка должна покрывать main, manual, tray, hotkeys, project Apply & Open, Link-Local, history/recovery и финальный preflight; включается в существующую координацию операций без изменения её правил безопасности.
- Connect блокируется при активном/pending сетевом apply или update exit. Не создаём второй независимый apply lock. Обход через уже запущенный elevated worker или внешнее изменение ОС остаётся внешним риском; после изменения состояния сетевые сессии не восстанавливаются автоматически.
- Admission Connect и Apply/update должен быть атомарным в рамках существующей [NetworkMutationLease](../../app/Services/NetworkMutationLease.cs): расширить её согласованный механизм для shared network-session reservations против exclusive mutation/update, сохраняя inhibition и все нынешние отказы. Проверка bool/count с последующим connect не является защитой от race. Reservation берётся до DNS/connect, сохраняется через auth/Connected/Disconnecting и снимается только после подтверждённого stop; неуспешный stop не открывает окно для apply. Точный ограниченный контракт этого shared state и concurrent tests предъявляются до его изменения в TERM-02; включение продуктовых mutation entry points завершается в TERM-08.
- Закрытие вкладки с активной сессией: Cancel-default подтверждение, затем остановка и drain. Reconnect — новая явная команда и новый snapshot; не повторяет последнюю команду, вставку или пароль.
- Главное окно продолжает скрываться в tray по нынешним правилам, сессии продолжают работать, их активность видна через terminal window/tray status. Закрытие terminal window предлагает отменить или завершить его сессии; не оставляет невидимые соединения.
- Tray Exit и update preparation перечисляют сессии, запрашивают согласие, отменяют connect/auth, закрывают сокеты/COM, ожидают bounded drain и только затем продолжают. Ошибка cleanup блокирует штатное обновление с понятной причиной. OS shutdown завершает best effort без бесконечного ожидания. Существующие проверки unsaved drafts/apply/scanner/mDNS сохраняются.

Disconnect/cancel прежде всего запрещает новый ввод, отменяет ожидающие write и **удаляет ещё не переданную input queue**, включая остаток paste/HEX send. Drain относится только к уже принятым output/render callbacks и освобождению ресурсов; он не отправляет оставшиеся команды. Уже переданные транспорту байты и начатую команду отозвать нельзя; UI объясняет эту границу. Остановка не отправляет Ctrl+C/exit/Break автоматически. Проверка paste → partial send → Disconnect обязана доказать отсутствие последующих queued writes.

## 5. Trust boundaries, секреты и ограничения ресурсов

### WebView2

Только упакованные локальные HTML/JS/CSS с фиксированным virtual origin, CSP и закрытым доступом к остальным файлам. Ни CDN, ни сетевых fonts, ни telemetry. Запретить внешнюю навигацию, popup, downloads, iframe и permission requests; не давать host objects/generic proxies. Точный resource allowlist охватывает подресурсы, fetch и WebSocket, не только NavigationStarting. Вывод передавать как данные `xterm.write`, не как HTML или строку JavaScript. Использовать JSON serialization/PostWebMessage, не конкатенацию ExecuteScript с удалёнными данными.

Bridge проверяет origin, protocol version, session ID, generation, message kind, длину и частоту. Разрешены input/resize/ready/ack; сообщения не могут connect/apply/open-file/run-command. Outgoing host messages отправляются только ожидаемому документу. ACK подтверждает реально потреблённую последовательность в том же поколении; duplicate/future/stale ACK не освобождает очередь. Renderer crash/nav/reload закрывает его transport без автоматического reconnect. Пароль/passphrase, вводимые в WPF для SSH-аутентификации, и private-key contents в JS/bridge не поступают.

OSC clipboard/file/integration sequences запрещены; remote title не заменяет доверенную подпись endpoint и не создаёт path/команду. В первой версии remote hyperlinks не активируются. Обычный Copy/Paste идёт только по пользовательской команде. Проверить terminal query responses: допустимы только безопасные ответы терминального протокола, без раскрытия clipboard/files/credentials. Не включать image/serialize/прочие addons без необходимости и отдельной проверки.

### SSH и хранение секретов

Host key проверяется до аутентификации. Unknown: алгоритм + SHA-256 fingerprint + endpoint и локальный scope в WPF, Cancel по умолчанию, явные Trust once / Trust and remember. Changed: отказ подключения; замена только отдельной операцией управления доверием с показом старого/нового ключа, не обычной кнопкой продолжения. Новая неизвестная key type также не считается автоматически доверенной.

Доверие хранится отдельно от переносимого project JSON, под текущим проверенным user storage root: proposed `terminal-known-hosts.v1.json`. Ключ записи — локальный trustScopeId + нормализованный host + port + key type. Quick Connect имеет отдельный local scope; проекту назначается локальная ассоциация scope. Импортированный project ID/name сам не выбирает чужое доверие. Копирование/Save as проекта не переносит trust автоматически; association/reassociation требует явного выбора. При работе на одинаковом IP в разных проектах ключи не перезаписывают друг друга. Не импортировать доверие из PuTTY/Tabby автоматически.

Файл доверия ограничен размером/числом записей, валидируется, сохраняется атомарно с revision/conflict protection и backup; corruption/root unavailable запрещают Remember, а не превращаются в accept-any. Trust once возможен только после отдельного подтверждения показанного ключа и без повреждения хранилища. Права пользователя и отсутствие криптографической защиты от другого процесса того же пользователя объясняются честно.

Username можно сохранять в настройках соединения после принятия нового формата. Пароль/passphrase вводятся вручную в PasswordBox и живут только для текущей попытки auth; новый Connect требует нового ввода. Локальный private key выбирается пользователем для сессии, его содержимое/путь не экспортируются в проект. Существующий device password v2 не передаётся в SSH/Telnet, не вставляется автоматически и сохраняет свой нынешний Show/Copy контракт. Новое сохранение terminal credentials/agent/auth scripts — отдельное будущее решение. Удалённый сервер может сам вывести секрет: гарантировать автоматическую очистку всего remote output нельзя.

Приложение не повышает привилегии для терминала; в elevated instance терминал недоступен с объяснением запуска от обычного пользователя. Никаких команд в процессных аргументах/URL/логах. Сессии не запускают OS shell или apply worker. Ручная запись вывода по умолчанию выключена; первая версия предлагает только явный export видимого text buffer с предупреждением о секретах и обычным overwrite consent. Нет автоматической истории команд, recordings, HTML/CSV/escape-sequence экспорта, облачных событий. Протокольные ошибки показывают безопасные коды, не auth payload.

Отдельная граница конфиденциальности: ручной ввод **в самом терминале**, например пароль Telnet или `sudo` внутри SSH, проходит через xterm/JS input bridge независимо от remote echo. Такие байты не логируются, не сохраняются как input history и не зеркалируются local echo по умолчанию. Для Telnet/Raw передача не зашифрована. Гарантия «не поступает в JS» относится только к WPF-managed SSH auth/key material; скрыть от renderer любой вручную введённый секрет нельзя. Export может включить секрет, если сервер или явно включённый local echo его показал; пользователь видит предупреждение, автоматическая redaction не обещается.

### Предлагаемые лимиты для измерения в TERM-01/02

Не более 8 открытых сессий; максимум 10 000 строк scrollback и ограничение размера экрана 300 columns × 120 rows; output chunk ≤32 KiB, очередь непотреблённого вывода ≤1 MiB/сессия, input queue ≤64 KiB, bridge frame ≤64 KiB. Base64/JSON overhead учитывается до отправки. UTF-8 и Telnet parser сохраняют состояние на границах chunks. Repeated oversized/malformed messages останавливают только свою сессию.

На network transports backpressure достигает socket/SSH read, UI не получает Dispatcher post на каждый байт. Для Serial без аппаратного flow control нельзя гарантировать отсутствие потерь: при overrun/buffer saturation явно сообщить incomplete output и остановить сессию, не молча отбрасывать байты. Renderer ACK timeout 5 s и connect/auth/stop budgets измеряются; предварительные ориентиры connect 10 s, auth/trust review 120 s с cancel, stop 3 s. Поздний callback не оживляет закрытую сессию; budget expiry не разрешает освободить ещё используемые ресурсы как будто stop завершился. Если библиотека не обеспечивает bounded cancel, TERM-01 обязан изменить подход, а не скрыть проблему.

## 6. Совместимость проектов и UI

Сначала Quick Connect в памяти: никакого изменения JSON для проверки терминала. Затем отдельный review нового формата **предложение v3**, не правка v1/v2. Самостоятельная top-level коллекция `terminalConnections` позволяет сохранить terminal-only устройство без выдуманного web URL; существующий `devices[].webUrl` остаётся HTTP(S) и обязательным по прежнему контракту.

Предлагаемые поля соединения: stable id/name/protocol, optional deviceId, явный host/port либо serial settings, username для SSH, encoding/line ending/local echo. Discriminated variants запрещают поля другого протокола. Host задаётся отдельно, не извлекается автоматически из web URL/IP устройства. Username — не userinfo в URL. Ни raw command strings, private keys, passwords, local trust, COM hardware IDs, ни автоматический reconnect не сериализуются. Machine-specific adapter/source и COM hints не считаются переносимой привязкой: после импорта нужен явный выбор; сохранённое имя COM — только hint с подтверждением перед открытием.

При первом сохранении терминальных данных из v1/v2 создаётся **новый v3 файл** с явным объяснением: старые сборки его не откроют, старый файл сохраняется независимой копией. Нет silent in-place upgrade, downgrade/merge/двойной записи. Точное v3 schema/пример/reader-writer matrix, сохранение optional v2 password/его consent и raw bytes исходного файла предъявляются на review в TERM-07 до кода. Existing ProjectStore conflict/backup/atomic guarantees остаются. Known-hosts и WebView2 user-data — отдельные local stores, не объекты миграции project JSON.

UI: существующая Tools-команда открывает Fluent terminal window; карточка устройства получает локализованное меню Connect только после появления сохранённых связей. Не добавлять новую общую систему навигации или менять профили. WPF toolbar/footer и settings используют текущие semantic resources; xterm theme выводится из них. Отдельные session tabs подписаны endpoint/protocol, имеют текстовый статус/нецветовой индикатор. Ошибка одной вкладки не закрывает остальные. English остаётся поддерживаемым языком.

Клавиатура: Ctrl+C остаётся terminal interrupt, Copy/Paste доступны через Ctrl+Shift+C/V и меню; доступен явный выход фокуса из terminal в WPF, без ловушки Tab. Видимые dialog/fingerprint prompts не перехватываются terminal shortcuts. Проверить Narrator/screen-reader mode, selection, IME, Unicode, 100/150/200% и mixed DPI, minimum window, theme change, а также airspace/focus ограничения WebView2. Не заявлять accessibility/physical DPI PASS по screenshots.

## 7. Offline-поставка и сопровождение

Предложение для первого интегрированного выпуска: **Fixed Version WebView2 Runtime** в обоих self-contained installer/ZIP для работы на чистом offline Windows без отдельной установки среды. Это увеличивает размер пакета; заранее измерить точный прирост и согласовать с владельцем в TERM-01. Не предполагать установленный Edge или скачивание при первом запуске. Не объявлять небольшую поставку с optional terminal эквивалентом согласованной полной версии.

Fixed Runtime обновляется нашей поставкой, отдельно от отсутствующей production updater trust: нужен ответственный/процесс проверки security updates и выпусков. Если такая стоимость/сопровождение неприемлемы, перед выбором движка сравнить native alternative или согласовать Evergreen как изменение delivery contract. Основные профили/диагностика запускаются даже при отсутствующем/повреждённом terminal Runtime; terminal сообщает отдельную ошибку. Runtime init ленивый, не в apply/elevated worker/package bootstrap.

JS assets поставляются локально, версии и transitive dependencies фиксируются lockfile; reproducible build и license/SBOM review до добавления. Не использовать CDN или исполнять postinstall Tabby. WebView2 SDK/Runtime, xterm/addons, SSH.NET и System.IO.Ports pins закрепляются после feasibility; исследованный xterm 6 в Tabby не равен утверждённой версии нашей поставки. Notices обновляются только для фактически включённых компонентов.

WebView2 user-data folder создаётся под текущим local storage root отдельно от проекта, с отказом при root unavailable. В нём не сохраняются credentials/transcripts; не восстанавливать tabs с auto-connect, не сохранять DOM/terminal buffer между запусками. Проверить shutdown/uninstall/portable folder locks и сохранение/удаление новых local stores в существующей retention policy. Изменение user-home migration inventory допускается лишь после отдельного совместимого review, без реального переноса персональных данных агентом.

## 8. Последовательность работ и контрольные точки

Каждый этап — отдельный небольшой commit/review, с указанием baseline, changed paths, exact checks, рисков/отклонений. Переход не означает принятие numbered phase. Реализация TERM-01–10 сейчас **NOT STARTED**.

| ID | Результат | Зависит от | Проверка перед переходом |
|---|---|---|---|
| TERM-00 | Этот план, исследование Tabby, traceable backlog и review. | Запрос владельца. | Offline planning/tooling, независимый разбор архитектурных рисков; owner review плана. |
| TERM-01 | Изолированный feasibility prototype без product integration/JSON. | Принятый план и разрешение prototype. | Pinned compatible packages; локальный fixture stream; fake SSH boundary; public API source-bind/host-key/auth/cancel proof; WebView2 offline publish/startup; размер/ресурсы; go/no-go memo. Native network/COM NOT RUN без отдельного разрешения. |
| TERM-02 | Core session lifecycle + renderer/bridge + test harness. | TERM-01 go. | Cancel/reentry/stale generation/ACK/limits, queued-input cancellation, UTF-8 splits, renderer crash, malicious navigation/OSC/bridge; atomic session-vs-mutation admission, bounded memory и отсутствие real IO. |
| TERM-03 | Raw TCP Quick Connect. | TERM-02. | Fake transport/loopback only в явно isolated test harness, partial writes/reads/EOF/timeout; text/HEX/CRLF, source rechecks и no fallback. |
| TERM-04 | Serial/COM Quick Connect. | TERM-02. | Fake COM: explicit selection, busy/remove/reinsert, supported settings, flow control/overrun и disposal. Hardware acceptance отдельно. |
| TERM-05 | SSH-2 + local trust store и session-only auth. | TERM-02/03, proof TERM-01. | Unknown/known/changed keys, before-auth ordering, cancelled prompts, key/passphrase errors, two projects/same IP, corrupted trust/concurrent writes, source bind и SSH dispose. |
| TERM-06 | Telnet Quick Connect. | TERM-03. | Incremental inbound/outbound fixtures, every-byte split, NVT CR-LF/CR-NUL, escaped FF, directional BINARY/encoding policy, partial SB, ECHO/SGA/NAWS/TTYPE, malformed/oversized negotiation; unencrypted warning. |
| TERM-07 | Reviewed v3 contract, connection editor и ProjectStore integration. | TERM-03–06. | Сначала contract acceptance; затем v1/v2/v3 matrix, original preservation, terminal-only entries, multiple protocols/device, deletion/reference validation, password consent и conflict/recovery cases. |
| TERM-08 | Product window/device entry points, tray/apply/update lifecycle guards. | TERM-02–07. | No implicit IO on open/import/select; all mutation entry points vs sessions, concurrent connect/apply race, project switch, close/Exit/update; existing drafts/apply safeguards и локализация. |
| TERM-09 | Полная safe regression + отдельно разрешённая native acceptance. | TERM-08. | Full unit/build/tooling/WPF; security/lifecycle review; isolated SSH/Telnet/COM/route capture, DPI/Narrator и owner workflows по отдельному разрешению. |
| TERM-10 | Same-source installer/ZIP и release readiness. | TERM-09 и подтверждённые native результаты. | Чистый offline Windows без .NET/Runtime, install/portable/upgrade/uninstall/retention, source/assets/hash/notices, owner review; публикация только по отдельному запросу. |

Quick Connect stages не поставляются как «полная функция PuTTY». Raw/Serial могут быть отдельно предъявлены как ограниченный внутренний checkpoint. Сроки в днях до TERM-01 не оцениваются: неизвестны native binding/cancellation и цена Runtime.

## 9. Матрица приёмки и критерий готовности

| Проверка | Требуемое доказательство |
|---|---|
| Сохранение текущего продукта | Release solution build; полный текущий unit suite; planning validator + tooling. Существующие profile/scanner/history/UAC/browser/JSON тесты не ослабляются. |
| Отсутствие побочных действий | Fake services доказывают 0 connect/write/apply/launch на открытие окна/проекта/файла/выбор записи; Connect и Send различаются. |
| Сессии и производительность | 1 и 8 fake sessions, 10 MiB непрерывного потока/сессию; ordered bytes, multi-byte splits, saturated queues, 100 create/close cycles без роста числа handles/subscriptions. Renderer ACK и stop контролируются независимо. |
| UI responsiveness | Предлагаемые цели: Disconnect обрабатывается UI ≤250 ms под fixture flood; terminal init ≤2 s warm на указанной машине; network drain ≤3 s или явный timeout. Измерить baseline/reference machine в TERM-01, не выдавать цели за результат. |
| Недоверенный вывод | HTML/script/OSC52/file hyperlinks/title spoofing; malformed frames, чужая generation, fake ACK, navigation/reload; никаких privileged host actions. |
| Auth/trust | До auth подтверждён ключ; unknown/changed/corrupt/Save failure; no new terminal credentials in JSON/logs/CLI; WPF-managed SSH auth/key contents не попадают в JS, отсутствие automatic use v2 password. Ограничения manual terminal input/remote echo/export показаны. |
| Реальная сеть | Отдельно согласованный isolated Windows+server/device test: source/route vs packet capture, disconnect/reconnect и overlapping NIC subnets. Без production scans/configuration. |
| COM | Разрешённый USB–RS-232 loopback/оборудование: настройки/flow-control, unplug и release handle; разные драйверы перечисляются, не «любой адаптер поддержан». |
| UI и доступность | Serial WPF captures Light/Dark/normal/minimum + реальные terminal input/selection/paste/auth focus. Native Narrator/IME/DPI покрытие отдельно. |
| Формат и поставка | v1/v2 сохранены, v3 create-only transition, mixed-version refusal, no secret/trust export; installer и ZIP работают offline в чистой disposable Windows. |

Продуктовый успех: владелец проходит «проект → устройство → диагностика → нужная консоль → явное завершение» внутри Toolkit без переключения на отдельный клиент; существующие сетевые workflows сохраняются. Baseline времени пока отсутствует. Измерять локально во время owner acceptance, без добавления telemetry. Если portable offline или безопасность ключей не подтверждены, полный выпуск блокируется; возможный меньший scope требует явного решения и честной маркировки.

## 10. Предлагаемые решения для review

1. Принять полный набор SSH-2/Telnet/Serial/Raw TCP и Quick Connect + сохранённые project connections как целевой объём follow-up.
2. Проверить WebView2/xterm/C# transports в TERM-01; выбрать Fixed Runtime для полной offline-поставки только после измерения и review размера/сопровождения.
3. Принять ручную session-only SSH authentication и отдельное local host trust; не расширять разрешение на device password до автоматического login.
4. Согласовать отдельный v3 create-new-file contract в TERM-07 до изменения схем; сохранять v1/v2 и terminal-only модель.

Это предложения, не записанные за владельца утверждения. Сейчас безопасный следующий шаг — review этого плана; после его принятия TERM-01 получает отдельный ограниченный результат go/no-go. Работа с production сетью, Phase 08, реальные credentials и публикация из данного документа не следуют.
