using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Services;
using NavPro.Frontend.Ui;

namespace NavPro.Frontend.Dialogs
{
    internal sealed class AttributesExporterDialog : Form
    {
        private readonly AttributesExporterService service;
        private List<ModelItem> roots;
        private List<AttributeExportRow> rows;
        private readonly ComboBox identifier = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckedListBox fields = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
        private readonly TextBox category = new TextBox { Text = "NavPro User Data", Width = 145 }, property = new TextBox { Text = "Classification", Width = 145 }, separator = new TextBox { Text = " - ", Width = 55 };
        private readonly DataGridView preview = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly Label status = new Label { AutoSize = true, Text = "Select items in the model or Selection Tree, then click Get properties." };
        private readonly Button apply = new Button { Text = "Set items attributes", AutoSize = true, Enabled = false };
        public AttributesExporterDialog(Document document)
        {
            service = new AttributesExporterService(document); Name = "AttributesExporter"; Text = "NavPro | Attributes Exporter"; Width = 1150; Height = 760; MinimumSize = new System.Drawing.Size(800, 540); StartPosition = FormStartPosition.CenterParent;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 36)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 64)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(new Label { Text = "Attributes Exporter", AutoSize = true, Font = new System.Drawing.Font(Font.FontFamily, 16, System.Drawing.FontStyle.Bold) }, 0, 0);
            var head = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill }; var get = new Button { Text = "Get properties", AutoSize = true }; head.Controls.Add(get); head.Controls.Add(new Label { Text = "Identifier on each selected item:", AutoSize = true, Padding = new Padding(6, 8, 0, 0) }); identifier.Dock = DockStyle.None; identifier.Width = 500; head.Controls.Add(identifier); root.Controls.Add(head, 0, 1);
            var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 }; top.RowStyles.Add(new RowStyle(SizeType.AutoSize)); top.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); top.Controls.Add(new Label { Text = "Choose descendant properties in the desired concatenation order (list order)", AutoSize = true }, 0, 0); top.Controls.Add(fields, 0, 1); root.Controls.Add(top, 0, 2);
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true }; options.Controls.Add(new Label { Text = "Category", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }); options.Controls.Add(category); options.Controls.Add(new Label { Text = "Property", AutoSize = true, Padding = new Padding(4, 8, 0, 0) }); options.Controls.Add(property); options.Controls.Add(new Label { Text = "Separator", AutoSize = true, Padding = new Padding(4, 8, 0, 0) }); options.Controls.Add(separator); var compare = new Button { Text = "Compare properties", AutoSize = true }; options.Controls.Add(compare); var calculate = new Button { Text = "Preview", AutoSize = true }; options.Controls.Add(calculate); options.Controls.Add(apply); root.Controls.Add(options, 0, 3);
            preview.Columns.Add("Item", "Item"); preview.Columns.Add("Value", "Proposed value"); preview.Columns.Add("State", "Status"); root.Controls.Add(preview, 0, 4); root.Controls.Add(status, 0, 5); root.Controls.Add(new Label { AutoSize = true, Text = "Existing categories are preserved. Changes are applied to the current document; save it to retain them." }, 0, 6); Controls.Add(root);
            Action invalidate = () => { rows = null; apply.Enabled = false; preview.Rows.Clear(); };
            get.Click += (s, e) => { try { invalidate(); roots = null; identifier.Items.Clear(); fields.Items.Clear(); var selected = service.Selection(); if (selected.Count == 0) { status.Text = "Select items in the model or Selection Tree, then click Get properties."; return; } var available = service.Properties(selected); roots = selected; foreach (var choice in available) { identifier.Items.Add(choice); fields.Items.Add(choice); } status.Text = roots.Count + " selected roots; " + available.Count + " properties found."; } catch (Exception ex) { roots = null; MessageBox.Show(this, ex.Message, "Attributes Exporter"); } };
            identifier.SelectedIndexChanged += (s, e) => invalidate(); fields.ItemCheck += (s, e) => invalidate(); category.TextChanged += (s, e) => invalidate(); property.TextChanged += (s, e) => invalidate(); separator.TextChanged += (s, e) => invalidate();
            compare.Click += (s, e) => { try { if (roots == null || identifier.SelectedItem == null || fields.CheckedItems.Count == 0) { status.Text = "Select an identifier and descendant properties first."; return; } MessageBox.Show(this, service.CompareProperties(roots, (AttributePropertyChoice)identifier.SelectedItem, fields.CheckedItems.Cast<AttributePropertyChoice>().ToList()), "Property comparison", MessageBoxButtons.OK, MessageBoxIcon.Information); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Property comparison"); } };
            calculate.Click += (s, e) => { try { invalidate(); if (roots == null || identifier.SelectedItem == null || fields.CheckedItems.Count == 0 || string.IsNullOrWhiteSpace(category.Text) || string.IsNullOrWhiteSpace(property.Text)) { status.Text = "Select an identifier and descendant properties, and enter category and property names."; return; } rows = service.Preview(roots, (AttributePropertyChoice)identifier.SelectedItem, fields.CheckedItems.Cast<AttributePropertyChoice>().ToList(), separator.Text, category.Text.Trim()); preview.Rows.Clear(); foreach (var row in rows) preview.Rows.Add(row.Item.DisplayName, row.Value, row.Status); apply.Enabled = rows.Any(x => x.Status == "Ready"); status.Text = rows.Count(x => x.Status == "Ready") + " ready; " + rows.Count(x => x.Status != "Ready") + " skipped. Review before applying."; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Attributes Exporter"); } };
            apply.Click += (s, e) => { if (rows == null || MessageBox.Show(this, "Add the previewed properties to the current document? Existing categories are skipped. Partial changes may remain if an operation fails.", "Attributes Exporter", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return; try { apply.Enabled = false; var current = service.Selection(); if (current.Count != roots.Count || !current.All(roots.Contains)) throw new InvalidOperationException("Selection changed. Get properties and preview again."); var refreshed = service.Preview(roots, (AttributePropertyChoice)identifier.SelectedItem, fields.CheckedItems.Cast<AttributePropertyChoice>().ToList(), separator.Text, category.Text.Trim()); if (refreshed.Count != rows.Count || refreshed.Where((r, i) => !r.Item.Equals(rows[i].Item) || r.Status != rows[i].Status || r.Value != rows[i].Value).Any()) throw new InvalidOperationException("The model or values changed. Preview again."); MessageBox.Show(this, service.Apply(refreshed, category.Text.Trim(), property.Text.Trim()), "Attributes Exporter"); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Attributes Exporter", MessageBoxButtons.OK, MessageBoxIcon.Warning); } finally { invalidate(); } };
#if !NAVPRO_COM_GEOMETRY
            status.Text = "Writing attributes is unavailable: the matching Navisworks COM bridge was not supplied for this release.";
            calculate.Enabled = false;
#endif
            DialogTheme.Apply(this, apply);
        }
    }
}
