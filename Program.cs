using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
        public double Duration { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string VideoCodec { get; set; }
        public string PixelFormat { get; set; }
        public double Fps { get; set; }
        public bool HasAudio { get; set; }
        public string AudioCodec { get; set; }
        public int SampleRate { get; set; }
        public string Channels { get; set; }
    }

    public class MainForm : Form
    {
        private TabControl tabControl;

        // Tab 1 Controls: สร้างวิดีโอ (ภาพ + เสียง)
        private TextBox txtImage, txtAudio, txtOutput;
        private Button btnImage, btnAudio, btnOutput, btnConvert, btnClear;
        private ComboBox cmbScale, cmbFps;
        private Label lblStatus, lblPreviewHint;
        private ProgressBar progressBarCreate;
        private PictureBox picPreview;
        private bool isCustomOutput = false;

        // Tab 2 Controls: รวมไฟล์วิดีโอ (Merge Videos)
        private ListBox lstMergeFiles;
        private Button btnAddMerge, btnRemoveMerge, btnMoveUp, btnMoveDown, btnClearMerge, btnMerge, btnMergeOutput;
        private ComboBox cmbMergeScale, cmbMergeFps;
        private TextBox txtMergeOutput;
        private Label lblMergeStatus;
        private ProgressBar progressBarMerge;
        private bool isCustomMergeOutput = false;

        private readonly string[] imageExts = { ".jpg", ".jpeg", ".png", ".bmp" };
        private readonly string[] audioExts = { ".mp3", ".wav", ".m4a", ".aac" };
        private readonly string[] videoExts = { ".mp4", ".mkv", ".mov", ".avi", ".wmv", ".flv", ".webm" };

        // ชุดสีสำหรับแยกแต่ละ Tab ให้ชัดเจน
        private readonly Color tab1ActiveColor = Color.FromArgb(0, 102, 204);     // สีน้ำเงินเข้ม
        private readonly Color tab1InactiveColor = Color.FromArgb(204, 229, 255); // สีฟ้าอ่อน
        private readonly Color tab1BgColor = Color.FromArgb(242, 248, 255);       // สีพื้นหลังฟ้าจางๆ

        private readonly Color tab2ActiveColor = Color.FromArgb(30, 130, 76);     // สีเขียวเข้ม
        private readonly Color tab2InactiveColor = Color.FromArgb(200, 240, 215); // สีเขียวอ่อน
        private readonly Color tab2BgColor = Color.FromArgb(242, 252, 246);       // สีพื้นหลังเขียวจางๆ

        public MainForm()
        {
            this.Text = "MakeVideoApp - สร้างและรวมไฟล์วิดีโอ (FFmpeg)";
            this.Size = new Size(1080, 620);
            this.Font = new Font("Segoe UI", 13F, FontStyle.Regular);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;

            tabControl = new TabControl()
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                DrawMode = TabDrawMode.OwnerDrawFixed,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(340, 46),
                Padding = new Point(15, 6)
            };
            tabControl.DrawItem += TabControl_DrawItem;

            TabPage tabCreate = new TabPage("  1. สร้างวิดีโอ (ภาพ + เสียง)  ")
            {
                BackColor = tab1BgColor,
                Font = new Font("Segoe UI", 13F, FontStyle.Regular)
            };

            TabPage tabMerge = new TabPage("  2. รวมไฟล์วิดีโอ (Merge)  ")
            {
                BackColor = tab2BgColor,
                Font = new Font("Segoe UI", 13F, FontStyle.Regular)
            };

            InitializeCreateTab(tabCreate);
            InitializeMergeTab(tabMerge);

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
                backColor = isSelected ? tab1ActiveColor : tab1InactiveColor;
                textColor = isSelected ? Color.White : Color.FromArgb(0, 60, 130);
            }
            else
            {
                backColor = isSelected ? tab2ActiveColor : tab2InactiveColor;
                textColor = isSelected ? Color.White : Color.FromArgb(15, 80, 45);
            }

            using (SolidBrush bgBrush = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(bgBrush, e.Bounds);
            }

            if (isSelected)
            {
                Rectangle barRect = new Rectangle(e.Bounds.Left, e.Bounds.Bottom - 5, e.Bounds.Width, 5);
                using (SolidBrush barBrush = new SolidBrush(Color.Gold))
                {
                    e.Graphics.FillRectangle(barBrush, barRect);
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

        #region Tab 1: สร้างวิดีโอ (ภาพ + เสียง)

        private void InitializeCreateTab(TabPage tab)
        {
            tab.AllowDrop = true;
            tab.DragEnter += CreateTab_DragEnter;
            tab.DragDrop += CreateTab_DragDrop;

            // 1. เลือกไฟล์ภาพ
            Label lblImg = new Label() { Text = "ไฟล์ภาพ:", Location = new Point(25, 28), AutoSize = true };
            txtImage = new TextBox() { Location = new Point(155, 24), Width = 380, ReadOnly = true, AllowDrop = true, BackColor = Color.White };
            txtImage.DragEnter += CreateTab_DragEnter;
            txtImage.DragDrop += CreateTab_DragDrop;

            btnImage = new Button() { Text = "เลือกภาพ...", Location = new Point(550, 21), Width = 135, Height = 38, BackColor = Color.White };
            btnImage.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetImageFile(ofd.FileName);
            };

            // 2. เลือกไฟล์เสียง
            Label lblAud = new Label() { Text = "ไฟล์เสียง:", Location = new Point(25, 82), AutoSize = true };
            txtAudio = new TextBox() { Location = new Point(155, 78), Width = 380, ReadOnly = true, AllowDrop = true, BackColor = Color.White };
            txtAudio.DragEnter += CreateTab_DragEnter;
            txtAudio.DragDrop += CreateTab_DragDrop;

            btnAudio = new Button() { Text = "เลือกเสียง...", Location = new Point(550, 75), Width = 135, Height = 38, BackColor = Color.White };
            btnAudio.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Audio Files|*.mp3;*.wav;*.m4a;*.aac" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetAudioFile(ofd.FileName);
            };

            // 3. เลือกไฟล์ปลายทาง
            Label lblOut = new Label() { Text = "บันทึกที่:", Location = new Point(25, 136), AutoSize = true };
            txtOutput = new TextBox() { Location = new Point(155, 132), Width = 380, BackColor = Color.White };
            btnOutput = new Button() { Text = "ปลายทาง...", Location = new Point(550, 129), Width = 135, Height = 38, BackColor = Color.White };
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

            // 4. เลือกความละเอียด (Scale)
            Label lblScale = new Label() { Text = "ความละเอียด:", Location = new Point(25, 190), AutoSize = true };
            cmbScale = new ComboBox()
            {
                Location = new Point(155, 186),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbScale.Items.AddRange(new object[] {
                "1080p (1920x1080)",
                "720p (1280x720)",
                "480p (854x480)"
            });
            cmbScale.SelectedIndex = 0;

            // 5. เลือกโหมด FPS
            Label lblFps = new Label() { Text = "โหมด FPS:", Location = new Point(25, 244), AutoSize = true };
            cmbFps = new ComboBox()
            {
                Location = new Point(155, 240),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbFps.Items.AddRange(new object[] {
                "1. สำหรับ YouTube (10fps - ไฟล์เล็ก)",
                "2. มาตรฐาน (25fps)"
            });
            cmbFps.SelectedIndex = 0;

            // 6. ปุ่ม Convert และปุ่ม Clear
            btnConvert = new Button()
            {
                Text = "Convert เป็นวิดีโอ MP4",
                Location = new Point(155, 300),
                Width = 380,
                Height = 52,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                BackColor = tab1ActiveColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnConvert.FlatAppearance.BorderSize = 0;
            btnConvert.Click += BtnConvert_Click;

            btnClear = new Button()
            {
                Text = "ล้างค่า",
                Location = new Point(550, 300),
                Width = 135,
                Height = 52,
                Font = new Font("Segoe UI", 13F, FontStyle.Regular),
                BackColor = Color.White
            };
            btnClear.Click += BtnClear_Click;

            // 7. แถบความคืบหน้าและสถานะการทำงาน
            progressBarCreate = new ProgressBar()
            {
                Location = new Point(25, 375),
                Size = new Size(1000, 26),
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };

            lblStatus = new Label()
            {
                Text = "สถานะ: พร้อมทำงาน (ลากไฟล์ภาพและเสียงมาวางได้ทันที)",
                Location = new Point(25, 412),
                AutoSize = true,
                ForeColor = Color.FromArgb(0, 60, 130),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold)
            };

            // กรอบแสดงภาพตัวอย่าง (Thumbnail Preview 16:9)
            Label lblPreviewTitle = new Label() { Text = "ตัวอย่างภาพ (16:9):", Location = new Point(705, 24), AutoSize = true };

            picPreview = new PictureBox()
            {
                Location = new Point(705, 58),
                Size = new Size(320, 180),
                BackColor = Color.Black,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                AllowDrop = true
            };
            picPreview.DragEnter += CreateTab_DragEnter;
            picPreview.DragDrop += CreateTab_DragDrop;

            lblPreviewHint = new Label()
            {
                Text = "ยังไม่ได้เลือกภาพ\n(ลากภาพมาวางที่นี่ได้)",
                ForeColor = Color.LightGray,
                BackColor = Color.Black,
                Font = new Font("Segoe UI", 12F, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(310, 60),
                Location = new Point(710, 118)
            };
            lblPreviewHint.Click += (s, e) => btnImage.PerformClick();

            tab.Controls.AddRange(new Control[] {
                lblImg, txtImage, btnImage,
                lblAud, txtAudio, btnAudio,
                lblOut, txtOutput, btnOutput,
                lblScale, cmbScale,
                lblFps, cmbFps,
                btnConvert, btnClear,
                progressBarCreate, lblStatus,
                lblPreviewTitle, picPreview, lblPreviewHint
            });
            lblPreviewHint.BringToFront();
        }

        private void CreateTab_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void CreateTab_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (imageExts.Contains(ext))
                {
                    SetImageFile(file);
                }
                else if (audioExts.Contains(ext))
                {
                    SetAudioFile(file);
                }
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
                    {
                        picPreview.Image.Dispose();
                    }
                    picPreview.Image = new Bitmap(img);
                }

                lblPreviewHint.Visible = false;
                txtImage.Text = filePath;

                if (!isCustomOutput && string.IsNullOrWhiteSpace(txtAudio.Text))
                {
                    txtOutput.Text = Path.ChangeExtension(filePath, ".mp4");
                }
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
            {
                txtOutput.Text = Path.ChangeExtension(filePath, ".mp4");
            }
        }

        private void BtnClear_Click(object sender, EventArgs e)
        {
            txtImage.Clear();
            txtAudio.Clear();
            txtOutput.Clear();
            cmbScale.SelectedIndex = 0;
            cmbFps.SelectedIndex = 0;
            isCustomOutput = false;
            progressBarCreate.Value = 0;

            if (picPreview.Image != null)
            {
                picPreview.Image.Dispose();
                picPreview.Image = null;
            }
            lblPreviewHint.Visible = true;

            lblStatus.Text = "สถานะ: ล้างค่าเรียบร้อย พร้อมเริ่มงานใหม่";
            lblStatus.ForeColor = Color.FromArgb(0, 60, 130);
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
                case 1:
                    width = 1280;
                    height = 720;
                    break;
                case 2:
                    width = 854;
                    height = 480;
                    break;
            }

            int fps = (cmbFps.SelectedIndex == 1) ? 25 : 10;

            string vfFilter = $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black";

            string audioExt = Path.GetExtension(txtAudio.Text).ToLowerInvariant();
            string audioOption = (audioExt == ".mp3" || audioExt == ".m4a" || audioExt == ".aac")
                ? "-c:a copy"
                : "-c:a aac -b:a 192k";

            string args = string.Format("-y -loop 1 -framerate 1 -i \"{0}\" -i \"{1}\" -c:v libx264 -preset superfast -tune stillimage -vf \"{2}\" -r {3} -g {3} -crf 28 {4} -pix_fmt yuv420p -movflags +faststart -shortest \"{5}\"",
                txtImage.Text, txtAudio.Text, vfFilter, fps, audioOption, txtOutput.Text);

            SetCreateControlsEnabled(false);
            progressBarCreate.Value = 0;
            lblStatus.Text = "สถานะ: กำลังตรวจสอบความยาวไฟล์เสียง...";
            lblStatus.ForeColor = Color.Blue;

            try
            {
                MediaInfo audioInfo = await Task.Run(() => ProbeMediaInfo(ffmpegPath, txtAudio.Text));
                double totalDuration = audioInfo.Duration;

                lblStatus.Text = $"สถานะ: กำลังแปลงไฟล์ ({fps}fps)... 0%";

                int exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, args, totalDuration, (percent, currentSec) =>
                {
                    this.Invoke((Action)(() =>
                    {
                        progressBarCreate.Value = percent;
                        lblStatus.Text = $"สถานะ: กำลังแปลงไฟล์ ({fps}fps) {percent}% ({FormatTime(currentSec)} / {FormatTime(totalDuration)})";
                    }));
                }));

                if (exitCode == 0)
                {
                    progressBarCreate.Value = 100;
                    lblStatus.Text = "สถานะ: แปลงไฟล์สำเร็จเรียบร้อย! (100%)";
                    lblStatus.ForeColor = Color.Green;
                    MessageBox.Show("สร้างวิดีโอสำเร็จ!\n\nบันทึกที่: " + txtOutput.Text, "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(txtOutput.Text))
                    {
                        Process.Start("explorer.exe", $"/select,\"{txtOutput.Text}\"");
                    }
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
                SetCreateControlsEnabled(true);
            }
        }

        private void SetCreateControlsEnabled(bool enabled)
        {
            btnConvert.Enabled = enabled;
            btnClear.Enabled = enabled;
            cmbScale.Enabled = enabled;
            cmbFps.Enabled = enabled;
            btnImage.Enabled = enabled;
            btnAudio.Enabled = enabled;
            btnOutput.Enabled = enabled;
        }

        #endregion

        #region Tab 2: รวมไฟล์วิดีโอ (Merge Videos)

        private void InitializeMergeTab(TabPage tab)
        {
            Label lblHint = new Label()
            {
                Text = "รายการไฟล์วิดีโอที่จะรวม (ลากไฟล์มาวางได้ เลือกโหมด Fast Copy / Normalize อัตโนมัติ):",
                Location = new Point(25, 18),
                AutoSize = true
            };

            lstMergeFiles = new ListBox()
            {
                Location = new Point(25, 50),
                Size = new Size(810, 175),
                SelectionMode = SelectionMode.MultiExtended,
                HorizontalScrollbar = true,
                AllowDrop = true,
                BackColor = Color.White
            };
            lstMergeFiles.DragEnter += MergeTab_DragEnter;
            lstMergeFiles.DragDrop += MergeTab_DragDrop;

            int btnX = 855;
            btnAddMerge = new Button() { Text = "เพิ่มวิดีโอ...", Location = new Point(btnX, 50), Width = 170, Height = 36, BackColor = Color.White };
            btnAddMerge.Click += BtnAddMerge_Click;

            btnRemoveMerge = new Button() { Text = "ลบรายการที่เลือก", Location = new Point(btnX, 92), Width = 170, Height = 36, BackColor = Color.White };
            btnRemoveMerge.Click += BtnRemoveMerge_Click;

            btnMoveUp = new Button() { Text = "เลื่อนขึ้น ▲", Location = new Point(btnX, 134), Width = 82, Height = 36, BackColor = Color.White };
            btnMoveUp.Click += (s, e) => MoveListBoxItem(-1);

            btnMoveDown = new Button() { Text = "เลื่อนลง ▼", Location = new Point(btnX + 88, 134), Width = 82, Height = 36, BackColor = Color.White };
            btnMoveDown.Click += (s, e) => MoveListBoxItem(1);

            btnClearMerge = new Button() { Text = "ล้างรายการ", Location = new Point(btnX, 176), Width = 170, Height = 36, BackColor = Color.White };
            btnClearMerge.Click += BtnClearMerge_Click;

            // บรรทัดที่ 1: เลือกความละเอียด และ โหมด FPS (กรณีสเปกต่างกันต้อง Normalize)
            Label lblMergeScale = new Label() { Text = "ความละเอียด (Normalize):", Location = new Point(25, 244), AutoSize = true };
            cmbMergeScale = new ComboBox()
            {
                Location = new Point(235, 240),
                Width = 230,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbMergeScale.Items.AddRange(new object[] {
                "1080p (1920x1080)",
                "720p (1280x720)",
                "480p (854x480)"
            });
            cmbMergeScale.SelectedIndex = 0;

            Label lblMergeFps = new Label() { Text = "โหมด FPS:", Location = new Point(495, 244), AutoSize = true };
            cmbMergeFps = new ComboBox()
            {
                Location = new Point(595, 240),
                Width = 240,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbMergeFps.Items.AddRange(new object[] {
                "1. YouTube (10fps)",
                "2. มาตรฐาน (25fps)"
            });
            cmbMergeFps.SelectedIndex = 0;

            // บรรทัดที่ 2: แยกบรรทัดบันทึกที่ (Destination)
            Label lblMergeOut = new Label() { Text = "บันทึกที่:", Location = new Point(25, 294), AutoSize = true };
            txtMergeOutput = new TextBox() { Location = new Point(120, 290), Width = 715, BackColor = Color.White };
            btnMergeOutput = new Button() { Text = "ปลายทาง...", Location = new Point(855, 287), Width = 170, Height = 36, BackColor = Color.White };
            btnMergeOutput.Click += (s, e) => {
                string defaultName = string.IsNullOrWhiteSpace(txtMergeOutput.Text) ? "merged_video.mp4" : Path.GetFileName(txtMergeOutput.Text);
                using (SaveFileDialog sfd = new SaveFileDialog { Filter = "MP4 Video|*.mp4", FileName = defaultName })
                {
                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        txtMergeOutput.Text = sfd.FileName;
                        isCustomMergeOutput = true;
                    }
                }
            };

            // ปุ่มรวมไฟล์วิดีโอ
            btnMerge = new Button()
            {
                Text = "รวมไฟล์วิดีโอทั้งหมดเป็น MP4",
                Location = new Point(25, 344),
                Width = 1000,
                Height = 50,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                BackColor = tab2ActiveColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnMerge.FlatAppearance.BorderSize = 0;
            btnMerge.Click += BtnMerge_Click;

            // แถบความคืบหน้าและสถานะการทำงานของ Tab 2
            progressBarMerge = new ProgressBar()
            {
                Location = new Point(25, 408),
                Size = new Size(1000, 26),
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };

            lblMergeStatus = new Label()
            {
                Text = "สถานะ: พร้อมทำงาน (เพิ่มไฟล์วิดีโออย่างน้อย 2 ไฟล์)",
                Location = new Point(25, 444),
                AutoSize = true,
                ForeColor = Color.FromArgb(15, 80, 45),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold)
            };

            tab.Controls.AddRange(new Control[] {
                lblHint, lstMergeFiles,
                btnAddMerge, btnRemoveMerge, btnMoveUp, btnMoveDown, btnClearMerge,
                lblMergeScale, cmbMergeScale, lblMergeFps, cmbMergeFps,
                lblMergeOut, txtMergeOutput, btnMergeOutput,
                btnMerge, progressBarMerge, lblMergeStatus
            });
        }

        private void MergeTab_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void MergeTab_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            AddVideoFilesToMergeList(files);
        }

        private void BtnAddMerge_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Video Files|*.mp4;*.mkv;*.mov;*.avi;*.wmv;*.flv;*.webm|All Files|*.*",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    AddVideoFilesToMergeList(ofd.FileNames);
                }
            }
        }

        private void AddVideoFilesToMergeList(string[] files)
        {
            bool added = false;
            foreach (string file in files.OrderBy(f => f))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (videoExts.Contains(ext) && !lstMergeFiles.Items.Contains(file))
                {
                    lstMergeFiles.Items.Add(file);
                    added = true;
                }
            }

            if (added && !isCustomMergeOutput && lstMergeFiles.Items.Count > 0 && string.IsNullOrWhiteSpace(txtMergeOutput.Text))
            {
                string firstFile = lstMergeFiles.Items[0].ToString();
                string dir = Path.GetDirectoryName(firstFile);
                string nameWithoutExt = Path.GetFileNameWithoutExtension(firstFile);
                txtMergeOutput.Text = Path.Combine(dir, nameWithoutExt + "_merged.mp4");
            }
        }

        private void BtnRemoveMerge_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.SelectedIndices.Count == 0) return;

            for (int i = lstMergeFiles.SelectedIndices.Count - 1; i >= 0; i--)
            {
                lstMergeFiles.Items.RemoveAt(lstMergeFiles.SelectedIndices[i]);
            }
        }

        private void MoveListBoxItem(int direction)
        {
            if (lstMergeFiles.SelectedIndex < 0 || lstMergeFiles.SelectedItems.Count > 1) return;

            int newIndex = lstMergeFiles.SelectedIndex + direction;
            if (newIndex < 0 || newIndex >= lstMergeFiles.Items.Count) return;

            object selected = lstMergeFiles.SelectedItem;
            lstMergeFiles.Items.Remove(selected);
            lstMergeFiles.Items.Insert(newIndex, selected);
            lstMergeFiles.SetSelected(newIndex, true);
        }

        private void BtnClearMerge_Click(object sender, EventArgs e)
        {
            lstMergeFiles.Items.Clear();
            txtMergeOutput.Clear();
            cmbMergeScale.SelectedIndex = 0;
            cmbMergeFps.SelectedIndex = 0;
            isCustomMergeOutput = false;
            progressBarMerge.Value = 0;
            lblMergeStatus.Text = "สถานะ: ล้างรายการเรียบร้อย พร้อมเริ่มงานใหม่";
            lblMergeStatus.ForeColor = Color.FromArgb(15, 80, 45);
        }

        private bool AreSpecsCompatible(List<MediaInfo> infos)
        {
            if (infos.Count <= 1) return true;
            MediaInfo first = infos[0];

            for (int i = 1; i < infos.Count; i++)
            {
                MediaInfo cur = infos[i];
                if (cur.Width != first.Width || cur.Height != first.Height) return false;
                if (cur.VideoCodec != first.VideoCodec) return false;
                if (cur.PixelFormat != first.PixelFormat) return false;
                if (Math.Abs(cur.Fps - first.Fps) > 0.1) return false;
                if (cur.HasAudio != first.HasAudio) return false;

                if (first.HasAudio)
                {
                    if (cur.AudioCodec != first.AudioCodec) return false;
                    if (cur.SampleRate != first.SampleRate) return false;
                    if (cur.Channels != first.Channels) return false;
                }
            }
            return true;
        }

        private async void BtnMerge_Click(object sender, EventArgs e)
        {
            if (lstMergeFiles.Items.Count < 2)
            {
                MessageBox.Show("กรุณาเพิ่มไฟล์วิดีโออย่างน้อย 2 ไฟล์เพื่อทำการรวม", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtMergeOutput.Text))
            {
                MessageBox.Show("กรุณาระบุตำแหน่งบันทึกไฟล์ปลายทาง", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string outputFile = txtMergeOutput.Text;
            foreach (var item in lstMergeFiles.Items)
            {
                if (string.Equals(item.ToString(), outputFile, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("ชื่อไฟล์ปลายทางต้องไม่ซ้ำกับไฟล์ต้นฉบับที่นำมารวม", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            string ffmpegPath = GetFfmpegPath();

            int width = 1920, height = 1080;
            switch (cmbMergeScale.SelectedIndex)
            {
                case 1:
                    width = 1280;
                    height = 720;
                    break;
                case 2:
                    width = 854;
                    height = 480;
                    break;
            }

            int targetFps = (cmbMergeFps.SelectedIndex == 1) ? 25 : 10;

            SetMergeControlsEnabled(false);
            progressBarMerge.Value = 0;
            lblMergeStatus.Text = "สถานะ: กำลังวิเคราะห์สเปกไฟล์วิดีโอทั้งหมด...";
            lblMergeStatus.ForeColor = Color.Blue;

            List<string> inputFiles = new List<string>();
            foreach (var item in lstMergeFiles.Items)
            {
                inputFiles.Add(item.ToString());
            }

            try
            {
                List<MediaInfo> mediaInfos = await Task.Run(() =>
                {
                    List<MediaInfo> list = new List<MediaInfo>();
                    foreach (string file in inputFiles)
                    {
                        list.Add(ProbeMediaInfo(ffmpegPath, file));
                    }
                    return list;
                });

                double totalDuration = mediaInfos.Sum(m => m.Duration);
                bool canFastCopy = AreSpecsCompatible(mediaInfos);
                int exitCode = -1;
                string usedMode = "";

                if (canFastCopy)
                {
                    usedMode = "Fast Copy (สเปกตรงกัน)";
                    lblMergeStatus.Text = $"สถานะ: พบสเปกตรงกัน กำลังรวมไฟล์โหมด {usedMode}... 0%";

                    string tempListFile = Path.Combine(Path.GetTempPath(), $"ffmpeg_concat_{Guid.NewGuid():N}.txt");
                    try
                    {
                        StringBuilder listSb = new StringBuilder();
                        foreach (string file in inputFiles)
                        {
                            string escapedPath = file.Replace("'", "'\\''");
                            listSb.AppendLine($"file '{escapedPath}'");
                        }
                        File.WriteAllText(tempListFile, listSb.ToString(), new UTF8Encoding(false));

                        string copyArgs = $"-y -f concat -safe 0 -i \"{tempListFile}\" -c copy -movflags +faststart \"{outputFile}\"";
                        exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, copyArgs, totalDuration, (percent, currentSec) =>
                        {
                            this.Invoke((Action)(() =>
                            {
                                progressBarMerge.Value = percent;
                                lblMergeStatus.Text = $"สถานะ: กำลังรวมไฟล์ [{usedMode}] {percent}% ({FormatTime(currentSec)} / {FormatTime(totalDuration)})";
                            }));
                        }));
                    }
                    finally
                    {
                        if (File.Exists(tempListFile)) File.Delete(tempListFile);
                    }
                }

                if (!canFastCopy || exitCode != 0)
                {
                    usedMode = $"Normalize {width}x{height} @ {targetFps}fps";
                    this.Invoke((Action)(() =>
                    {
                        progressBarMerge.Value = 0;
                        lblMergeStatus.Text = $"สถานะ: กำลังปรับสเปกและรวมไฟล์ [{usedMode}]... 0%";
                    }));

                    string tempFilterScript = Path.Combine(Path.GetTempPath(), $"ffmpeg_filter_{Guid.NewGuid():N}.txt");
                    try
                    {
                        StringBuilder inputArgs = new StringBuilder();
                        StringBuilder filterSb = new StringBuilder();
                        StringBuilder concatInputs = new StringBuilder();

                        for (int i = 0; i < mediaInfos.Count; i++)
                        {
                            MediaInfo info = mediaInfos[i];
                            inputArgs.Append($"-i \"{info.FilePath}\" ");

                            filterSb.Append($"[{i}:v]scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black,fps={targetFps},setsar=1,setpts=PTS-STARTPTS[v{i}];");

                            if (info.HasAudio)
                            {
                                filterSb.Append($"[{i}:a]aresample=44100:async=1,aformat=sample_fmts=fltp:sample_rates=44100:channel_layouts=stereo,asetpts=PTS-STARTPTS[a{i}];");
                            }
                            else
                            {
                                double dur = info.Duration > 0 ? info.Duration : 1.0;
                                filterSb.Append($"anullsrc=channel_layout=stereo:sample_rate=44100:d={dur.ToString(System.Globalization.CultureInfo.InvariantCulture)}[a{i}];");
                            }

                            concatInputs.Append($"[v{i}][a{i}]");
                        }

                        filterSb.Append($"{concatInputs}concat=n={mediaInfos.Count}:v=1:a=1[outv][outa]");
                        File.WriteAllText(tempFilterScript, filterSb.ToString(), new UTF8Encoding(false));

                        string args = string.Format("-y {0}-filter_complex_script \"{1}\" -map \"[outv]\" -map \"[outa]\" -c:v libx264 -preset superfast -tune stillimage -crf 28 -g {2} -c:a aac -b:a 192k -pix_fmt yuv420p -movflags +faststart \"{3}\"",
                            inputArgs.ToString(), tempFilterScript, targetFps, outputFile);

                        exitCode = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, args, totalDuration, (percent, currentSec) =>
                        {
                            this.Invoke((Action)(() =>
                            {
                                progressBarMerge.Value = percent;
                                lblMergeStatus.Text = $"สถานะ: กำลังรวมไฟล์ [{usedMode}] {percent}% ({FormatTime(currentSec)} / {FormatTime(totalDuration)})";
                            }));
                        }));
                    }
                    finally
                    {
                        if (File.Exists(tempFilterScript)) File.Delete(tempFilterScript);
                    }
                }

                if (exitCode == 0)
                {
                    progressBarMerge.Value = 100;
                    lblMergeStatus.Text = $"สถานะ: รวมไฟล์วิดีโอสำเร็จ! [{usedMode}] (100%)";
                    lblMergeStatus.ForeColor = Color.Green;
                    MessageBox.Show($"รวมไฟล์วิดีโอ {inputFiles.Count} ไฟล์สำเร็จ!\nโหมดที่ใช้: {usedMode}\n\nบันทึกที่: {outputFile}", "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(outputFile))
                    {
                        Process.Start("explorer.exe", $"/select,\"{outputFile}\"");
                    }
                }
                else
                {
                    lblMergeStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการรวมไฟล์ (รหัส: " + exitCode + ")";
                    lblMergeStatus.ForeColor = Color.Red;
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
                SetMergeControlsEnabled(true);
            }
        }

        private void SetMergeControlsEnabled(bool enabled)
        {
            btnMerge.Enabled = enabled;
            btnAddMerge.Enabled = enabled;
            btnRemoveMerge.Enabled = enabled;
            btnMoveUp.Enabled = enabled;
            btnMoveDown.Enabled = enabled;
            btnClearMerge.Enabled = enabled;
            cmbMergeScale.Enabled = enabled;
            cmbMergeFps.Enabled = enabled;
            btnMergeOutput.Enabled = enabled;
        }

        #endregion

        #region Shared FFmpeg Helpers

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

            using (Process p = Process.Start(psi))
            {
                string output = p.StandardError.ReadToEnd();
                p.WaitForExit();

                Match durMatch = Regex.Match(output, @"Duration:\s*(\d{2}):(\d{2}):(\d{2}\.\d+)");
                if (durMatch.Success)
                {
                    int hours = int.Parse(durMatch.Groups[1].Value);
                    int minutes = int.Parse(durMatch.Groups[2].Value);
                    double seconds = double.Parse(durMatch.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                    info.Duration = (hours * 3600) + (minutes * 60) + seconds;
                }

                Match videoMatch = Regex.Match(output, @"Stream #\d+:\d+.*?Video:\s*([a-zA-Z0-9_]+).*?,\s*([a-zA-Z0-9_]+)(?:\([^)]+\))?,\s*(\d+)x(\d+).*?,\s*(\d+(?:\.\d+)?)\s*fps");
                if (videoMatch.Success)
                {
                    info.VideoCodec = videoMatch.Groups[1].Value.ToLowerInvariant();
                    info.PixelFormat = videoMatch.Groups[2].Value.ToLowerInvariant();
                    info.Width = int.Parse(videoMatch.Groups[3].Value);
                    info.Height = int.Parse(videoMatch.Groups[4].Value);
                    info.Fps = double.Parse(videoMatch.Groups[5].Value, System.Globalization.CultureInfo.InvariantCulture);
                }

                Match audioMatch = Regex.Match(output, @"Stream #\d+:\d+.*?Audio:\s*([a-zA-Z0-9_]+).*?,\s*(\d+)\s*Hz,\s*([^,\r\n]+)");
                if (audioMatch.Success)
                {
                    info.HasAudio = true;
                    info.AudioCodec = audioMatch.Groups[1].Value.ToLowerInvariant();
                    info.SampleRate = int.Parse(audioMatch.Groups[2].Value);
                    info.Channels = audioMatch.Groups[3].Value.Trim().ToLowerInvariant();
                }
                else
                {
                    info.HasAudio = Regex.IsMatch(output, @"Stream #\d+:\d+.*?Audio:");
                }
            }
            return info;
        }

        private string FormatTime(double totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            TimeSpan ts = TimeSpan.FromSeconds(totalSeconds);
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
            return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
        }

        private int RunFFmpegWithProgress(string ffmpegPath, string arguments, double totalDuration, Action<int, double> onProgress)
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

            using (Process process = new Process { StartInfo = psi })
            {
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data)) return;

                    Match timeMatch = Regex.Match(e.Data, @"time=(\d{2}):(\d{2}):(\d{2}\.\d+)");
                    if (timeMatch.Success && totalDuration > 0)
                    {
                        int h = int.Parse(timeMatch.Groups[1].Value);
                        int m = int.Parse(timeMatch.Groups[2].Value);
                        double s = double.Parse(timeMatch.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                        double currentSec = (h * 3600) + (m * 60) + s;

                        int percent = (int)Math.Min(99, Math.Max(0, (currentSec / totalDuration) * 100));
                        onProgress?.Invoke(percent, currentSec);
                    }
                };

                process.Start();
                process.BeginErrorReadLine();
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        #endregion

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
