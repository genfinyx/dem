CREATE TABLE partner_types (id INT PRIMARY KEY, name VARCHAR(40) NOT NULL UNIQUE);
CREATE TABLE partners (
 id VARCHAR(30) PRIMARY KEY, name VARCHAR(200) NOT NULL, inn VARCHAR(20) NOT NULL DEFAULT '',
 address VARCHAR(300) NOT NULL DEFAULT '', phone VARCHAR(40) NOT NULL DEFAULT '',
 type_id INT NOT NULL, FOREIGN KEY (type_id) REFERENCES partner_types(id)
);
CREATE TABLE units (id INT PRIMARY KEY, name VARCHAR(30) NOT NULL UNIQUE);
CREATE TABLE items (
 id INT PRIMARY KEY, name VARCHAR(200) NOT NULL UNIQUE, kind VARCHAR(20) NOT NULL,
 unit_id INT NOT NULL, price DECIMAL(14,4) NULL,
 CHECK (kind IN ('product','material','operation')), CHECK(price IS NULL OR price >= 0),
 FOREIGN KEY(unit_id) REFERENCES units(id)
);
CREATE TABLE item_codes (
 item_id INT NOT NULL, source VARCHAR(80) NOT NULL, code VARCHAR(30) NOT NULL,
 PRIMARY KEY(source,code), FOREIGN KEY(item_id) REFERENCES items(id)
);
CREATE TABLE specifications (
 id INT PRIMARY KEY, product_id INT NOT NULL, manufacturer_id VARCHAR(30) NOT NULL, name VARCHAR(200) NOT NULL,
 FOREIGN KEY(product_id) REFERENCES items(id), FOREIGN KEY(manufacturer_id) REFERENCES partners(id)
);
CREATE TABLE specification_lines (
 specification_id INT NOT NULL, component_id INT NOT NULL, quantity DECIMAL(14,6) NOT NULL,
 time_norm DECIMAL(14,6) NOT NULL DEFAULT 1,
 PRIMARY KEY(specification_id,component_id), CHECK(quantity > 0), CHECK(time_norm > 0),
 FOREIGN KEY(specification_id) REFERENCES specifications(id), FOREIGN KEY(component_id) REFERENCES items(id)
);
CREATE TABLE customer_orders (
 id INT PRIMARY KEY, order_date DATE NOT NULL, customer_id VARCHAR(30) NOT NULL, executor_id VARCHAR(30) NOT NULL,
 FOREIGN KEY(customer_id) REFERENCES partners(id), FOREIGN KEY(executor_id) REFERENCES partners(id)
);
CREATE TABLE order_lines (
 order_id INT NOT NULL, line_no INT NOT NULL, specification_id INT NOT NULL,
 quantity DECIMAL(14,6) NOT NULL, sale_price DECIMAL(14,2) NOT NULL, discount DECIMAL(14,2) NOT NULL DEFAULT 0,
 PRIMARY KEY(order_id,line_no), CHECK(quantity > 0), CHECK(sale_price >= 0), CHECK(discount >= 0),
 CHECK(discount <= quantity * sale_price),
 FOREIGN KEY(order_id) REFERENCES customer_orders(id), FOREIGN KEY(specification_id) REFERENCES specifications(id)
);
CREATE TABLE departments (id INT PRIMARY KEY, name VARCHAR(100) NOT NULL UNIQUE);
CREATE TABLE production_orders (
 id INT PRIMARY KEY, order_date DATE NOT NULL, launch_date DATE NOT NULL, department_id INT NOT NULL,
 FOREIGN KEY(department_id) REFERENCES departments(id)
);
CREATE TABLE production_lines (
 production_order_id INT NOT NULL, line_no INT NOT NULL, specification_id INT NOT NULL, quantity DECIMAL(14,6) NOT NULL,
 PRIMARY KEY(production_order_id,line_no), CHECK(quantity>0),
 FOREIGN KEY(production_order_id) REFERENCES production_orders(id), FOREIGN KEY(specification_id) REFERENCES specifications(id)
);
CREATE TABLE roles (id INT PRIMARY KEY, name VARCHAR(30) NOT NULL UNIQUE);
CREATE TABLE users (
 id INT AUTO_INCREMENT PRIMARY KEY, login VARCHAR(80) COLLATE utf8mb4_0900_as_cs NOT NULL UNIQUE,
 display_name VARCHAR(160) NOT NULL, password_hash VARCHAR(300) NOT NULL,
 role_id INT NOT NULL, failed_attempts INT NOT NULL DEFAULT 0, blocked BOOLEAN NOT NULL DEFAULT FALSE,
 CHECK(failed_attempts BETWEEN 0 AND 3), FOREIGN KEY(role_id) REFERENCES roles(id)
);
INSERT INTO roles VALUES (1,'Администратор'),(2,'Пользователь');
INSERT INTO partner_types VALUES (1,'Поставщик'),(2,'Покупатель'),(3,'Изготовитель');
CREATE VIEW specification_costs AS
 SELECT s.id AS specification_id,
 CASE WHEN COUNT(l.component_id)=0 OR SUM(i.price IS NULL)>0 THEN NULL
 ELSE SUM(l.quantity * l.time_norm * i.price) END AS unit_cost
 FROM specifications s LEFT JOIN specification_lines l ON l.specification_id=s.id
 LEFT JOIN items i ON i.id=l.component_id GROUP BY s.id;
CREATE VIEW order_costs AS
 SELECT o.id AS order_id,
 CASE WHEN COUNT(l.line_no)=0 OR SUM(c.unit_cost IS NULL)>0 THEN NULL
 ELSE ROUND(SUM(l.quantity*c.unit_cost),2) END AS total_cost
 FROM customer_orders o LEFT JOIN order_lines l ON l.order_id=o.id
 LEFT JOIN specification_costs c ON c.specification_id=l.specification_id GROUP BY o.id;
