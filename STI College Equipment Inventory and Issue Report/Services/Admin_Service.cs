using System;
using System.Data;
using Microsoft.Data.SqlClient;
using BCryptHasher = BCrypt.Net.BCrypt;
using System.Security.Cryptography;

using STI_College_Equipment_Inventory_and_Issue_Report.Models;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class Admin_Service
    {
        private readonly string connectionString =
            "Server=localhost\\SQLEXPRESS01;" +
            "Database=STI_College_Caloocan_Inventory_Management_System_SSMS;" +
            "Trusted_Connection=True;" +
            "TrustServerCertificate=True;";

        public bool CreateAdmin(
            string fullName,
            string username,
            string password)
        {
            using (SqlConnection connection =
                   new SqlConnection(connectionString))
            {
                connection.Open();

                string passwordHash =
                    BCryptHasher.HashPassword(password);

                string query = @"
                    INSERT INTO dbo.Admin
                    (
                        FullName,
                        Username,
                        PasswordHash,
                        IsActive
                    )
                    VALUES
                    (
                        @FullName,
                        @Username,
                        @PasswordHash,
                        1
                    )";

                using (SqlCommand command =
                       new SqlCommand(query, connection))
                {
                    command.Parameters.Add(
                        "@FullName",
                        SqlDbType.NVarChar,
                        100).Value = fullName;

                    command.Parameters.Add(
                        "@Username",
                        SqlDbType.NVarChar,
                        50).Value = username;

                    command.Parameters.Add(
                        "@PasswordHash",
                        SqlDbType.NVarChar,
                        255).Value = passwordHash;

                    return command.ExecuteNonQuery() > 0;
                }
            }
        }

        public Admin? Login(string username, string password)
        {
            using (SqlConnection connection =
                   new SqlConnection(connectionString))
            {
                connection.Open();

                string query = @"
                    SELECT
                        AdminID,
                        FullName,
                        Username,
                        PasswordHash,
                        IsActive
                    FROM dbo.Admin
                    WHERE Username = @Username";

                using (SqlCommand command =
                       new SqlCommand(query, connection))
                {
                    command.Parameters.Add(
                        "@Username",
                        SqlDbType.NVarChar,
                        50).Value = username;

                    using (SqlDataReader reader =
                           command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string passwordHash =
                                reader["PasswordHash"].ToString()!;

                            bool isActive =
                                Convert.ToBoolean(reader["IsActive"]);

                            if (!isActive)
                                return null;

                            if (BCryptHasher.Verify(
                                password,
                                passwordHash))
                            {
                                return new Admin
                                {
                                    AdminID = Convert.ToInt32(
                                        reader["AdminID"]),

                                    FullName =
                                        reader["FullName"].ToString()!,

                                    Username =
                                        reader["Username"].ToString()!,

                                    IsActive = isActive
                                };
                            }
                        }
                    }
                }
            }

            return null;
        }

        public string? GeneratePasswordResetOTP(string email)
        {
            using (SqlConnection connection =
                   new SqlConnection(connectionString))
            {
                connection.Open();

                int adminID;

                string findAdminQuery = @"
                    SELECT AdminID
                    FROM dbo.Admin
                    WHERE Email = @Email
                    AND IsActive = 1";

                using (SqlCommand command =
                       new SqlCommand(findAdminQuery, connection))
                {
                    command.Parameters.Add(
                        "@Email",
                        SqlDbType.NVarChar,
                        150).Value = email;

                    object? result = command.ExecuteScalar();

                    if (result == null)
                        return null;

                    adminID = Convert.ToInt32(result);
                }

                string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

                string otpHash =
                    BCryptHasher.HashPassword(otp);

                using (SqlTransaction transaction =
                       connection.BeginTransaction())
                {
                    try
                    {
                        string invalidateQuery = @"
                            UPDATE dbo.PasswordResetTokens
                            SET IsUsed = 1
                            WHERE AdminID = @AdminID
                            AND IsUsed = 0";

                        using (SqlCommand command =
                               new SqlCommand(
                                   invalidateQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@AdminID",
                                SqlDbType.Int).Value = adminID;

                            command.ExecuteNonQuery();
                        }

                        string insertQuery = @"
                            INSERT INTO dbo.PasswordResetTokens
                            (
                                AdminID,
                                OTPHash,
                                ExpiresAt,
                                Attempts,
                                IsUsed
                            )
                            VALUES
                            (
                                @AdminID,
                                @OTPHash,
                                DATEADD(MINUTE, 10, GETDATE()),
                                0,
                                0
                            )";

                        using (SqlCommand command =
                               new SqlCommand(
                                   insertQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@AdminID",
                                SqlDbType.Int).Value = adminID;

                            command.Parameters.Add(
                                "@OTPHash",
                                SqlDbType.NVarChar,
                                255).Value = otpHash;

                            command.ExecuteNonQuery();
                        }

                        transaction.Commit();

                        return otp;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        public bool ResetPassword(
            string email,
            string otp,
            string newPassword)
        {
            using (SqlConnection connection =
                   new SqlConnection(connectionString))
            {
                connection.Open();

                using (SqlTransaction transaction =
                       connection.BeginTransaction())
                {
                    try
                    {
                        int tokenID;
                        int adminID;
                        string otpHash;
                        DateTime expiresAt;
                        int attempts;

                        string tokenQuery = @"
                            SELECT TOP 1
                                t.TokenID,
                                t.AdminID,
                                t.OTPHash,
                                t.ExpiresAt,
                                t.Attempts
                            FROM dbo.PasswordResetTokens t
                            INNER JOIN dbo.Admin a
                                ON t.AdminID = a.AdminID
                            WHERE a.Email = @Email
                            AND a.IsActive = 1
                            AND t.IsUsed = 0
                            ORDER BY t.DateCreated DESC";

                        using (SqlCommand command =
                               new SqlCommand(
                                   tokenQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@Email",
                                SqlDbType.NVarChar,
                                150).Value = email;

                            using (SqlDataReader reader =
                                   command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    transaction.Rollback();
                                    return false;
                                }

                                tokenID = Convert.ToInt32(
                                    reader["TokenID"]);

                                adminID = Convert.ToInt32(
                                    reader["AdminID"]);

                                otpHash =
                                    reader["OTPHash"].ToString()!;

                                expiresAt = Convert.ToDateTime(
                                    reader["ExpiresAt"]);

                                attempts = Convert.ToInt32(
                                    reader["Attempts"]);
                            }
                        }

                        if (attempts >= 5 ||
                            expiresAt <= DateTime.Now)
                        {
                            transaction.Rollback();
                            return false;
                        }

                        bool validOTP = BCryptHasher.Verify(
                            otp,
                            otpHash
                        );

                        string attemptQuery = @"
                            UPDATE dbo.PasswordResetTokens
                            SET Attempts = Attempts + 1
                            WHERE TokenID = @TokenID";

                        using (SqlCommand command =
                               new SqlCommand(
                                   attemptQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@TokenID",
                                SqlDbType.Int).Value = tokenID;

                            command.ExecuteNonQuery();
                        }

                        if (!validOTP)
                        {
                            transaction.Commit();
                            return false;
                        }

                        string newPasswordHash =
                            BCryptHasher.HashPassword(newPassword);

                        string updatePasswordQuery = @"
                            UPDATE dbo.Admin
                            SET PasswordHash = @PasswordHash
                            WHERE AdminID = @AdminID
                            AND IsActive = 1";

                        using (SqlCommand command =
                               new SqlCommand(
                                   updatePasswordQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@PasswordHash",
                                SqlDbType.NVarChar,
                                255).Value = newPasswordHash;

                            command.Parameters.Add(
                                "@AdminID",
                                SqlDbType.Int).Value = adminID;

                            if (command.ExecuteNonQuery() == 0)
                            {
                                transaction.Rollback();
                                return false;
                            }
                        }

                        string useTokenQuery = @"
                            UPDATE dbo.PasswordResetTokens
                            SET IsUsed = 1
                            WHERE TokenID = @TokenID";

                        using (SqlCommand command =
                               new SqlCommand(
                                   useTokenQuery,
                                   connection,
                                   transaction))
                        {
                            command.Parameters.Add(
                                "@TokenID",
                                SqlDbType.Int).Value = tokenID;

                            command.ExecuteNonQuery();
                        }

                        transaction.Commit();

                        return true;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }
    }
}
