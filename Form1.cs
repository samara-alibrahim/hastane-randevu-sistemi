using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace HospitalAppointmentSystem
{
    // =========================================================================
    // CORE LOGIC CLASSES (Miras, Çok Biçimlilik, Soyutlama, Kapsülleme)
    // =========================================================================

    public interface IRandevuAlabilir
    {
        void TakeAppointment(Hasta hasta);
        void CancelAppointment(Hasta hasta);
    }

    public abstract class Kisi
    {
        private int _id;
        private string _name;

        public int Id { get => _id; set => _id = value; }
        public string Name { get => _name; set => _name = value; }

        protected Kisi(int id, string name) { Id = id; Name = name; }
        public abstract double CalculateFee();
        public override string ToString() => Name;
    }

    public class Doktor : Kisi, IRandevuAlabilir
    {
        private List<Hasta> _assignedPatients = new List<Hasta>();
        public List<Hasta> AssignedPatients => _assignedPatients;
        public int AppointmentCount => _assignedPatients.Count;

        public Doktor(int id, string name) : base(id, name) { }
        
        public override double CalculateFee() => 500 + (AppointmentCount * 50);

        public void TakeAppointment(Hasta hasta)
        {
            if (!_assignedPatients.Contains(hasta))
            {
                _assignedPatients.Add(hasta);
                hasta.AssignedDoctor = this;
            }
        }

        public void CancelAppointment(Hasta hasta)
        {
            if (_assignedPatients.Contains(hasta))
            {
                _assignedPatients.Remove(hasta);
                hasta.AssignedDoctor = null;
            }
        }
    }

    public class Hasta : Kisi
    {
        public Doktor AssignedDoctor { get; set; }

        public Hasta(int id, string name) : base(id, name) { }

        public override double CalculateFee() => 100;
    }

    public class Asistan : Kisi
    {
        public Asistan(int id, string name) : base(id, name) { }
        public override double CalculateFee() => 300;
    }

    public class HastaneSistemi
    {
        private List<Kisi> _kisiler = new List<Kisi>();
        public List<Kisi> Kisiler => _kisiler;

        public void AddPerson(Kisi kisi)
        {
            if (_kisiler.Any(k => k.Id == kisi.Id)) throw new Exception("Bu ID zaten mevcut!");
            _kisiler.Add(kisi);
        }

        public void RemovePerson(int id)
        {
            var person = FindById(id);
            if (person == null) throw new Exception("Kişi bulunamadı.");

            if (person is Doktor d)
            {
                foreach (var h in d.AssignedPatients.ToList())
                    h.AssignedDoctor = null;
            }
            else if (person is Hasta h && h.AssignedDoctor != null)
            {
                h.AssignedDoctor.CancelAppointment(h);
            }

            _kisiler.Remove(person);
        }

        public Kisi FindById(int id) => _kisiler.FirstOrDefault(k => k.Id == id);

        public Doktor FindBusiestDoctor()
        {
            return _kisiler.OfType<Doktor>().OrderByDescending(d => d.AppointmentCount).FirstOrDefault();
        }

        public string GetDetailedReport()
        {
            int totalAppts = _kisiler.OfType<Doktor>().Sum(d => d.AppointmentCount);
            return $"T: {_kisiler.Count} | D: {_kisiler.OfType<Doktor>().Count()} | H: {_kisiler.OfType<Hasta>().Count()} | Randevular: {totalAppts}";
        }
    }

    // =========================================================================
    // POPUP DIALOG CLASS (AppointmentDialog)
    // =========================================================================

    public class AppointmentDialog : Form
    {
        private ComboBox cmbDoctor, cmbPatient;
        private Button btnConfirm;
        private bool _isBooking;
        private HastaneSistemi _system;

        public Doktor SelectedDoctor => (Doktor)cmbDoctor.SelectedItem;
        public Hasta SelectedPatient => (Hasta)cmbPatient.SelectedItem;

        public AppointmentDialog(HastaneSistemi system, bool isBooking)
        {
            _system = system;
            _isBooking = isBooking;
            InitializeComponent();
            LoadData();
        }

        private void InitializeComponent()
        {
            this.Text = _isBooking ? "Yeni Randevu Oluştur" : "Randevu İptal Et";
            this.Size = new Size(350, 250);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            Label lblDoc = new Label() { Text = "Doktor Seçin:", Location = new Point(20, 20), AutoSize = true };
            cmbDoctor = new ComboBox() { Location = new Point(20, 40), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            
            Label lblPatient = new Label() { Text = "Hasta Seçin:", Location = new Point(20, 80), AutoSize = true };
            cmbPatient = new ComboBox() { Location = new Point(20, 100), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };

            btnConfirm = new Button() { 
                Text = _isBooking ? "Randevu Oluştur" : "Randevuyu Sil", 
                Location = new Point(20, 150), 
                Size = new Size(280, 40),
                BackColor = _isBooking ? Color.FromArgb(40, 167, 69) : Color.FromArgb(220, 53, 69),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnConfirm.Click += (s, e) => {
                if (cmbDoctor.SelectedItem == null || cmbPatient.SelectedItem == null)
                    MessageBox.Show("Lütfen hem doktor hem de hasta seçin.");
                else
                    this.DialogResult = DialogResult.OK;
            };

            if (!_isBooking)
            {
                cmbDoctor.SelectedIndexChanged += (s, e) => LoadPatientsForDoctor();
            }

            this.Controls.AddRange(new Control[] { lblDoc, cmbDoctor, lblPatient, cmbPatient, btnConfirm });
        }

        private void LoadData()
        {
            cmbDoctor.Items.AddRange(_system.Kisiler.OfType<Doktor>().ToArray());
            if (cmbDoctor.Items.Count > 0) cmbDoctor.SelectedIndex = 0;

            if (_isBooking)
            {
                var availablePatients = _system.Kisiler.OfType<Hasta>().Where(h => h.AssignedDoctor == null).ToArray();
                cmbPatient.Items.AddRange(availablePatients);
            }
            else
            {
                LoadPatientsForDoctor();
            }
        }

        private void LoadPatientsForDoctor()
        {
            cmbPatient.Items.Clear();
            if (cmbDoctor.SelectedItem is Doktor d)
            {
                cmbPatient.Items.AddRange(d.AssignedPatients.ToArray());
            }
            if (cmbPatient.Items.Count > 0) cmbPatient.SelectedIndex = 0;
        }
    }

    // =========================================================================
    // MAIN GUI CLASS (Form1)
    // =========================================================================

    public class Form1 : Form
    {
        private HastaneSistemi _system = new HastaneSistemi();
        private TextBox txtId, txtName;
        private ComboBox cmbType;
        private DataGridView dgvKisiler;
        private Label lblSummary;

        public Form1(){
            InitializeComponent();
            this.DoubleBuffered = true;
            RefreshGrid();
        }

        private void InitializeComponent()
        {
            this.Text = "Hastane Gelişmiş Randevu Sistemi - SAMARA ALIBRAHIM";
            this.Size = new Size(950, 700);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Segoe UI", 9F);

            Panel pnlHeader = new Panel() 
            { 
                Dock = DockStyle.Top, 
                Height = 130, 
                BackColor = Color.FromArgb(180, 255, 255, 255), 
                Padding = new Padding(20) 
            };            

            Label lblAuthorTop = new Label()
            {
                Text = "SAMARA ALIBRAHIM",
                AutoSize = true,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Color.DarkBlue,
                BackColor = Color.Transparent,
                Location = new Point(700, 10)
            };

            Label lblId = new Label() { Text = "ID", Location = new Point(20, 25), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.Transparent };
            txtId = new TextBox() { Location = new Point(20, 45), Width = 110, BackColor = Color.White };

            Label lblName = new Label() { Text = "İsim Soyisim", Location = new Point(150, 25), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.Transparent };
            txtName = new TextBox() { Location = new Point(150, 45), Width = 200, BackColor = Color.White };

            Label lblType = new Label() { Text = "Kişi Türü", Location = new Point(370, 25), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.Transparent };
            cmbType = new ComboBox() { Location = new Point(370, 45), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.White };
            cmbType.Items.AddRange(new string[] { "Doktor", "Hasta", "Asistan" });
            cmbType.SelectedIndex = 0;

            Button btnAdd = CreateStyledButton("Yeni Kayıt", new Point(540, 40), Color.FromArgb(40, 167, 69));
            btnAdd.Click += (s, e) => Execute(() => {
                if (!int.TryParse(txtId.Text, out int id)) throw new Exception("ID sayı olmalıdır!");
                if (string.IsNullOrWhiteSpace(txtName.Text)) throw new Exception("İsim boş olamaz!");
                switch (cmbType.SelectedItem.ToString()) {
                    case "Doktor": _system.AddPerson(new Doktor(id, txtName.Text)); break;
                    case "Hasta": _system.AddPerson(new Hasta(id, txtName.Text)); break;
                    case "Asistan": _system.AddPerson(new Asistan(id, txtName.Text)); break;
                }
                RefreshGrid();
                txtId.Clear(); txtName.Clear();
            });

            pnlHeader.Controls.AddRange(new Control[] { lblId, txtId, lblName, txtName, lblType, cmbType, btnAdd, lblAuthorTop });

            dgvKisiler = new DataGridView() { 
                Dock = DockStyle.Fill, 
                BackgroundColor = Color.White,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                RowTemplate = { Height = 40 }
            };
            dgvKisiler.Columns.AddRange(new DataGridViewColumn[] {
                new DataGridViewTextBoxColumn() { Name = "ID", HeaderText = "ID", Width = 60 },
                new DataGridViewTextBoxColumn() { Name = "Name", HeaderText = "İsim Soyisim" },
                new DataGridViewTextBoxColumn() { Name = "Type", HeaderText = "Tür" },
                new DataGridViewTextBoxColumn() { Name = "Details", HeaderText = "Randevu Bilgisi / Atanan Doktor" }
            });

            Panel pnlFooter = new Panel() 
            { 
                Dock = DockStyle.Bottom, 
                Height = 100, 
                BackColor = Color.FromArgb(180, 255, 255, 255), 
                Padding = new Padding(20) 
            };            

            Button btnTake = CreateStyledButton("Randevu AL", new Point(20, 30), Color.FromArgb(0, 123, 255));
            btnTake.Click += (s, e) => ShowAppointmentPopup(true);

            Button btnCancel = CreateStyledButton("Randevu İPTAL", new Point(140, 30), Color.FromArgb(108, 117, 125));
            btnCancel.Click += (s, e) => ShowAppointmentPopup(false);

            Button btnDelete = CreateStyledButton("Kaydı SİL", new Point(260, 30), Color.FromArgb(220, 53, 69));
            btnDelete.Click += (s, e) => DeleteSelected();

            Button btnBusiest = CreateStyledButton("En Yoğun Doktor", new Point(380, 30), Color.Orange);
            btnBusiest.Click += (s, e) => ShowBusiestDoctor();

            lblSummary = new Label() { Text = "Sistem Raporu...", Location = new Point(520, 38), AutoSize = true, Font = new Font("Segoe UI", 11F, FontStyle.Bold), BackColor = Color.Transparent };

            Label lblAuthor = new Label()
            {
                Text = "SAMARA ALIBRAHIM",
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.Black,
                BackColor = Color.Transparent,
                Location = new Point(520, 65)
            };

            pnlFooter.Controls.AddRange(new Control[] { btnTake, btnCancel, btnDelete, btnBusiest, lblSummary, lblAuthor });

            this.Controls.Add(dgvKisiler);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(pnlFooter);
        }

        private void RefreshGrid()
        {
            dgvKisiler.Rows.Clear();
            foreach (var k in _system.Kisiler)
            {
                string info = "-";
                if (k is Doktor d) info = $"{d.AppointmentCount} Randevu";
                else if (k is Hasta h) info = h.AssignedDoctor != null ? $"Doktor: {h.AssignedDoctor.Name}" : "Atanmadı";
                
                dgvKisiler.Rows.Add(k.Id, k.Name, k.GetType().Name, info);
            }
            lblSummary.Text = _system.GetDetailedReport();
        }

        private void ShowBusiestDoctor()
        {
            var doctors = _system.Kisiler.OfType<Doktor>().ToList();
            if (!doctors.Any())
            {
                MessageBox.Show("Hiç doktor bulunamadı");
                return;
            }

            var busiest = doctors.OrderByDescending(d => d.AppointmentCount).First();
            if (busiest.AppointmentCount == 0)
            {
                MessageBox.Show("Henüz randevu yok");
            }
            else
            {
                MessageBox.Show($"En yoğun doktor: Dr. {busiest.Name} ({busiest.AppointmentCount} randevu)");
            }
        }

        private void ShowAppointmentPopup(bool isBooking)
        {
            using (var dialog = new AppointmentDialog(_system, isBooking))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    if (isBooking) dialog.SelectedDoctor.TakeAppointment(dialog.SelectedPatient);
                    else dialog.SelectedDoctor.CancelAppointment(dialog.SelectedPatient);
                    RefreshGrid();
                    MessageBox.Show(isBooking ? "Randevu başarıyla oluşturuldu." : "Randevu iptal edildi.");
                }
            }
        }

        private void DeleteSelected()
        {
            if (dgvKisiler.SelectedRows.Count == 0) return;
            int id = (int)dgvKisiler.SelectedRows[0].Cells["ID"].Value;
            string name = dgvKisiler.SelectedRows[0].Cells["Name"].Value.ToString();

            if (MessageBox.Show($"{name} kaydını silmek istiyor musunuz?", "Onay", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                Execute(() => {
                    _system.RemovePerson(id);
                    RefreshGrid();
                });
            }
        }

        private void Execute(Action action)
        {
            try { action(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata"); }
        }

        private Button CreateStyledButton(string text, Point location, Color backColor)
        {
            return new Button() {
                Text = text, Location = location, Size = new Size(130, 35),
                FlatStyle = FlatStyle.Flat, BackColor = backColor, ForeColor = Color.White,
                Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                FlatAppearance = { BorderSize = 0 }
            };
        }
    }
}
