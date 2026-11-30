using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class SupplierManagement : Form
    {
        private readonly DatabaseConnection database = new DatabaseConnection();
        private readonly bool canEdit;

        public SupplierManagement() : this(true)
        {
        }

        public SupplierManagement(bool canEdit)
        {
            InitializeComponent();
            this.canEdit = canEdit;

            txtSupplierID.ReadOnly = true;

            dgvSuppliers.ReadOnly = true;
            dgvSuppliers.AllowUserToAddRows = false;
            dgvSuppliers.MultiSelect = false;
            dgvSuppliers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSuppliers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            btnAddSupplier.Click += btnAddSupplier_Click;
            // btnUpdateSupplier is already wired in SupplierManagement.Designer.cs
            btnDeleteSupplier.Click += btnDeleteSupplier_Click;
            btnClearSupplier.Click += btnClearSupplier_Click;
            btnSearchSupplier.Click += btnSearchSupplier_Click;
            dgvSuppliers.CellClick += dgvSuppliers_CellClick;

            // Press Enter in the search box to search
            txtSupplierList.KeyDown += delegate (object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.SuppressKeyPress = true;
                    LoadSuppliers(txtSupplierList.Text.Trim());
                }
            };

            SetSupplierPermissions();
            LoadSuppliers(string.Empty);
        }

        // View-only: the fields are locked and the Add / Update / Delete buttons are off.
        private void SetSupplierPermissions()
        {
            btnAddSupplier.Enabled = canEdit;
            btnUpdateSupplier.Enabled = canEdit;
            btnDeleteSupplier.Enabled = canEdit;

            txtSupplierName.ReadOnly = !canEdit;
            txtContactPerson.ReadOnly = !canEdit;
            txtContactNumber.ReadOnly = !canEdit;
            txtAddress.ReadOnly = !canEdit;
        }

        private bool DenyIfViewOnly()
        {
            if (canEdit)
                return false;

            MessageBox.Show("Your account can only view suppliers.",
                "View Only", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        private void LoadSuppliers(string search)
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT SupplierID, SupplierName, ContactPerson, ContactNumber, Address
                    FROM Suppliers
                    WHERE IsActive = 1
                      AND (@Search = '' OR SupplierName LIKE @Pattern
                           OR ContactPerson LIKE @Pattern)
                    ORDER BY SupplierName;", con))
                {
                    adapter.SelectCommand.Parameters.AddWithValue("@Search", search);
                    adapter.SelectCommand.Parameters.AddWithValue("@Pattern", "%" + search + "%");

                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    dgvSuppliers.DataSource = table;

                    if (table.Rows.Count == 0 && search.Length > 0)
                        MessageBox.Show("No matching suppliers found.", "Search",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load suppliers.\n\n" + ex.Message,
                    "Supplier Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool ValidateFields()
        {
            if (string.IsNullOrWhiteSpace(txtSupplierName.Text))
            {
                MessageBox.Show("Enter the supplier name.");
                txtSupplierName.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtContactNumber.Text))
            {
                MessageBox.Show("Enter the supplier's phone number.");
                txtContactNumber.Focus();
                return false;
            }

            return true;
        }

        private bool NameExists(string name, int excludeId)
        {
            using (SqlConnection con = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT COUNT(1) FROM Suppliers
                WHERE SupplierName = @Name AND SupplierID <> @ID AND IsActive = 1;", con))
            {
                command.Parameters.AddWithValue("@Name", name);
                command.Parameters.AddWithValue("@ID", excludeId);
                con.Open();
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        private void AddParameters(SqlCommand command)
        {
            command.Parameters.AddWithValue("@Name", txtSupplierName.Text.Trim());
            command.Parameters.AddWithValue("@Contact", txtContactPerson.Text.Trim());
            command.Parameters.AddWithValue("@Phone", txtContactNumber.Text.Trim());
            command.Parameters.AddWithValue("@Address", txtAddress.Text.Trim());
        }

        private void btnAddSupplier_Click(object sender, EventArgs e)
        {
            if (DenyIfViewOnly())
                return;

            if (!ValidateFields())
                return;

            try
            {
                if (NameExists(txtSupplierName.Text.Trim(), 0))
                {
                    MessageBox.Show("A supplier with this name already exists.",
                        "Duplicate Supplier", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(@"
                    INSERT INTO Suppliers (SupplierName, ContactPerson, ContactNumber, Address, IsActive)
                    VALUES (@Name, @Contact, @Phone, @Address, 1);", con))
                {
                    AddParameters(command);
                    con.Open();
                    command.ExecuteNonQuery();
                }

                MessageBox.Show("Supplier added successfully.");
                LoadSuppliers(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to add supplier.\n\n" + ex.Message);
            }
        }

        private void btnUpdateSupplier_Click(object sender, EventArgs e)
        {
            if (DenyIfViewOnly())
                return;

            int id;
            if (!int.TryParse(txtSupplierID.Text, out id))
            {
                MessageBox.Show("Select a supplier to update.");
                return;
            }

            if (!ValidateFields())
                return;

            try
            {
                if (NameExists(txtSupplierName.Text.Trim(), id))
                {
                    MessageBox.Show("Another supplier with this name already exists.",
                        "Duplicate Supplier", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(@"
                    UPDATE Suppliers
                    SET SupplierName = @Name,
                        ContactPerson = @Contact,
                        ContactNumber = @Phone,
                        Address = @Address
                    WHERE SupplierID = @ID AND IsActive = 1;", con))
                {
                    AddParameters(command);
                    command.Parameters.AddWithValue("@ID", id);
                    con.Open();

                    if (command.ExecuteNonQuery() != 1)
                        throw new Exception("Supplier was not found or is inactive.");
                }

                MessageBox.Show("Supplier updated successfully.");
                LoadSuppliers(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to update supplier.\n\n" + ex.Message);
            }
        }

        private void btnDeleteSupplier_Click(object sender, EventArgs e)
        {
            if (DenyIfViewOnly())
                return;

            int id;
            if (!int.TryParse(txtSupplierID.Text, out id))
            {
                MessageBox.Show("Select a supplier to delete.");
                return;
            }

            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlCommand check = new SqlCommand(@"
                    SELECT COUNT(1) FROM Products
                    WHERE SupplierID = @ID AND IsActive = 1;", con))
                {
                    check.Parameters.AddWithValue("@ID", id);
                    con.Open();

                    if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                    {
                        MessageBox.Show(
                            "This supplier still has active products. Reassign those products to another supplier first.",
                            "Cannot Delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                if (MessageBox.Show(
                    "Remove this supplier from the active list? Past stock records will be kept.",
                    "Confirm Delete", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(
                    "UPDATE Suppliers SET IsActive = 0 WHERE SupplierID = @ID;", con))
                {
                    command.Parameters.AddWithValue("@ID", id);
                    con.Open();
                    command.ExecuteNonQuery();
                }

                MessageBox.Show("Supplier removed.");
                LoadSuppliers(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to delete supplier.\n\n" + ex.Message);
            }
        }

        private void btnClearSupplier_Click(object sender, EventArgs e)
        {
            ClearFields();
            LoadSuppliers(string.Empty);
        }

        private void btnSearchSupplier_Click(object sender, EventArgs e)
        {
            LoadSuppliers(txtSupplierList.Text.Trim());
        }

        private void dgvSuppliers_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataGridViewRow row = dgvSuppliers.Rows[e.RowIndex];

            txtSupplierID.Text = Convert.ToString(row.Cells["SupplierID"].Value);
            txtSupplierName.Text = Convert.ToString(row.Cells["SupplierName"].Value);
            txtContactPerson.Text = Convert.ToString(row.Cells["ContactPerson"].Value);
            txtContactNumber.Text = Convert.ToString(row.Cells["ContactNumber"].Value);
            txtAddress.Text = Convert.ToString(row.Cells["Address"].Value);
        }

        private void ClearFields()
        {
            txtSupplierID.Clear();
            txtSupplierName.Clear();
            txtContactPerson.Clear();
            txtContactNumber.Clear();
            txtAddress.Clear();
            txtSupplierList.Clear();
            dgvSuppliers.ClearSelection();
        }

        // These three handlers are referenced by SupplierManagement.Designer.cs - keep them.
        private void SupplierManagement_Load(object sender, EventArgs e)
        {
        }

        private void Label1_Click(object sender, EventArgs e)
        {
        }

        private void txtSupplierID_TextChanged(object sender, EventArgs e)
        {
        }
    }
}

