SELECT schema_name FROM information_schema.schemata
WHERE schema_name NOT IN ('information_schema','mysql','performance_schema','sys')
ORDER BY schema_name;
SELECT COUNT(*) AS db_count FROM information_schema.schemata
WHERE schema_name NOT IN ('information_schema','mysql','performance_schema','sys');
