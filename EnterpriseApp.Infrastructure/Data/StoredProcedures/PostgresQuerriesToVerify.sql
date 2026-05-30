SELECT routine_name
FROM information_schema.routines
WHERE routine_schema = 'public'
ORDER BY routine_name;


SELECT
    trigger_name,
    event_object_table
FROM information_schema.triggers
ORDER BY trigger_name;


SELECT indexname
FROM pg_indexes
WHERE schemaname = 'public'
ORDER BY indexname;


SELECT *
FROM fn_get_low_stock_products(10);

SELECT *
FROM fn_get_products_report(1,10,NULL,NULL);

SELECT fn_cleanup_expired_refresh_tokens(14);

SELECT *
FROM fn_get_user_audit_history('admin', NULL, NULL);