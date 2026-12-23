using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lunaria.Game.Player.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChatRelationsAndBattleLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "battle_log_segments",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "INTEGER", nullable: false),
                    BattleUid = table.Column<ulong>(type: "INTEGER", nullable: false),
                    SegmentId = table.Column<uint>(type: "INTEGER", nullable: false),
                    EndFrame = table.Column<uint>(type: "INTEGER", nullable: false),
                    Final = table.Column<bool>(type: "INTEGER", nullable: false),
                    Payload = table.Column<byte[]>(type: "BLOB", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                    RoleId = table.Column<long>(type: "INTEGER", nullable: false),
                    PeerId = table.Column<long>(type: "INTEGER", nullable: false),
                    LastReceived = table.Column<long>(type: "INTEGER", nullable: false),
                    LastRead = table.Column<long>(type: "INTEGER", nullable: false),
                    LastMessageTime = table.Column<uint>(type: "INTEGER", nullable: false),
                    LastSentMilliseconds = table.Column<long>(type: "INTEGER", nullable: false),
                    Hidden = table.Column<bool>(type: "INTEGER", nullable: false)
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
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Sender = table.Column<long>(type: "INTEGER", nullable: false),
                    Receiver = table.Column<long>(type: "INTEGER", nullable: false),
                    Type = table.Column<uint>(type: "INTEGER", nullable: false),
                    Content = table.Column<string>(type: "TEXT", nullable: false),
                    Emoji = table.Column<uint>(type: "INTEGER", nullable: false),
                    SentAt = table.Column<uint>(type: "INTEGER", nullable: false)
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
                    RoleId = table.Column<long>(type: "INTEGER", nullable: false),
                    Reason = table.Column<uint>(type: "INTEGER", nullable: false),
                    EndTime = table.Column<long>(type: "INTEGER", nullable: false)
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
                name: "social_relations",
                columns: table => new
                {
                    RoleId = table.Column<long>(type: "INTEGER", nullable: false),
                    PeerId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Since = table.Column<long>(type: "INTEGER", nullable: false),
                    Remark = table.Column<byte[]>(type: "BLOB", nullable: false)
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
                name: "social_relations");
        }
    }
}
