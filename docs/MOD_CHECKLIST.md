# Чеклист доработки мода CardLife Revival

Статусы: ✅ сделано и проверено · 🟡 сделано, ждёт проверки в мире · ⬜ не сделано · ⛔ не делаем (почему).
Проверка «в мире» требует загрузки мира: на этой машине настоящий мир пользователя трогать нельзя, а песочница
(`-revival-datadir`) требует кликов в меню — см. раздел E.

## A. Ошибки оригинала из логов (`game\Logs\client.log`, `server.log`, `BepInEx\LogOutput.log`)
| # | Ошибка | Причина (по коду) | Статус |
|---|---|---|---|
| A1 | `Cannot parse Age 1.0`, `SqliteSyntaxException: N values for N columns` (сохранение точки возрождения) | дробные числа с запятой на ru-RU | ✅ `InvariantCulture` (0.1.0); последние случаи — до включения исправления |
| A2 | `Code crashed inside Remove callback Game.AI.CreatureAudioNode` | `CreatureAudioEngine.Remove`: `KeyNotFoundException` | ✅ `CreatureRemoveFix` (0.1.0) |
| A3 | `Code crashed inside Remove callback Game.AI.AIClientAgentNode` (17×) | `AIClientSpawningEngine.RecycleGameObject` → `SetActive` уничтоженного объекта при выходе | 🟡 `CreatureRemoveFix` (0.3.0) |
| A4 | NRE в `GuiCraftingToolDrawingSpaceView.TryBuildShape` (рисование формы) | слишком маленькая фигура: `importedPartShape == null` | 🟡 `ShapeDrawFix` (0.3.0) |
| A5 | `no durabilityNode on client, but client requested to update uniqueID` (127×, 7 предметов) | обновление прочности для предмета без клиентской записи; полоса не меняется | 🟡 `DurabilitySyncFix` (0.3.0), причина — гипотеза |
| A6 | `OnContextDestroyed3` NRE в `TaskRunner.PauseAllTasks` при выходе | Svelto останавливает планировщик после уничтожения объектов | ⛔ только при закрытии, на игру не влияет |
| A7 | `Unable to find contour: probably the shape is too small` | сообщение самой игры при маленькой фигуре | ⛔ не ошибка |

## B. Производительность и надёжность
| # | Пункт | Статус |
|---|---|---|
| B1 | Ошибка одной функции не останавливает остальные (`Safe` в `Update`) | ✅ 0.2.0 |
| B2 | Масштаб UI: `CanvasScaler.OnEnable` вместо поиска раз в секунду; `Camera.main`, `PlayerPrefs` — реже | ✅ 0.2.0 (в меню), 🟡 в мире |
| B3 | Нет аллокаций в `Update` (делегаты закэшированы) | ✅ 0.2.0 |
| B4 | Изменения `cardlife.revival.cfg` применяются без перезапуска игры | ✅ 0.3.0 |
| B5 | Замер провалов кадров в мире (GC, загрузка чанков) | ⬜ нужен мир |

## C. Удобства
| # | Пункт | Статус |
|---|---|---|
| C1 | F12 скриншот, F8 скрыть интерфейс, F7 FPS | ✅ 0.2.0 |
| C2 | Тишина в неактивном окне, окно без рамки | 🟡 0.2.0 |
| C3 | Окно настроек в игре не только для мира: графика и удобства меняются ползунками сразу | ✅ 0.3.0 |
| C4 | Скорость крафта, размер стопки | ✅ мод генерируется, 🟡 в мире |
| C5 | Восстановление снимка мира — есть в `CardLife.Manager` (окно «Сохранения») | ✅ (раньше) |
| C6 | Запуск сразу в последний мир (`-revival-continue`) | ⬜ нужен разбор меню (`FrontEnd`) и мир для проверки |

## D. Сеть
| # | Пункт | Статус |
|---|---|---|
| D1 | Кооператив между двумя разными ПК | ⬜ (ROADMAP A4) — первая игра с друзьями |
| D2 | Логи гостя и хоста для разбора: `BepInEx\LogOutput.log`, `Logs\client.log`, `Logs\server.log` | ✅ |

## E. Что проверить в первой же игре (займёт 5 минут)
1. F7 → счётчик, F8 → интерфейс пропал и вернулся, F12 → файл в `Screenshots\`.
2. Alt+Tab → звук пропал, вернулся.
3. `FullscreenMode = Borderless` в F11 → вкладка «Графика».
4. Поработать инструментом → полоса прочности уменьшается; в `BepInEx\LogOutput.log` может быть строка
   `Durability: no client record for item … created from update` — это и есть исправление A5.
5. С модом `RevivalWorld` и стопкой 198 — набрать больше 99 ресурса в одну ячейку.
