using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class InventoryUpdate : Form
    {
        private readonly DatabaseConnection database = new DatabaseConnection();
        private readonly bool canEdit;

        public InventoryUpdate() : this(true)
        {
        }

        public InventoryUpdate(bool canEdit)
        {
            InitializeComponent();
            this.canEdit = canEdit;

            txtCurrentStock.ReadOnly = true;

            cmbProduct.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAction.DropDownStyle = ComboBoxStyle.DropDownList;

            // Only receiving stock is allowed. Removing / setting stock was taken out.
            cmbAction.Items.Clear();
            cmbAction.Items.Add("Receive Stock");
            cmbAction.SelectedIndex = 0;
            cmbAction.Enabled = false;

            nudQuantity.Minimum = 1;
            nudQuantity.Maximum = 1000000;

            dgvInventoryLogs.ReadOnly = true;
            dgvInventoryLogs.AllowUserToAddRows = false;
            dgvInventoryLogs.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvInventoryLogs.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            dgvLowStock.ReadOnly = true;
            dgvLowStock.AllowUserToAddRows = false;
            dgvLowStock.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvLowStock.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            GridStyle.ApplyStatusColors(dgvLowStock);

            cmbProduct.SelectedIndexChanged += cmbProduct_SelectedIndexChanged;
            btnUpdateStock.Click += btnUpdateStock_Click;

            SetInventoryPermissions();
            LoadSuppliers();
            LoadProducts();
            LoadInventoryLogs();
            LoadLowStock();
        }

        private void SetInventoryPermissions()
        {
            btnUpdateStock.Enabled = canEdit;
            nudQuantity.Enabled = canEdit;
            cmbSupplier.Enabled = canEdit;
            txtReason.ReadOnly = !canEdit;
        }

        private void LoadSuppliers()
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT SupplierID, SupplierName
                    FROM Suppliers
                    WHERE IsActive = 1
                    ORDER BY SupplierName;", con))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    cmbSupplier.DataSource = null;
                    cmbSupplier.DisplayMember = "SupplierName";
                    cmbSupplier.ValueMember = "SupplierID";
                    cmbSupplier.DataSource = table;
                    cmbSupplier.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load suppliers.\n\n" + ex.Message,
                    "Inventory Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadProducts()
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT ProductID,
                           ProductName
                             + CASE WHEN Brand IS NULL OR Brand = '' THEN '' ELSE ' - ' + Brand END
                             + CASE WHEN Unit IS NULL OR Unit = '' THEN '' ELSE ' (' + Unit + ')' END
                             AS DisplayName,
                           StockQuantity,
                           SupplierID
                    FROM Products
                    WHERE IsActive = 1
                    ORDER BY ProductName, Brand;", con))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    cmbProduct.DataSource = null;
                    cmbProduct.DisplayMember = "DisplayName";
                    cmbProduct.ValueMember = "ProductID";
                    cmbProduct.DataSource = table;
                    cmbProduct.SelectedIndex = -1;

                    txtCurrentStock.Clear();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load products.\n\n" + ex.Message,
                    "Inventory Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void cmbProduct_SelectedIndexChanged(object sender, EventArgs e)
        {
            DataRowView selected = cmbProduct.SelectedItem as DataRowView;

            if (selected == null)
            {
                txtCurrentStock.Clear();
                return;
            }

            txtCurrentStock.Text = Convert.ToString(selected["StockQuantity"]);

            // Suggest the product's usual supplier (the staff can still change it)
            if (selected["SupplierID"] != DBNull.Value)
                cmbSupplier.SelectedValue = Convert.ToInt32(selected["SupplierID"]);
        }

        private void LoadInventoryLogs()
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT TOP 200
                        l.LogID,
                        l.ProductName,
                        l.[Action],
                        l.QuantityChanged,
                        l.PreviousStock,
                        l.NewStock,
                        s.SupplierName,
                        l.UpdatedBy,
                        l.Reason,
                        l.UpdateDate
                    FROM InventoryLogs l
                    LEFT JOIN Suppliers s ON s.SupplierID = l.SupplierID
                    ORDER BY l.UpdateDate DESC, l.LogID DESC;", con))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    dgvInventoryLogs.DataSource = table;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load inventory logs.\n\n" + ex.Message,
                    "Inventory Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Automatically lists products that are low or out of stock, with the supplier to order from.
        private void LoadLowStock()
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT
                        p.ProductName AS [Product Name],
                        CASE
                            WHEN p.StockQuantity <= 0 THEN 'Out of Stock'
                            ELSE 'Low Stock'
                        END AS [Status]
                    FROM Products p
                    WHERE p.IsActive = 1
                      AND p.StockQuantity <= p.ReorderLevel
                    ORDER BY
                        CASE WHEN p.StockQuantity <= 0 THEN 0 ELSE 1 END,
                        p.ProductName;", con))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    dgvLowStock.DataSource = table;

                    // Keep the list limited to two readable columns.
                    dgvLowStock.AutoGenerateColumns = true;
                    dgvLowStock.Columns["Product Name"].HeaderText = "Product Name";
                    dgvLowStock.Columns["Status"].HeaderText = "Status";
                    dgvLowStock.Columns["Product Name"].FillWeight = 70;
                    dgvLowStock.Columns["Status"].FillWeight = 30;
                    dgvLowStock.RowHeadersVisible = false;
                    dgvLowStock.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

                    label9.Text = table.Rows.Count > 0
                        ? "Low Stock List (" + table.Rows.Count + ")"
                        : "Low Stock List (none)";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load the low stock list.\n\n" + ex.Message,
                    "Inventory Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void btnUpdateStock_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to update inventory.");
                return;
            }

            DataRowView selected = cmbProduct.SelectedItem as DataRowView;

            if (selected == null)
            {
                MessageBox.Show("Select a product.");
                return;
            }

            if (cmbSupplier.SelectedIndex < 0)
            {
                MessageBox.Show("Select the supplier this stock came from.");
                cmbSupplier.Focus();
                return;
            }

            int productId = Convert.ToInt32(selected["ProductID"]);
            int supplierId = Convert.ToInt32(cmbSupplier.SelectedValue);
            int quantity = Convert.ToInt32(nudQuantity.Value);

            string reason = string.IsNullOrWhiteSpace(txtReason.Text)
                ? "Stock received from " + cmbSupplier.Text
                : txtReason.Text.Trim();

            try
            {
                using (SqlConnection con = database.GetConnection())
                {
                    con.Open();

                    using (SqlTransaction transaction = con.BeginTransaction())
                    {
                        try
                        {
                            int currentStock;

                            using (SqlCommand command = new SqlCommand(@"
                                SELECT StockQuantity
                                FROM Products WITH (UPDLOCK, HOLDLOCK)
                                WHERE ProductID = @ID AND IsActive = 1;", con, transaction))
                            {
                                command.Parameters.AddWithValue("@ID", productId);
                                object result = command.ExecuteScalar();

                                if (result == null || result == DBNull.Value)
                                    throw new Exception("The selected product could not be found.");

                                currentStock = Convert.ToInt32(result);
                            }

                            int newStock = checked(currentStock + quantity);

                            using (SqlCommand command = new SqlCommand(@"
                                UPDATE Products
                                SET StockQuantity = @Stock,
                                    Status = CASE
                                        WHEN @Stock <= 0 THEN 'Out of Stock'
                                        WHEN @Stock <= ReorderLevel THEN 'Low Stock'
                                        ELSE 'Available'
                                    END
                                WHERE ProductID = @ID AND IsActive = 1;", con, transaction))
                            {
                                command.Parameters.AddWithValue("@Stock", newStock);
                                command.Parameters.AddWithValue("@ID", productId);

                                if (command.ExecuteNonQuery() != 1)
                                    throw new Exception("The selected product could not be updated.");
                            }

                            using (SqlCommand command = new SqlCommand(@"
                                INSERT INTO InventoryLogs
                                (ProductID, ProductName, [Action], QuantityChanged,
                                 PreviousStock, NewStock, Reason, SupplierID, UpdatedBy)
                                SELECT ProductID, ProductName, 'Receive Stock', @Quantity,
                                       @PreviousStock, @NewStock, @Reason, @SupplierID, @UpdatedBy
                                FROM Products
                                WHERE ProductID = @ID;", con, transaction))
                            {
                                command.Parameters.AddWithValue("@ID", productId);
                                command.Parameters.AddWithValue("@Quantity", quantity);
                                command.Parameters.AddWithValue("@PreviousStock", currentStock);
                                command.Parameters.AddWithValue("@NewStock", newStock);
                                command.Parameters.AddWithValue("@Reason", reason);
                                command.Parameters.AddWithValue("@SupplierID", supplierId);
                                command.Parameters.AddWithValue("@UpdatedBy", Session.DisplayName ?? string.Empty);

                                command.ExecuteNonQuery();
                            }

                            transaction.Commit();
                        }
                        catch
                        {
                            try
                            {
                                transaction.Rollback();
                            }
                            catch
                            {
                            }

                            throw;
                        }
                    }
                }

                MessageBox.Show("Stock received and recorded successfully.",
                    "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);

                txtReason.Clear();
                nudQuantity.Value = 1;
                LoadProducts();
                LoadInventoryLogs();
                LoadLowStock();
            }
            catch (OverflowException)
            {
                MessageBox.Show("The stock quantity is too large.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Inventory update failed.\n\n" + ex.Message,
                    "Inventory Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InventoryUpdate_Load(object sender, EventArgs e)
        {
        }
    }
}

