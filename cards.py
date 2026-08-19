# -*- coding: utf-8 -*-
"""
Система банковских карточек для настольной игры.

Запуск:  python cards.py

Возможности:
  * выбор количества игроков (2..10) и названия каждой карточки;
  * главные операции: перевод (оплата), вывод в наличку, пополнение;
  * оплата наличкой — из рук в руки, минуя счета;
  * уборка денег — списание суммы с карточки в никуда;
  * бизнесы: без названий, по количеству или на сумму; настройки — до игры;
  * чем выше доход с бизнесов, тем дороже новые (×10, ×100, ×1000, ×10000);
  * доминошки: всего 77, продавец назначается до игры, торгует за деньги;
  * акции: событие на день, ставится вручную или выпадает случайно;
  * время: день идёт по таймеру, можно остановить, пропустить и промотать;
  * служебные операции: отмена и отмена отмены (повтор) — откатывают и дни тоже.
"""

import random
import tkinter as tk
from tkinter import ttk, messagebox
from dataclasses import dataclass

MIN_PLAYERS = 2
MAX_PLAYERS = 10
DEFAULT_PLAYERS = 3
DEFAULT_BALANCE = 1500
BUSINESS_INCOME = 5     # сколько бизнес приносит за одну выплату
BUSINESS_PRICE = 20     # цена покупки бизнеса
BUSINESS_PERIOD = 1     # раз в сколько дней бизнес платит
SELL_RATE = 0.5         # доля цены, которая возвращается при продаже бизнеса

# Чем больше карточка зарабатывает с бизнесов, тем дороже ей новые.
# Смотрим на доход за выплату — тот, что бизнесы дают, а не на деньги в руках.
# (порог дохода, во сколько раз дороже) — по возрастанию порога.
PRICE_TIERS = (
    (1_000, 10),
    (10_000, 100),
    (1_000_000, 1_000),
    (1_000_000_000, 10_000),
)

DOMINO_TOTAL = 77       # всего доминошек в игре
DOMINO_START = 10       # сколько доминошек на руках у каждого в начале
DOMINO_PRICE = 5        # цена одной доминошки у продавца
DAY_SECONDS = 60        # сколько длится день в секундах (0 — таймер выключен)

# Палитра карточек — по кругу на всех игроков.
CARD_COLORS = [
    ("#1e3a8a", "#3b82f6"),
    ("#7f1d1d", "#ef4444"),
    ("#14532d", "#22c55e"),
    ("#713f12", "#eab308"),
    ("#4c1d95", "#a855f7"),
    ("#164e63", "#06b6d4"),
    ("#7c2d12", "#f97316"),
    ("#831843", "#ec4899"),
    ("#334155", "#94a3b8"),
    ("#3f6212", "#84cc16"),
]


@dataclass
class Promo:
    """Акция — событие на один день. Множитель хранится дробью, чтобы
    цены оставались целыми: итог = значение * num // den."""
    name: str
    target: str        # biz_price | payout | domino_price
    num: int
    den: int
    text: str

    def apply(self, value: int) -> int:
        return value * self.num // self.den


# Что вообще может выпасть или быть поставлено вручную.
PROMOS = (
    Promo("Распродажа бизнесов", "biz_price", 1, 2, "бизнесы вдвое дешевле"),
    Promo("Бизнесы подорожали", "biz_price", 2, 1, "бизнесы вдвое дороже"),
    Promo("Двойная выплата", "payout", 2, 1, "бизнесы платят вдвое"),
    Promo("Тройная выплата", "payout", 3, 1, "бизнесы платят втройне"),
    Promo("Простой", "payout", 0, 1, "выплаты в этот день нет"),
    Promo("Доминошки даром", "domino_price", 0, 1, "доминошки бесплатно"),
    Promo("Дефицит доминошек", "domino_price", 3, 1, "доминошки втрое дороже"),
)


@dataclass
class Settings:
    """Правила игры. Задаются на экране настройки до начала."""
    business_price: int = BUSINESS_PRICE
    business_income: int = BUSINESS_INCOME
    business_period: int = BUSINESS_PERIOD
    seller: int = 0                      # индекс карточки-продавца доминошек
    domino_start: int = DOMINO_START     # сколько доминошек выдать каждому
    domino_price: int = DOMINO_PRICE     # почём продавец отдаёт доминошку
    day_seconds: int = DAY_SECONDS       # длительность дня, 0 — без таймера

    @property
    def sell_price(self) -> int:
        """Сколько возвращается за один проданный бизнес."""
        return int(self.business_price * SELL_RATE)

    def is_payday(self, day: int) -> bool:
        """Платят ли бизнесы в этот день."""
        return day % self.business_period == 0

    def days_left(self, day: int) -> int:
        """Через сколько дней следующая выплата."""
        return self.business_period - day % self.business_period


@dataclass
class Card:
    name: str          # название карточки
    balance: int       # деньги на счёте
    cash: int          # снятая наличка
    businesses: int = 0    # сколько бизнесов куплено (все одинаковые, без названий)
    dominoes: int = 0      # доминошек на руках

    def number(self, index: int) -> str:
        """Красивый «номер карты», выводится только для вида."""
        return "**** **** **** {:04d}".format(4000 + index * 111)


def money(value: int) -> str:
    """1234567 -> '1 234 567 ₽'"""
    return "{:,}".format(value).replace(",", " ") + " ₽"


