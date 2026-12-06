using System;
using System.Collections.Generic;
using System.Text;

using Microsoft.Data.SqlClient;
using MongoDB.Bson.Serialization.Serializers;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class SQL_Server_Service
    {
        public class SQL_Server_Service_Connection
        {
            private readonly string Connection_String =
                @"Server=localhost\SQLEXPRESS01;
                  Database=STI_College_Caloocan_Inventory_Management_System_SSMS;
                  Integrated Security=true;
                  TrustServerCertificate=true;";

            public async Task<bool> TestConnectionAsync()
            {
                try
                {
                    using var connection = new SqlConnection(Connection_String);
                    await connection.OpenAsync();
                    return true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error connecting to SQL Server: {ex.Message}");
                    return false;
                }
            }
        }
    }
}