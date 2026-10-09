-- Runs the ABC Supermarket scenario against schema-reference.sql, then attempts
-- each forbidden case. Each negative test prints PASS if PostgreSQL rejects it.
\set ON_ERROR_STOP on
SET client_min_messages = notice;

-- Fixed IDs so the script is readable.
-- manager = ...0001, ahmed = ...0002, sara (second employee) = ...0003
INSERT INTO asp_net_roles VALUES
  ('10000000-0000-0000-0000-000000000001', 'Manager',  'MANAGER'),
  ('10000000-0000-0000-0000-000000000002', 'Employee', 'EMPLOYEE');

-- Step 1–3: manager exists (seeded); manager registers Ahmed (and Sara for ownership tests)
INSERT INTO asp_net_users (id, user_name, normalized_user_name, email, normalized_email, full_name, created_at, updated_at) VALUES
  ('00000000-0000-0000-0000-000000000001', 'manager@fieldops.local', 'MANAGER@FIELDOPS.LOCAL', 'manager@fieldops.local', 'MANAGER@FIELDOPS.LOCAL', 'Operations Manager', now(), now()),
  ('00000000-0000-0000-0000-000000000002', 'ahmed@fieldops.local',   'AHMED@FIELDOPS.LOCAL',   'ahmed@fieldops.local',   'AHMED@FIELDOPS.LOCAL',   'Ahmed Al-Harbi',     now(), now()),
  ('00000000-0000-0000-0000-000000000003', 'sara@fieldops.local',    'SARA@FIELDOPS.LOCAL',    'sara@fieldops.local',    'SARA@FIELDOPS.LOCAL',    'Sara Al-Qahtani',    now(), now());
INSERT INTO asp_net_user_roles VALUES
  ('00000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001'),
  ('00000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000002'),
  ('00000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000002');

INSERT INTO stores (name, address, city, contact_name, contact_phone, created_at, updated_at)
VALUES ('ABC Supermarket', 'King Fahd Rd, Al Olaya', 'Riyadh', 'Store Supervisor', '+966500000000', now(), now());

INSERT INTO products (sku, name, brand, category, created_at, updated_at) VALUES
  ('SKU-WATER-500', 'Mineral Water 500ml', 'Clearspring', 'Beverages', now(), now()),
  ('SKU-JUICE-1L',  'Orange Juice 1L',     'Sunvale',     'Beverages', now(), now()),
  ('SKU-CHIPS-150', 'Potato Chips 150g',   'Crunchy',     'Snacks',    now(), now());

-- Step 4: manager assigns the visit with 3 products (one transaction in the service)
BEGIN;
INSERT INTO visits (store_id, employee_id, planned_date, instructions, status, created_by_id, created_at, updated_at)
VALUES (1, '00000000-0000-0000-0000-000000000002', DATE '2026-10-12',
        'Check beverage aisle and snack end-cap.', 'Assigned',
        '00000000-0000-0000-0000-000000000001', now(), now());
INSERT INTO visit_product_checks (visit_id, product_id) VALUES (1, 1), (1, 2), (1, 3);
COMMIT;

-- Step 5: what Ahmed's "my visits" query sees (owner filter comes from the session, not the request)
\echo '--- Ahmed sees:'
SELECT v.id, s.name AS store, v.planned_date, v.status
FROM visits v JOIN stores s ON s.id = v.store_id
WHERE v.employee_id = '00000000-0000-0000-0000-000000000002';
\echo '--- Sara sees (expect 0 rows):'
SELECT count(*) FROM visits WHERE employee_id = '00000000-0000-0000-0000-000000000003';

-- Step 6: start
UPDATE visits SET status = 'InProgress', started_at = TIMESTAMPTZ '2026-10-12 09:05+03', updated_at = now() WHERE id = 1;

