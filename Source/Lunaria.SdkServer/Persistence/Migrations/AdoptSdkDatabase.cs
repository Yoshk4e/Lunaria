using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Lunaria.SdkServer.Persistence.Migrations;

[DbContext(typeof(SdkDbContext))]
[Migration("20270101000000_AdoptSdkDatabase")]
public sealed class AdoptSdkDatabase : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Earlier deployments used EnsureCreated and may already have users and sessions.
        var postgres = ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL";
        var idType = postgres ? "uuid" : "TEXT";
        var timestampType = postgres ? "timestamp with time zone" : "TEXT";
        var booleanType = postgres ? "boolean" : "INTEGER";
        migrationBuilder.Sql($"""
            CREATE TABLE IF NOT EXISTS users (
                id {idType} PRIMARY KEY NOT NULL,
                email varchar(255) NOT NULL,
                password_hash varchar(255) NOT NULL,
                nickname varchar(32),
                avatar_url TEXT,
                locked {booleanType} NOT NULL,
                failed_login_attempts INTEGER NOT NULL,
                created_at {timestampType} NOT NULL,
                updated_at {timestampType} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_users_email" ON users (email);
            CREATE TABLE IF NOT EXISTS sessions (
                hei_token TEXT NOT NULL PRIMARY KEY,
                channel_token TEXT NOT NULL,
                sdk_uid TEXT NOT NULL,
                user_id TEXT NOT NULL,
                email TEXT NOT NULL,
                channel_uid TEXT NOT NULL,
                channel_name TEXT NOT NULL,
                sub_channel_name TEXT NOT NULL,
                expires_at BIGINT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_sessions_expires_at" ON sessions (expires_at);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("This migration adopts existing SDK accounts. Restore a backup to downgrade.");
}
