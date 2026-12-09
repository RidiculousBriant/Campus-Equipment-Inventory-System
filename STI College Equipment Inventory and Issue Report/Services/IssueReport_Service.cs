using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class IssueReport_Service
    {
        private readonly SQL_Server_Service.SQL_Server_Service_Connection sql =
            new SQL_Server_Service.SQL_Server_Service_Connection();

        private readonly Activity_Log_Service activityLog =
            new Activity_Log_Service();

        // GET EQUIPMENT FOR THE "SELECT EQUIPMENT" DROPDOWN
        public async Task<List<EquipmentOption>> GetEquipmentOptionsAsync()
        {
            var options = new List<EquipmentOption>();

            const string query = @"
                SELECT
                    EquipmentID,
                    EquipmentName
                FROM dbo.Equipment
                ORDER BY EquipmentName;
            ";

            using var connection = sql.GetConnection();

            await connection.OpenAsync();

            using var command = new SqlCommand(query, connection);

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                options.Add(new EquipmentOption
                {
                    EquipmentID = reader.GetInt32(0),
                    EquipmentName = reader.GetString(1)
                });
            }

            return options;
        }

        // GET ALL ISSUE REPORTS
        public async Task<List<IssueReport>> GetAllIssueReportsAsync()
        {
            var reports = new List<IssueReport>();

            const string query = @"
                SELECT
                    IR.IssueReportID,
                    IR.EquipmentID,
                    E.EquipmentName,
                    IR.ReportedBy,
                    IR.IssueType,
                    IR.Title,
                    IR.Description,
                    IR.Priority,
                    IR.Status,
                    IR.DateReported,
                    IR.DateResolved,
                    IR.Remarks
                FROM dbo.IssueReports IR
                INNER JOIN dbo.Equipment E
                    ON IR.EquipmentID = E.EquipmentID
                ORDER BY IR.DateReported DESC;
            ";

            using var connection = sql.GetConnection();

            await connection.OpenAsync();

            using var command = new SqlCommand(query, connection);

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                reports.Add(new IssueReport
                {
                    IssueReportID = reader.GetInt32(0),
                    EquipmentID = reader.GetInt32(1),
                    EquipmentName = reader.GetString(2),
                    ReportedBy = reader.GetString(3),
                    IssueType = reader.GetString(4),
                    Title = reader.GetString(5),
                    Description = reader.GetString(6),
                    Priority = reader.GetString(7),
                    Status = reader.GetString(8),
                    DateReported = reader.GetDateTime(9),
                    DateResolved = reader.IsDBNull(10)
                        ? null
                        : reader.GetDateTime(10),
                    Remarks = reader.IsDBNull(11)
                        ? null
                        : reader.GetString(11)
                });
            }

            return reports;
        }

        // ADD ISSUE REPORT
        public async Task<int> AddIssueReportAsync(
            IssueReport report)
        {
            const string query = @"
                INSERT INTO dbo.IssueReports
                (
                    EquipmentID,
                    ReportedBy,
                    IssueType,
                    Title,
                    Description,
                    Priority,
                    Status,
                    Remarks
                )
                OUTPUT INSERTED.IssueReportID
                VALUES
                (
                    @EquipmentID,
                    @ReportedBy,
                    @IssueType,
                    @Title,
                    @Description,
                    @Priority,
                    'Pending',
                    @Remarks
                );
            ";

            int issueReportID;

            using (var connection = sql.GetConnection())
            {
                await connection.OpenAsync();

                using var command = new SqlCommand(query, connection);

                command.Parameters.AddWithValue(
                    "@EquipmentID", report.EquipmentID);

                command.Parameters.AddWithValue(
                    "@ReportedBy", report.ReportedBy);

                command.Parameters.AddWithValue(
                    "@IssueType", report.IssueType);

                command.Parameters.AddWithValue(
                    "@Title", report.Title);

                command.Parameters.AddWithValue(
                    "@Description", report.Description);

                command.Parameters.AddWithValue(
                    "@Priority", report.Priority);

                command.Parameters.AddWithValue(
                    "@Remarks", (object?)report.Remarks ?? DBNull.Value);

                issueReportID = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            await LogActivitySafelyAsync(
                report.EquipmentID,
                report.EquipmentName,
                report.ReportedBy,
                "Issue Report Created",
                $"Created issue report #{issueReportID}: {report.Title}"
            );

            return issueReportID;
        }

        // UPDATE ISSUE REPORT
        public async Task<bool> UpdateIssueReportAsync(
            IssueReport report)
        {
            const string query = @"
                UPDATE dbo.IssueReports
                SET
                    EquipmentID = @EquipmentID,
                    ReportedBy = @ReportedBy,
                    IssueType = @IssueType,
                    Title = @Title,
                    Description = @Description,
                    Priority = @Priority,
                    Status = @Status,
                    DateResolved =
                        CASE
                            WHEN @Status = 'Resolved'
                                THEN COALESCE(DateResolved, SYSDATETIME())
                            ELSE NULL
                        END,
                    Remarks = @Remarks
                WHERE IssueReportID = @IssueReportID;
            ";

            int affectedRows;

            using (var connection = sql.GetConnection())
            {
                await connection.OpenAsync();

                using var command = new SqlCommand(query, connection);

                command.Parameters.AddWithValue(
                    "@IssueReportID", report.IssueReportID);

                command.Parameters.AddWithValue(
                    "@EquipmentID", report.EquipmentID);

                command.Parameters.AddWithValue(
                    "@ReportedBy", report.ReportedBy);

                command.Parameters.AddWithValue(
                    "@IssueType", report.IssueType);

                command.Parameters.AddWithValue(
                    "@Title", report.Title);

                command.Parameters.AddWithValue(
                    "@Description", report.Description);

                command.Parameters.AddWithValue(
                    "@Priority", report.Priority);

                command.Parameters.AddWithValue(
                    "@Status", report.Status);

                command.Parameters.AddWithValue(
                    "@Remarks", (object?)report.Remarks ?? DBNull.Value);

                affectedRows = await command.ExecuteNonQueryAsync();
            }

            if (affectedRows > 0)
            {
                await LogActivitySafelyAsync(
                    report.EquipmentID,
                    report.EquipmentName,
                    report.ReportedBy,
                    "Issue Report Updated",
                    $"Updated issue report #{report.IssueReportID}: {report.Title}. Status: {report.Status}"
                );
            }

            return affectedRows > 0;
        }

        // DELETE ISSUE REPORT
        public async Task<bool> DeleteIssueReportAsync(
            int issueReportID,
            string userName)
        {
            const string selectQuery = @"
                SELECT
                    IR.EquipmentID,
                    E.EquipmentName,
                    IR.Title
                FROM dbo.IssueReports IR
                INNER JOIN dbo.Equipment E
                    ON IR.EquipmentID = E.EquipmentID
                WHERE IR.IssueReportID = @IssueReportID;
            ";

            const string deleteQuery = @"
                DELETE FROM dbo.IssueReports
                WHERE IssueReportID = @IssueReportID;
            ";

            int equipmentID = 0;
            string equipmentName = string.Empty;
            string title = string.Empty;

            using (var connection = sql.GetConnection())
            {
                await connection.OpenAsync();

                using (var selectCommand = new SqlCommand(
                    selectQuery, connection))
                {
                    selectCommand.Parameters.AddWithValue(
                        "@IssueReportID", issueReportID);

                    using var reader =
                        await selectCommand.ExecuteReaderAsync();

                    if (!await reader.ReadAsync())
                        return false;

                    equipmentID = reader.GetInt32(0);
                    equipmentName = reader.GetString(1);
                    title = reader.GetString(2);
                }

                using var deleteCommand =
                    new SqlCommand(deleteQuery, connection);

                deleteCommand.Parameters.AddWithValue(
                    "@IssueReportID", issueReportID);

                int affectedRows =
                    await deleteCommand.ExecuteNonQueryAsync();

                if (affectedRows == 0)
                    return false;
            }

            await LogActivitySafelyAsync(
                equipmentID,
                equipmentName,
                userName,
                "Issue Report Deleted",
                $"Deleted issue report #{issueReportID}: {title}"
            );

            return true;
        }

        // SAVE ACTIVITY TO MONGODB
        private async Task LogActivitySafelyAsync(
            int equipmentID,
            string equipmentName,
            string userName,
            string action,
            string description)
        {
            try
            {
                var log = new Activity_Log
                {
                    EquipmentID = equipmentID,
                    EquipmentName = equipmentName,
                    UserName = userName,
                    Action = action,
                    Description = description,
                    DateCreated = DateTime.UtcNow
                };

                await activityLog.AddLogAsync(log);
            }
            catch (Exception ex)
            {
                // SQL operation has already succeeded.
                // Log the MongoDB error without undoing the SQL operation.
                Console.WriteLine(
                    $"MongoDB Activity Log Error: {ex.Message}"
                );
            }
        }
    }

    // Lightweight item for the equipment dropdown on the Issue Reports page.
    internal class EquipmentOption
    {
        public int EquipmentID { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
    }
}