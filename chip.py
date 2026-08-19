# -*- coding: utf-8 -*-
"""
Цветной «чип» для карточек: печатается на карте, читается камерой.

Устройство чипа — сетка 3×3 клетки в чёрной рамке:

    ┌─────┬─────┬─────┐
    │ угол│ верх│ угол│      Углы — двухцветные, по диагонали. Их четыре
    ├─────┼─────┼─────┤      пары цветов, все разные, поэтому по ним видно,
    │ лево│центр│право│      как чип повёрнут перед камерой.
    ├─────┼─────┼─────┤
    │ угол│  низ│ угол│      Верх/право/низ/лево — данные, центр — контроль.
    └─────┴─────┴─────┘

Четыре клетки данных дают число в пятеричной системе: 5⁴ = 625 значений,
с запасом на любое число карточек. Центральная клетка — контрольная сумма,
чтобы случайная цветная тряпка перед камерой не сошла за чип.

Запуск как программы печатает лист с чипами:  python chip.py 4
"""

import sys
from PIL import Image, ImageDraw, ImageFont

# Пять цветов чипа. Порядок важен — он задаёт цифры 0..4.
COLORS = (
    ("red", (220, 30, 40)),
    ("yellow", (250, 220, 20)),
    ("green", (40, 170, 70)),
    ("blue", (0, 160, 230)),
    ("purple", (165, 90, 190)),
)
COLOR_NAMES = [name for name, _rgb in COLORS]
COLOR_RGB = dict(COLORS)
BASE = len(COLORS)
CAPACITY = BASE ** 4          # сколько разных чипов бывает

BLACK = (0, 0, 0)
WHITE = (255, 255, 255)

# Углы: позиция (строка, столбец) -> (цвет внешнего треугольника, внутреннего).
# Пары подобраны так, чтобы по кругу цвета сцеплялись, а все четыре пары
# оставались разными — только поэтому и определяется поворот.
CORNERS = {
    (0, 0): ("red", "yellow"),
    (0, 2): ("yellow", "blue"),
    (2, 2): ("blue", "purple"),
    (2, 0): ("purple", "red"),
}
CORNER_KEYS = {frozenset(pair): spot for spot, pair in CORNERS.items()}

# Клетки данных в порядке разрядов и клетка контрольной суммы.
DATA_SPOTS = ((0, 1), (1, 2), (2, 1), (1, 0))
CHECK_SPOT = (1, 1)