-- Steps 7–9: record checks (2 Available, 1 Out of Stock with a note) + an issue + general notes
UPDATE visit_product_checks SET stock_status = 'Available',  checked_at = TIMESTAMPTZ '2026-10-12 09:10+03' WHERE visit_id = 1 AND product_id IN (1, 2);
UPDATE visit_product_checks SET stock_status = 'OutOfStock', checked_at = TIMESTAMPTZ '2026-10-12 09:14+03',
       note = 'Shelf empty; storeroom also empty. Last delivery 5 days ago.' WHERE visit_id = 1 AND product_id = 3;
INSERT INTO visit_issues (visit_id, category, product_id, description, created_at)
VALUES (1, 'ShelfPlacement', 3, 'Empty shelf space given to a competitor brand.', now());
UPDATE visits SET employee_notes = 'Store manager will raise an urgent order for chips.' WHERE id = 1;

-- Step 10–11: submit
UPDATE visits SET status = 'Submitted', submitted_at = TIMESTAMPTZ '2026-10-12 09:30+03', updated_at = now() WHERE id = 1;

-- Step 12: dashboard numbers (definitions from Phase 1, Section 6)
\echo '--- Dashboard for 2026-10-01..2026-10-31:'
SELECT
  count(*) FILTER (WHERE status <> 'Cancelled')  AS total,
  count(*) FILTER (WHERE status = 'Submitted')   AS submitted,
  (SELECT count(*) FROM visit_product_checks c JOIN visits v2 ON v2.id = c.visit_id
     WHERE v2.status = 'Submitted' AND c.stock_status = 'OutOfStock'
       AND v2.planned_date BETWEEN '2026-10-01' AND '2026-10-31') AS out_of_stock_checks,
  (SELECT count(*) FROM visit_issues i JOIN visits v3 ON v3.id = i.visit_id
     WHERE v3.status = 'Submitted' AND v3.planned_date BETWEEN '2026-10-01' AND '2026-10-31') AS issues
FROM visits WHERE planned_date BETWEEN '2026-10-01' AND '2026-10-31';

-- Step 13: report detail
\echo '--- Report for visit 1:'
SELECT p.sku, p.name, c.stock_status, c.note
FROM visit_product_checks c JOIN products p ON p.id = c.product_id
WHERE c.visit_id = 1 ORDER BY p.sku;

-- ───────────── Negative tests: the database must reject each of these ─────────────
\echo '--- Negative tests:'
DO $$ BEGIN
  INSERT INTO visits (store_id, employee_id, planned_date, status, created_by_id, created_at, updated_at)
  VALUES (1, '00000000-0000-0000-0000-000000000002', DATE '2026-10-12', 'Assigned', '00000000-0000-0000-0000-000000000001', now(), now());
  RAISE EXCEPTION 'FAIL: duplicate visit was accepted';
EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'PASS: duplicate visit (same employee, store, day) rejected';
END $$;

DO $$ BEGIN
  UPDATE visits SET status = 'Submitted', started_at = NULL WHERE id = 1;
  RAISE EXCEPTION 'FAIL: submitted visit without start time accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: Submitted without started_at rejected';
END $$;

DO $$ BEGIN
  INSERT INTO visits (store_id, employee_id, planned_date, status, submitted_at, created_by_id, created_at, updated_at)
  VALUES (1, '00000000-0000-0000-0000-000000000003', DATE '2026-10-13', 'Assigned', now(), '00000000-0000-0000-0000-000000000001', now(), now());
  RAISE EXCEPTION 'FAIL: Assigned visit with submitted_at accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: Assigned visit with submitted_at rejected';
END $$;

DO $$ BEGIN
  INSERT INTO visits (store_id, employee_id, planned_date, status, cancelled_at, created_by_id, created_at, updated_at)
  VALUES (1, '00000000-0000-0000-0000-000000000003', DATE '2026-10-13', 'Cancelled', now(), '00000000-0000-0000-0000-000000000001', now(), now());
  RAISE EXCEPTION 'FAIL: cancellation without reason accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: cancellation without reason rejected';
END $$;

DO $$ BEGIN
  UPDATE visits SET status = 'Closed' WHERE id = 1;
  RAISE EXCEPTION 'FAIL: unknown status accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: unknown status rejected';
END $$;

