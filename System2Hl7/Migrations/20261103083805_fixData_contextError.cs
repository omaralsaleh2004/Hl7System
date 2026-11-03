using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace System2Hl7.Migrations
{
    /// <inheritdoc />
    public partial class fixData_contextError : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisit_Doctor_DoctorId",
                table: "PatientVisit");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisit_Patients_PatientId",
                table: "PatientVisit");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PatientVisit",
                table: "PatientVisit");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Doctor",
                table: "Doctor");

            migrationBuilder.RenameTable(
                name: "PatientVisit",
                newName: "PatientVisits");

            migrationBuilder.RenameTable(
                name: "Doctor",
                newName: "Doctors");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisit_PatientId",
                table: "PatientVisits",
                newName: "IX_PatientVisits_PatientId");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisit_DoctorId",
                table: "PatientVisits",
                newName: "IX_PatientVisits_DoctorId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PatientVisits",
                table: "PatientVisits",
                column: "PatientVisitId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Doctors",
                table: "Doctors",
                column: "DoctorId");

            migrationBuilder.CreateTable(
                name: "PatinetContacts",
                columns: table => new
                {
                    PateintContactId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PatientId = table.Column<int>(type: "int", nullable: false),
                    SetId = table.Column<int>(type: "int", nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Relationship = table.Column<int>(type: "int", nullable: true),
                    Address = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatinetContacts", x => x.PateintContactId);
                    table.ForeignKey(
                        name: "FK_PatinetContacts_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "PatientId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatinetContacts_PatientId",
                table: "PatinetContacts",
                column: "PatientId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisits_Doctors_DoctorId",
                table: "PatientVisits",
                column: "DoctorId",
                principalTable: "Doctors",
                principalColumn: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisits_Patients_PatientId",
                table: "PatientVisits",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisits_Doctors_DoctorId",
                table: "PatientVisits");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisits_Patients_PatientId",
                table: "PatientVisits");

            migrationBuilder.DropTable(
                name: "PatinetContacts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PatientVisits",
                table: "PatientVisits");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Doctors",
                table: "Doctors");

            migrationBuilder.RenameTable(
                name: "PatientVisits",
                newName: "PatientVisit");

            migrationBuilder.RenameTable(
                name: "Doctors",
                newName: "Doctor");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisits_PatientId",
                table: "PatientVisit",
                newName: "IX_PatientVisit_PatientId");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisits_DoctorId",
                table: "PatientVisit",
                newName: "IX_PatientVisit_DoctorId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PatientVisit",
                table: "PatientVisit",
                column: "PatientVisitId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Doctor",
                table: "Doctor",
                column: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisit_Doctor_DoctorId",
                table: "PatientVisit",
                column: "DoctorId",
                principalTable: "Doctor",
                principalColumn: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisit_Patients_PatientId",
                table: "PatientVisit",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
