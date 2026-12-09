using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using GhoghnoosAcc.Data;

#nullable disable

namespace GhoghnoosAcc.Data.Migrations;

/// <summary>
/// Creates the durable OpenIddict application, authorization, scope, session and token stores.
/// This migration is feature-branch only and must be reviewed before application to any database.
/// </summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261210110000_AddOpenIddictOAuthPersistence")]
public partial class AddOpenIddictOAuthPersistence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "OpenIddictApplications" (
                "Id" character varying(100) NOT NULL,
                "ApplicationType" character varying(50),
                "ClientId" character varying(100),
                "ClientSecret" text,
                "ClientType" character varying(50),
                "ConcurrencyToken" character varying(50),
                "ConsentType" character varying(50),
                "DisplayName" text,
                "DisplayNames" jsonb,
                "JsonWebKeySet" jsonb,
                "Permissions" text,
                "PostLogoutRedirectUris" text,
                "Properties" jsonb,
                "RedirectUris" text,
                "Requirements" text,
                "Settings" jsonb,
                CONSTRAINT "PK_OpenIddictApplications" PRIMARY KEY ("Id")
            );

            CREATE UNIQUE INDEX "IX_OpenIddictApplications_ClientId"
                ON "OpenIddictApplications" ("ClientId");

            CREATE TABLE "OpenIddictAuthorizations" (
                "Id" character varying(100) NOT NULL,
                "ApplicationId" character varying(100),
                "ConcurrencyToken" character varying(50),
                "CreationDate" timestamp with time zone,
                "Properties" jsonb,
                "Scopes" text,
                "Status" character varying(50),
                "Subject" character varying(400),
                "Type" character varying(50),
                CONSTRAINT "PK_OpenIddictAuthorizations" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId"
                    FOREIGN KEY ("ApplicationId") REFERENCES "OpenIddictApplications" ("Id") ON DELETE SET NULL
            );

            CREATE INDEX "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type"
                ON "OpenIddictAuthorizations" ("ApplicationId", "Status", "Subject", "Type");

            CREATE TABLE "OpenIddictScopes" (
                "Id" character varying(100) NOT NULL,
                "ConcurrencyToken" character varying(50),
                "Description" text,
                "Descriptions" jsonb,
                "DisplayName" text,
                "DisplayNames" jsonb,
                "Name" character varying(200),
                "Properties" jsonb,
                "Resources" text,
                CONSTRAINT "PK_OpenIddictScopes" PRIMARY KEY ("Id")
            );

            CREATE UNIQUE INDEX "IX_OpenIddictScopes_Name" ON "OpenIddictScopes" ("Name");

            CREATE TABLE "OpenIddictSessions" (
                "Id" character varying(100) NOT NULL,
                "ApplicationId" character varying(100),
                "AuthorizationId" character varying(100),
                "ConcurrencyToken" character varying(50),
                "CreationDate" timestamp with time zone,
                "LoginId" character varying(100),
                "Properties" jsonb,
                "Status" character varying(50),
                "Subject" character varying(400),
                CONSTRAINT "PK_OpenIddictSessions" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_OpenIddictSessions_OpenIddictApplications_ApplicationId"
                    FOREIGN KEY ("ApplicationId") REFERENCES "OpenIddictApplications" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_OpenIddictSessions_OpenIddictAuthorizations_AuthorizationId"
                    FOREIGN KEY ("AuthorizationId") REFERENCES "OpenIddictAuthorizations" ("Id") ON DELETE SET NULL
            );

            CREATE INDEX "IX_OpenIddictSessions_ApplicationId" ON "OpenIddictSessions" ("ApplicationId");
            CREATE INDEX "IX_OpenIddictSessions_AuthorizationId" ON "OpenIddictSessions" ("AuthorizationId");
            CREATE INDEX "IX_OpenIddictSessions_LoginId" ON "OpenIddictSessions" ("LoginId");
            CREATE INDEX "IX_OpenIddictSessions_Status_Subject" ON "OpenIddictSessions" ("Status", "Subject");

            CREATE TABLE "OpenIddictTokens" (
                "Id" character varying(100) NOT NULL,
                "ApplicationId" character varying(100),
                "AuthorizationId" character varying(100),
                "ConcurrencyToken" character varying(50),
                "CreationDate" timestamp with time zone,
                "ExpirationDate" timestamp with time zone,
                "Payload" text,
                "Properties" jsonb,
                "RedemptionDate" timestamp with time zone,
                "ReferenceId" character varying(100),
                "SessionId" character varying(100),
                "Status" character varying(50),
                "Subject" character varying(400),
                "Type" character varying(150),
                CONSTRAINT "PK_OpenIddictTokens" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId"
                    FOREIGN KEY ("ApplicationId") REFERENCES "OpenIddictApplications" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId"
                    FOREIGN KEY ("AuthorizationId") REFERENCES "OpenIddictAuthorizations" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_OpenIddictTokens_OpenIddictSessions_SessionId"
                    FOREIGN KEY ("SessionId") REFERENCES "OpenIddictSessions" ("Id") ON DELETE SET NULL
            );

            CREATE INDEX "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type"
                ON "OpenIddictTokens" ("ApplicationId", "Status", "Subject", "Type");
            CREATE UNIQUE INDEX "IX_OpenIddictTokens_ReferenceId" ON "OpenIddictTokens" ("ReferenceId");
            CREATE INDEX "IX_OpenIddictTokens_AuthorizationId" ON "OpenIddictTokens" ("AuthorizationId");
            CREATE INDEX "IX_OpenIddictTokens_SessionId" ON "OpenIddictTokens" ("SessionId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "OpenIddictTokens";
            DROP TABLE IF EXISTS "OpenIddictSessions";
            DROP TABLE IF EXISTS "OpenIddictScopes";
            DROP TABLE IF EXISTS "OpenIddictAuthorizations";
            DROP TABLE IF EXISTS "OpenIddictApplications";
            """);
    }
}
