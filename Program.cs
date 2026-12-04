using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ImageAudioToVideo
{
    public class MediaInfo
    {
        public string FilePath { get; set; }
        public double DurationSeconds { get; set; }
        public bool HasVideo { get; set; }
        public string VideoCodec { get; set; }
        public string PixelFormat { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double Fps { get; set; }
        public bool HasAudio { get; set; }
        public string AudioCodec { get; set; }
        public int SampleRate { get; set; }
        public string ChannelLayout { get; set; }
    }

    public class MainForm : Form
    {
        private TabControl tabControl;
        private TabPage tabCreate, tabMerge;

        // Tab 1 Controls (สร้างวิดีโอ ภาพ + เสียง)
        private TextBox txtImage, txtAudio, txtOutput;
        private Button btnImage, btnAudio, btnOutput, btnConvert, btnClear;
        private ComboBox cmbScale;
        private ProgressBar pbConvert;
        private Label lblStatus, lblPreviewHint;
        private PictureBox picPreview;
        private bool isCustomOutput = false;

        // Tab 2 Controls (รวมไฟล์วิดีโอ)
        private ListBox lstMergeFiles;
        private Button btnAddVideos, btnRemoveVideo, btnMoveUp, btnMoveDown, btnClearVideos;
        private Button btnMergeOutput, btnMerge, btnMergeClear;
        private ComboBox cmbMergeScale;
        private TextBox txtMergeOutput;
        private ProgressBar pbMerge;
        private Label lblMergeStatus;
        private bool isCustomMergeOutput = false;

        private readonly string[] imageExts = { ".jpg", ".jpeg", ".png", ".bmp" };
        private readonly string[] audioExts = { ".mp3", ".wav", ".m4a", ".aac" };
        private readonly string[] videoExts = { ".mp4", ".mkv", ".avi", ".mov", ".webm" };

        // โทนสีสำหรับแยก Tab ให้ชัดเจน
        private readonly Color tab1ActiveBg = Color.FromArgb(24, 90, 189);
        private readonly Color tab1InactiveBg = Color.FromArgb(215, 232, 255);
        private readonly Color tab1PageBg = Color.FromArgb(242, 247, 255);

        private readonly Color tab2ActiveBg = Color.FromArgb(24, 135, 78);
        private readonly Color tab2InactiveBg = Color.FromArgb(215, 245, 228);
        private readonly Color tab2PageBg = Color.FromArgb(242, 253, 246);

        public MainForm()
        {
            this.Text = "Video Creator & Merger (FFmpeg)";
            this.Size = new Size(1080, 580);
            this.Font = new Font("Segoe UI", 13F, FontStyle.Regular);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;

            tabControl = new TabControl()
            {
                Dock = DockStyle.Fill,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(310, 44),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold)
            };
            tabControl.DrawItem += TabControl_DrawItem;

            tabCreate = new TabPage("1. สร้างวิดีโอ (ภาพ + เสียง)")
            {
                BackColor = tab1PageBg,
                AllowDrop = true
            };
            tabCreate.DragEnter += TabCreate_DragEnter;
            tabCreate.DragDrop += TabCreate_DragDrop;

            tabMerge = new TabPage("2. รวมไฟล์วิดีโอ (Merge Videos)")
            {
                BackColor = tab2PageBg,
                AllowDrop = true
            };
            tabMerge.DragEnter += TabMerge_DragEnter;
            tabMerge.DragDrop += TabMerge_DragDrop;

            InitTabCreate();
            InitTabMerge();

            tabControl.TabPages.Add(tabCreate);
            tabControl.TabPages.Add(tabMerge);
            this.Controls.Add(tabControl);
        }

        private void TabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            TabPage page = tabControl.TabPages[e.Index];
            bool isSelected = (tabControl.SelectedIndex == e.Index);

            Color backColor;
            Color textColor;

            if (e.Index == 0)
            {
                backColor = isSelected ? tab1ActiveBg : tab1InactiveBg;
                textColor = isSelected ? Color.White : Color.FromArgb(15, 55, 120);
            }
            else
            {
                backColor = isSelected ? tab2ActiveBg : tab2InactiveBg;
                textColor = isSelected ? Color.White : Color.FromArgb(15, 85, 48);
            }

            using (SolidBrush bgBrush = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(bgBrush, e.Bounds);
            }

            if (isSelected)
            {
                Rectangle accentRect = new Rectangle(e.Bounds.Left, e.Bounds.Bottom - 5, e.Bounds.Width, 5);
                using (SolidBrush accentBrush = new SolidBrush(Color.Gold))
                {
                    e.Graphics.FillRectangle(accentBrush, accentRect);
                }
            }

            TextRenderer.DrawText(
                e.Graphics,
                page.Text,
                tabControl.Font,
                e.Bounds,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            );
        }

        // ==========================================
        // TAB 1: สร้างวิดีโอจากภาพนิ่ง + ไฟล์เสียง
        // ==========================================
        private void InitTabCreate()
        {
            Label lblImg = new Label() { Text = "ไฟล์ภาพ:", Location = new Point(25, 28), AutoSize = true };
            txtImage = new TextBox() { Location = new Point(150, 24), Width = 380, ReadOnly = true, AllowDrop = true };
            txtImage.DragEnter += TabCreate_DragEnter;
            txtImage.DragDrop += TabCreate_DragDrop;

            btnImage = new Button() { Text = "เลือกภาพ...", Location = new Point(545, 21), Width = 140, Height = 38 };
            btnImage.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetImageFile(ofd.FileName);
            };

            Label lblAud = new Label() { Text = "ไฟล์เสียง:", Location = new Point(25, 84), AutoSize = true };
            txtAudio = new TextBox() { Location = new Point(150, 80), Width = 380, ReadOnly = true, AllowDrop = true };
            txtAudio.DragEnter += TabCreate_DragEnter;
            txtAudio.DragDrop += TabCreate_DragDrop;

            btnAudio = new Button() { Text = "เลือกเสียง...", Location = new Point(545, 77), Width = 140, Height = 38 };
            btnAudio.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Audio Files|*.mp3;*.wav;*.m4a;*.aac" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetAudioFile(ofd.FileName);
            };

            Label lblOut = new Label() { Text = "บันทึกที่:", Location = new Point(25, 140), AutoSize = true };
            txtOutput = new TextBox() { Location = new Point(150, 136), Width = 380 };
            btnOutput = new Button() { Text = "ปลายทาง...", Location = new Point(545, 133), Width = 140, Height = 38 };
            btnOutput.Click += (s, e) => {
                string defaultName = string.IsNullOrWhiteSpace(txtOutput.Text) ? "vdo.mp4" : Path.GetFileName(txtOutput.Text);
                using (SaveFileDialog sfd = new SaveFileDialog { Filter = "MP4 Video|*.mp4", FileName = defaultName })
                {
                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        txtOutput.Text = sfd.FileName;
                        isCustomOutput = true;
                    }
                }
            };

            Label lblScale = new Label() { Text = "ความละเอียด:", Location = new Point(25, 196), AutoSize = true };
            cmbScale = new ComboBox()
            {
                Location = new Point(150, 192),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbScale.Items.AddRange(new object[] {
                "1080p (1920x1080)",
                "720p (1280x720)",
                "480p (854x480)"
            });
            cmbScale.SelectedIndex = 0;

            btnConvert = new Button()
            {
                Text = "Convert เป็นวิดีโอ MP4",
                Location = new Point(150, 252),
                Width = 380,
                Height = 52,
                BackColor = tab1ActiveBg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold)
            };
            btnConvert.Click += BtnConvert_Click;

            btnClear = new Button()
            {
                Text = "ล้างค่า",
                Location = new Point(545, 252),
                Width = 140,
                Height = 52,
                Font = new Font("Segoe UI", 13F, FontStyle.Regular)
            };
            btnClear.Click += BtnClear_Click;

            pbConvert = new ProgressBar()
            {
                Location = new Point(25, 328),
                Width = 1005,
                Height = 24,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            lblStatus = new Label()
            {
                Text = "สถานะ: พร้อมทำงาน (ลากไฟล์ภาพและเสียงมาวางได้ทันที)",
                Location = new Point(25, 365),
                AutoSize = true,
                ForeColor = Color.FromArgb(20, 65, 140),
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold)
            };

            Label lblPreviewTitle = new Label() { Text = "ตัวอย่างภาพ (16:9):", Location = new Point(710, 21), AutoSize = true };

            picPreview = new PictureBox()
            {
                Location = new Point(710, 56),
                Size = new Size(320, 180),
                BackColor = Color.Black,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                AllowDrop = true
            };
            picPreview.DragEnter += TabCreate_DragEnter;
            picPreview.DragDrop += TabCreate_DragDrop;

            lblPreviewHint = new Label()
            {
                Text = "ยังไม่ได้เลือกภาพ\n(ลากภาพมาวางที่นี่ได้)",
                ForeColor = Color.LightGray,
                BackColor = Color.Black,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(310, 60),
                Location = new Point(715, 116)
            };
            lblPreviewHint.Click += (s, e) => btnImage.PerformClick();

            tabCreate.Controls.AddRange(new Control[] {
                lblImg, txtImage, btnImage,
                lblAud, txtAudio, btnAudio,
                lblOut, txtOutput, btnOutput,
                lblScale, cmbScale,
                btnConvert, btnClear, pbConvert, lblStatus,
                lblPreviewTitle, picPreview, lblPreviewHint
            });
            lblPreviewHint.BringToFront();
        }

        private void TabCreate_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void TabCreate_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (imageExts.Contains(ext))
                    SetImageFile(file);
                else if (audioExts.Contains(ext))
                    SetAudioFile(file);
            }
        }

        private void SetImageFile(string filePath)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    Image img = Image.FromStream(ms);
                    if (picPreview.Image != null)
                        picPreview.Image.Dispose();
                    picPreview.Image = new Bitmap(img);
                }

                lblPreviewHint.Visible = false;
                txtImage.Text = filePath;

                if (!isCustomOutput && string.IsNullOrWhiteSpace(txtAudio.Text))
                    txtOutput.Text = Path.ChangeExtension(filePath, ".mp4");
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดภาพตัวอย่างได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetAudioFile(string filePath)
        {
            txtAudio.Text = filePath;
            if (!isCustomOutput)
                txtOutput.Text = Path.ChangeExtension(filePath, ".mp4");
        }

        private void BtnClear_Click(object sender, EventArgs e)
        {
            txtImage.Clear();
            txtAudio.Clear();
            txtOutput.Clear();
            cmbScale.SelectedIndex = 0;
            isCustomOutput = false;
            pbConvert.Value = 0;

            if (picPreview.Image != null)
            {
                picPreview.Image.Dispose();
                picPreview.Image = null;
            }
            lblPreviewHint.Visible = true;

            lblStatus.Text = "สถานะ: ล้างค่าเรียบร้อย พร้อมเริ่มงานใหม่";
            lblStatus.ForeColor = Color.FromArgb(20, 65, 140);
        }

        private async void BtnConvert_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtImage.Text) || string.IsNullOrWhiteSpace(txtAudio.Text) || string.IsNullOrWhiteSpace(txtOutput.Text))
            {
                MessageBox.Show("กรุณาเลือกไฟล์ภาพ ไฟล์เสียง และที่เก็บไฟล์ปลายทางให้ครบถ้วน", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string ffmpegPath = GetFfmpegPath();

            int width = 1920, height = 1080;
            switch (cmbScale.SelectedIndex)
            {
                case 1: width = 1280; height = 720; break;
                case 2: width = 854; height = 480; break;
            }

            string vfFilter = $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black";
            string audioExt = Path.GetExtension(txtAudio.Text).ToLowerInvariant();
            string audioOption = (audioExt == ".mp3" || audioExt == ".m4a" || audioExt == ".aac")
                ? "-c:a copy"
                : "-c:a aac -b:a 192k";

            string args = string.Format(
                "-y -loop 1 -framerate 1 -i \"{0}\" -i \"{1}\" -c:v libx264 -preset superfast -tune stillimage -crf 28 -vf \"{2}\" -r 25 -g 25 {3} -pix_fmt yuv420p -shortest \"{4}\"",
                txtImage.Text, txtAudio.Text, vfFilter, audioOption, txtOutput.Text);

            SetTab1Enabled(false);
            pbConvert.Value = 0;
            lblStatus.Text = "สถานะ: กำลังตรวจสอบความยาวไฟล์เสียง...";
            lblStatus.ForeColor = Color.Blue;

            try
            {
                MediaInfo audioInfo = await Task.Run(() => ProbeMediaInfo(ffmpegPath, txtAudio.Text));
                double totalSeconds = audioInfo.DurationSeconds;

                lblStatus.Text = "สถานะ: กำลังแปลงไฟล์ 0%...";

                int exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, args, totalSeconds, (percent, currentSec) =>
                {
                    this.Invoke((Action)(() =>
                    {
                        pbConvert.Value = percent;
                        if (totalSeconds > 0)
                            lblStatus.Text = $"สถานะ: กำลังแปลงไฟล์ {percent}% ({FormatDuration(currentSec)} / {FormatDuration(totalSeconds)})";
                        else
                            lblStatus.Text = $"สถานะ: กำลังแปลงไฟล์ ({FormatDuration(currentSec)})...";
                    }));
                }));

                if (exitCode == 0)
                {
                    pbConvert.Value = 100;
                    lblStatus.Text = "สถานะ: แปลงไฟล์สำเร็จเรียบร้อย! (100%)";
                    lblStatus.ForeColor = Color.Green;
                    MessageBox.Show("สร้างวิดีโอสำเร็จ!\n\nบันทึกที่: " + txtOutput.Text, "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(txtOutput.Text))
                        Process.Start("explorer.exe", $"/select,\"{txtOutput.Text}\"");
                }
                else
                {
                    lblStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการแปลงไฟล์ (รหัส: " + exitCode + ")";
                    lblStatus.ForeColor = Color.Red;
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "สถานะ: ไม่พบไฟล์ ffmpeg.exe";
                lblStatus.ForeColor = Color.Red;
                MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message + "\n\nกรุณานำไฟล์ ffmpeg.exe มาวางไว้ในโฟลเดอร์เดียวกับโปรแกรม", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetTab1Enabled(true);
            }
        }

        private void SetTab1Enabled(bool enabled)
        {
            btnConvert.Enabled = enabled;
            btnClear.Enabled = enabled;
            cmbScale.Enabled = enabled;
            btnImage.Enabled = enabled;
            btnAudio.Enabled = enabled;
            btnOutput.Enabled = enabled;
        }

        // ==========================================
        // TAB 2: รวมไฟล์วิดีโอ (Merge Videos - Auto Mode)
        // ==========================================
        private void InitTabMerge()
        {
            Label lblList = new Label()
            {
                Text = "รายการไฟล์วิดีโอ (เลือกโหมด Fast Copy / Normalize อัตโนมัติตามสเปกไฟล์):",
                Location = new Point(25, 16),
                AutoSize = true
            };

            lstMergeFiles = new ListBox()
            {
                Location = new Point(25, 48),
                Size = new Size(835, 195),
                SelectionMode = SelectionMode.MultiExtended,
                AllowDrop = true
            };
            lstMergeFiles.DragEnter += TabMerge_DragEnter;
            lstMergeFiles.DragDrop += TabMerge_DragDrop;

            btnAddVideos = new Button() { Text = "+ เพิ่มวิดีโอ", Location = new Point(875, 48), Width = 155, Height = 35 };
            btnAddVideos.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog
                {
                    Filter = "Video Files|*.mp4;*.mkv;*.avi;*.mov;*.webm|All Files|*.*",
                    Multiselect = true
                })
                {
                    if (ofd.ShowDialog() == DialogResult.OK)
                        AddVideoFiles(ofd.FileNames);
                }
            };

            btnMoveUp = new Button() { Text = "เลื่อนขึ้น ▲", Location = new Point(875, 88), Width = 155, Height = 35 };
            btnMoveUp.Click += BtnMoveUp_Click;

            btnMoveDown = new Button() { Text = "เลื่อนลง ▼", Location = new Point(875, 128), Width = 155, Height = 35 };
            btnMoveDown.Click += BtnMoveDown_Click;

            btnRemoveVideo = new Button() { Text = "ลบรายการ", Location = new Point(875, 168), Width = 155, Height = 35 };
            btnRemoveVideo.Click += BtnRemoveVideo_Click;

            btnClearVideos = new Button() { Text = "ล้างทั้งหมด", Location = new Point(875, 208), Width = 155, Height = 35 };
            btnClearVideos.Click += (s, e) => {
                lstMergeFiles.Items.Clear();
                if (!isCustomMergeOutput) txtMergeOutput.Clear();
                pbMerge.Value = 0;
                lblMergeStatus.Text = "สถานะ: ล้างรายการวิดีโอเรียบร้อย";
                lblMergeStatus.ForeColor = Color.FromArgb(15, 95, 55);
            };

            // แถวที่ 1: เลือกความละเอียด (กรณีสเปกต่างกัน)
            Label lblMergeScale = new Label()
            {
                Text = "ความละเอียด (กรณีสเปกต่างกัน):",
                Location = new Point(25, 260),
                AutoSize = true
            };
            cmbMergeScale = new ComboBox()
            {
                Location = new Point(285, 256),
                Width = 240,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbMergeScale.Items.AddRange(new object[] {
                "1080p (1920x1080)",
                "720p (1280x720)",
                "480p (854x480)"
            });
            cmbMergeScale.SelectedIndex = 0;

            // แถวที่ 2: แยกบรรทัด Destination (บันทึกที่) ให้ชัดเจน
            Label lblMergeOut = new Label()
            {
                Text = "บันทึกที่:",
                Location = new Point(25, 304),
                AutoSize = true
            };
            txtMergeOutput = new TextBox()
            {
                Location = new Point(115, 300),
                Width = 745
            };
            btnMergeOutput = new Button()
            {
                Text = "ปลายทาง...",
                Location = new Point(875, 298),
                Width = 155,
                Height = 36
            };
            btnMergeOutput.Click += (s, e) => {
                string defaultName = string.IsNullOrWhiteSpace(txtMergeOutput.Text) ? "merged_vdo.mp4" : Path.GetFileName(txtMergeOutput.Text);
                using (SaveFileDialog sfd = new SaveFileDialog { Filter = "MP4 Video|*.mp4", FileName = defaultName })
                {
                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        txtMergeOutput.Text = sfd.FileName;
                        isCustomMergeOutput = true;
                    }
                }
            };

            // แถวที่ 3: ปุ่มกดรวมไฟล์วิดีโอ
            btnMerge = new Button()
            {
                Text = "รวมไฟล์วิดีโอ (Merge MP4)",
                Location = new Point(25, 350),
                Width = 835,
                Height = 46,
                BackColor = tab2ActiveBg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold)
            };
            btnMerge.Click += BtnMerge_Click;

            btnMergeClear = new Button()
            {
                Text = "รีเซ็ตหน้าจอ",
                Location = new Point(875, 350),
                Width = 155,
                Height = 46,
                Font = new Font("Segoe UI", 13F, FontStyle.Regular)
            };
            btnMergeClear.Click += (s, e) => {
                lstMergeFiles.Items.Clear();
                txtMergeOutput.Clear();
                cmbMergeScale.SelectedIndex = 0;
                isCustomMergeOutput = false;
                pbMerge.Value = 0;
                lblMergeStatus.Text = "สถานะ: พร้อมรวมไฟล์วิดีโอ (ลากไฟล์มาวางในกล่องรายการได้)";
                lblMergeStatus.ForeColor = Color.FromArgb(15, 95, 55);
            };

            // แถวที่ 4: Progress Bar และ Status
            pbMerge = new ProgressBar()
            {
                Location = new Point(25, 410),
                Width = 1005,
                Height = 22,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            lblMergeStatus = new Label()
            {
                Text = "สถานะ: พร้อมรวมไฟล์วิดีโอ (ลากไฟล์มาวางในกล่องรายการได้)",
                Location = new Point(25, 442),
                AutoSize = true,
                ForeColor = Color.FromArgb(15, 95, 55),
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold)
            };

            tabMerge.Controls.AddRange(new Control[] {
                lblList, lstMergeFiles,
                btnAddVideos, btnMoveUp, btnMoveDown, btnRemoveVideo, btnClearVideos,
                lblMergeScale, cmbMergeScale,
                lblMergeOut, txtMergeOutput, btnMergeOutput,
                btnMerge, btnMergeClear, pbMerge, lblMergeStatus
            });
        }

        private void TabMerge_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void TabMerge_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            var validVideos = files.Where(f => videoExts.Contains(Path.GetExtension(f).ToLowerInvariant())).ToArray();
            if (validVideos.Length > 0)
                AddVideoFiles(validVideos);
        }

        private void AddVideoFiles(string[] files)
        {
            foreach (string file in files)
                lstMergeFiles.Items.Add(file);

            if (!isCustomMergeOutput && string.IsNullOrWhiteSpace(txtMergeOutput.Text) && lstMergeFiles.Items.Count > 0)
            {
                string firstFile = lstMergeFiles.Items[0].ToString();
                string dir = Path.GetDirectoryName(firstFile);
                string nameWithoutExt = Path.GetFileNameWithoutExtension(firstFile);
                txtMergeOutput.Text = Path.Combine(dir, nameWithoutExt + "_merged.mp4");
            }
        }

        private void BtnRemoveVideo_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.SelectedIndices.Count == 0) return;
            for (int i = lstMergeFiles.SelectedIndices.Count - 1; i >= 0; i--)
                lstMergeFiles.Items.RemoveAt(lstMergeFiles.SelectedIndices[i]);
        }

        private void BtnMoveUp_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.SelectedIndices.Count != 1) return;
            int idx = lstMergeFiles.SelectedIndex;
            if (idx > 0)
            {
                object item = lstMergeFiles.Items[idx];
                lstMergeFiles.Items.RemoveAt(idx);
                lstMergeFiles.Items.Insert(idx - 1, item);
                lstMergeFiles.SelectedIndex = idx - 1;
            }
        }

        private void BtnMoveDown_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.SelectedIndices.Count != 1) return;
            int idx = lstMergeFiles.SelectedIndex;
            if (idx < lstMergeFiles.Items.Count - 1)
            {
                object item = lstMergeFiles.Items[idx];
                lstMergeFiles.Items.RemoveAt(idx);
                lstMergeFiles.Items.Insert(idx + 1, item);
                lstMergeFiles.SelectedIndex = idx + 1;
            }
        }

        private async void BtnMerge_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.Items.Count < 2)
            {
                MessageBox.Show("กรุณาเลือกไฟล์วิดีโออย่างน้อย 2 ไฟล์ขึ้นไปเพื่อรวมไฟล์", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtMergeOutput.Text))
            {
                MessageBox.Show("กรุณาระบุตำแหน่งไฟล์ปลายทางที่ต้องการบันทึก", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string ffmpegPath = GetFfmpegPath();
            List<string> files = lstMergeFiles.Items.Cast<string>().ToList();

            int width = 1920, height = 1080;
            switch (cmbMergeScale.SelectedIndex)
            {
                case 1: width = 1280; height = 720; break;
                case 2: width = 854; height = 480; break;
            }

            SetTab2Enabled(false);
            pbMerge.Value = 0;
            lblMergeStatus.Text = "สถานะ: กำลังวิเคราะห์สเปกของไฟล์วิดีโอทั้งหมด...";
            lblMergeStatus.ForeColor = Color.Blue;

            string tempConcatFile = Path.Combine(Path.GetTempPath(), $"ffmpeg_concat_{Guid.NewGuid():N}.txt");
            string tempFilterFile = Path.Combine(Path.GetTempPath(), $"ffmpeg_filter_{Guid.NewGuid():N}.txt");

            try
            {
                List<MediaInfo> mediaInfos = await Task.Run(() =>
                {
                    var list = new List<MediaInfo>();
                    foreach (string f in files)
                        list.Add(ProbeMediaInfo(ffmpegPath, f));
                    return list;
                });

                double totalSeconds = mediaInfos.Sum(m => m.DurationSeconds);
                bool canFastCopy = AreSpecsCompatibleForCopy(mediaInfos);
                int exitCode = -1;

                if (canFastCopy)
                {
                    lblMergeStatus.Text = "สถานะ: สเปกไฟล์ตรงกัน -> กำลังรวมแบบ Fast Copy (0%)...";
                    StringBuilder sbList = new StringBuilder();
                    foreach (string f in files)
                    {
                        string escapedPath = f.Replace("'", "'\\''");
                        sbList.AppendLine($"file '{escapedPath}'");
                    }
                    File.WriteAllText(tempConcatFile, sbList.ToString(), new UTF8Encoding(false));

                    string copyArgs = $"-y -f concat -safe 0 -i \"{tempConcatFile}\" -c copy \"{txtMergeOutput.Text}\"";
                    exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, copyArgs, totalSeconds, (percent, currentSec) =>
                    {
                        this.Invoke((Action)(() =>
                        {
                            pbMerge.Value = percent;
                            if (totalSeconds > 0)
                                lblMergeStatus.Text = $"สถานะ: [โหมด Fast Copy] กำลังรวมไฟล์ {percent}% ({FormatDuration(currentSec)} / {FormatDuration(totalSeconds)})";
                            else
                                lblMergeStatus.Text = $"สถานะ: [โหมด Fast Copy] กำลังรวมไฟล์ ({FormatDuration(currentSec)})...";
                        }));
                    }));
                }

                if (!canFastCopy || exitCode != 0)
                {
                    pbMerge.Value = 0;
                    lblMergeStatus.Text = canFastCopy
                        ? "สถานะ: Fast Copy ไม่สำเร็จ -> สลับเป็นโหมดปรับสเปกอัตโนมัติ (0%)..."
                        : "สถานะ: สเปกไฟล์ต่างกัน -> กำลังปรับสเปกและรวมไฟล์ (0%)...";

                    StringBuilder inputArgs = new StringBuilder();
                    StringBuilder filterComplex = new StringBuilder();
                    StringBuilder concatStreams = new StringBuilder();

                    for (int i = 0; i < files.Count; i++)
                    {
                        inputArgs.Append($"-i \"{files[i]}\" ");
                        MediaInfo info = mediaInfos[i];

                        filterComplex.Append($"[{i}:v]scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black,fps=25,setsar=1,setpts=PTS-STARTPTS[v{i}];");

                        if (info.HasAudio)
                        {
                            filterComplex.Append($"[{i}:a]aresample=44100:async=1,aformat=sample_fmts=fltp:sample_rates=44100:channel_layouts=stereo,asetpts=PTS-STARTPTS[a{i}];");
                        }
                        else
                        {
                            double dur = info.DurationSeconds > 0 ? info.DurationSeconds : 1.0;
                            filterComplex.Append($"anullsrc=channel_layout=stereo:sample_rate=44100:d={dur.ToString("0.###", CultureInfo.InvariantCulture)},aformat=sample_fmts=fltp:sample_rates=44100:channel_layouts=stereo[a{i}];");
                        }

                        concatStreams.Append($"[v{i}][a{i}]");
                    }

                    filterComplex.Append($"{concatStreams}concat=n={files.Count}:v=1:a=1[outv][outa]");
                    File.WriteAllText(tempFilterFile, filterComplex.ToString(), new UTF8Encoding(false));

                    string mergeArgs = string.Format(
                        "-y {0} -filter_complex_script \"{1}\" -map \"[outv]\" -map \"[outa]\" -c:v libx264 -preset superfast -tune stillimage -crf 28 -g 25 -c:a aac -b:a 192k -pix_fmt yuv420p \"{2}\"",
                        inputArgs.ToString().Trim(), tempFilterFile, txtMergeOutput.Text);

                    exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, mergeArgs, totalSeconds, (percent, currentSec) =>
                    {
                        this.Invoke((Action)(() =>
                        {
                            pbMerge.Value = percent;
                            if (totalSeconds > 0)
                                lblMergeStatus.Text = $"สถานะ: [โหมด Normalize] กำลังรวมไฟล์ {percent}% ({FormatDuration(currentSec)} / {FormatDuration(totalSeconds)})";
                            else
                                lblMergeStatus.Text = $"สถานะ: [โหมด Normalize] กำลังรวมไฟล์ ({FormatDuration(currentSec)})...";
                        }));
                    }));
                }

                if (exitCode == 0)
                {
                    pbMerge.Value = 100;
                    string usedMode = canFastCopy ? "Fast Copy" : "Normalize";
                    lblMergeStatus.Text = $"สถานะ: รวมไฟล์วิดีโอสำเร็จ! (100% - โหมด {usedMode})";
                    lblMergeStatus.ForeColor = Color.Green;
                    MessageBox.Show($"รวมไฟล์วิดีโอ {files.Count} ไฟล์สำเร็จ! (โหมด {usedMode})\n\nบันทึกที่: {txtMergeOutput.Text}", "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(txtMergeOutput.Text))
                        Process.Start("explorer.exe", $"/select,\"{txtMergeOutput.Text}\"");
                }
                else
                {
                    lblMergeStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการรวมไฟล์ (รหัส: " + exitCode + ")";
                    lblMergeStatus.ForeColor = Color.Red;
                    MessageBox.Show("ไม่สามารถรวมไฟล์วิดีโอได้ กรุณาตรวจสอบไฟล์ต้นฉบับว่าไม่เสียหาย", "ข้อผิดพลาด", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                lblMergeStatus.Text = "สถานะ: ไม่พบไฟล์ ffmpeg.exe หรือเกิดข้อผิดพลาด";
                lblMergeStatus.ForeColor = Color.Red;
                MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message + "\n\nกรุณานำไฟล์ ffmpeg.exe มาวางไว้ในโฟลเดอร์เดียวกับโปรแกรม", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (File.Exists(tempConcatFile))
                {
                    try { File.Delete(tempConcatFile); } catch { }
                }
                if (File.Exists(tempFilterFile))
                {
                    try { File.Delete(tempFilterFile); } catch { }
                }
                SetTab2Enabled(true);
            }
        }

        private bool AreSpecsCompatibleForCopy(List<MediaInfo> infos)
        {
            if (infos == null || infos.Count < 2) return true;
            MediaInfo first = infos[0];

            if (!first.HasVideo || first.Width <= 0 || first.Height <= 0)
                return false;

            for (int i = 1; i < infos.Count; i++)
            {
                MediaInfo curr = infos[i];
                if (!curr.HasVideo) return false;
                if (curr.Width != first.Width || curr.Height != first.Height) return false;
                if (!string.Equals(curr.VideoCodec, first.VideoCodec, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(curr.PixelFormat, first.PixelFormat, StringComparison.OrdinalIgnoreCase)) return false;
                if (Math.Abs(curr.Fps - first.Fps) > 0.1) return false;

                if (curr.HasAudio != first.HasAudio) return false;
                if (first.HasAudio)
                {
                    if (!string.Equals(curr.AudioCodec, first.AudioCodec, StringComparison.OrdinalIgnoreCase)) return false;
                    if (curr.SampleRate != first.SampleRate) return false;
                    if (!string.Equals(curr.ChannelLayout, first.ChannelLayout, StringComparison.OrdinalIgnoreCase)) return false;
                }
            }
            return true;
        }

        private void SetTab2Enabled(bool enabled)
        {
            btnMerge.Enabled = enabled;
            btnMergeClear.Enabled = enabled;
            btnAddVideos.Enabled = enabled;
            btnRemoveVideo.Enabled = enabled;
            btnMoveUp.Enabled = enabled;
            btnMoveDown.Enabled = enabled;
            btnClearVideos.Enabled = enabled;
            btnMergeOutput.Enabled = enabled;
            cmbMergeScale.Enabled = enabled;
            lstMergeFiles.Enabled = enabled;
        }

        // ==========================================
        // Helper Methods สำหรับจัดการ FFmpeg & Progress
        // ==========================================
        private string GetFfmpegPath()
        {
            string localFfmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            return File.Exists(localFfmpeg) ? localFfmpeg : "ffmpeg";
        }

        private MediaInfo ProbeMediaInfo(string ffmpegPath, string filePath)
        {
            MediaInfo info = new MediaInfo { FilePath = filePath };
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = $"-i \"{filePath}\"",
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardErrorEncoding = Encoding.UTF8
            };

            string output = "";
            using (Process p = Process.Start(psi))
            {
                output = p.StandardError.ReadToEnd();
                p.WaitForExit();
            }

            Match durMatch = Regex.Match(output, @"Duration:\s*(\d{2}):(\d{2}):(\d{2}(?:\.\d+)?)");
            if (durMatch.Success)
            {
                int h = int.Parse(durMatch.Groups[1].Value);
                int m = int.Parse(durMatch.Groups[2].Value);
                double s = double.Parse(durMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                info.DurationSeconds = h * 3600 + m * 60 + s;
            }

            Match videoLineMatch = Regex.Match(output, @"Stream #\d+:\d+.*?Video:\s*(.+)");
            if (videoLineMatch.Success)
            {
                info.HasVideo = true;
                string vDetails = videoLineMatch.Groups[1].Value;

                Match codecMatch = Regex.Match(vDetails, @"^([a-zA-Z0-9_]+)");
                if (codecMatch.Success) info.VideoCodec = codecMatch.Groups[1].Value.ToLowerInvariant();

                Match pixMatch = Regex.Match(vDetails, @",\s*(yuv[a-z0-9]+|rgb[a-z0-9]+|bgra|nv12)");
                if (pixMatch.Success) info.PixelFormat = pixMatch.Groups[1].Value.ToLowerInvariant();

                Match resMatch = Regex.Match(vDetails, @",\s*(\d{2,5})x(\d{2,5})");
                if (resMatch.Success)
                {
                    info.Width = int.Parse(resMatch.Groups[1].Value);
                    info.Height = int.Parse(resMatch.Groups[2].Value);
                }

                Match fpsMatch = Regex.Match(vDetails, @"(\d+(?:\.\d+)?)\s*fps");
                if (fpsMatch.Success)
                {
                    info.Fps = double.Parse(fpsMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                }
            }

            Match audioLineMatch = Regex.Match(output, @"Stream #\d+:\d+.*?Audio:\s*(.+)");
            if (audioLineMatch.Success)
            {
                info.HasAudio = true;
                string aDetails = audioLineMatch.Groups[1].Value;

                Match aCodecMatch = Regex.Match(aDetails, @"^([a-zA-Z0-9_]+)");
                if (aCodecMatch.Success) info.AudioCodec = aCodecMatch.Groups[1].Value.ToLowerInvariant();

                Match srMatch = Regex.Match(aDetails, @"(\d+)\s*Hz");
                if (srMatch.Success) info.SampleRate = int.Parse(srMatch.Groups[1].Value);

                if (aDetails.Contains("stereo") || aDetails.Contains("2 channels"))
                    info.ChannelLayout = "stereo";
                else if (aDetails.Contains("mono") || aDetails.Contains("1 channels"))
                    info.ChannelLayout = "mono";
                else
                    info.ChannelLayout = "other";
            }

            return info;
        }

        private int RunFFmpegWithProgress(string ffmpegPath, string arguments, double totalDurationSeconds, Action<int, double> onProgress)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardErrorEncoding = Encoding.UTF8
            };

            Regex timeRegex = new Regex(@"time=(\d{2}):(\d{2}):(\d{2}(?:\.\d+)?)", RegexOptions.Compiled);

            using (Process process = new Process { StartInfo = psi })
            {
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data)) return;
                    Match m = timeRegex.Match(e.Data);
                    if (m.Success)
                    {
                        int h = int.Parse(m.Groups[1].Value);
                        int min = int.Parse(m.Groups[2].Value);
                        double sec = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                        double currentSec = h * 3600 + min * 60 + sec;

                        int percent = 0;
                        if (totalDurationSeconds > 0)
                        {
                            percent = (int)Math.Round((currentSec / totalDurationSeconds) * 100.0);
                            if (percent > 99) percent = 99;
                            if (percent < 0) percent = 0;
                        }
                        onProgress?.Invoke(percent, currentSec);
                    }
                };

                process.Start();
                process.BeginErrorReadLine();
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private string FormatDuration(double seconds)
        {
            if (seconds < 0) seconds = 0;
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
            return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
