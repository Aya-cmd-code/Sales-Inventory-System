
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
    SELECT Role, FullName FROM Users
    WHERE Username = @Username
      AND [Password] = CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', @Password), 2)
      AND (IsActive = 1 OR IsActive IS NULL);", connection))
            {
                command.Parameters.Add("@Username", SqlDbType.NVarChar, 50).Value = username.Trim();
                command.Parameters.Add("@Password", SqlDbType.VarChar, 100).Value = password;
                connection.Open();
                using (SqlDataReader r = command.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    role = Convert.ToString(r["Role"]);
                    Session.Username = username.Trim();
                    Session.Role = role;
                    Session.FullName = r["FullName"] == DBNull.Value ? null : Convert.ToString(r["FullName"]);
                    return !string.IsNullOrWhiteSpace(role);
                }
            }
        }
    }
}