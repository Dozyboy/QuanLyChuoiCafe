-- Phân hệ Kho (TV2). Chuẩn 3NF. Số lượng là số nguyên theo đơn vị nhỏ nhất (g, ml, cái).
CREATE TABLE IF NOT EXISTS ingredients (
    id        INTEGER PRIMARY KEY AUTOINCREMENT,
    name      TEXT NOT NULL UNIQUE,
    unit      TEXT NOT NULL,
    min_stock INTEGER NOT NULL DEFAULT 0 CHECK (min_stock >= 0)
);

CREATE TABLE IF NOT EXISTS suppliers (
    id      INTEGER PRIMARY KEY AUTOINCREMENT,
    name    TEXT NOT NULL UNIQUE,
    phone   TEXT NOT NULL DEFAULT '',
    address TEXT NOT NULL DEFAULT ''
);

-- Công thức định lượng: món - size dùng nguyên liệu nào, bao nhiêu.
CREATE TABLE IF NOT EXISTS recipe_lines (
    product_size_id INTEGER NOT NULL REFERENCES product_sizes(id),
    ingredient_id   INTEGER NOT NULL REFERENCES ingredients(id),
    quantity        INTEGER NOT NULL CHECK (quantity > 0),
    PRIMARY KEY (product_size_id, ingredient_id)
);

CREATE TABLE IF NOT EXISTS stock_levels (
    branch_id     INTEGER NOT NULL REFERENCES branches(id),
    ingredient_id INTEGER NOT NULL REFERENCES ingredients(id),
    quantity      INTEGER NOT NULL CHECK (quantity >= 0),
    avg_cost      REAL NOT NULL DEFAULT 0,
    PRIMARY KEY (branch_id, ingredient_id)
);

CREATE TABLE IF NOT EXISTS purchase_receipts (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    supplier_id INTEGER NOT NULL REFERENCES suppliers(id),
    branch_id   INTEGER NOT NULL REFERENCES branches(id),
    created_at  TEXT NOT NULL,
    status      INTEGER NOT NULL,
    approved_at TEXT
);

CREATE TABLE IF NOT EXISTS purchase_lines (
    receipt_id    INTEGER NOT NULL REFERENCES purchase_receipts(id),
    ingredient_id INTEGER NOT NULL REFERENCES ingredients(id),
    quantity      INTEGER NOT NULL CHECK (quantity > 0),
    unit_price    REAL NOT NULL CHECK (unit_price >= 0),
    PRIMARY KEY (receipt_id, ingredient_id)
);

-- Nhật ký kho: delta dương là vào kho, âm là ra kho. Tồn kho (stock_levels.quantity) luôn bằng tổng delta.
CREATE TABLE IF NOT EXISTS stock_movements (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    branch_id     INTEGER NOT NULL REFERENCES branches(id),
    ingredient_id INTEGER NOT NULL REFERENCES ingredients(id),
    type          INTEGER NOT NULL,
    delta         INTEGER NOT NULL,
    unit_cost     REAL NOT NULL DEFAULT 0,
    created_at    TEXT NOT NULL,
    note          TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_movements_branch_time ON stock_movements(branch_id, created_at);
