using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    public partial class LandingPage : Form
    {
        private readonly string currentRole;
        private Form currentChildForm;
        private bool isOpeningForm;

        public event EventHandler LogoutRequested;

        public LandingPage(string role)
        {
            InitializeComponent();

            currentRole = (role ?? string.Empty).Trim();
            ShowTitle(null, true);

            // Start maximized and let the panels follow the window size
            WindowState = FormWindowState.Maximized;
            panel1.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            panel2.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            pnlMainContent.Anchor = AnchorStyles.Top | AnchorStyles.Bottom
                                  | AnchorStyles.Left | AnchorStyles.Right;
            panel2.Resize += delegate { ArrangeMenu(); };

            // NOTE: lblSupplierManagement.Click is already wired in LandingPage.Designer.cs,
            // so do NOT add it here again (it would open the form twice).
            lblProductManagement.Click += LblProductManagement_Click;
            lblSalesTransaction.Click += LblSalesTransaction_Click;
            lblPayment.Click += LblPayment_Click;
            lblInventoryUpdate.Click += LblInventoryUpdate_Click;
            lblReports.Click += LblReports_Click;
            lblLogout.Click += LblLogout_Click;

            ShowAllMenus();
        }

        private static string FormatRole(string role)
        {
            string r = (role ?? string.Empty).Trim().ToLowerInvariant();

            if (r.Contains("admin")) return "Admin";
            if (r.Contains("cashier")) return "Cashier";
            if (r.Contains("inventory")) return "Inventory Staff";

            return string.IsNullOrEmpty(role) ? "User" : role;
        }

        // Everyone can OPEN every page. This says whether the role can CONTROL (edit) it.
        //   Admin     -> Product Management, Supplier Management, Reports
        //   Cashier   -> Sales Transaction, Payment
        //   Inventory -> Inventory Update
        // Any other page opens in view-only mode.
        private bool CanManage(string module)
        {
            string role = currentRole.ToLowerInvariant();

            if (role.Contains("admin"))
                return module == "products" || module == "suppliers" || module == "reports";

            if (role.Contains("cashier"))
                return module == "sales" || module == "payment";

            if (role.Contains("inventory"))
                return module == "inventory";

            return false;
        }

        private void ShowTitle(string pageName, bool canEdit)
        {
            string text = "Welcome, " + FormatRole(currentRole);

            if (!string.IsNullOrEmpty(pageName))
                text += "   |   " + pageName + (canEdit ? string.Empty : "  (view only)");

            lblWelcome.Text = text;
        }

        private void ShowAllMenus()
        {
            lblProductManagement.Visible = true;
            lblSupplierManagement.Visible = true;
            lblSalesTransaction.Visible = true;
            lblPayment.Visible = true;
            lblInventoryUpdate.Visible = true;
            lblReports.Visible = true;
            lblLogout.Visible = true;

            ArrangeMenu();
        }

        // Spreads the menu items down the left panel to fit its current height,
        // and keeps "Log out" at the bottom.
        private void ArrangeMenu()
        {
            Label[] order =
            {
                lblProductManagement,
                lblSupplierManagement,
                lblSalesTransaction,
                lblPayment,
                lblInventoryUpdate,
                lblReports
            };

            List<Label> visible = new List<Label>();

            foreach (Label item in order)
            {
                if (item.Visible)
                    visible.Add(item);
            }

            int top = 262;
            int bottomReserve = 80;
            int available = panel2.ClientSize.Height - top - bottomReserve;

            int spacing = 96;
            if (visible.Count > 0)
                spacing = Math.Max(48, Math.Min(96, available / visible.Count));

            for (int i = 0; i < visible.Count; i++)
            {
                Label item = visible[i];
                int x = (panel2.ClientSize.Width - item.Width) / 2;
                item.Location = new Point(Math.Max(0, x), top + (i * spacing));
            }

            lblLogout.Location = new Point(
                Math.Max(0, (panel2.ClientSize.Width - lblLogout.Width) / 2),
                Math.Max(top, panel2.ClientSize.Height - 50));
        }

        private void OpenForm(Form childForm)
        {
            if (childForm == null || IsDisposed || pnlMainContent.IsDisposed)
                return;

            try
            {
                if (currentChildForm != null)
                {
                    pnlMainContent.Controls.Remove(currentChildForm);
                    currentChildForm.Close();
                    currentChildForm.Dispose();
                    currentChildForm = null;
                }

                pnlMainContent.Controls.Clear();

                currentChildForm = childForm;
                childForm.TopLevel = false;
                childForm.FormBorderStyle = FormBorderStyle.None;
                childForm.Dock = DockStyle.Fill;
                childForm.AutoScroll = true;   // scroll bars when the page is bigger than the panel

                pnlMainContent.Controls.Add(childForm);
                childForm.Show();
                childForm.BringToFront();
            }
            catch (Exception ex)
            {
                if (childForm != currentChildForm)
                    childForm.Dispose();

                MessageBox.Show("Unable to open this form.\n\n" + ex.Message,
                    "Navigation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowNavigationError(Exception ex)
        {
            MessageBox.Show("The selected page could not be opened.\n\n" + ex.Message,
                "Form Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void LblProductManagement_Click(object sender, EventArgs e)
        {
            bool canEdit = CanManage("products");

            try
            {
                OpenForm(new ProductManagement(canEdit));
                ShowTitle("Product Management", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
        }

        private void LblSupplierManagement_Click(object sender, EventArgs e)
        {
            bool canEdit = CanManage("suppliers");

            try
            {
                OpenForm(new SupplierManagement(canEdit));
                ShowTitle("Supplier Management", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
        }

        private void LblSalesTransaction_Click(object sender, EventArgs e)
        {
            if (isOpeningForm)
                return;

            bool canEdit = CanManage("sales");

            try
            {
                isOpeningForm = true;

                SalesTransaction salesForm = new SalesTransaction(canEdit);

                salesForm.PaymentRequested += delegate (int saleId)
                {
                    if (IsDisposed || !IsHandleCreated)
                        return;

                    BeginInvoke((Action)delegate
                    {
                        if (!IsDisposed)
                        {
                            try
                            {
                                bool canPay = CanManage("payment");
                                OpenForm(new Payment_Form(saleId, canPay));
                                ShowTitle("Payment", canPay);
                            }
                            catch (Exception ex)
                            {
                                ShowNavigationError(ex);
                            }
                        }
                    });
                };

                OpenForm(salesForm);
                ShowTitle("Sales Transaction", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
            finally
            {
                isOpeningForm = false;
            }
        }

        private void LblPayment_Click(object sender, EventArgs e)
        {
            bool canEdit = CanManage("payment");

            try
            {
                OpenForm(new Payment_Form(canEdit));
                ShowTitle("Payment", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
        }

        private void LblInventoryUpdate_Click(object sender, EventArgs e)
        {
            bool canEdit = CanManage("inventory");

            try
            {
                OpenForm(new InventoryUpdate(canEdit));
                ShowTitle("Inventory Update", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
        }

        private void LblReports_Click(object sender, EventArgs e)
        {
            bool canEdit = CanManage("reports");

            try
            {
                OpenForm(new Reports_Form(canEdit));
                ShowTitle("Reports", canEdit);
            }
            catch (Exception ex)
            {
                ShowNavigationError(ex);
            }
        }

        private void LblLogout_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("Are you sure you want to logout?",
                "Confirm Logout", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes)
            {
                LogoutRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        private void LandingPage_Load(object sender, EventArgs e)
        {
        }

        private void PnlMainContent_Paint(object sender, PaintEventArgs e)
        {
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (currentChildForm != null)
            {
                pnlMainContent.Controls.Remove(currentChildForm);
                currentChildForm.Close();
                currentChildForm.Dispose();
                currentChildForm = null;
            }

            base.OnFormClosed(e);
        }
    }
}