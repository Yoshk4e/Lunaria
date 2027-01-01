using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Lunaria.GameServer.Persistence.Postgres
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    account_key = table.Column<string>(type: "text", nullable: false),
                    userid = table.Column<string>(type: "text", nullable: false),
                    channel_name = table.Column<string>(type: "text", nullable: false),
                    channel_uid = table.Column<string>(type: "text", nullable: false),
                    udid = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    account_id = table.Column<long>(type: "bigint", nullable: false),
                    slot = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "citext", nullable: false),
                    second_name = table.Column<string>(type: "text", nullable: false),
                    gender = table.Column<int>(type: "integer", nullable: false),
                    initialized = table.Column<bool>(type: "boolean", nullable: false),
                    name_code = table.Column<int>(type: "integer", nullable: false),
                    next_rename_time = table.Column<long>(type: "bigint", nullable: false),
                    next_second_rename_time = table.Column<long>(type: "bigint", nullable: false),
                    last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_minted_inst_id = table.Column<long>(type: "bigint", nullable: false),
                    save_revision = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_roles_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "battle_log_segments",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "bigint", nullable: false),
                    BattleUid = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                    SegmentId = table.Column<long>(type: "bigint", nullable: false),
                    EndFrame = table.Column<long>(type: "bigint", nullable: false),
                    Final = table.Column<bool>(type: "boolean", nullable: false),
                    Payload = table.Column<byte[]>(type: "bytea", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_battle_log_segments", x => new { x.RoleId, x.BattleUid, x.SegmentId });
                    table.ForeignKey(
                        name: "FK_battle_log_segments_roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "chat_conversations",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "bigint", nullable: false),
                    PeerId = table.Column<long>(type: "bigint", nullable: false),
                    LastReceived = table.Column<long>(type: "bigint", nullable: false),
                    LastRead = table.Column<long>(type: "bigint", nullable: false),
                    LastMessageTime = table.Column<long>(type: "bigint", nullable: false),
                    LastSentMilliseconds = table.Column<long>(type: "bigint", nullable: false),
                    Hidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_conversations", x => new { x.RoleId, x.PeerId });
                    table.ForeignKey(
                        name: "FK_chat_conversations_roles_PeerId",
                        column: x => x.PeerId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_chat_conversations_roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "chat_messages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Sender = table.Column<long>(type: "bigint", nullable: false),
                    Receiver = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<long>(type: "bigint", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    Emoji = table.Column<long>(type: "bigint", nullable: false),
                    SentAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_chat_messages_roles_Receiver",
                        column: x => x.Receiver,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_chat_messages_roles_Sender",
                        column: x => x.Sender,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "chat_mutes",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<long>(type: "bigint", nullable: false),
                    EndTime = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_mutes", x => x.RoleId);
                    table.ForeignKey(
                        name: "FK_chat_mutes_roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_characters",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    inst_id = table.Column<long>(type: "bigint", nullable: false),
                    character_id = table.Column<long>(type: "bigint", nullable: false),
                    level = table.Column<long>(type: "bigint", nullable: false),
                    exp = table.Column<long>(type: "bigint", nullable: false),
                    break_level = table.Column<long>(type: "bigint", nullable: false),
                    motive_uniq_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_characters", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_characters_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_guides",
                columns: table => new
                {
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    entries = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_guides", x => x.role_id);
                    table.ForeignKey(
                        name: "FK_role_guides_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_mails",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    mail_id = table.Column<long>(type: "bigint", nullable: false),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    type = table.Column<long>(type: "bigint", nullable: false),
                    important = table.Column<bool>(type: "boolean", nullable: false),
                    open = table.Column<bool>(type: "boolean", nullable: false),
                    has_attach = table.Column<bool>(type: "boolean", nullable: false),
                    items = table.Column<string>(type: "text", nullable: false),
                    template_content_params = table.Column<string>(type: "text", nullable: false, defaultValue: "[]"),
                    contents = table.Column<string>(type: "text", nullable: false, defaultValue: "[]"),
                    questionnaires = table.Column<string>(type: "text", nullable: false, defaultValue: "[]"),
                    time = table.Column<long>(type: "bigint", nullable: false),
                    expire_time = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_mails", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_mails_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_motives",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    uniq_id = table.Column<long>(type: "bigint", nullable: false),
                    motive_id = table.Column<long>(type: "bigint", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    claim_time = table.Column<long>(type: "bigint", nullable: false),
                    level = table.Column<long>(type: "bigint", nullable: false),
                    exp = table.Column<long>(type: "bigint", nullable: false),
                    refine_level = table.Column<long>(type: "bigint", nullable: false),
                    break_level = table.Column<long>(type: "bigint", nullable: false),
                    locked = table.Column<bool>(type: "boolean", nullable: false),
                    equiped_target = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_motives", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_motives_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_save_sections",
                columns: table => new
                {
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_save_sections", x => new { x.role_id, x.name });
                    table.ForeignKey(
                        name: "FK_role_save_sections_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_saves",
                columns: table => new
                {
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_saves", x => x.role_id);
                    table.ForeignKey(
                        name: "FK_role_saves_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "social_relations",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "bigint", nullable: false),
                    PeerId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Since = table.Column<long>(type: "bigint", nullable: false),
                    Remark = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_social_relations", x => new { x.RoleId, x.PeerId, x.Kind });
                    table.ForeignKey(
                        name: "FK_social_relations_roles_PeerId",
                        column: x => x.PeerId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_social_relations_roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_accounts_account_key",
                table: "accounts",
                column: "account_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_accounts_userid",
                table: "accounts",
                column: "userid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_chat_conversations_PeerId",
                table: "chat_conversations",
                column: "PeerId");

            migrationBuilder.CreateIndex(
                name: "IX_chat_messages_Receiver",
                table: "chat_messages",
                column: "Receiver");

            migrationBuilder.CreateIndex(
                name: "IX_chat_messages_Sender_Receiver_Id",
                table: "chat_messages",
                columns: new[] { "Sender", "Receiver", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_role_characters_role_id",
                table: "role_characters",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_role_characters_role_id_inst_id",
                table: "role_characters",
                columns: new[] { "role_id", "inst_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_role_mails_role_id",
                table: "role_mails",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_role_mails_role_id_mail_id",
                table: "role_mails",
                columns: new[] { "role_id", "mail_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_role_motives_role_id",
                table: "role_motives",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_role_motives_role_id_uniq_id",
                table: "role_motives",
                columns: new[] { "role_id", "uniq_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_roles_account_id",
                table: "roles",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "IX_roles_account_id_slot",
                table: "roles",
                columns: new[] { "account_id", "slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_roles_name_name_code",
                table: "roles",
                columns: new[] { "name", "name_code" },
                unique: true,
                filter: "initialized");

            migrationBuilder.CreateIndex(
                name: "IX_social_relations_PeerId_Kind",
                table: "social_relations",
                columns: new[] { "PeerId", "Kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "battle_log_segments");

            migrationBuilder.DropTable(
                name: "chat_conversations");

            migrationBuilder.DropTable(
                name: "chat_messages");

            migrationBuilder.DropTable(
                name: "chat_mutes");

            migrationBuilder.DropTable(
                name: "role_characters");

            migrationBuilder.DropTable(
                name: "role_guides");

            migrationBuilder.DropTable(
                name: "role_mails");

            migrationBuilder.DropTable(
                name: "role_motives");

            migrationBuilder.DropTable(
                name: "role_save_sections");

            migrationBuilder.DropTable(
                name: "role_saves");

            migrationBuilder.DropTable(
                name: "social_relations");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "accounts");
        }
    }
}
