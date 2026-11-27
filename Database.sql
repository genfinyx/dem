SET NAMES utf8mb4;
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

INSERT INTO partners VALUES ('local-manufacturer','ООО ТД "Вершина"','','','',3);
INSERT INTO partners VALUES ('local-customer','ИП Томилин Александр Сергеевич','','','',2);
INSERT INTO units VALUES (1,'шт');
INSERT INTO units VALUES (2,'тыс. шт');
INSERT INTO units VALUES (3,'ч');
INSERT INTO items VALUES (1,'Стол кухонный "Самобранка"','product',1,NULL);
INSERT INTO items VALUES (2,'Столешница круглая','material',1,3250);
INSERT INTO items VALUES (3,'Мебельная деталь 500х800','material',1,95);
INSERT INTO items VALUES (4,'Мебельная деталь 600х800','material',1,140);
INSERT INTO items VALUES (5,'Евровинт 6,5х5','material',2,595);
INSERT INTO items VALUES (6,'Опора','material',1,245);
INSERT INTO items VALUES (7,'Сборка модулей','operation',3,1400);
INSERT INTO items VALUES (8,'Распил ДСП, МДФ и листового материала','operation',3,450);
INSERT INTO items VALUES (9,'Упаковка','operation',3,950);
INSERT INTO specifications VALUES (1,1,'local-manufacturer','Спецификация Стол кухонный "Самобранка"');
INSERT INTO specification_lines VALUES (1,2,1,1);
INSERT INTO specification_lines VALUES (1,3,2,1);
INSERT INTO specification_lines VALUES (1,4,4,1);
INSERT INTO specification_lines VALUES (1,5,0.012,1);
INSERT INTO specification_lines VALUES (1,6,4,1);
INSERT INTO specification_lines VALUES (1,7,1,0.75);
INSERT INTO specification_lines VALUES (1,8,1,1.5);
INSERT INTO specification_lines VALUES (1,9,1,0.5);
INSERT INTO item_codes VALUES (1,'Заказ на производство','НФ-00000006');
INSERT INTO item_codes VALUES (2,'Заказ на производство','ФР-00000009');
INSERT INTO item_codes VALUES (3,'Заказ на производство','ФР-00000013');
INSERT INTO item_codes VALUES (4,'Заказ на производство','ФР-00000016');
INSERT INTO item_codes VALUES (5,'Заказ на производство','ФР-00000027');
INSERT INTO item_codes VALUES (6,'Заказ на производство','ФР-00000026');
INSERT INTO item_codes VALUES (7,'Заказ на производство','ФР-00000053');
INSERT INTO item_codes VALUES (8,'Заказ на производство','ФР-00000052');
INSERT INTO item_codes VALUES (9,'Заказ на производство','ФР-00000494');
INSERT INTO item_codes VALUES (1,'Заказ покупателя','ФР-00000034');
INSERT INTO customer_orders VALUES (1,'2026-04-22','local-customer','local-manufacturer');
INSERT INTO order_lines VALUES (1,1,1,2,14120,1412.00);
INSERT INTO departments VALUES (1,'Основное подразделение');
INSERT INTO production_orders VALUES (1,'2026-04-23','2026-04-23',1);
INSERT INTO production_lines VALUES (1,1,1,2);

INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000001','ООО "Поставка"','','г.Пятигорск','+79198634592',1);
INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000002','ООО "Кинотеатр Квант"','26320045123','г. Железноводск, ул. Мира, 123','+79884581555',2);
INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000008','ООО "Новый JDTO"','26320045111','г. Железноводсу','+79884581555',2);
INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000003','ООО "Ромашка"','4140784214','г. Омск, ул. Строителей, 294','+79882584546',1);
INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000009','ООО "Ипподром"','5874045632','г. Уфа, ул. Набережная,  37','+79627486389',1);
INSERT INTO partners(id,name,inn,address,phone,type_id) VALUES ('000000010','ООО "Ассоль"','2629011278','г. Калуга, ул. Пушкина, 94','+79184572398',2);
INSERT INTO users(login,display_name,password_hash,role_id) VALUES ('admin','Администратор','210000:aah2Ejm3+GTNp5d1HqVIIA==:8Y5acrw4r6GPkXggF+82MgSak2mGt2OgNT377+bo4Zs=',1);
INSERT INTO users(login,display_name,password_hash,role_id) VALUES ('user','Пользователь','210000:XXVZJp1xdh23XFxsBbOvPw==:3CLLgLRtB+iXRigijdfrISAUFJyLnsPdI6/YslMFYoA=',2);