DO $$ BEGIN
  UPDATE visit_product_checks SET stock_status = 'Missing' WHERE id = 1;
  RAISE EXCEPTION 'FAIL: unknown stock status accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: unknown stock status rejected';
END $$;

DO $$ BEGIN
  UPDATE visit_product_checks SET checked_at = NULL WHERE id = 1;
  RAISE EXCEPTION 'FAIL: stock status without timestamp accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: stock status without checked_at rejected';
END $$;

DO $$ BEGIN
  INSERT INTO visit_product_checks (visit_id, product_id) VALUES (1, 1);
  RAISE EXCEPTION 'FAIL: same product twice on a visit accepted';
EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'PASS: same product twice on one visit rejected';
END $$;

DO $$ BEGIN
  DELETE FROM stores WHERE id = 1;
  RAISE EXCEPTION 'FAIL: store with visits deleted';
EXCEPTION WHEN foreign_key_violation THEN RAISE NOTICE 'PASS: deleting a store with visit history rejected';
END $$;

DO $$ BEGIN
  DELETE FROM products WHERE id = 3;
  RAISE EXCEPTION 'FAIL: product with checks deleted';
EXCEPTION WHEN foreign_key_violation THEN RAISE NOTICE 'PASS: deleting a product with check history rejected';
END $$;

DO $$ BEGIN
  DELETE FROM asp_net_users WHERE id = '00000000-0000-0000-0000-000000000002';
  RAISE EXCEPTION 'FAIL: employee with visits deleted';
EXCEPTION WHEN foreign_key_violation THEN RAISE NOTICE 'PASS: deleting an employee with visits rejected';
END $$;

DO $$ BEGIN
  INSERT INTO stores (name, address, city, created_at, updated_at)
  VALUES ('abc supermarket', 'KING FAHD RD, AL OLAYA', 'riyadh', now(), now());
  RAISE EXCEPTION 'FAIL: duplicate store (different case) accepted';
EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'PASS: duplicate store branch (case-insensitive) rejected';
END $$;

DO $$ BEGIN
  INSERT INTO products (sku, name, created_at, updated_at) VALUES ('SKU-WATER-500', 'Copy', now(), now());
  RAISE EXCEPTION 'FAIL: duplicate SKU accepted';
EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'PASS: duplicate SKU rejected';
END $$;

DO $$ BEGIN
  INSERT INTO visit_issues (visit_id, category, description, created_at) VALUES (1, 'Other', '   ', now());
  RAISE EXCEPTION 'FAIL: blank issue description accepted';
EXCEPTION WHEN check_violation THEN RAISE NOTICE 'PASS: blank issue description rejected';
END $$;

-- Positive edge case: after cancelling, the same employee/store/day can be re-assigned.
BEGIN;
INSERT INTO visits (store_id, employee_id, planned_date, status, created_by_id, created_at, updated_at)
VALUES (1, '00000000-0000-0000-0000-000000000003', DATE '2026-10-14', 'Assigned', '00000000-0000-0000-0000-000000000001', now(), now());
UPDATE visits SET status = 'Cancelled', cancelled_at = now(), cancellation_reason = 'Store closed for inventory',
                  cancelled_by_id = '00000000-0000-0000-0000-000000000001'
 WHERE employee_id = '00000000-0000-0000-0000-000000000003' AND planned_date = '2026-10-14';
INSERT INTO visits (store_id, employee_id, planned_date, status, created_by_id, created_at, updated_at)
VALUES (1, '00000000-0000-0000-0000-000000000003', DATE '2026-10-14', 'Assigned', '00000000-0000-0000-0000-000000000001', now(), now());
ROLLBACK;
\echo 'PASS: cancelled visit does not block re-assigning the same slot'

-- Concurrency: xmin changes on every update, which is what EF Core's concurrency token compares.
\echo '--- xmin before/after an update (must differ):'
SELECT xmin FROM visits WHERE id = 1;
UPDATE visits SET updated_at = now() WHERE id = 1;
SELECT xmin FROM visits WHERE id = 1;
