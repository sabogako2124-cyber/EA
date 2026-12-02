using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PetriorFinalPetshopSystem.Models;
using PetriorFinalPetshopSystem.Services;

namespace PetriorFinalPetshopSystem.Views.UserControls
{
    public partial class StoreApplicationsControl : UserControl
    {
        private readonly StoreService storeService = new StoreService();
        private readonly List<(Store Store, string Owner)> records = new();
        private readonly DataGridView applications = MakeGrid();
        private readonly DataGridView registered = MakeGrid();
        private readonly TextBox search = new TextBox();
        private readonly ComboBox filter = new ComboBox();
        private readonly Label status = new Label();
        private readonly Button refresh = new Button();
        private bool busy;
        private static readonly Color Bg = Color.FromArgb(11, 18, 32);
        private static readonly Color Card = Color.FromArgb(31, 41, 55);
        private static readonly Color Muted = Color.FromArgb(148, 163, 184);

        public StoreApplicationsControl()
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            BackColor = Bg;
            BuildInterface();
            Load += async (s, e) => await ReloadAsync();
        }

        private void BuildInterface()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 7, AutoScroll = true, BackColor = Bg };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 42, 28, 210, 42, 44 })
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.Controls.Add(Heading("Business Applications"), 0, 0);
            layout.Controls.Add(new Label { Text = "Review pending applications and see rejected requests.", ForeColor = Muted, Dock = DockStyle.Fill }, 0, 1);
            AddCommonColumns(applications);
            applications.Columns.Add("Status", "Application Status");
            AddAction(applications, "Permit", "Business Permit");
            applications.Columns["Permit"].MinimumWidth = 120;
            AddAction(applications, "Approve", "Approve");
            AddAction(applications, "Reject", "Reject");
            layout.Controls.Add(applications, 0, 2);
            layout.Controls.Add(Heading("Registered Stores"), 0, 3);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            search.Width = 230; search.BackColor = Card; search.ForeColor = Color.White; search.Font = new Font("Segoe UI", 10); search.PlaceholderText = "Search stores...";
            filter.DropDownStyle = ComboBoxStyle.DropDownList; filter.Width = 140; filter.BackColor = Card; filter.ForeColor = Color.White;
            filter.Items.AddRange(new object[] { "All Status", "Active", "Suspended" }); filter.SelectedIndex = 0;
            refresh.Text = "Refresh"; refresh.Width = 100; refresh.Height = 29; refresh.FlatStyle = FlatStyle.Flat; refresh.ForeColor = Color.White; refresh.BackColor = Card;
            toolbar.Controls.Add(search); toolbar.Controls.Add(filter); toolbar.Controls.Add(refresh);
            layout.Controls.Add(toolbar, 0, 4);
            AddCommonColumns(registered);
            registered.Columns.Add("Status", "Store Status");
            AddAction(registered, "Manage", "Change Status");
            registered.MinimumSize = new Size(0, 150);
            layout.Controls.Add(registered, 0, 5);
            status.Dock = DockStyle.Fill; status.ForeColor = Muted;
            layout.Controls.Add(status, 0, 6);
            Controls.Add(layout);
            layout.BringToFront();
            search.TextChanged += (s, e) => RenderRegistered();
            filter.SelectedIndexChanged += (s, e) => RenderRegistered();
            refresh.Click += async (s, e) => await ReloadAsync();
            applications.CellContentClick += async (s, e) => await ReviewAsync(e);
            registered.CellContentClick += async (s, e) => await ChangeStatusAsync(e);
            applications.CellPainting += PaintAction;
            registered.CellPainting += PaintAction;
        }

        private static Label Heading(string text) => new Label { Text = text, Font = new Font("Segoe UI", 18, FontStyle.Bold), ForeColor = Color.White, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        private static DataGridView MakeGrid()
        {
            var grid = new DataGridView { Dock = DockStyle.Fill, BackgroundColor = Color.FromArgb(31, 41, 55), BorderStyle = BorderStyle.None, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, EnableHeadersVisualStyles = false, ColumnHeadersHeight = 38 };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(15, 23, 42);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.DefaultCellStyle.BackColor = Color.FromArgb(31, 41, 55);
            grid.DefaultCellStyle.ForeColor = Color.White;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 60, 80);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.RowTemplate.Height = 38;
            return grid;
        }
        private static void AddCommonColumns(DataGridView grid)
        {
            grid.Columns.Add("StoreName", "Store Name"); grid.Columns.Add("Owner", "Owner");
            grid.Columns.Add("Location", "Location"); grid.Columns.Add("Contact", "Contact");
        }
        private static void AddAction(DataGridView grid, string name, string heading)
        {
            grid.Columns.Add(new DataGridViewButtonColumn { Name = name, HeaderText = heading, FlatStyle = FlatStyle.Flat, MinimumWidth = 80 });
        }
        private void PaintAction(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex] is not DataGridViewButtonColumn) return;
            string text = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "";
            e.PaintBackground(e.CellBounds, true);
            if (text.Length > 0)
            {
                var rect = Rectangle.Inflate(e.CellBounds, -5, -6);
                Color color = text == "Suspend" ? Color.FromArgb(120, 75, 24) : text == "Reject" ? Color.FromArgb(100, 39, 49) : Color.FromArgb(5, 130, 100);
                using var brush = new SolidBrush(color);
                e.Graphics.FillRectangle(brush, rect);
                TextRenderer.DrawText(e.Graphics, text, grid.Font, rect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            e.Handled = true;
        }
        private bool Gone => IsDisposed || Disposing;
        private void SetBusy(bool value)
        {
            busy = value;
            if (Gone) return;
            applications.Enabled = registered.Enabled = refresh.Enabled = search.Enabled = filter.Enabled = !value;
        }
        private async Task ReloadAsync()
        {
            if (busy || Gone) return;
            SetBusy(true);
            try { await LoadRecordsAsync(); }
            catch (Exception ex) { if (!Gone) { status.Text = "Unable to load stores."; MessageBox.Show(this, ex.Message, "PETRIOR", MessageBoxButtons.OK, MessageBoxIcon.Error); } }
            finally { SetBusy(false); }
        }
        private async Task LoadRecordsAsync()
        {
            status.Text = "Loading stores...";
            var stores = await storeService.GetAllStoresAsync();
            if (Gone) return;
            var loaded = new List<(Store Store, string Owner)>();
            foreach (var store in stores)
            {
                var owner = await storeService.GetStoreOwnerAsync(store.OwnerId);
                if (Gone) return;
                loaded.Add((store, owner == null ? "Unknown Owner" : $"{owner.FirstName} {owner.LastName}"));
            }
            records.Clear(); records.AddRange(loaded);
            applications.Rows.Clear();
            foreach (var item in records.Where(x => x.Store.ApplicationStatus != "Approved"))
            {
                var st = item.Store; bool pending = st.ApplicationStatus == "Pending";
                int index = applications.Rows.Add(st.StoreName, item.Owner, $"{st.City}, {st.Province}", st.ContactNumber, st.ApplicationStatus, string.IsNullOrWhiteSpace(st.BusinessPermitPath) ? "" : "View Permit", pending ? "Approve" : "", pending ? "Reject" : "");
                applications.Rows[index].Tag = st;
            }
            RenderRegistered();
            status.Text = $"{records.Count(x => x.Store.ApplicationStatus == "Pending")} pending application(s) • {records.Count(x => x.Store.ApplicationStatus == "Approved")} registered store(s)";
        }
        private void RenderRegistered()
        {
            if (Gone) return;
            registered.Rows.Clear();
            string term = search.Text.Trim(); string selected = filter.SelectedItem?.ToString() ?? "All Status";
            foreach (var item in records.Where(x => x.Store.ApplicationStatus == "Approved"))
            {
                var st = item.Store;
                if (selected != "All Status" && st.StoreStatus != selected) continue;
                if (term.Length > 0 && $"{st.StoreName} {item.Owner} {st.City} {st.Province}".IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int index = registered.Rows.Add(st.StoreName, item.Owner, $"{st.City}, {st.Province}", st.ContactNumber, st.StoreStatus, st.StoreStatus == "Active" ? "Suspend" : "Activate");
                registered.Rows[index].Tag = st;
            }
        }
        private async Task ReviewAsync(DataGridViewCellEventArgs e)
        {
            if (busy || Gone || e.RowIndex < 0 || e.ColumnIndex < 0 || applications.Rows[e.RowIndex].Tag is not Store store) return;
            string action = applications.Columns[e.ColumnIndex].Name;
            if (action == "Permit")
            {
                if (string.IsNullOrWhiteSpace(store.BusinessPermitPath)) return;
                SetBusy(true);
                try
                {
                    string url = await storeService.GetBusinessPermitUrlAsync(store);
                    if (!Gone)
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    if (!Gone) MessageBox.Show(this, ex.Message, "Business Permit", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { SetBusy(false); }
                return;
            }
            if (store.ApplicationStatus != "Pending") return;
            if (action != "Approve" && action != "Reject") return;
            string decision = action == "Approve" ? "Approved" : "Rejected";
            if (MessageBox.Show(this, $"{action} the application for {store.StoreName}?", "PETRIOR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            await ExecuteAsync(() => storeService.ReviewStoreApplicationAsync(store.StoreId, decision));
        }
        private async Task ChangeStatusAsync(DataGridViewCellEventArgs e)
        {
            if (busy || Gone || e.RowIndex < 0 || e.ColumnIndex < 0 || registered.Columns[e.ColumnIndex].Name != "Manage" || registered.Rows[e.RowIndex].Tag is not Store store) return;
            if (store.StoreStatus != "Active" && store.StoreStatus != "Suspended") return;
            bool suspend = store.StoreStatus == "Active";
            string message = suspend ? $"Suspend {store.StoreName}? The store will be suspended from the marketplace. The owner and eligible staff can continue managing the store. Existing records will be preserved." : $"Activate {store.StoreName}?";
            if (MessageBox.Show(this, message, "PETRIOR Store Management", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            await ExecuteAsync(() => suspend ? storeService.SuspendStoreAsync(store.StoreId) : storeService.ActivateStoreAsync(store.StoreId));
        }
        private async Task ExecuteAsync(Func<Task> action)
        {
            SetBusy(true);
            try { await action(); if (!Gone) await LoadRecordsAsync(); }
            catch (Exception ex) { if (!Gone) MessageBox.Show(this, ex.Message, "PETRIOR", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { SetBusy(false); }
        }
    }
}
