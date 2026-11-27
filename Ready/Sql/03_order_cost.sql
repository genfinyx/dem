WITH unit_costs AS (
    SELECT s.id AS specification_id,
           CASE WHEN COUNT(l.component_id)=0 OR SUM(i.price IS NULL)>0 THEN NULL
                ELSE SUM(l.quantity*l.time_norm*i.price) END AS unit_cost
    FROM specifications s
    LEFT JOIN specification_lines l ON l.specification_id=s.id
    LEFT JOIN items i ON i.id=l.component_id
    GROUP BY s.id
)
SELECT o.id AS order_id,
       CASE WHEN COUNT(l.line_no)=0 OR SUM(c.unit_cost IS NULL)>0 THEN NULL
            ELSE ROUND(SUM(l.quantity*c.unit_cost),2) END AS total_cost
FROM customer_orders o
LEFT JOIN order_lines l ON l.order_id=o.id
LEFT JOIN unit_costs c ON c.specification_id=l.specification_id
WHERE o.id=@order_id
GROUP BY o.id;
