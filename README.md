# DepthMapLab

Лабораторные работы по дисциплине «Моделирование трехмерных сцен и виртуальная реальность»  
Вариант 8. Студент: Иванов Я.Р., гр. 4327.

## Состав репозитория

- **ЛР №3** — чтение бинарной карты глубины `.dat`, построение 3D-сетки, визуализация через OpenTK (OpenGL), экспорт в `.ply`.
- **ЛР №4** — чтение карты глубины, визуализация на Canvas (WinForms `PictureBox`), 3 модели отражения света (Ламберт, Фонг-Блинн, Орен-Найар), конфигурация через JSON, экспорт в `.obj`, `.ply`, `.stl` (ASCII).

### Основные файлы

| Файл | Назначение |
|---|---|
| `Form1.cs` | ЛР №3 (OpenGL / OpenTK) |
| `DepthMapProcessor.cs` | Обработка карты глубины и экспорт PLY для ЛР №3 |
| `Form2.cs` | ЛР №4 (Canvas, переключение моделей, экспорт) |
| `Lab4.cs` | Конфиг JSON, сетка, экспорт OBJ/PLY/STL для ЛР №4 |
| `config.json` | Параметры сцены, света, камеры и модели отражения для ЛР №4 |
| `DepthMap_8.dat` | Исходная карта глубины (вариант 8) |

## Запуск (ЛР №4)

1. Открыть `DepthMapLab.sln` в Visual Studio (.NET Framework WinForms).
2. Убедиться, что подключена ссылка **System.Runtime.Serialization** (для чтения JSON).
3. Проверить, что `config.json` и `DepthMap_8.dat` лежат рядом с `.exe` (`bin\Debug`) или укажите путь в `config.json`.

### Управление в Form2

- **Модель** (`ComboBox`) — переключение между `lambert`, `phong_blinn`, `oren_nayar` с автоматической перерисовкой.
- **Экспорт OBJ/PLY/STL** — сохраняет `DepthMap_8.obj`, `DepthMap_8.ply`, `DepthMap_8.stl` рядом с `.dat` (или в рабочей папке).
- **Сохранить BMP** — сохраняет текущее изображение Canvas.
- **Назад к ЛР3** — возврат на `Form1`.

## Формат входного файла `.dat`

- `Height` и `Width` записаны как `double` (с приведением к `int`);
- далее массив `double` размером `Height × Width`, записанный построчно;
- значение `0` — фон.

## Параметры моделей отражения (JSON)

- `lambert`: `ambient`, `diffuse`, `albedo`
- `phong_blinn`: `ambient`, `diffuse`, `specular`, `shininess`, `albedo`
- `oren_nayar`: `ambient`, `diffuse`, `roughness`, `albedo`

Свет задается направлением `direction`, цветом `color` и `intensity`.
