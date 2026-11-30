using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class Reports_Form : Form
    {
        private readonly DatabaseConnection database = new DatabaseConnection();
        private string reportType = "Sales";
        private DataTable currentReport = new DataTable();
        private readonly PrintDocument reportDocument = new PrintDocument();
        private int printRowIndex;
        private readonly bool canEdit;
        private TextBox txtSearchReport;
        private Button btnSearchReport;

        public Reports_Form() : this(true)
        {
        }

        public Reports_Form(bool canEdit)
        {
            InitializeComponent();
            this.canEdit = canEdit;

            dtpStartDate.Value = DateTime.Today.AddDays(-30);
            dtpEndDate.Value = DateTime.Today;

            btnSalesReport.Click += btnSalesReport_Click;
            btnInventoryReport.Click += btnInventoryReport_Click;

            btnPrintReport.Click += btnPrintReport_Click;
            btnCloseReport.Click += btnCloseReport_Click;

            reportDocument.BeginPrint += delegate
            {
                printRowIndex = 0;
            };

            reportDocument.PrintPage += reportDocument_PrintPage;

            dgvReportRecords.ReadOnly = true;
            dgvReportRecords.AllowUserToAddRows = false;
            dgvReportRecords.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            dgvReportRecords.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;

            // Status column colors (inventory report) and double-click to see an invoice's products
            GridStyle.ApplyStatusColors(dgvReportRecords);
            dgvReportRecords.CellDoubleClick += dgvReportRecords_CellDoubleClick;

            SetReportPermissions();
            AddSearchControls();
            LoadSalesReport();
        }

        private void SetReportPermissions()
        {
            btnSalesReport.Enabled = canEdit;
            btnInventoryReport.Enabled = canEdit;

            btnPrintReport.Enabled = canEdit;
            dtpStartDate.Enabled = canEdit;
            dtpEndDate.Enabled = canEdit;
        }

        // Search box for the Sales report (invoice number or cashier name).
        private void AddSearchControls()
        {
            Label lbl = new Label();
            lbl.AutoSize = true;
            lbl.Text = "Search invoice / cashier:";
            lbl.Font = label2.Font;
            lbl.ForeColor = label2.ForeColor;
            lbl.Location = new Point(74, 108);

            txtSearchReport = new TextBox();
            txtSearchReport.Location = new Point(250, 105);
            txtSearchReport.Width = 250;
            txtSearchReport.Enabled = canEdit;
            txtSearchReport.KeyDown += delegate (object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.SuppressKeyPress = true;
                    btnSearchReport_Click(s, EventArgs.Empty);
                }
            };

            btnSearchReport = new Button();
            btnSearchReport.Text = "Search";
            btnSearchReport.Location = new Point(510, 102);
            btnSearchReport.Size = new Size(90, 28);
            btnSearchReport.Enabled = canEdit;
            btnSearchReport.Click += btnSearchReport_Click;

            panel2.Controls.Add(lbl);
            panel2.Controls.Add(txtSearchReport);
            panel2.Controls.Add(btnSearchReport);
        }

        private void btnSearchReport_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to search reports.");
                return;
            }

            if (!ValidateDates())
                return;
            btnSearchReport.Click += btnSearchReport_Click;
            txtSearchReport.KeyDown += delegate (object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter) { ev.SuppressKeyPress = true; btnSearchReport_Click(s, EventArgs.Empty); }
            };

            reportType = "Sales";
            LoadSalesReport();
        }

        private bool ValidateDates()
        {
            if (dtpStartDate.Value.Date > dtpEndDate.Value.Date)
            {
                MessageBox.Show("Start date cannot be later than end date.");
                return false;
            }

            return true;
        }

        private void btnSalesReport_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to change report settings.");
                return;
            }

            reportType = "Sales";

            if (ValidateDates())
                LoadSalesReport();
        }

        private void btnInventoryReport_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to change report settings.");
                return;
            }

            reportType = "Inventory";
            LoadInventoryReport();
        }

        private void btnGenerateReport_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to generate reports.");
                return;
            }

            if (!ValidateDates())
                return;

            if (reportType == "Sales")
                LoadSalesReport();
            else
                LoadInventoryReport();
        }

        // "Today's Income": the money collected today (cash that can be remitted)
        private void LoadTodayIncome()
        {
            using (SqlConnection con = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT ISNULL(SUM(AmountPaid), 0)
                FROM Payments
                WHERE CAST(PaymentDate AS DATE) = CAST(GETDATE() AS DATE);", con))
            {
                con.Open();
                decimal total = Convert.ToDecimal(command.ExecuteScalar());
                lblTotalSalesAmount.Text = "₱" + total.ToString("N2");
            }
        }

        private void LoadSalesReport()
        {
            try
            {
                string searchText = txtSearchReport == null
                    ? string.Empty
                    : txtSearchReport.Text.Trim();

                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT
                        s.InvoiceNumber,
                        s.CashierName,
                        s.SaleDate,
                        s.TotalAmount,
                        s.PaymentStatus
                    FROM Sales s
                    WHERE s.SaleDate >= @StartDate
                      AND s.SaleDate < @EndDate
                      AND (@Search = ''
                           OR s.InvoiceNumber LIKE @Pattern
                           OR s.CashierName LIKE @Pattern)
                    ORDER BY s.SaleDate DESC;", con))
                {
                    adapter.SelectCommand.Parameters.AddWithValue(
                        "@StartDate", dtpStartDate.Value.Date);

                    adapter.SelectCommand.Parameters.AddWithValue(
                        "@EndDate", dtpEndDate.Value.Date.AddDays(1));

                    adapter.SelectCommand.Parameters.AddWithValue("@Search", searchText);
                    adapter.SelectCommand.Parameters.AddWithValue("@Pattern", "%" + searchText + "%");

                    currentReport = new DataTable();
                    adapter.Fill(currentReport);

                    dgvReportRecords.DataSource = currentReport;
                }

                LoadTodayIncome();

                if (currentReport.Rows.Count == 0 && searchText.Length > 0)
                    MessageBox.Show("No matching sales records found.", "Search",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);

                lblTotalProductsCount.Text = GetProductCount().ToString();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Sales report could not be loaded.\n\n" + ex.Message,
                    "Report Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadInventoryReport()
        {
            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT
                        p.ProductName,
                        p.Brand,
                        p.Category,
                        p.Unit,
                        s.SupplierName,
                        p.SupplierPrice,
                        p.Price,
                        p.StockQuantity,
                        p.ReorderLevel,
                        p.Status
                    FROM Products p
                    LEFT JOIN Suppliers s ON s.SupplierID = p.SupplierID
                    WHERE p.IsActive = 1
                    ORDER BY p.ProductName, p.Brand;", con))
                {
                    currentReport = new DataTable();
                    adapter.Fill(currentReport);

                    dgvReportRecords.DataSource = currentReport;
                }

                LoadTodayIncome();
                lblTotalProductsCount.Text = GetProductCount().ToString();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Inventory report could not be loaded.\n\n" + ex.Message,
                    "Report Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private int GetProductCount()
        {
            using (SqlConnection con = database.GetConnection())
            using (SqlCommand command = new SqlCommand(@"
                SELECT COUNT(*)
                FROM Products
                WHERE IsActive = 1;", con))
            {
                con.Open();
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        // Double-click an invoice in the Sales report to see the products that were bought.
        private void dgvReportRecords_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || reportType != "Sales")
                return;

            if (!dgvReportRecords.Columns.Contains("InvoiceNumber"))
                return;

            string invoice = Convert.ToString(
                dgvReportRecords.Rows[e.RowIndex].Cells["InvoiceNumber"].Value);

            if (string.IsNullOrWhiteSpace(invoice))
                return;

            DataTable items = new DataTable();

            try
            {
                using (SqlConnection con = database.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(@"
                    SELECT p.ProductName, p.Brand, p.Unit,
                           si.Quantity, si.UnitPrice, si.Subtotal
                    FROM SaleItems si
                    INNER JOIN Sales s ON s.SaleID = si.SaleID
                    INNER JOIN Products p ON p.ProductID = si.ProductID
                    WHERE s.InvoiceNumber = @Invoice
                    ORDER BY p.ProductName;", con))
                {
                    adapter.SelectCommand.Parameters.AddWithValue("@Invoice", invoice);
                    adapter.Fill(items);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load the invoice items.\n\n" + ex.Message,
                    "Report Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using (Form dialog = new Form())
            {
                dialog.Text = "Invoice " + invoice + " - products bought";
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.Size = new Size(760, 380);

                DataGridView grid = new DataGridView();
                grid.Dock = DockStyle.Fill;
                grid.ReadOnly = true;
                grid.AllowUserToAddRows = false;
                grid.RowHeadersVisible = false;
                grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                grid.DataSource = items;

                dialog.Controls.Add(grid);
                dialog.ShowDialog(this);
            }
        }

        private void btnPrintReport_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                MessageBox.Show("You are not authorized to print reports.");
                return;
            }

            if (currentReport == null || currentReport.Rows.Count == 0)
            {
                MessageBox.Show("There are no records to print.");
                return;
            }

            using (PrintPreviewDialog preview = new PrintPreviewDialog())
            {
                preview.Document = reportDocument;
                preview.Width = 1000;
                preview.Height = 700;
                preview.ShowDialog(this);
            }
        }

        private void reportDocument_PrintPage(object sender, PrintPageEventArgs e)
        {
            using (Font titleFont = new Font("Arial", 15, FontStyle.Bold))
            using (Font headerFont = new Font("Arial", 8, FontStyle.Bold))
            using (Font rowFont = new Font("Arial", 8))
            {
                float y = e.MarginBounds.Top;

                e.Graphics.DrawString(
                    reportType + " Report",
                    titleFont,
                    Brushes.Black,
                    e.MarginBounds.Left,
                    y);

                y += 35;

                if (reportType == "Sales")
                {
                    e.Graphics.DrawString(
                        "Period: " + dtpStartDate.Value.ToShortDateString() +
                        " to " + dtpEndDate.Value.ToShortDateString(),
                        rowFont,
                        Brushes.Black,
                        e.MarginBounds.Left,
                        y);

                    y += 18;
                }

                // Who printed this report
                e.Graphics.DrawString(
                    "Printed by: " + Session.DisplayName + " (" + Session.Role + ")   " +
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    rowFont,
                    Brushes.Black,
                    e.MarginBounds.Left,
                    y);

                y += 28;

                float columnWidth =
                    (float)e.MarginBounds.Width /
                    Math.Max(1, currentReport.Columns.Count);

                float x = e.MarginBounds.Left;

                foreach (DataColumn column in currentReport.Columns)
                {
                    e.Graphics.DrawString(
                        column.ColumnName,
                        headerFont,
                        Brushes.Black,
                        new RectangleF(x, y, columnWidth - 4, 30));

                    x += columnWidth;
                }

                y += 25;

                while (printRowIndex < currentReport.Rows.Count)
                {
                    if (y > e.MarginBounds.Bottom - 25)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    DataRow row = currentReport.Rows[printRowIndex];
                    x = e.MarginBounds.Left;

                    foreach (DataColumn column in currentReport.Columns)
                    {
                        string value = Convert.ToString(row[column]);

                        if (value.Length > 25)
                            value = value.Substring(0, 22) + "...";

                        e.Graphics.DrawString(
                            value,
                            rowFont,
                            Brushes.Black,
                            new RectangleF(x, y, columnWidth - 4, 25));

                        x += columnWidth;
                    }

                    y += 20;
                    printRowIndex++;
                }

                e.HasMorePages = false;
            }
        }

        private void btnCloseReport_Click(object sender, EventArgs e)
        {
            Close();
        }

        // ---- handlers referenced by Reports_Form.Designer.cs (keep them) ----
        private void panel3_Paint(object sender, PaintEventArgs e)
        {
        }

        private void Reports_Form_Load(object sender, EventArgs e)
        {
        }

        private void btnCloseReport_Click_1(object sender, EventArgs e)
        {
        }
    }
}