def clock(seconds: int) -> str:
    """95 -> '1:35'"""
    return "{}:{:02d}".format(seconds // 60, seconds % 60)


def price_multiplier(income: int) -> int:
    """Во сколько раз дороже бизнесы при таком доходе за выплату."""
    factor = 1
    for threshold, value in PRICE_TIERS:
        if income < threshold:
            break
        factor = value
    return factor


def tier_start(factor: int) -> int:
    """С какого дохода начинается этот множитель."""
    for threshold, value in PRICE_TIERS:
        if value == factor:
            return threshold
    return 0


def next_threshold(income: int):
    """Ближайший порог выше текущего дохода, или None, если выше некуда."""
    for threshold, _factor in PRICE_TIERS:
        if income < threshold:
            return threshold
    return None


# ---------------------------------------------------------------- окно набора


class SetupWindow(tk.Frame):
    """Первый экран: сколько игроков, как называются карточки, стартовый баланс."""

    def __init__(self, master, on_start):
        super().__init__(master, bg="#0f172a", padx=30, pady=25)
        self.on_start = on_start
        self.name_vars = []
        self.seller_index = 0      # продавца помним по номеру, а не по имени

        tk.Label(
            self, text="НАСТРОЙКА ИГРЫ", bg="#0f172a", fg="#f8fafc",
            font=("Segoe UI", 18, "bold"),
        ).grid(row=0, column=0, columnspan=2, pady=(0, 18))

        options = tk.Frame(self, bg="#0f172a")
        options.grid(row=1, column=0, columnspan=2, sticky="w", pady=(0, 14))

        tk.Label(options, text="Игроков", bg="#0f172a", fg="#cbd5e1",
                 font=("Segoe UI", 11)).grid(row=0, column=0, sticky="w", pady=3)
        self.count_var = tk.IntVar(value=DEFAULT_PLAYERS)
        self.count_box = ttk.Spinbox(
            options, from_=MIN_PLAYERS, to=MAX_PLAYERS, width=6, justify="center",
            textvariable=self.count_var, command=self.rebuild_names,
            font=("Segoe UI", 11),
        )
        self.count_box.grid(row=0, column=1, sticky="w", padx=(8, 24), pady=3)
        self.count_box.bind("<Return>", lambda _e: self.rebuild_names())
        self.count_box.bind("<FocusOut>", lambda _e: self.rebuild_names())

        # Настройки бизнесов задаются здесь, до начала игры: в самой игре
        # покупка спрашивает только название и количество.
        self.balance_var = tk.StringVar(value=str(DEFAULT_BALANCE))
        self.price_var = tk.StringVar(value=str(BUSINESS_PRICE))
        self.income_var = tk.StringVar(value=str(BUSINESS_INCOME))
        self.period_var = tk.StringVar(value=str(BUSINESS_PERIOD))
        self.domino_start_var = tk.StringVar(value=str(DOMINO_START))
        self.domino_price_var = tk.StringVar(value=str(DOMINO_PRICE))
        self.day_seconds_var = tk.StringVar(value=str(DAY_SECONDS))

        cells = (
            (0, 2, "Стартовый баланс", self.balance_var),
            (1, 0, "Цена бизнеса", self.price_var),
            (1, 2, "Доход за выплату", self.income_var),
            (2, 0, "Платит раз в (дней)", self.period_var),
            (2, 2, "Время дня (сек)", self.day_seconds_var),
            (3, 0, "Стартовых доминошек", self.domino_start_var),
            (3, 2, "Цена доминошки", self.domino_price_var),
        )
        for line, column, label, var in cells:
            tk.Label(options, text=label, bg="#0f172a", fg="#cbd5e1",
                     font=("Segoe UI", 11)).grid(row=line, column=column,
                                                 sticky="w", pady=3)
            ttk.Entry(options, width=8, justify="center", textvariable=var,
                      font=("Segoe UI", 11)).grid(row=line, column=column + 1,
                                                  sticky="w", padx=(8, 24), pady=3)

        tk.Label(options, text="Продавец доминошек", bg="#0f172a", fg="#cbd5e1",
                 font=("Segoe UI", 11)).grid(row=4, column=0, sticky="w", pady=3)
        self.seller_var = tk.StringVar()
        self.seller_box = ttk.Combobox(options, textvariable=self.seller_var,
                                       state="readonly", width=20,
                                       font=("Segoe UI", 10))
        self.seller_box.grid(row=4, column=1, columnspan=3, sticky="w",
                             padx=(8, 24), pady=3)
        self.seller_box.bind("<<ComboboxSelected>>", lambda _e: self.remember_seller())

        self.stock_label = tk.Label(options, text="", bg="#0f172a", fg="#64748b",
                                    font=("Segoe UI", 9))
        self.stock_label.grid(row=5, column=0, columnspan=4, sticky="w", pady=(4, 0))
        self.domino_start_var.trace_add("write", lambda *_a: self.update_stock())

        self.names_frame = tk.Frame(self, bg="#0f172a")
        self.names_frame.grid(row=3, column=0, columnspan=2, sticky="ew")

        tk.Button(
            self, text="НАЧАТЬ ИГРУ", command=self.start,
            bg="#22c55e", fg="white", activebackground="#16a34a",
            font=("Segoe UI", 12, "bold"), relief="flat", cursor="hand2",
            padx=20, pady=8,
        ).grid(row=4, column=0, columnspan=2, pady=(18, 0), sticky="ew")

        self.rebuild_names()

    def rebuild_names(self):
        try:
            count = int(self.count_var.get())
        except (tk.TclError, ValueError):
            return
        count = max(MIN_PLAYERS, min(MAX_PLAYERS, count))
        self.count_var.set(count)

        # сохраняем уже введённые названия
        old = [var.get() for var in self.name_vars]
        for child in self.names_frame.winfo_children():
            child.destroy()
        self.name_vars = []

        tk.Label(self.names_frame, text="Названия карточек:", bg="#0f172a",
                 fg="#cbd5e1", font=("Segoe UI", 11)).grid(
            row=0, column=0, columnspan=4, sticky="w", pady=(0, 6))

        # больше пяти игроков — раскладываем имена в два столбца, иначе
        # экран настройки перестаёт помещаться по высоте
        columns = 2 if count > 5 else 1
        per_column = -(-count // columns)

        for i in range(count):
            default = old[i] if i < len(old) and old[i].strip() else "Игрок {}".format(i + 1)
            var = tk.StringVar(value=default)
            var.trace_add("write", lambda *_a: self.update_seller_options())
            self.name_vars.append(var)
            dark, light = CARD_COLORS[i % len(CARD_COLORS)]
            line = i % per_column + 1
            column = i // per_column * 2
            tk.Label(self.names_frame, text="  ", bg=light).grid(
                row=line, column=column, padx=(0 if column == 0 else 16, 8),
                pady=3, sticky="ns")
            ttk.Entry(self.names_frame, textvariable=var, width=24,
                      font=("Segoe UI", 11)).grid(row=line, column=column + 1,
                                                  pady=3, sticky="w")

        self.update_seller_options()

    def player_names(self):
        return [var.get().strip() or "Игрок {}".format(i + 1)
                for i, var in enumerate(self.name_vars)]

    def update_seller_options(self):
        """Список продавцов идёт за названиями карточек."""
        names = self.player_names()
        if self.seller_index >= len(names):
            self.seller_index = 0
        self.seller_box.configure(values=names)
        self.seller_var.set(names[self.seller_index] if names else "")
        self.update_stock()

    def remember_seller(self):
        chosen = self.seller_box.current()
        if chosen >= 0:
            self.seller_index = chosen

    def update_stock(self):
        """Показывает, сколько доминошек останется у продавца."""
        try:
            start = int(self.domino_start_var.get().strip())
        except ValueError:
            self.stock_label.configure(
                text="Всего доминошек: {}".format(DOMINO_TOTAL), fg="#64748b")
            return
        left = DOMINO_TOTAL - start * len(self.name_vars)
        if left < 0:
            self.stock_label.configure(
                text="Всего {} доминошек — на {} игроков по {} не хватает {} шт.".format(
                    DOMINO_TOTAL, len(self.name_vars), start, -left), fg="#f87171")
        else:
            self.stock_label.configure(
                text="Всего {} доминошек: по {} на руки, {} остаётся продавцу.".format(
                    DOMINO_TOTAL, start, left), fg="#64748b")

    def start(self):
        try:
            balance = int(self.balance_var.get().strip())
            price = int(self.price_var.get().strip())
            income = int(self.income_var.get().strip())
            period = int(self.period_var.get().strip())
            domino_start = int(self.domino_start_var.get().strip())
            domino_price = int(self.domino_price_var.get().strip())
            day_seconds = int(self.day_seconds_var.get().strip())
        except ValueError:
            messagebox.showerror("Ошибка", "Все настройки должны быть целыми числами.")
            return
        if balance < 0:
            messagebox.showerror("Ошибка", "Стартовый баланс не может быть отрицательным.")
            return
        if price < 0:
            messagebox.showerror("Ошибка", "Цена бизнеса не может быть отрицательной.")
            return
        if income <= 0:
            messagebox.showerror("Ошибка", "Доход бизнеса должен быть больше нуля.")
            return
        if period < 1:
            messagebox.showerror("Ошибка", "Бизнес должен платить хотя бы раз в один день.")
            return
        if domino_start < 0 or domino_price < 0:
            messagebox.showerror("Ошибка", "Доминошки не могут быть отрицательными.")
            return
        if day_seconds < 0:
            messagebox.showerror("Ошибка", "Время дня не может быть отрицательным.")
            return

        names = self.player_names()
        if len(set(names)) != len(names):
            messagebox.showerror("Ошибка", "Названия карточек не должны повторяться.")
            return

        stock = DOMINO_TOTAL - domino_start * len(names)
        if stock < 0:
            messagebox.showerror(
                "Ошибка",
                "Доминошек всего {}. На {} игроков по {} нужно {} — не хватает.".format(
                    DOMINO_TOTAL, len(names), domino_start, domino_start * len(names)))
            return

        seller = min(self.seller_index, len(names) - 1)
        # Непроданные доминошки лежат отдельной кучкой у продавца и с его
        # собственной рукой не смешиваются.
        cards = [Card(name, balance, 0, 0, domino_start) for name in names]
        self.on_start(cards, Settings(price, income, period, seller,
                                      domino_start, domino_price, day_seconds))


# ----------------------------------------------------------------- окно игры


class GameWindow(tk.Frame):
    """Основной экран: карточки, кнопки операций, история."""

    def __init__(self, master, cards, settings, on_restart):
        super().__init__(master, bg="#0f172a")
        self.cards = cards
        self.settings = settings
        self.on_restart = on_restart
        self.active = 0            # индекс выбранной карточки
        self.day = 1               # текущий день
        self.undo_stack = []       # [(снимок состояния, описание операции)]
        self.redo_stack = []
        self.card_widgets = []
        self.remaining = settings.day_seconds   # секунд до следующего дня
        self.paused = False
        self.timer_id = None
        # непроданная кучка у продавца, отдельная от его собственной руки
        self.stock = DOMINO_TOTAL - settings.domino_start * len(cards)
        self.promo = None          # действующая акция, снимается со сменой дня

        self.build_ui()
        self.refresh()
        self.log("Игра начата. Карточек: {}. Бизнес: {} за {}, платит раз в {} дн.".format(
            len(self.cards), money(settings.business_income),
            money(settings.business_price), settings.business_period))
        self.log("Продавец доминошек — {}, в кучке {} шт. по {}. День длится {}.".format(
            self.cards[settings.seller].name, self.stock,
            money(settings.domino_price),
            clock(settings.day_seconds) if settings.day_seconds else "вручную"))
        if settings.day_seconds:
            self.timer_id = self.after(1000, self.tick)

    # -------------------------------------------------------------- интерфейс

    def build_ui(self):
        # --- история ---
        # Пакуется первой: pack раздаёт место в порядке вызова, и если сначала
        # упаковать боковые панели с expand=True, ленте не останется высоты.
        bottom = tk.Frame(self, bg="#0f172a")
        bottom.pack(side="bottom", fill="x")
        tk.Label(bottom, text="ИСТОРИЯ", bg="#0f172a", fg="#94a3b8",
                 font=("Segoe UI", 9, "bold")).pack(anchor="w", padx=18)

        log_frame = tk.Frame(bottom, bg="#020617")
        log_frame.pack(fill="x", padx=18, pady=(2, 12))
        log_scroll = ttk.Scrollbar(log_frame, orient="vertical")
        log_scroll.pack(side="right", fill="y")
        self.log_box = tk.Text(log_frame, height=6, bg="#020617", fg="#cbd5e1",
                               font=("Consolas", 9), relief="flat", state="disabled",
                               padx=10, pady=6, wrap="word",
                               yscrollcommand=log_scroll.set)
        self.log_box.pack(side="left", fill="both", expand=True)
        log_scroll.configure(command=self.log_box.yview)

        left = tk.Frame(self, bg="#0f172a", padx=18, pady=18)
        left.pack(side="left", fill="both", expand=True)

        tk.Label(left, text="КАРТОЧКИ  (нажми, чтобы выбрать)", bg="#0f172a",
                 fg="#94a3b8", font=("Segoe UI", 10, "bold")).pack(anchor="w", pady=(0, 8))

        # прокручиваемый список карточек
        canvas = tk.Canvas(left, bg="#0f172a", highlightthickness=0, width=340)
        scroll = ttk.Scrollbar(left, orient="vertical", command=canvas.yview)
        holder = tk.Frame(canvas, bg="#0f172a")
        holder.bind("<Configure>",
                    lambda _e: canvas.configure(scrollregion=canvas.bbox("all")))
        canvas.create_window((0, 0), window=holder, anchor="nw")
        canvas.configure(yscrollcommand=scroll.set)
        canvas.pack(side="left", fill="both", expand=True)
        scroll.pack(side="right", fill="y")
        for i, card in enumerate(self.cards):
            self.card_widgets.append(self.make_card(holder, i, card))

        # Правая панель тоже прокручивается: разделов стало столько, что на
        # ноутбучном экране они перестали помещаться по высоте.
        right_wrap = tk.Frame(self, bg="#111827")
        right_wrap.pack(side="right", fill="y")
        right_canvas = tk.Canvas(right_wrap, bg="#111827", highlightthickness=0,
                                 width=310)
        right_scroll = ttk.Scrollbar(right_wrap, orient="vertical",
                                     command=right_canvas.yview)
        right = tk.Frame(right_canvas, bg="#111827", padx=14, pady=8)
        right.bind("<Configure>", lambda _e: right_canvas.configure(
            scrollregion=right_canvas.bbox("all")))
        panel_id = right_canvas.create_window((0, 0), window=right, anchor="nw")
        right_canvas.bind("<Configure>",
                          lambda e: right_canvas.itemconfigure(panel_id, width=e.width))
        right_canvas.configure(yscrollcommand=right_scroll.set)
        right_canvas.pack(side="left", fill="both", expand=True)
        right_scroll.pack(side="right", fill="y")
        self.right_canvas = right_canvas

        def on_wheel(event):
            """Колесо крутит ту область, над которой стоит курсор."""
            widget = self.winfo_containing(event.x_root, event.y_root)
            step = int(-event.delta / 120)
            while widget is not None:
                if widget is self.log_box:
                    return
                if widget is right_canvas or widget is right:
                    right_canvas.yview_scroll(step, "units")
                    return
                widget = widget.master
            canvas.yview_scroll(step, "units")

        canvas.bind_all("<MouseWheel>", on_wheel)

        self.day_label = tk.Label(right, text="", bg="#111827", fg="#38bdf8",
                                  font=("Segoe UI", 13, "bold"), anchor="w")
        self.day_label.pack(anchor="w")

        self.active_label = tk.Label(right, text="", bg="#111827", fg="#f8fafc",
                                     font=("Segoe UI", 10), wraplength=290,
                                     justify="left")
        self.active_label.pack(anchor="w", pady=(0, 8))

        amount_row = tk.Frame(right, bg="#111827")
        amount_row.pack(fill="x", pady=(0, 4))
        tk.Label(amount_row, text="Сумма", bg="#111827", fg="#94a3b8",
                 font=("Segoe UI", 9)).pack(side="left", padx=(0, 8))
        self.amount_var = tk.StringVar(value="100")
        amount_entry = ttk.Entry(amount_row, textvariable=self.amount_var, width=14,
                                 font=("Segoe UI", 13), justify="center")
        amount_entry.pack(side="left", fill="x", expand=True)
        amount_entry.bind("<Return>", lambda _e: self.transfer())

        quick = tk.Frame(right, bg="#111827")
        quick.pack(anchor="w", pady=(0, 8))
        for value in (50, 100, 500, 1000):
            tk.Button(quick, text="+{}".format(value), width=5, relief="flat",
                      bg="#1f2937", fg="#e5e7eb", activebackground="#374151",
                      cursor="hand2",
                      command=lambda v=value: self.bump_amount(v)).pack(side="left", padx=2)
        tk.Button(quick, text="C", width=3, relief="flat", bg="#374151", fg="#e5e7eb",
                  activebackground="#4b5563", cursor="hand2",
                  command=lambda: self.amount_var.set("0")).pack(side="left", padx=2)

        target_row = tk.Frame(right, bg="#111827")
        target_row.pack(fill="x", pady=(0, 8))
        tk.Label(target_row, text="Кому", bg="#111827", fg="#94a3b8",
                 font=("Segoe UI", 9)).pack(side="left", padx=(0, 8))
        self.target_var = tk.StringVar()
        self.target_box = ttk.Combobox(target_row, textvariable=self.target_var,
                                       state="readonly", font=("Segoe UI", 10))
        self.target_box.pack(side="left", fill="x", expand=True)

        # --- главные кнопки: по две в ряд, иначе панель не влезает по высоте ---
        row = self.make_row(right)
        self.btn_transfer = self.make_button(
            row, "1. ПЕРЕВЕСТИ", "#3b82f6", "#2563eb", self.transfer, side="left")
        self.btn_cash_pay = self.make_button(
            row, "ОПЛАТИТЬ НАЛИЧКОЙ", "#0d9488", "#0f766e", self.pay_cash, side="left")

        row = self.make_row(right)
        self.btn_cashout = self.make_button(
            row, "2. В НАЛИЧКУ", "#f59e0b", "#d97706", self.cash_out, side="left")
        self.btn_add = self.make_button(
            row, "3. ДОБАВИТЬ", "#22c55e", "#16a34a", self.add_money, side="left")

        self.btn_remove = self.make_button(
            right, "УБРАТЬ ДЕНЬГИ (списать с карты)", "#ef4444", "#dc2626",
            self.remove_money)

        self.section(right, "БИЗНЕСЫ")

        self.biz_price_label = tk.Label(right, text="", bg="#111827", fg="#94a3b8",
                                        font=("Segoe UI", 9), anchor="w",
                                        justify="left", wraplength=280)
        self.biz_price_label.pack(anchor="w", pady=(0, 4))

        # Количество задаётся тут же: кнопка покупает сразу, без диалога.
        row = self.make_row(right)
        tk.Label(row, text="шт", bg="#111827", fg="#94a3b8",
                 font=("Segoe UI", 9)).pack(side="left", padx=(0, 4))
        self.biz_count_var = tk.StringVar(value="1")
        ttk.Spinbox(row, from_=1, to=999, width=4, justify="center",
                    textvariable=self.biz_count_var,
                    font=("Segoe UI", 10)).pack(side="left", padx=(0, 6))
        self.btn_business = self.make_button(
            row, "КУПИТЬ", "#8b5cf6", "#7c3aed", self.buy_business, side="left")
        self.btn_sell = self.make_button(
            row, "ПРОДАТЬ", "#6d28d9", "#5b21b6", self.sell_business, side="left")

        row = self.make_row(right)
        tk.Label(row, text="на сумму", bg="#111827", fg="#94a3b8",
                 font=("Segoe UI", 9)).pack(side="left", padx=(0, 4))
        self.biz_sum_var = tk.StringVar(value="100")
        ttk.Entry(row, textvariable=self.biz_sum_var, width=7, justify="center",
                  font=("Segoe UI", 10)).pack(side="left", padx=(0, 6))
        self.btn_biz_sum = self.make_button(
            row, "ЗАПЛАТИТЬ ЗА БИЗНЕСЫ", "#a855f7", "#9333ea",
            self.buy_business_for_sum, side="left")

        self.section(right, "ДОМИНОШКИ")

        self.stock_label = tk.Label(right, text="", bg="#111827", fg="#94a3b8",
                                    font=("Segoe UI", 9), anchor="w", justify="left",
                                    wraplength=280)
        self.stock_label.pack(anchor="w", pady=(0, 4))

        row = self.make_row(right)
        tk.Label(row, text="шт", bg="#111827", fg="#94a3b8",
                 font=("Segoe UI", 9)).pack(side="left", padx=(0, 4))
        self.domino_count_var = tk.StringVar(value="1")
        ttk.Spinbox(row, from_=1, to=DOMINO_TOTAL, width=4, justify="center",
                    textvariable=self.domino_count_var,
                    font=("Segoe UI", 10)).pack(side="left", padx=(0, 6))
        self.btn_domino_buy = self.make_button(
            row, "КУПИТЬ У ПРОДАВЦА", "#f43f5e", "#e11d48",
            self.buy_dominoes, side="left")

        self.section(right, "АКЦИИ")

        self.promo_label = tk.Label(right, text="", bg="#111827", fg="#fbbf24",
                                    font=("Segoe UI", 9, "bold"), anchor="w",
                                    justify="left", wraplength=280)
        self.promo_label.pack(anchor="w", pady=(0, 4))

        self.promo_var = tk.StringVar(value=PROMOS[0].name)
        ttk.Combobox(right, textvariable=self.promo_var, state="readonly",
                     font=("Segoe UI", 9),
                     values=[p.name for p in PROMOS]).pack(fill="x", pady=(0, 2))

        row = self.make_row(right)
        self.make_button(row, "ПОСТАВИТЬ", "#d97706", "#b45309",
                         self.set_promo, side="left")
        self.make_button(row, "СЛУЧАЙНАЯ", "#ea580c", "#c2410c",
                         self.random_promo, side="left")
        self.btn_promo_off = self.make_button(
            row, "УБРАТЬ", "#475569", "#334155", self.clear_promo, side="left")

        self.section(right, "ВРЕМЯ ДО ДНЯ")

        self.timer_label = tk.Label(right, text="", bg="#111827", fg="#f8fafc",
                                    font=("Segoe UI", 11, "bold"), anchor="w")
        self.timer_label.pack(anchor="w", pady=(0, 4))

        row = self.make_row(right)
        self.btn_pause = self.make_button(
            row, "ОСТАНОВИТЬ ВРЕМЯ", "#475569", "#334155",
            self.toggle_pause, side="left")
        self.btn_skip_time = self.make_button(
            row, "СКИПНУТЬ ВРЕМЯ", "#0891b2", "#0e7490",
            self.skip_time, side="left")
        self.btn_day = self.make_button(
            right, "ПРОПУСТИТЬ ДЕНЬ", "#0ea5e9", "#0284c7", self.next_day)

        ttk.Separator(right, orient="horizontal").pack(fill="x", pady=8)

        # --- служебные кнопки ---
        row = self.make_row(right)
        self.btn_undo = self.make_button(
            row, "4. ОТМЕНА", "#64748b", "#475569", self.undo, side="left")
        self.btn_redo = self.make_button(
            row, "5. ОТМЕНА ОТМЕНЫ", "#64748b", "#475569", self.redo, side="left")

        tk.Button(right, text="Новая игра", command=self.restart, relief="flat",
                  bg="#111827", fg="#64748b", activebackground="#1f2937",
                  cursor="hand2", font=("Segoe UI", 8, "underline")).pack(pady=(8, 0))

        # горячие клавиши
        self.winfo_toplevel().bind("<Control-z>", lambda _e: self.undo())
        self.winfo_toplevel().bind("<Control-y>", lambda _e: self.redo())

    def make_row(self, parent):
        """Полоса под две кнопки в ряд."""
        row = tk.Frame(parent, bg="#111827")
        row.pack(fill="x")
        return row

    def section(self, parent, title):
        """Заголовок раздела с чертой над ним."""
        ttk.Separator(parent, orient="horizontal").pack(fill="x", pady=(8, 4))
        tk.Label(parent, text=title, bg="#111827", fg="#64748b",
                 font=("Segoe UI", 8, "bold")).pack(anchor="w", pady=(0, 2))

    def make_button(self, parent, text, bg, active, command, side=None):
        btn = tk.Button(
            parent, text=text, command=command, bg=bg, fg="white",
            activebackground=active, activeforeground="white", relief="flat",
            cursor="hand2", pady=7, wraplength=140 if side else 0,
            font=("Segoe UI", 9, "bold"), disabledforeground="#94a3b8",
        )
        if side:
            btn.pack(side=side, fill="both", expand=True, padx=(0, 4), pady=2)
        else:
            btn.pack(fill="x", pady=2)
        return btn

    def make_card(self, parent, index, card):
        dark, light = CARD_COLORS[index % len(CARD_COLORS)]
        frame = tk.Frame(parent, bg=dark, padx=14, pady=10, cursor="hand2",
                         highlightthickness=3, highlightbackground=dark)
        frame.pack(fill="x", pady=5)

        name = tk.Label(frame, text=card.name, bg=dark, fg="white",
                        font=("Segoe UI", 12, "bold"), anchor="w")
        name.pack(fill="x")
        number = tk.Label(frame, text=card.number(index), bg=dark, fg=light,
                          font=("Consolas", 10), anchor="w")
        number.pack(fill="x", pady=(2, 6))
        balance = tk.Label(frame, text="", bg=dark, fg="white",
                           font=("Segoe UI", 15, "bold"), anchor="w")
        balance.pack(fill="x")
        cash = tk.Label(frame, text="", bg=dark, fg=light,
                        font=("Segoe UI", 9), anchor="w")
        cash.pack(fill="x")
        dominoes = tk.Label(frame, text="", bg=dark, fg="#e2e8f0",
                            font=("Segoe UI", 9), anchor="w")
        dominoes.pack(fill="x")

        for widget in (frame, name, number, balance, cash, dominoes):
            widget.bind("<Button-1>", lambda _e, i=index: self.select(i))

        return {"frame": frame, "name": name, "balance": balance, "cash": cash,
                "dominoes": dominoes, "dark": dark, "light": light}

    # ---------------------------------------------------------------- утилиты

    def select(self, index):
        self.active = index
        self.refresh()

    def bump_amount(self, value):
        try:
            current = int(self.amount_var.get().strip() or 0)
        except ValueError:
            current = 0
        self.amount_var.set(str(current + value))

    def read_amount(self):
        """Возвращает положительную сумму или None (с показом ошибки)."""
        raw = self.amount_var.get().strip().replace(" ", "")
        try:
            amount = int(raw)
        except ValueError:
            messagebox.showerror("Ошибка", "Сумма должна быть целым числом.")
            return None
        if amount <= 0:
            messagebox.showerror("Ошибка", "Сумма должна быть больше нуля.")
            return None
        return amount

    def log(self, text):
        self.log_box.configure(state="normal")
        self.log_box.insert("end", "д.{} • {}\n".format(self.day, text))
        self.log_box.see("end")
        self.log_box.configure(state="disabled")

    def snapshot(self):
        """Слепок: день, акция, кучка продавца и всё нажитое карточками."""
        return (self.day, self.stock, self.promo,
                [(c.balance, c.cash, c.businesses, c.dominoes) for c in self.cards])

    def restore(self, snap):
        day, stock, promo, rows = snap
        self.day = day
        self.stock = stock
        self.promo = promo
        for card, (balance, cash, businesses, dominoes) in zip(self.cards, rows):
            card.balance, card.cash = balance, cash
            card.businesses, card.dominoes = businesses, dominoes

    def commit(self, description):
        """Фиксирует операцию: снимок ДО неё уже лежит в undo_stack."""
        self.redo_stack.clear()
        self.log(description)
        self.refresh()

    def refresh(self):
        seller = self.cards[self.settings.seller]
        for i, (card, widget) in enumerate(zip(self.cards, self.card_widgets)):
            widget["name"].configure(
                text=card.name + ("  ★ продавец" if i == self.settings.seller else ""))
            widget["balance"].configure(text=money(card.balance))
            widget["cash"].configure(
                text="наличка: {}".format(money(card.cash)) if card.cash else "наличка: —")
            widget["dominoes"].configure(
                text="доминошек: {}".format(card.dominoes))
            widget["frame"].configure(
                highlightbackground="#f8fafc" if i == self.active else widget["dark"])

        active = self.cards[self.active]
        left = self.settings.days_left(self.day)
        self.day_label.configure(text="ДЕНЬ {}   (выплата через {} дн.)".format(
            self.day, left) if left > 1 else "ДЕНЬ {}   (выплата завтра)".format(self.day))
        self.active_label.configure(
            text="{} — {}\nналичка: {} · бизнесов: {} на {} за выплату".format(
                active.name, money(active.balance), money(active.cash),
                active.businesses, money(self.income(active))))
        self.btn_sell.configure(state="normal" if active.businesses else "disabled")
        self.btn_cash_pay.configure(state="normal" if active.cash else "disabled")

        # бизнесы: цена растёт вместе с доходом карточки
        factor = price_multiplier(self.income(active))
        text = "Следующий бизнес: {}".format(money(self.business_price(active)))
        if factor > 1:
            text += "  (×{} — доход дорос до {})".format(factor, money(tier_start(factor)))
        text += "\nПродажа всегда по {}".format(money(self.settings.sell_price))
        self.biz_price_label.configure(text=text)

        # доминошки
        self.stock_label.configure(
            text="Кучка продавца «{}»: {} шт. по {}\n(на руках у него — свои {})".format(
                seller.name, self.stock, money(self.domino_price()),
                seller.dominoes))

        # акции
        if self.promo:
            self.promo_label.configure(
                text="Идёт акция «{}» — {}.\nЗакончится со сменой дня.".format(
                    self.promo.name, self.promo.text))
        else:
            self.promo_label.configure(text="Акции нет.")
        self.btn_promo_off.configure(state="normal" if self.promo else "disabled")
        self.btn_domino_buy.configure(
            text="ВЗЯТЬ СЕБЕ" if self.active == self.settings.seller
            else "КУПИТЬ У ПРОДАВЦА")

        # время
        self.timer_label.configure(text=self.timer_text())
        self.btn_pause.configure(
            text="ПРОДОЛЖИТЬ ВРЕМЯ" if self.paused else "ОСТАНОВИТЬ ВРЕМЯ",
            state="disabled" if not self.settings.day_seconds else "normal")
        self.btn_skip_time.configure(
            state="disabled" if not self.settings.day_seconds else "normal")

        others = [c.name for i, c in enumerate(self.cards) if i != self.active]
        self.target_box.configure(values=others)
        if self.target_var.get() not in others:
            self.target_var.set(others[0] if others else "")

        self.btn_undo.configure(state="normal" if self.undo_stack else "disabled")
        self.btn_redo.configure(state="normal" if self.redo_stack else "disabled")
        self.btn_undo.configure(
            text="4. ОТМЕНА ({})".format(len(self.undo_stack)) if self.undo_stack
            else "4. ОТМЕНА")
        self.btn_redo.configure(
            text="5. ОТМЕНА ОТМЕНЫ ({})".format(len(self.redo_stack)) if self.redo_stack
            else "5. ОТМЕНА ОТМЕНЫ")

    # -------------------------------------------------------------- операции

    def transfer(self):
        """1) Перевести — оплата другой карточке."""
        amount = self.read_amount()
        if amount is None:
            return
        target_name = self.target_var.get()
        if not target_name:
            messagebox.showerror("Ошибка", "Некому переводить — нужна вторая карточка.")
            return
        sender = self.cards[self.active]
        receiver = next(c for c in self.cards if c.name == target_name)
        if sender.balance < amount:
            messagebox.showwarning(
                "Недостаточно средств",
                "На карточке «{}» только {}.".format(sender.name, money(sender.balance)))
            return

        self.undo_stack.append((self.snapshot(), "перевод"))
        sender.balance -= amount
        receiver.balance += amount
        self.commit("{} → {}: {}".format(sender.name, receiver.name, money(amount)))

    def pay_cash(self):
        """Оплата наличкой — из рук в руки, счета не задействованы."""
        amount = self.read_amount()
        if amount is None:
            return
        target_name = self.target_var.get()
        if not target_name:
            messagebox.showerror("Ошибка", "Некому платить — нужна вторая карточка.")
            return
        payer = self.cards[self.active]
        receiver = next(c for c in self.cards if c.name == target_name)
        if payer.cash < amount:
            messagebox.showwarning(
                "Не хватает налички",
                "У «{}» на руках только {}.\nСначала выведи деньги с карты.".format(
                    payer.name, money(payer.cash)))
            return

        self.undo_stack.append((self.snapshot(), "оплата наличкой"))
        payer.cash -= amount
        receiver.cash += amount
        self.commit("{} → {}: {} наличкой".format(
            payer.name, receiver.name, money(amount)))

    def cash_out(self):
        """2) Вывести в наличку — со счёта в руки."""
        amount = self.read_amount()
        if amount is None:
            return
        card = self.cards[self.active]
        if card.balance < amount:
            messagebox.showwarning(
                "Недостаточно средств",
                "На карточке «{}» только {}.".format(card.name, money(card.balance)))
            return

        self.undo_stack.append((self.snapshot(), "вывод"))
        card.balance -= amount
        card.cash += amount
        self.commit("{}: вывод в наличку {}".format(card.name, money(amount)))

    def add_money(self):
        """3) Добавить — пополнение (сначала из своей налички, остаток — извне)."""
        amount = self.read_amount()
        if amount is None:
            return
        card = self.cards[self.active]

        self.undo_stack.append((self.snapshot(), "пополнение"))
        from_cash = min(card.cash, amount)
        card.cash -= from_cash
        card.balance += amount
        if from_cash:
            self.commit("{}: пополнение {} (из налички {})".format(
                card.name, money(amount), money(from_cash)))
        else:
            self.commit("{}: пополнение {}".format(card.name, money(amount)))

    def remove_money(self):
        """Уборка денег из карты — списание со счёта в никуда (штраф, налог, трата)."""
        amount = self.read_amount()
        if amount is None:
            return
        card = self.cards[self.active]
        if card.balance < amount:
            messagebox.showwarning(
                "Недостаточно средств",
                "На карточке «{}» только {}.".format(card.name, money(card.balance)))
            return

        self.undo_stack.append((self.snapshot(), "уборка денег"))
        card.balance -= amount
        self.commit("{}: убрано с карты {}".format(card.name, money(amount)))

    # ------------------------------------------------------- бизнесы и дни

    def read_biz_count(self):
        """Сколько бизнесов покупаем/продаём за раз."""
        try:
            count = int(self.biz_count_var.get().strip())
        except ValueError:
            messagebox.showerror("Ошибка", "Количество бизнесов — целое число от 1.")
            return None
        if count < 1:
            messagebox.showerror("Ошибка", "Купить нужно хотя бы один бизнес.")
            return None
        return count

    def income(self, card):
        """Сколько карточка получает за одну выплату."""
        return card.businesses * self.settings.business_income

    def promo_for(self, target):
        """Действует ли сейчас акция на эту статью."""
        return self.promo if self.promo and self.promo.target == target else None

    def base_price(self):
        """Базовая цена бизнеса с учётом действующей акции."""
        promo = self.promo_for("biz_price")
        price = self.settings.business_price
        return promo.apply(price) if promo else price

    def domino_price(self):
        promo = self.promo_for("domino_price")
        price = self.settings.domino_price
        return promo.apply(price) if promo else price

    def business_price(self, card):
        """Цена следующего бизнеса для этой карточки, с учётом её дохода."""
        return self.base_price() * price_multiplier(self.income(card))

    def batch_cost(self, card, count):
        """Цена пачки: множитель пересчитывается после каждой покупки.

        Считаем не по одному бизнесу, а сразу отрезками с одинаковой ценой —
        отрезков всего столько, сколько порогов, так что хоть миллион штук
        считается мгновенно.
        """
        income = self.income(card)
        step = self.settings.business_income
        base = self.base_price()
        total, bought = 0, 0
        while bought < count:
            factor = price_multiplier(income)
            edge = next_threshold(income)
            if edge is None:
                chunk = count - bought
            else:
                # столько покупок держат цену прежней — до самого порога
                chunk = min(count - bought, -(-(edge - income) // step))
            total += base * factor * chunk
            bought += chunk
            income += step * chunk
        return total

    def affordable(self, card, budget):
        """Сколько бизнесов влезает в бюджет и сколько это стоит."""
        income = self.income(card)
        step = self.settings.business_income
        base = self.base_price()
        count, total = 0, 0
        while base:
            price = base * price_multiplier(income)
            room = (budget - total) // price
            if room < 1:
                break
            edge = next_threshold(income)
            chunk = room if edge is None else min(room, -(-(edge - income) // step))
            total += price * chunk
            count += chunk
            income += step * chunk
        return count, total

    def buy_business(self):
        """Покупка бизнесов: списывает цену со счёта, добавляет доход к выплатам."""
        count = self.read_biz_count()
        if count is None:
            return
        card = self.cards[self.active]
        total = self.batch_cost(card, count)
        if card.balance < total:
            messagebox.showwarning(
                "Недостаточно средств",
                "{} шт. стоят {}, а на карточке «{}» только {}.".format(
                    count, money(total), card.name, money(card.balance)))
            return

        was = price_multiplier(self.income(card))
        self.undo_stack.append((self.snapshot(), "покупка бизнеса"))
        card.balance -= total
        card.businesses += count
        became = price_multiplier(self.income(card))
        self.commit("{}: куплено бизнесов {} шт. за {} (+{} за выплату){}".format(
            card.name, count, money(total),
            money(self.settings.business_income * count),
            "" if became == was else ", цена бизнеса теперь ×{}".format(became)))

    def buy_business_for_sum(self):
        """Покупка бизнесов на заданную сумму: берём столько, сколько влезает."""
        raw = self.biz_sum_var.get().strip().replace(" ", "")
        try:
            budget = int(raw)
        except ValueError:
            messagebox.showerror("Ошибка", "Сумма на бизнесы — целое число.")
            return
        if budget <= 0:
            messagebox.showerror("Ошибка", "Сумма на бизнесы должна быть больше нуля.")
            return

        card = self.cards[self.active]
        if self.base_price() == 0:
            messagebox.showinfo("Бизнесы бесплатные",
                                "Цена бизнеса 0 — покупай по количеству.")
            return
        budget = min(budget, card.balance)
        count, total = self.affordable(card, budget)
        if count < 1:
            messagebox.showwarning(
                "Мало денег",
                "На {} не купить ни одного бизнеса: один стоит {}.".format(
                    money(budget), money(self.business_price(card))))
            return

        was = price_multiplier(self.income(card))
        self.undo_stack.append((self.snapshot(), "покупка бизнеса на сумму"))
        card.balance -= total
        card.businesses += count
        became = price_multiplier(self.income(card))
        self.commit("{}: на {} куплено {} бизнесов, сдача {}{}".format(
            card.name, money(budget), count, money(budget - total),
            "" if became == was else ", цена бизнеса теперь ×{}".format(became)))

    def sell_business(self):
        """Продажа бизнесов: возвращает половину цены за каждый."""
        count = self.read_biz_count()
        if count is None:
            return
        card = self.cards[self.active]
        if not card.businesses:
            messagebox.showinfo("Нет бизнесов",
                                "У карточки «{}» пока нет бизнесов.".format(card.name))
            return
        if count > card.businesses:
            messagebox.showwarning(
                "Столько нет",
                "У «{}» всего {} бизнесов.".format(card.name, card.businesses))
            return

        refund = self.settings.sell_price * count
        self.undo_stack.append((self.snapshot(), "продажа бизнеса"))
        card.businesses -= count
        card.balance += refund
        self.commit("{}: продано бизнесов {} шт. за {} (−{} за выплату)".format(
            card.name, count, money(refund),
            money(self.settings.business_income * count)))

    # ------------------------------------------------------------- доминошки

    def buy_dominoes(self):
        """Покупка доминошек у продавца: деньги ему, доминошки покупателю."""
        try:
            count = int(self.domino_count_var.get().strip())
        except ValueError:
            messagebox.showerror("Ошибка", "Количество доминошек — целое число от 1.")
            return
        if count < 1:
            messagebox.showerror("Ошибка", "Купить нужно хотя бы одну доминошку.")
            return

        buyer = self.cards[self.active]
        seller = self.cards[self.settings.seller]
        if self.stock < count:
            messagebox.showwarning(
                "В кучке нет столько",
                "У «{}» в кучке осталось {} доминошек.".format(seller.name, self.stock))
            return

        total = count * self.domino_price()
        if buyer.balance < total:
            messagebox.showwarning(
                "Недостаточно средств",
                "{} доминошек стоят {}, а на карточке «{}» только {}.".format(
                    count, money(total), buyer.name, money(buyer.balance)))
            return

        self.undo_stack.append((self.snapshot(), "покупка доминошек"))
        buyer.balance -= total
        self.stock -= count
        buyer.dominoes += count
        if buyer is seller:
            # Продавец берёт из своей же кучки: платит, но себе деньги не
            # зачисляет — иначе покупка выходила бы бесплатной.
            self.commit("{} взял из кучки {} шт. за {} (деньги ушли из игры)".format(
                buyer.name, count, money(total)))
            return
        seller.balance += total
        self.commit("{} купил у {} доминошек {} шт. за {}".format(
            buyer.name, seller.name, count, money(total)))

    # ----------------------------------------------------------------- акции

    def start_promo(self, promo, how):
        self.undo_stack.append((self.snapshot(), "акция"))
        self.promo = promo
        self.commit("АКЦИЯ {}: «{}» — {}".format(how, promo.name, promo.text))

    def set_promo(self):
        """Поставить выбранную акцию вручную."""
        name = self.promo_var.get()
        promo = next((p for p in PROMOS if p.name == name), None)
        if promo is None or promo is self.promo:
            return
        self.start_promo(promo, "объявлена")

    def random_promo(self):
        """Случайная акция из списка (текущая не выпадет повторно)."""
        choices = [p for p in PROMOS if p is not self.promo]
        promo = random.choice(choices)
        self.promo_var.set(promo.name)
        self.start_promo(promo, "выпала")

    def clear_promo(self):
        if self.promo is None:
            return
        self.undo_stack.append((self.snapshot(), "акция"))
        name = self.promo.name
        self.promo = None
        self.commit("АКЦИЯ «{}» отменена".format(name))

    # ----------------------------------------------------------------- время

    def timer_text(self):
        if not self.settings.day_seconds:
            return "Таймер выключен — дни только вручную"
        if self.paused:
            return "До следующего дня {} — ПАУЗА".format(clock(self.remaining))
        return "До следующего дня {}".format(clock(self.remaining))

    def tick(self):
        """Секунда реального времени. День сменяется сам, когда время вышло."""
        self.timer_id = None
        if not self.winfo_exists():
            return
        if self.settings.day_seconds and not self.paused:
            self.remaining -= 1
            if self.remaining <= 0:
                self.next_day()      # сам сбросит остаток на полный день
            else:
                self.timer_label.configure(text=self.timer_text())
        self.timer_id = self.after(1000, self.tick)

    def reset_timer(self):
        self.remaining = self.settings.day_seconds

    def toggle_pause(self):
        """Остановить время / продолжить."""
        if not self.settings.day_seconds:
            return
        self.paused = not self.paused
        self.log("время остановлено" if self.paused else "время пошло дальше")
        self.refresh()

    def skip_time(self):
        """Скипнуть время: промотать дни до ближайшей выплаты."""
        if not self.settings.day_seconds:
            return
        days = self.settings.days_left(self.day)
        for _ in range(days):
            self.next_day()
        self.log("время промотано на {} дн. до выплаты".format(days))
        self.refresh()

    def next_day(self):
        """Следующий день. Бизнесы платят не каждый день, а раз в N дней.

        Акция действует на выплату этого дня и снимается вместе с ним.
        """
        self.undo_stack.append((self.snapshot(), "смена дня"))
        promo = self.promo
        self.day += 1
        self.reset_timer()
        self.promo = None
        ended = " Акция «{}» закончилась.".format(promo.name) if promo else ""

        if not self.settings.is_payday(self.day):
            self.commit("День {}: не день выплаты, до неё {} дн.{}".format(
                self.day, self.settings.days_left(self.day), ended))
            return

        boost = promo if promo and promo.target == "payout" else None
        earners = []
        for card in self.cards:
            income = self.income(card)
            if boost:
                income = boost.apply(income)
            if income:
                card.balance += income
                earners.append("{} +{}".format(card.name, money(income)))

        mark = " ({})".format(boost.text) if boost else ""
        if earners:
            self.commit("День {} — выплата{}: {}.{}".format(
                self.day, mark, ", ".join(earners), ended))
        else:
            self.commit("День {} — выплата{}, но получать некому.{}".format(
                self.day, mark, ended))

    def undo(self):
        """4) Отмена."""
        if not self.undo_stack:
            return
        snap, description = self.undo_stack.pop()
        self.redo_stack.append((self.snapshot(), description))
        self.restore(snap)
        self.reset_timer()          # день откатился — отсчёт начинается заново
        self.log("ОТМЕНА: {}".format(description))
        self.refresh()

    def redo(self):
        """5) Отмена отмены — возвращает то, что отменила кнопка 4."""
        if not self.redo_stack:
            return
        snap, description = self.redo_stack.pop()
        self.undo_stack.append((self.snapshot(), description))
        self.restore(snap)
        self.reset_timer()
        self.log("ОТМЕНА ОТМЕНЫ: {}".format(description))
        self.refresh()

    def restart(self):
        if messagebox.askyesno("Новая игра", "Начать заново? Текущие балансы пропадут."):
            if self.timer_id is not None:
                self.after_cancel(self.timer_id)
                self.timer_id = None
            self.winfo_toplevel().unbind("<Control-z>")
            self.winfo_toplevel().unbind("<Control-y>")
            self.unbind_all("<MouseWheel>")   # иначе колесо дёргает мёртвый canvas
            self.on_restart()


# ---------------------------------------------------------------- приложение


class App(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("Банк — система карточек")
        self.configure(bg="#0f172a")
        # окно подгоняем под экран — на ноутбучных 1366x768 полный размер не влезает
        width = min(900, self.winfo_screenwidth() - 60)
        height = min(780, self.winfo_screenheight() - 90)
        self.geometry("{}x{}".format(width, height))
        self.minsize(min(780, width), min(600, height))
        self.current = None
        self.show_setup()

    def show_setup(self):
        if self.current is not None:
            self.current.destroy()
        self.current = SetupWindow(self, self.start_game)
        self.current.pack(fill="both", expand=True)

    def start_game(self, cards, settings):
        self.current.destroy()
        self.current = GameWindow(self, cards, settings, self.show_setup)
        self.current.pack(fill="both", expand=True)


if __name__ == "__main__":
    App().mainloop()
