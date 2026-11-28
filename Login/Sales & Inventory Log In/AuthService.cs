
using System;
using System.Data;
using System.Data.SqlClient;

namespace Sales___Inventory_Log_In
{
    public class AuthService
    {
        private readonly DatabaseConnection database = new DatabaseConnection();

        public bool Login(string username, string password, out string role)
        {
            role = null;

            using (SqlConnection connection = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT Role
                FROM Users
                WHERE Username = @Username
                  AND [Password] = CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', @Password), 2)
                  AND (IsActive = 1 OR IsActive IS NULL);", connection))
            {
                command.Parameters.Add("@Username", SqlDbType.NVarChar, 50)
                    .Value = username.Trim();

                command.Parameters.Add("@Password", SqlDbType.VarChar, 100)
                    .Value = password;

                connection.Open();

                object result = command.ExecuteScalar();

                if (result == null || result == DBNull.Value)
                    return false;

                role = result.ToString();

                return !string.IsNullOrWhiteSpace(role);
            }
        }
    }
}
