using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeLeaveManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApprovalRoutes",
                columns: table => new
                {
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManagerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HrId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalRoutes", x => x.DepartmentId);
                    table.CheckConstraint("CK_ApprovalRoutes_DistinctApprovers", "[ManagerId] <> [HrId]");
                    table.ForeignKey(
                        name: "FK_ApprovalRoutes_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalRoutes_Employees_HrId",
                        column: x => x.HrId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalRoutes_Employees_ManagerId",
                        column: x => x.ManagerId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssigneeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EnabledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalTasks", x => x.Id);
                    table.CheckConstraint("CK_ApprovalTasks_Stage", "[Stage] IN (1, 2)");
                    table.CheckConstraint("CK_ApprovalTasks_Status", "[Status] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_ApprovalTasks_Employees_AssigneeId",
                        column: x => x.AssigneeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalTasks_LeaveApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "LeaveApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalRoutes_HrId",
                table: "ApprovalRoutes",
                column: "HrId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalRoutes_ManagerId",
                table: "ApprovalRoutes",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ApplicationId_Stage",
                table: "ApprovalTasks",
                columns: new[] { "ApplicationId", "Stage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_AssigneeId_Status_EnabledAt",
                table: "ApprovalTasks",
                columns: new[] { "AssigneeId", "Status", "EnabledAt" });

            // Bootstrap only the existing development accounts. Other departments configure their own route in HR.
            migrationBuilder.Sql("""
                WITH Reviewers AS (
                    SELECT e.Id, e.DepartmentId, e.Number, u.NormalizedUserName, r.Name AS RoleName
                    FROM dbo.Employees AS e
                    JOIN dbo.AspNetUsers AS u ON e.UserId = u.Id
                    JOIN dbo.AspNetUserRoles AS membership ON u.Id = membership.UserId
                    JOIN dbo.AspNetRoles AS r ON r.Id = membership.RoleId
                )
                INSERT INTO dbo.ApprovalRoutes (DepartmentId, ManagerId, HrId)
                SELECT department.Id, manager.Id, hr.Id
                FROM dbo.Departments AS department
                JOIN Reviewers AS manager ON department.Id = manager.DepartmentId
                JOIN Reviewers AS hr ON department.Id = hr.DepartmentId
                WHERE department.Code = N'DEV'
                  AND manager.Number = N'DEV-002' AND manager.NormalizedUserName = N'MANAGER@FLOWERP.EXAMPLE'
                  AND manager.RoleName = N'Manager'
                  AND hr.Number = N'DEV-003' AND hr.NormalizedUserName = N'HR@FLOWERP.EXAMPLE'
                  AND hr.RoleName = N'HrAdministrator';

                INSERT INTO dbo.ApprovalTasks (Id, ApplicationId, AssigneeId, Stage, Status, EnabledAt)
                SELECT NEWID(), application.Id, step.AssigneeId, step.Stage, step.Status, step.EnabledAt
                FROM dbo.LeaveApplications AS application
                JOIN dbo.Employees AS employee ON application.EmployeeId = employee.Id
                JOIN dbo.ApprovalRoutes AS route ON employee.DepartmentId = route.DepartmentId
                CROSS APPLY (VALUES
                    (route.ManagerId, 1, 2, TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
                    (route.HrId, 2, 1, NULL)
                ) AS step(AssigneeId, Stage, Status, EnabledAt)
                WHERE application.Status = 1 AND employee.Id NOT IN (route.ManagerId, route.HrId);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalRoutes");

            migrationBuilder.DropTable(
                name: "ApprovalTasks");
        }
    }
}
