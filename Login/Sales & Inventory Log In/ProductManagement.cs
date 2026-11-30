using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class ProductManagement : Form
    {
        private readonly DatabaseConnection database = new DatabaseConnection();
        private readonly bool canEdit;

        private const string ProductSelect = @"
            SELECT p.ProductID, p.ProductName, p.Brand, p.Category, p.Unit, p.Description,
                   p.SupplierID, s.SupplierName, p.SupplierPrice, p.Price,
                   p.StockQuantity, p.ReorderLevel, p.Status
            FROM Products p
            LEFT JOIN Suppliers s ON s.SupplierID = p.SupplierID";

        public ProductManagement() : this(true)
        {
        }

        public ProductManagement(bool canEdit)
        {
            InitializeComponent();
            this.canEdit = canEdit;

            // Read-only fields: the selling price is computed from the supplier price,
            // and stock is managed by the inventory staff (not the admin).
            txtProductID.ReadOnly = true;
            txtPrice.ReadOnly = true;
            txtStockQuantity.ReadOnly = true;

            cmbProductStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbProductStatus.Items.Clear();
            cmbProductStatus.Items.AddRange(new object[]
            {
                "Available", "Low Stock", "Out of Stock"
            });
            cmbProductStatus.Enabled = false;

            cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCategory.Items.Clear();
            cmbCategory.Items.AddRange(new object[]
            {
                "Notebooks & Paper",
                "Writing Instruments",
                "Art Supplies",
                "Office & Desk Supplies",
                "School Bags",
                "Calculators & Instruments"
            });

            cmbUnit.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbUnit.Items.Clear();
            cmbUnit.Items.AddRange(new object[]
            {
                "Per piece", "Per box", "Per pack", "Per pad", "Per dozen", "Per ream"
            });

            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;

            dgvProducts.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvProducts.MultiSelect = false;
            dgvProducts.ReadOnly = true;
            dgvProducts.AllowUserToAddRows = false;
            dgvProducts.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            GridStyle.ApplyStatusColors(dgvProducts);

            btnAddProduct.Click += btnAddProduct_Click;
            btnUpdateProduct.Click += btnUpdateProduct_Click;
            btnDeleteProduct.Click += btnDeleteProduct_Click;
            btnClearProduct.Click += btnClearProduct_Click;
            btnRefreshProducts.Click += btnRefreshProducts_Click;
            btnSearchProduct.Click += btnSearchProduct_Click;
            dgvProducts.CellClick += dgvProducts_CellClick;

            txtSearchProduct.KeyDown += delegate (object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.SuppressKeyPress = true;
                    btnSearchProduct_Click(s, EventArgs.Empty);
                }
            };

            // Selling price = supplier price + markup %
            txtSupplierPrice.TextChanged += PriceFields_TextChanged;
            txtMarkup.TextChanged += PriceFields_TextChanged;
            txtReorderLevel.TextChanged += ProductFields_TextChanged;

            txtMarkup.Text = "20";

            LoadSuppliers();
            SetProductPermissions();
            LoadProducts(string.Empty);
        }

        private void SetProductPermissions()
        {
            btnAddProduct.Enabled = canEdit;
            btnUpdateProduct.Enabled = canEdit;
            btnDeleteProduct.Enabled = canEdit;

            txtProductName.ReadOnly = !canEdit;
            txtBrand.ReadOnly = !canEdit;
            txtDescription.ReadOnly = !canEdit;
            txtSupplierPrice.ReadOnly = !canEdit;
            txtMarkup.ReadOnly = !canEdit;
            txtReorderLevel.ReadOnly = !canEdit;

            cmbCategory.Enabled = canEdit;
            cmbUnit.Enabled = canEdit;
            cmbSupplier.Enabled = canEdit;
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
                    "Supplier Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadProducts(string search)
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(ProductSelect + @"
                    WHERE p.IsActive = 1
                      AND (@Search = ''
                           OR p.ProductName LIKE @Pattern
                           OR p.Brand LIKE @Pattern
                           OR p.Category LIKE @Pattern
                           OR s.SupplierName LIKE @Pattern
                           OR CAST(p.ProductID AS VARCHAR(20)) = @Search)
                    ORDER BY p.ProductName, p.Brand;", con))
                {
                    adapter.SelectCommand.Parameters.AddWithValue("@Search", search);
                    adapter.SelectCommand.Parameters.AddWithValue("@Pattern", "%" + search + "%");

                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    dgvProducts.DataSource = table;

                    if (dgvProducts.Columns.Contains("SupplierID"))
                        dgvProducts.Columns["SupplierID"].Visible = false;

                    if (table.Rows.Count == 0 && search.Length > 0)
                        MessageBox.Show("No matching products found.", "Search",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load products.\n\n" + ex.Message,
                    "Product Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnAddProduct_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to add products.");
                return;
            }

            if (!ValidateFields())
                return;

            try
            {
                if (NameExists(txtProductName.Text.Trim(), txtBrand.Text.Trim(), 0))
                {
                    MessageBox.Show("This product already exists for this brand.",
                        "Duplicate Product", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // New products start with ZERO stock. The inventory staff adds the stock
                // when it arrives from the supplier.
                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(@"
                    INSERT INTO Products
                    (ProductName, Brand, Category, Unit, Description, SupplierID,
                     SupplierPrice, Price, StockQuantity, ReorderLevel, Status, IsActive)
                    VALUES
                    (@Name, @Brand, @Category, @Unit, @Description, @SupplierID,
                     @SupplierPrice, @Price, 0, @Reorder, 'Out of Stock', 1);", con))
                {
                    AddParameters(command);
                    con.Open();
                    command.ExecuteNonQuery();
                }

                MessageBox.Show("Product added successfully. Ask the inventory staff to add its stock.");
                LoadProducts(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to add product.\n\n" + ex.Message);
            }
        }

        private void btnUpdateProduct_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to update products.");
                return;
            }

            int id;
            if (!int.TryParse(txtProductID.Text, out id))
            {
                MessageBox.Show("Select a product to update.");
                return;
            }

            if (!ValidateFields())
                return;

            try
            {
                if (NameExists(txtProductName.Text.Trim(), txtBrand.Text.Trim(), id))
                {
                    MessageBox.Show("Another product with this name and brand already exists.",
                        "Duplicate Product", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Stock is NOT changed here - only the inventory staff can change stock.
                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(@"
                    UPDATE Products
                    SET ProductName = @Name,
                        Brand = @Brand,
                        Category = @Category,
                        Unit = @Unit,
                        Description = @Description,
                        SupplierID = @SupplierID,
                        SupplierPrice = @SupplierPrice,
                        Price = @Price,
                        ReorderLevel = @Reorder,
                        Status = CASE
                            WHEN StockQuantity <= 0 THEN 'Out of Stock'
                            WHEN StockQuantity <= @Reorder THEN 'Low Stock'
                            ELSE 'Available'
                        END
                    WHERE ProductID = @ID AND IsActive = 1;", con))
                {
                    AddParameters(command);
                    command.Parameters.AddWithValue("@ID", id);

                    con.Open();

                    if (command.ExecuteNonQuery() != 1)
                        throw new Exception("Product was not found or is inactive.");
                }

                MessageBox.Show("Product updated successfully.");
                LoadProducts(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to update product.\n\n" + ex.Message);
            }
        }

        private void btnDeleteProduct_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to delete products.");
                return;
            }

            int id;
            if (!int.TryParse(txtProductID.Text, out id))
            {
                MessageBox.Show("Select a product to delete.");
                return;
            }

            try
            {
                if (HasUnpaidSaleItems(id))
                {
                    MessageBox.Show(
                        "This product is part of a sale that is still unpaid, so it cannot be removed yet.",
                        "Cannot Delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to verify product usage.\n\n" + ex.Message);
                return;
            }

            if (MessageBox.Show(
                "Are you sure you want to deactivate this product? Existing sales records will be preserved.",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlCommand command = new SqlCommand(
                    "UPDATE Products SET IsActive = 0 WHERE ProductID = @ID;", con))
                {
                    command.Parameters.AddWithValue("@ID", id);
                    con.Open();
                    command.ExecuteNonQuery();
                }

                MessageBox.Show("Product removed from the active product list.");
                LoadProducts(string.Empty);
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to delete product.\n\n" + ex.Message);
            }
        }

        private void btnClearProduct_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void btnRefreshProducts_Click(object sender, EventArgs e)
        {
            LoadSuppliers();
            LoadProducts(string.Empty);
            ClearFields();
        }

        private void btnSearchProduct_Click(object sender, EventArgs e)
        {
            LoadProducts(txtSearchProduct.Text.Trim());
        }

        private void dgvProducts_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataGridViewRow row = dgvProducts.Rows[e.RowIndex];

            txtProductID.Text = Convert.ToString(row.Cells["ProductID"].Value);
            txtProductName.Text = Convert.ToString(row.Cells["ProductName"].Value);
            txtBrand.Text = Convert.ToString(row.Cells["Brand"].Value);
            txtDescription.Text = Convert.ToString(row.Cells["Description"].Value);

            SelectComboText(cmbCategory, Convert.ToString(row.Cells["Category"].Value));
            SelectComboText(cmbUnit, Convert.ToString(row.Cells["Unit"].Value));

            object supplierId = row.Cells["SupplierID"].Value;
            if (supplierId == null || supplierId == DBNull.Value)
                cmbSupplier.SelectedIndex = -1;
            else
                cmbSupplier.SelectedValue = Convert.ToInt32(supplierId);

            decimal supplierPrice = ToDecimal(row.Cells["SupplierPrice"].Value);
            decimal price = ToDecimal(row.Cells["Price"].Value);

            // Show the markup that was used (so the three price boxes stay consistent)
            txtSupplierPrice.TextChanged -= PriceFields_TextChanged;
            txtMarkup.TextChanged -= PriceFields_TextChanged;

            txtSupplierPrice.Text = supplierPrice.ToString("0.00");
            txtMarkup.Text = supplierPrice > 0
                ? Math.Round((price / supplierPrice - 1m) * 100m, 2).ToString("0.##")
                : "0";
            txtPrice.Text = price.ToString("0.00");

            txtSupplierPrice.TextChanged += PriceFields_TextChanged;
            txtMarkup.TextChanged += PriceFields_TextChanged;

            txtStockQuantity.Text = Convert.ToString(row.Cells["StockQuantity"].Value);
            txtReorderLevel.Text = Convert.ToString(row.Cells["ReorderLevel"].Value);

            UpdateStatusPreview();
        }

        private static decimal ToDecimal(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0m;

            return Convert.ToDecimal(value);
        }

        private static void SelectComboText(ComboBox box, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                box.SelectedIndex = -1;
                return;
            }

            int index = box.FindStringExact(text);
            box.SelectedIndex = index;
        }

        private void PriceFields_TextChanged(object sender, EventArgs e)
        {
            ComputePrice();
        }

        // Selling price = supplier price + markup %
        private void ComputePrice()
        {
            decimal cost;
            decimal markup;

            if (!decimal.TryParse(txtSupplierPrice.Text.Trim(), out cost) || cost < 0)
            {
                txtPrice.Clear();
                return;
            }

            if (!decimal.TryParse(txtMarkup.Text.Trim(), out markup) || markup < 0)
                markup = 0m;

            txtPrice.Text = Math.Round(cost * (1m + markup / 100m), 2).ToString("0.00");
        }

        private void ProductFields_TextChanged(object sender, EventArgs e)
        {
            UpdateStatusPreview();
        }

        private void UpdateStatusPreview()
        {
            int stock;
            int reorder;

            if (!int.TryParse(txtStockQuantity.Text, out stock))
                stock = 0;

            if (!int.TryParse(txtReorderLevel.Text, out reorder))
                return;

            cmbProductStatus.Text = stock <= 0
                ? "Out of Stock"
                : stock <= reorder
                    ? "Low Stock"
                    : "Available";
        }

        private bool ValidateFields()
        {
            decimal cost;
            decimal markup;
            int reorder;

            if (string.IsNullOrWhiteSpace(txtProductName.Text))
            {
                MessageBox.Show("Enter the product name.");
                txtProductName.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtBrand.Text))
            {
                MessageBox.Show("Enter the brand.");
                txtBrand.Focus();
                return false;
            }

            if (cmbCategory.SelectedIndex < 0)
            {
                MessageBox.Show("Select the category.");
                return false;
            }

            if (cmbUnit.SelectedIndex < 0)
            {
                MessageBox.Show("Select the unit (per piece, per box, ...).");
                return false;
            }

            if (cmbSupplier.SelectedIndex < 0)
            {
                MessageBox.Show("Select the supplier of this product.");
                return false;
            }

            if (!decimal.TryParse(txtSupplierPrice.Text.Trim(), out cost) || cost <= 0)
            {
                MessageBox.Show("Enter a supplier price greater than zero.");
                txtSupplierPrice.Focus();
                return false;
            }

            if (!decimal.TryParse(txtMarkup.Text.Trim(), out markup) || markup < 0)
            {
                MessageBox.Show("Enter a markup percentage of 0 or more.");
                txtMarkup.Focus();
                return false;
            }

            if (!int.TryParse(txtReorderLevel.Text.Trim(), out reorder) || reorder < 0)
            {
                MessageBox.Show("Enter a valid reorder level.");
                txtReorderLevel.Focus();
                return false;
            }

            ComputePrice();
            return true;
        }

        private void AddParameters(SqlCommand command)
        {
            decimal cost = Convert.ToDecimal(txtSupplierPrice.Text.Trim());
            decimal price = Convert.ToDecimal(txtPrice.Text.Trim());

            command.Parameters.AddWithValue("@Name", txtProductName.Text.Trim());
            command.Parameters.AddWithValue("@Brand", txtBrand.Text.Trim());
            command.Parameters.AddWithValue("@Category", cmbCategory.Text);
            command.Parameters.AddWithValue("@Unit", cmbUnit.Text);
            command.Parameters.AddWithValue("@Description", txtDescription.Text.Trim());
            command.Parameters.AddWithValue("@SupplierID", Convert.ToInt32(cmbSupplier.SelectedValue));
            command.Parameters.AddWithValue("@SupplierPrice", cost);
            command.Parameters.AddWithValue("@Price", price);
            command.Parameters.AddWithValue("@Reorder", Convert.ToInt32(txtReorderLevel.Text.Trim()));
        }

        private void ClearFields()
        {
            txtProductID.Clear();
            txtProductName.Clear();
            txtBrand.Clear();
            txtDescription.Clear();
            txtSupplierPrice.Clear();
            txtPrice.Clear();
            txtStockQuantity.Clear();
            txtReorderLevel.Clear();
            txtSearchProduct.Clear();

            txtMarkup.Text = "20";

            cmbCategory.SelectedIndex = -1;
            cmbUnit.SelectedIndex = -1;
            cmbSupplier.SelectedIndex = -1;
            cmbProductStatus.SelectedIndex = -1;

            dgvProducts.ClearSelection();
        }

        // Same name is allowed for different brands (they have different prices).
        private bool NameExists(string name, string brand, int excludeId)
        {
            using (SqlConnection con = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT COUNT(1)
                FROM Products
                WHERE ProductName = @Name
                  AND ISNULL(Brand, '') = @Brand
                  AND ProductID <> @ID
                  AND IsActive = 1;", con))
            {
                command.Parameters.AddWithValue("@Name", name);
                command.Parameters.AddWithValue("@Brand", brand);
                command.Parameters.AddWithValue("@ID", excludeId);
                con.Open();
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        private bool HasUnpaidSaleItems(int productId)
        {
            using (SqlConnection con = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT COUNT(1)
                FROM SaleItems si
                INNER JOIN Sales s ON s.SaleID = si.SaleID
                WHERE si.ProductID = @ID
                  AND s.StockDeducted = 0;", con))
            {
                command.Parameters.AddWithValue("@ID", productId);
                con.Open();
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        // ---- handlers referenced by ProductManagement.Designer.cs (keep them) ----
        private void ProductManagement_Load(object sender, EventArgs e)
        {
        }

        private void dgvProducts_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {
        }

        private void btnAddProduct_Click_1(object sender, EventArgs e)
        {
        }

        private void btnRefreshProducts_Click_1(object sender, EventArgs e)
        {
        }
    }
}

