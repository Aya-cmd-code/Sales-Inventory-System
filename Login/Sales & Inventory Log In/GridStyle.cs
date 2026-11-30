using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sales___Inventory_Log_In
{
    internal static class GridStyle
    {
        // Colors the "Status" column:
        //   Available    = green
        //   Low Stock    = yellow
        //   Out of Stock = red
        public static void ApplyStatusColors(DataGridView grid)
        {
            if (grid == null)
                return;

            // Remove first so it is never attached twice
            grid.CellFormatting -= Grid_CellFormatting;
            grid.CellFormatting += Grid_CellFormatting;
        }

        private static void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            DataGridView grid = sender as DataGridView;

            if (grid == null || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (!string.Equals(grid.Columns[e.ColumnIndex].Name, "Status",
                StringComparison.OrdinalIgnoreCase))
                return;

            string status = Convert.ToString(e.Value) ?? string.Empty;
            status = status.Trim();

            if (status.Equals("Out of Stock", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.Red;
                e.CellStyle.ForeColor = Color.White;
                e.CellStyle.SelectionBackColor = Color.DarkRed;
                e.CellStyle.SelectionForeColor = Color.White;
            }
            else if (status.Equals("Low Stock", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.Yellow;
                e.CellStyle.ForeColor = Color.Black;
                e.CellStyle.SelectionBackColor = Color.Gold;
                e.CellStyle.SelectionForeColor = Color.Black;
            }
            else if (status.Equals("Available", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.LightGreen;
                e.CellStyle.ForeColor = Color.Black;
                e.CellStyle.SelectionBackColor = Color.MediumSeaGreen;
                e.CellStyle.SelectionForeColor = Color.Black;
            }
        }
    }
}

