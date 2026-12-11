# Delivery Robot

Небольшая 3D-игра на Unity. Игрок управляет ровером-курьером, собирает ресурсы, устанавливает ножницы для расчистки завалов и доставляет заказ в нужный подъезд.

## Как открыть проект

1. Установите **Unity 6000.6.0f1** через Unity Hub. Точная версия записана в [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt).
2. Клонируйте репозиторий. В Unity Hub выберите **Add → Add project from disk** и укажите папку с `Assets`, `Packages` и `ProjectSettings`.
3. Дождитесь импорта. Unity восстановит кэш `Library` и пакеты. Для первой загрузки пакетов обычно нужен интернет. Зависимости и их версии хранятся в [manifest.json](Packages/manifest.json) и [packages-lock.json](Packages/packages-lock.json). Проект использует URP и Unity Input System.
4. Откройте [Level_01_copy_fin.unity](Assets/Scenes/Level_01_copy_fin.unity) и нажмите **Play**. Это рабочий уровень и первая сцена в списке сборки. `Level_01`, `Level_01_copy` и `SampleScene` пригодны для сравнения и экспериментов.

Для сборки откройте **File → Build Profiles**, выберите платформу и проверьте, что `Level_01_copy_fin` включена и стоит первой в списке сцен. Если платформы нет, добавьте соответствующий модуль к этой версии Unity через Hub.

## Управление

| Управление | Действие |
| --- | --- |
| **WASD** или **стрелки** | Ехать и поворачивать |
| **Пробел** | Тормоз |
| **Мышь**, **колесо**, **C** | Обзор, зум и возврат камеры за ровер |
| **F** | Взаимодействие. После покупки улучшения также смыкает и раскрывает ножницы даже без объекта рядом |
| **Esc**, **R**, **H** | Пауза, перезапуск, показ или скрытие справки |

Ресурсы подбираются автоматически. Модуль «Разрушение» стоит три ресурса и устанавливается по **F**. По этой же клавише ровер с модулем убирает завалы. Ближайшая доступная цель подсвечивается, над ней появляется подсказка. Доставка завершается по **F** у подъезда по адресу из задания.

## Где вносить изменения

| Файл или объект | За что отвечает |
| --- | --- |
| [Рабочая сцена](Assets/Scenes/Level_01_copy_fin.unity) | Город, старт ровера, ресурсы, завалы, подъезды и объект `GameManager` |
| [GameManager.cs](Assets/Scripts/GameManager.cs), [GameHUD.cs](Assets/Scripts/GameHUD.cs) | Состояние уровня, выбор объекта для **F**, таймер, интерфейс и итоги |
| [RobotController.cs](Assets/Scripts/RobotController.cs), [GameInput.cs](Assets/Scripts/GameInput.cs), [CameraFollow.cs](Assets/Scripts/CameraFollow.cs) | Физика ровера, батарея, ввод и камера |
| [LevelInteractable.cs](Assets/Scripts/LevelInteractable.cs), [UpgradePickup.cs](Assets/Scripts/UpgradePickup.cs), [BreakableObstacle.cs](Assets/Scripts/BreakableObstacle.cs) | Радиус, видимость и подсветка интерактивных объектов, цена модуля и расчистка |
| [EntranceDoor.prefab](Assets/Prefabs/EntranceDoor.prefab), [EntranceDoor.cs](Assets/Scripts/EntranceDoor.cs) | Модель двери, адрес и открытие. Целевой подъезд назначается в поле `Delivery Door` у `GameManager` |
| [RoverScissors.cs](Assets/Scripts/RoverScissors.cs), [модели ножниц](Assets/Resources/RoverScissors) | Установка на корпус и анимация. Крепление и оба лезвия используют общий центр шарнира |
| [Assets/Editor](Assets/Editor) | Команды меню **Delivery Robot** для подготовки уровня, высоты и цвета зданий и добавления зарядной станции |

## Совместная работа

- Храните в Git `Assets`, `Packages` и `ProjectSettings`. Добавляйте новые ассеты вместе с их `.meta`. Перемещайте и переименовывайте ассеты в окне **Project** Unity, чтобы сохранить ссылки.
- Кэш, логи, сборки и локальные настройки редактора исключены через [.gitignore](.gitignore).
- Перед работой заберите свежие изменения. Старайтесь не редактировать одну сцену одновременно. После правок сцены сохраните её в Unity и просмотрите `git diff` перед коммитом.
- После изменения карты проверьте в **Play Mode**, что три ресурса доступны до расчистки завалов, а у нужной двери назначен корректный адрес. После изменения ввода или ножниц проверьте **F** с целью и на пустом участке.
