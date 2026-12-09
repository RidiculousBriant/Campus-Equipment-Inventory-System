using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class SQL_Server_Service
    {
        internal class SQL_Server_Service_Connection
        {
            private readonly string Connection_String =
                @"Server=localhost\SQLEXPRESS01;Database=STI_College_Caloocan_Inventory_Management_System_SSMS;Integrated Security=true;TrustServerCertificate=true;";

            // Create reusable SQL Server connection
            public SqlConnection GetConnection()
            {
                return new SqlConnection(Connection_String);
            }

            // Test SQL Server connection
            public async Task<bool> TestConnectionAsync()
            {
                try
                {
                    using var connection = GetConnection();

                    await connection.OpenAsync();

                    return true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        $"Error connecting to SQL Server: {ex.Message}"
                    );

                    return false;
                }
            }
        }
    }
}
