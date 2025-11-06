-- Database Creation Script for SimAvn Healthcare Scheduling System
-- Run this first to create the database, then run database_schema.sql and sample_data_inserts.sql

-- Connect to PostgreSQL as superuser first, then run:
-- CREATE DATABASE "SimAvn" OWNER postgres;

-- Or using command line:
-- createdb -U postgres SimAvn

-- Verify database exists:
-- \l

-- Connect to the new database:
-- \c SimAvn

-- After creating the database, run the schema and sample data:
-- \i database_schema.sql
-- \i sample_data_inserts.sql

-- Complete setup commands in order:
-- 1. createdb -U postgres SimAvn
-- 2. psql -U postgres -d SimAvn -f database_schema.sql
-- 3. psql -U postgres -d SimAvn -f sample_data_inserts.sql
-- 4. Update connection string in Program.cs
-- 5. dotnet run