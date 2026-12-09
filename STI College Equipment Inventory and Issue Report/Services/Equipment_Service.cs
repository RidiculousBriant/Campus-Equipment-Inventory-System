using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class Equipment_Service
    {
        private readonly Activity_Log_Service activityLogService =
            new Activity_Log_Service();

        // TODO: replace with the logged-in user once you have a login/session
        private const string CurrentUser = "Administrator";

        // CREATE: Add equipment to SQL Server
        public async Task<bool> AddEquipmentAsync(Equipment equipment)
        {
            string query = @"
                INSERT INTO dbo.Equipment
                (
                    EquipmentName,
                    Category,
                    Brand,
                    SerialNumber,
                    Quantity,
                    EquipmentStatus
                )
                OUTPUT INSERTED.EquipmentID
                VALUES
                (
                    @EquipmentName,
                    @Category,
                    @Brand,
                    @SerialNumber,
                    @Quantity,
                    @EquipmentStatus
                )";

            using var connection = new SqlConnection(Db.ConnectionString);
            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@EquipmentName", equipment.EquipmentName);
            command.Parameters.AddWithValue("@Category", equipment.Category);
            command.Parameters.AddWithValue("@Brand", (object?)equipment.Brand ?? DBNull.Value);
            command.Parameters.AddWithValue("@SerialNumber", (object?)equipment.SerialNumber ?? DBNull.Value);
            command.Parameters.AddWithValue("@Quantity", equipment.Quantity);
            command.Parameters.AddWithValue("@EquipmentStatus", equipment.EquipmentStatus);

            await connection.OpenAsync();

            var result = await command.ExecuteScalarAsync();

            if (result == null || result == DBNull.Value)
                return false;

            // Get the generated EquipmentID
            equipment.EquipmentID = Convert.ToInt32(result);

            // Record activity in MongoDB (the ONLY place this is logged)
            await TryLogAsync(
                equipment.EquipmentID,
                equipment.EquipmentName,
                "Equipment Added",
                $"Added new equipment: {equipment.EquipmentName}");

            return true;
        }

        // READ: Get all equipment from SQL Server
        public async Task<List<Equipment>> GetAllEquipmentAsync()
        {
            string query = @"
                SELECT
                    EquipmentID,
                    EquipmentName,
                    Category,
                    Brand,
                    SerialNumber,
                    Quantity,
                    EquipmentStatus,
                    DateAdded
                FROM dbo.Equipment";

            var equipmentList = new List<Equipment>();

            using var connection = new SqlConnection(Db.ConnectionString);
            using var command = new SqlCommand(query, connection);

            await connection.OpenAsync();

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                equipmentList.Add(new Equipment
                {
                    EquipmentID = reader.GetInt32(0),
                    EquipmentName = reader.GetString(1),
                    Category = reader.GetString(2),
                    Brand = reader.IsDBNull(3) ? null : reader.GetString(3),
                    SerialNumber = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Quantity = reader.GetInt32(5),
                    EquipmentStatus = reader.GetString(6),
                    DateAdded = reader.GetDateTime(7)
                });
            }

            return equipmentList;
        }

        // UPDATE: Update equipment in SQL Server
        public async Task<bool> UpdateEquipmentAsync(Equipment equipment)
        {
            using var connection = new SqlConnection(Db.ConnectionString);
            await connection.OpenAsync();

            // Read the current status first so the log can say what really happened
            string? oldStatus;

            using (var selectCommand = new SqlCommand(
                "SELECT EquipmentStatus FROM dbo.Equipment WHERE EquipmentID = @EquipmentID",
                connection))
            {
                selectCommand.Parameters.AddWithValue("@EquipmentID", equipment.EquipmentID);

                var result = await selectCommand.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                    return false;

                oldStatus = result.ToString();
            }

            string query = @"
                UPDATE dbo.Equipment
                SET
                    EquipmentName = @EquipmentName,
                    Category = @Category,
                    Brand = @Brand,
                    SerialNumber = @SerialNumber,
                    Quantity = @Quantity,
                    EquipmentStatus = @EquipmentStatus
                WHERE EquipmentID = @EquipmentID";

            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@EquipmentID", equipment.EquipmentID);
            command.Parameters.AddWithValue("@EquipmentName", equipment.EquipmentName);
            command.Parameters.AddWithValue("@Category", equipment.Category);
            command.Parameters.AddWithValue("@Brand", (object?)equipment.Brand ?? DBNull.Value);
            command.Parameters.AddWithValue("@SerialNumber", (object?)equipment.SerialNumber ?? DBNull.Value);
            command.Parameters.AddWithValue("@Quantity", equipment.Quantity);
            command.Parameters.AddWithValue("@EquipmentStatus", equipment.EquipmentStatus);

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected <= 0)
                return false;

            // Record activity in MongoDB (the ONLY place this is logged)
            string action = GetUpdateActivity(oldStatus ?? "", equipment.EquipmentStatus);

            await TryLogAsync(
                equipment.EquipmentID,
                equipment.EquipmentName,
                action,
                $"{action}: {equipment.EquipmentName}");

            return true;
        }

        // DELETE: Delete equipment from SQL Server
        public async Task<bool> DeleteEquipmentAsync(int equipmentID)
        {
            string equipmentName = string.Empty;

            // Retrieve equipment name before deleting
            string selectQuery = @"
                SELECT EquipmentName
                FROM dbo.Equipment
                WHERE EquipmentID = @EquipmentID";

            using (var connection = new SqlConnection(Db.ConnectionString))
            using (var command = new SqlCommand(selectQuery, connection))
            {
                command.Parameters.AddWithValue("@EquipmentID", equipmentID);

                await connection.OpenAsync();

                var result = await command.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                    return false;

                equipmentName = result.ToString()!;
            }

            // Delete equipment
            string deleteQuery = @"
                DELETE FROM dbo.Equipment
                WHERE EquipmentID = @EquipmentID";

            using (var connection = new SqlConnection(Db.ConnectionString))
            using (var command = new SqlCommand(deleteQuery, connection))
            {
                command.Parameters.AddWithValue("@EquipmentID", equipmentID);

                await connection.OpenAsync();

                int rowsAffected = await command.ExecuteNonQueryAsync();

                if (rowsAffected > 0)
                {
                    // Record activity in MongoDB (the ONLY place this is logged)
                    await TryLogAsync(
                        equipmentID,
                        equipmentName,
                        "Equipment Deleted",
                        $"Deleted equipment: {equipmentName}");

                    return true;
                }
            }

            return false;
        }

        // ===================== ACTIVITY LOG (MongoDB) =====================

        // The SQL change has already succeeded by the time this runs, so a MongoDB
        // failure must not make the whole save/delete look like it failed.
        private async Task TryLogAsync(int equipmentID, string equipmentName, string action, string description)
        {
            try
            {
                await activityLogService.AddLogAsync(new Activity_Log
                {
                    EquipmentID = equipmentID,
                    EquipmentName = equipmentName,
                    UserName = CurrentUser,
                    Action = action,
                    Description = description,
                    DateCreated = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Activity log not written: {ex.Message}");
            }
        }

        // Uses the same wording the Dashboard pills already color
        private static string GetUpdateActivity(string oldStatus, string newStatus)
        {
            if (string.Equals(oldStatus, newStatus, StringComparison.OrdinalIgnoreCase))
                return "Equipment Updated";

            return newStatus switch
            {
                "Issued" => "Equipment Issued",
                "Under Maintenance" => "Maintenance Reported",
                "Available" when string.Equals(oldStatus, "Issued", StringComparison.OrdinalIgnoreCase)
                    => "Equipment Returned",
                "Available" when string.Equals(oldStatus, "Under Maintenance", StringComparison.OrdinalIgnoreCase)
                    => "Maintenance Completed",
                _ => "Equipment Updated"
            };
        }
    }
}