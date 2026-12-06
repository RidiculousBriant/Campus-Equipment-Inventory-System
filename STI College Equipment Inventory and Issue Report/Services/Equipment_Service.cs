using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Data.SqlClient;
using STI_College_Equipment_Inventory_and_Issue_Report.Models;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class Equipment_Service
    {
        private readonly string connectionString =
            @"Server=localhost;
            Database=STI_College_Caloocan_Inventory_Management_System_SSMS;
            Integrated Security=true;
            TrustServerCertificate=true;";

        // Create method to add equipment to the SSMS
        public async Task<bool> AddEquipmentAsync(Equipment equipment)
        {
            string query = @"
                 INSERT INTO Equipment(EquipmentName, Category, Brand, SerialNumber, Quantity, EquipmentStatus)
                 VALUES(@EquipmentName, @Category, @Brand, @SerialNumber, @Quantity, @EquipmentStatus)";
            
            using var connection = new SqlConnection(connectionString);
            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@EquipmentName", equipment.EquipmentName);
            command.Parameters.AddWithValue("@Category", equipment.Category);
            command.Parameters.AddWithValue("@Brand", (object?)equipment.Brand ?? DBNull.Value);
            command.Parameters.AddWithValue("@SerialNumber", (object?)equipment.SerialNumber ?? DBNull.Value);
            command.Parameters.AddWithValue("@Quantity", equipment.Quantity);
            command.Parameters.AddWithValue("@EquipmentStatus", equipment.EquipmentStatus);

            await connection.OpenAsync();

            return await command.ExecuteNonQueryAsync() > 0;
        }

        // Read method to get all equipment from the SSMS
        public async Task<List<Equipment>> GetAllEquipmentAsync()
        {
            string query = "SELECT * FROM Equipment";
            var equipmentList = new List<Equipment>();

            using var connection = new SqlConnection(connectionString);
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

        // Update method to update equipment in the SSMS
        public async Task<bool> UpdateEquipmentAsync(Equipment equipment)
        {
            string query = @"
                 UPDATE Equipment
                 SET EquipmentName = @EquipmentName,
                     Category = @Category,
                     Brand = @Brand,
                     SerialNumber = @SerialNumber,
                     Quantity = @Quantity,
                     EquipmentStatus = @EquipmentStatus
                 WHERE EquipmentID = @EquipmentID";

            using var connection = new SqlConnection(connectionString);
            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@EquipmentID", equipment.EquipmentID);
            command.Parameters.AddWithValue("@EquipmentName", equipment.EquipmentName);
            command.Parameters.AddWithValue("@Category", equipment.Category);
            command.Parameters.AddWithValue("@Brand", (object?)equipment.Brand ?? DBNull.Value);
            command.Parameters.AddWithValue("@SerialNumber", (object?)equipment.SerialNumber ?? DBNull.Value);
            command.Parameters.AddWithValue("@Quantity", equipment.Quantity);
            command.Parameters.AddWithValue("@EquipmentStatus", equipment.EquipmentStatus);

            await connection.OpenAsync();

            return await command.ExecuteNonQueryAsync() > 0;
        }

        // Delete method to delete equipment from the SSMS
        public async Task<bool> DeleteEquipmentAsync(int equipmentID)
        {
            string query = "DELETE FROM Equipment WHERE EquipmentID = @EquipmentID";
            using var connection = new SqlConnection(connectionString);
            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@EquipmentID", equipmentID);
            await connection.OpenAsync();
            return await command.ExecuteNonQueryAsync() > 0;
        }
    }
}
