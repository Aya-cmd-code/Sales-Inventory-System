using System;
using System.Data;
using System.Data.SqlClient;

namespace Sales___Inventory_Log_In
{
    public class AuthService
    {
        private readonly DatabaseConnection database = new DatabaseConnection();

        // Passwords are stored as SHA-256 hashes in Users.[Password].
        // @Password MUST be VarChar (not NVarChar) so the hash matches the one in the SQL script.
        public bool Login(string username, string password, string role)
        {
            using (SqlConnection connection = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT COUNT(1)
                FROM Users
                WHERE Username = @Username
                  AND [Password] = CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', @Password), 2)
                  AND Role = @Role
                  AND (IsActive = 1 OR IsActive IS NULL);", connection))
            {
                command.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = username.Trim();
                command.Parameters.Add("@Password", SqlDbType.VarChar, 100).Value = password;
                command.Parameters.Add("@Role", SqlDbType.VarChar, 20).Value = role;

                connection.Open();
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }
    }
}