def digits(value):
    """Число -> четыре пятеричные цифры, младшая первой."""
    if not 0 <= value < CAPACITY:
        raise ValueError("чип вмещает значения 0..{}".format(CAPACITY - 1))
    return [(value // BASE ** i) % BASE for i in range(4)]


def checksum(parts):
    return sum(parts) % BASE


def encode(value):
    """Число -> сетка 3×3. В углах кортеж из двух цветов, в остальных — один."""
    grid = [[None] * 3 for _ in range(3)]
    for spot, pair in CORNERS.items():
        grid[spot[0]][spot[1]] = pair
    parts = digits(value)
    for (row, column), part in zip(DATA_SPOTS, parts):
        grid[row][column] = COLOR_NAMES[part]
    grid[CHECK_SPOT[0]][CHECK_SPOT[1]] = COLOR_NAMES[checksum(parts)]
    return grid


# ------------------------------------------------------------------- рисование


def render(value, cell=60, line=6):
    """Картинка чипа: клетки cell пикселей, чёрные линии line пикселей."""
    grid = encode(value)
    side = 3 * cell + 4 * line
    image = Image.new("RGB", (side, side), BLACK)
    draw = ImageDraw.Draw(image)

    for row in range(3):
        for column in range(3):
            x = line + column * (cell + line)
            y = line + row * (cell + line)
            paint = grid[row][column]
            if isinstance(paint, str):
                draw.rectangle([x, y, x + cell - 1, y + cell - 1],
                               fill=COLOR_RGB[paint])
                continue
            # Угол: делим по диагонали, идущей из внешнего угла чипа.
            outer, inner = paint
            slash = (row == 0) == (column == 2)     # «/» или «\»
            if slash:
                first = [(x, y), (x + cell, y), (x, y + cell)]
                second = [(x + cell, y), (x + cell, y + cell), (x, y + cell)]
            else:
                first = [(x, y), (x + cell, y), (x + cell, y + cell)]
                second = [(x, y), (x, y + cell), (x + cell, y + cell)]
            outer_first = (row == 0) == (column == 0)
            draw.polygon(first, fill=COLOR_RGB[outer if outer_first else inner])
            draw.polygon(second, fill=COLOR_RGB[inner if outer_first else outer])
    return image


# ------------------------------------------------------------------ распознание


def nearest_color(pixel):
    """Ближайший цвет чипа к снятому пикселю."""
    red, green, blue = pixel[:3]
    best, best_gap = None, None
    for name, (r, g, b) in COLORS:
        gap = (red - r) ** 2 + (green - g) ** 2 + (blue - b) ** 2
        if best_gap is None or gap < best_gap:
            best, best_gap = name, gap
    return best


def read_grid(image):
    """Снимает с картинки чипа сетку 3×3.

    В каждой клетке щупаем середины четырёх четвертей: у одноцветной клетки
    все четыре совпадут, у диагонального угла получатся ровно два цвета.
    Так поворот угла не важен — сравниваем неупорядоченную пару.
    """
    image = image.convert("RGB")
    width, height = image.size
    grid = []
    for row in range(3):
        line = []
        for column in range(3):
            found = []
            for dy in (0.3, 0.7):
                for dx in (0.3, 0.7):
                    x = int(width * (column + dx) / 3)
                    y = int(height * (row + dy) / 3)
                    x = min(max(x, 0), width - 1)
                    y = min(max(y, 0), height - 1)
                    name = nearest_color(image.getpixel((x, y)))
                    if name not in found:
                        found.append(name)
            line.append(found[0] if len(found) == 1 else frozenset(found))

        grid.append(line)
    return grid


def turn(grid):
    """Поворот сетки на 90° по часовой стрелке."""
    return [[grid[2 - c][r] for c in range(3)] for r in range(3)]


def decode(grid):
    """Сетка -> число, или None, если это не чип."""
    for _ in range(4):
        value = read_upright(grid)
        if value is not None:
            return value
        grid = turn(grid)
    return None


def read_upright(grid):
    """Читает сетку, считая, что она уже повёрнута правильно."""
    for spot, pair in CORNERS.items():
        cell = grid[spot[0]][spot[1]]
        if not isinstance(cell, frozenset) or cell != frozenset(pair):
            return None
    parts = []
    for row, column in DATA_SPOTS:
        cell = grid[row][column]
        if not isinstance(cell, str):
            return None
        parts.append(COLOR_NAMES.index(cell))
    check = grid[CHECK_SPOT[0]][CHECK_SPOT[1]]
    if not isinstance(check, str) or COLOR_NAMES.index(check) != checksum(parts):
        return None
    return sum(part * BASE ** i for i, part in enumerate(parts))


def read_image(image):
    """Картинка ровно обрезанного чипа -> число или None."""
    return decode(read_grid(image))


# --------------------------------------------------------------- лист для печати


def sheet(names, path, cell=60, line=6):
    """Лист с чипами по числу карточек — распечатать и наклеить на карты."""
    chips = [render(i, cell, line) for i in range(len(names))]
    if not chips:
        raise ValueError("нужна хотя бы одна карточка")
    chip_side = chips[0].width
    pad, caption = 20, 24
    columns = min(4, len(chips))
    rows = -(-len(chips) // columns)

    image = Image.new("RGB",
                      (columns * (chip_side + pad) + pad,
                       rows * (chip_side + caption + pad) + pad), WHITE)
    draw = ImageDraw.Draw(image)
    try:
        font = ImageFont.truetype("arial.ttf", 14)
    except OSError:
        font = ImageFont.load_default()

    for i, (chip, name) in enumerate(zip(chips, names)):
        x = pad + (i % columns) * (chip_side + pad)
        y = pad + (i // columns) * (chip_side + caption + pad)
        image.paste(chip, (x, y))
        draw.text((x, y + chip_side + 4), "{} · чип {}".format(name, i),
                  fill=BLACK, font=font)
    image.save(path)
    return path


if __name__ == "__main__":
    count = int(sys.argv[1]) if len(sys.argv) > 1 else 4
    where = sheet(["Игрок {}".format(i + 1) for i in range(count)], "chips.png")
    print("лист с чипами: {} ({} шт.)".format(where, count))
