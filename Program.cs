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
    public class MainForm : Form
    {
        private TabControl tabControl;

        // Tab 1 Controls (Image + Audio)
        private TextBox txtImage, txtAudio, txtOutput;
        private Button btnImage, btnAudio, btnOutput, btnConvert, btnCancel1, btnClear;
        private ComboBox cmbScale, cmbFps1;
        private PictureBox picPreview;
        private Label lblPreviewHint;
        private bool isCustomOutput = false;

        // Tab 2 Controls (Merge Videos)
        private ListBox lstVideos;
        private Button btnAddVideos, btnRemoveVideo, btnMoveUp, btnMoveDown, btnClearVideos;
        private ComboBox cmbMergeScale, cmbFps2;
        private TextBox txtMergeOutput;
        private Button btnMergeOutput, btnMerge, btnCancel2;
        private bool isCustomMergeOutput = false;

        // Shared Controls
        private ProgressBar progressBar;
        private Label lblStatus;

        // Process & Cancellation Management
        private Process currentFfmpegProcess = null;
        private bool isCancelling = false;
        private readonly object processLock = new object();

        private readonly string[] imageExts = { ".jpg", ".jpeg", ".png", ".bmp" };
        private readonly string[] audioExts = { ".mp3", ".wav", ".m4a", ".aac" };
        private readonly string[] videoExts = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm" };

        private class MediaInfo
        {
            public double Duration { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
            public string VideoCodec { get; set; } = "";
            public string PixFmt { get; set; } = "";
            public string Fps { get; set; } = "";
            public bool HasAudio { get; set; }
            public string AudioCodec { get; set; } = "";
            public string SampleRate { get; set; } = "";
            public string Channels { get; set; } = "";
        }

        public MainForm()
        {
            this.Text = "MakeVideoApp - สร้างและรวมวิดีโอ (FFmpeg)";
            this.Size = new Size(1060, 620);
            this.Font = new Font("Segoe UI", 13F, FontStyle.Regular);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormClosing += MainForm_FormClosing;

            tabControl = new TabControl()
            {
                Location = new Point(15, 12),
                Size = new Size(1015, 480),
                DrawMode = TabDrawMode.OwnerDrawFixed,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(340, 42),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold)
            };
            tabControl.DrawItem += TabControl_DrawItem;

            TabPage tab1 = new TabPage("  1. สร้างวิดีโอ (ภาพ + เสียง)  ");
            tab1.BackColor = Color.FromArgb(240, 247, 255);
            SetupTab1(tab1);

            TabPage tab2 = new TabPage("  2. รวมไฟล์วิดีโอ (Merge Videos)  ");
            tab2.BackColor = Color.FromArgb(242, 252, 245);
            SetupTab2(tab2);

            tabControl.TabPages.Add(tab1);
            tabControl.TabPages.Add(tab2);
            this.Controls.Add(tabControl);

            progressBar = new ProgressBar()
            {
                Location = new Point(15, 502),
                Size = new Size(1015, 24),
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };
            this.Controls.Add(progressBar);

            lblStatus = new Label()
            {
                Text = "สถานะ: พร้อมทำงาน (ลากไฟล์มาวางในแต่ละแท็บได้ทันที)",
                Location = new Point(15, 534),
                Size = new Size(1015, 32),
                ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold)
            };
            this.Controls.Add(lblStatus);
        }

        private void TabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            TabPage page = tabControl.TabPages[e.Index];
            bool isSelected = (e.Index == tabControl.SelectedIndex);

            Color backColor;
            Color textColor;
            Color accentColor;

            if (e.Index == 0)
            {
                backColor = isSelected ? Color.FromArgb(25, 118, 210) : Color.FromArgb(215, 232, 250);
                textColor = isSelected ? Color.White : Color.FromArgb(20, 75, 140);
                accentColor = Color.Gold;
            }
            else
            {
                backColor = isSelected ? Color.FromArgb(46, 125, 50) : Color.FromArgb(216, 242, 222);
                textColor = isSelected ? Color.White : Color.FromArgb(25, 90, 35);
                accentColor = Color.Gold;
            }

            using (SolidBrush brush = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (isSelected)
            {
                using (SolidBrush accentBrush = new SolidBrush(accentColor))
                {
                    e.Graphics.FillRectangle(accentBrush, e.Bounds.X, e.Bounds.Bottom - 5, e.Bounds.Width, 5);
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

        private void SetupTab1(TabPage tab)
        {
            tab.AllowDrop = true;
            tab.DragEnter += Tab1_DragEnter;
            tab.DragDrop += Tab1_DragDrop;

            // 1. Image File
            Label lblImg = new Label() { Text = "ไฟล์ภาพ:", Location = new Point(20, 26), AutoSize = true };
            txtImage = new TextBox() { Location = new Point(140, 22), Width = 385, ReadOnly = true, AllowDrop = true, BackColor = Color.White };
            txtImage.DragEnter += Tab1_DragEnter;
            txtImage.DragDrop += Tab1_DragDrop;

            btnImage = new Button() { Text = "เลือกภาพ...", Location = new Point(538, 19), Width = 135, Height = 38, BackColor = Color.White };
            btnImage.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetImageFile(ofd.FileName);
            };

            // 2. Audio File
            Label lblAud = new Label() { Text = "ไฟล์เสียง:", Location = new Point(20, 80), AutoSize = true };
            txtAudio = new TextBox() { Location = new Point(140, 76), Width = 385, ReadOnly = true, AllowDrop = true, BackColor = Color.White };
            txtAudio.DragEnter += Tab1_DragEnter;
            txtAudio.DragDrop += Tab1_DragDrop;

            btnAudio = new Button() { Text = "เลือกเสียง...", Location = new Point(538, 73), Width = 135, Height = 38, BackColor = Color.White };
            btnAudio.Click += (s, e) => {
                using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Audio Files|*.mp3;*.wav;*.m4a;*.aac" })
                    if (ofd.ShowDialog() == DialogResult.OK) SetAudioFile(ofd.FileName);
            };

            // 3. Output File
            Label lblOut = new Label() { Text = "บันทึกที่:", Location = new Point(20, 134), AutoSize = true };
            txtOutput = new TextBox() { Location = new Point(140, 130), Width = 385, BackColor = Color.White };
            btnOutput = new Button() { Text = "ปลายทาง...", Location = new Point(538, 127), Width = 135, Height = 38, BackColor = Color.White };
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

            // 4. Scale Dropdown
            Label lblScale = new Label() { Text = "ความละเอียด:", Location = new Point(20, 188), AutoSize = true };
            cmbScale = new ComboBox()
            {
                Location = new Point(140, 184),
                Width = 385,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbScale.Items.AddRange(new object[] {
                "1080p (1920x1080)",
                "720p (1280x720)",
                "480p (854x480)"
            });
            cmbScale.SelectedIndex = 0;

            // 5. FPS Mode Dropdown
            Label lblFps = new Label() { Text = "โหมด FPS:", Location = new Point(20, 242), AutoSize = true };
            cmbFps1 = new ComboBox()
            {
                Location = new Point(140, 238),
                Width = 385,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbFps1.Items.AddRange(new object[] {
                "1. สำหรับ YouTube (10fps - ไฟล์เล็ก/ตัดต่อง่าย)",
                "2. มาตรฐาน (25fps)"
            });
            cmbFps1.SelectedIndex = 0;

            // 6. Action Buttons (Convert, Cancel, Clear)
            btnConvert = new Button()
            {
                Text = "สร้างวิดีโอ MP4",
                Location = new Point(140, 305),
                Width = 255,
                Height = 52,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 118, 210),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnConvert.Click += BtnConvert_Click;

            btnCancel1 = new Button()
            {
                Text = "ยกเลิก",
                Location = new Point(405, 305),
                Width = 120,
                Height = 52,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                BackColor = Color.FromArgb(211, 47, 47),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            btnCancel1.Click += BtnCancel_Click;

            btnClear = new Button()
            {
                Text = "ล้างค่า",
                Location = new Point(538, 305),
                Width = 135,
                Height = 52,
                BackColor = Color.White
            };
            btnClear.Click += BtnClear_Click;

            // Thumbnail Preview (16:9)
            Label lblPreviewTitle = new Label() { Text = "ตัวอย่างภาพ (16:9):", Location = new Point(695, 22), AutoSize = true };
            picPreview = new PictureBox()
            {
                Location = new Point(695, 56),
                Size = new Size(295, 166),
                BackColor = Color.Black,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                AllowDrop = true
            };
            picPreview.DragEnter += Tab1_DragEnter;
            picPreview.DragDrop += Tab1_DragDrop;

            lblPreviewHint = new Label()
            {
                Text = "ยังไม่ได้เลือกภาพ\n(ลากภาพมาวางที่นี่ได้)",
                ForeColor = Color.LightGray,
                BackColor = Color.Black,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(285, 56),
                Location = new Point(700, 110)
            };
            lblPreviewHint.Click += (s, e) => btnImage.PerformClick();

            tab.Controls.AddRange(new Control[] {
                lblImg, txtImage, btnImage,
                lblAud, txtAudio, btnAudio,
                lblOut, txtOutput, btnOutput,
                lblScale, cmbScale,
                lblFps, cmbFps1,
                btnConvert, btnCancel1, btnClear,
                lblPreviewTitle, picPreview, lblPreviewHint
            });
            lblPreviewHint.BringToFront();
        }

        private void SetupTab2(TabPage tab)
        {
            tab.AllowDrop = true;
            tab.DragEnter += Tab2_DragEnter;
            tab.DragDrop += Tab2_DragDrop;

            Label lblList = new Label()
            {
                Text = "รายการไฟล์วิดีโอที่จะรวม (ลากไฟล์มาวางได้หลายไฟล์พร้อมกัน):",
                Location = new Point(20, 14),
                AutoSize = true
            };

            lstVideos = new ListBox()
            {
                Location = new Point(20, 44),
                Size = new Size(805, 195),
                SelectionMode = SelectionMode.MultiExtended,
                AllowDrop = true,
                HorizontalScrollbar = true,
                BackColor = Color.White
            };
            lstVideos.DragEnter += Tab2_DragEnter;
            lstVideos.DragDrop += Tab2_DragDrop;

            // Side Management Buttons
            btnAddVideos = new Button() { Text = "+ เพิ่มไฟล์...", Location = new Point(840, 44), Width = 150, Height = 36, BackColor = Color.White };
            btnAddVideos.Click += BtnAddVideos_Click;

            btnRemoveVideo = new Button() { Text = "- ลบที่เลือก", Location = new Point(840, 84), Width = 150, Height = 36, BackColor = Color.White };
            btnRemoveVideo.Click += BtnRemoveVideo_Click;

            btnMoveUp = new Button() { Text = "เลื่อนขึ้น", Location = new Point(840, 124), Width = 150, Height = 36, BackColor = Color.White };
            btnMoveUp.Click += (s, e) => MoveListBoxItem(-1);

            btnMoveDown = new Button() { Text = "เลื่อนลง", Location = new Point(840, 164), Width = 150, Height = 36, BackColor = Color.White };
            btnMoveDown.Click += (s, e) => MoveListBoxItem(1);

            btnClearVideos = new Button() { Text = "ล้างรายการ", Location = new Point(840, 204), Width = 150, Height = 36, BackColor = Color.White };
            btnClearVideos.Click += (s, e) => {
                lstVideos.Items.Clear();
                txtMergeOutput.Clear();
                isCustomMergeOutput = false;
                lblStatus.Text = "สถานะ: ล้างรายการวิดีโอเรียบร้อย";
                lblStatus.ForeColor = Color.DimGray;
            };

            // Row 1: Scale and FPS Options
            Label lblMergeScale = new Label() { Text = "ขนาดภาพ:", Location = new Point(20, 255), AutoSize = true };
            cmbMergeScale = new ComboBox()
            {
                Location = new Point(115, 251),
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

            Label lblMergeFps = new Label() { Text = "โหมด FPS:", Location = new Point(365, 255), AutoSize = true };
            cmbFps2 = new ComboBox()
            {
                Location = new Point(465, 251),
                Width = 360,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbFps2.Items.AddRange(new object[] {
                "1. สำหรับ YouTube (10fps - ไฟล์เล็ก/ตัดต่อง่าย)",
                "2. มาตรฐาน (25fps)"
            });
            cmbFps2.SelectedIndex = 0;

            // Row 2: Separate Destination Line
            Label lblMergeOut = new Label() { Text = "บันทึกที่:", Location = new Point(20, 307), AutoSize = true };
            txtMergeOutput = new TextBox() { Location = new Point(115, 303), Width = 710, BackColor = Color.White };
            btnMergeOutput = new Button() { Text = "ปลายทาง...", Location = new Point(840, 300), Width = 150, Height = 38, BackColor = Color.White };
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

            // Row 3: Merge & Cancel Buttons
            btnMerge = new Button()
            {
                Text = "รวมไฟล์วิดีโอทั้งหมด (Merge Auto)",
                Location = new Point(115, 358),
                Width = 710,
                Height = 52,
                Font = new Font("Segoe UI", 14.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(46, 125, 50),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnMerge.Click += BtnMerge_Click;

            btnCancel2 = new Button()
            {
                Text = "ยกเลิก",
                Location = new Point(840, 358),
                Width = 150,
                Height = 52,
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(211, 47, 47),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            btnCancel2.Click += BtnCancel_Click;

            tab.Controls.AddRange(new Control[] {
                lblList, lstVideos,
                btnAddVideos, btnRemoveVideo, btnMoveUp, btnMoveDown, btnClearVideos,
                lblMergeScale, cmbMergeScale, lblMergeFps, cmbFps2,
                lblMergeOut, txtMergeOutput, btnMergeOutput,
                btnMerge, btnCancel2
            });
        }

        // ==================== Cancellation & Window Closing ====================

        private void BtnCancel_Click(object sender, EventArgs e)
        {
            isCancelling = true;
            lblStatus.Text = "สถานะ: กำลังยกเลิกการทำงาน กรุณารอสักครู่...";
            lblStatus.ForeColor = Color.DarkOrange;
            KillCurrentFfmpegProcess();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            bool isRunning = false;
            lock (processLock)
            {
                isRunning = (currentFfmpegProcess != null && !currentFfmpegProcess.HasExited);
            }

            if (isRunning)
            {
                DialogResult result = MessageBox.Show(
                    "โปรแกรมกำลังประมวลผลวิดีโออยู่ ต้องการยกเลิกและปิดโปรแกรมทันทีหรือไม่?",
                    "ยืนยันการปิดโปรแกรม",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (result == DialogResult.No)
                {
                    e.Cancel = true;
                    return;
                }

                isCancelling = true;
                KillCurrentFfmpegProcess();
            }
        }

        private void KillCurrentFfmpegProcess()
        {
            lock (processLock)
            {
                if (currentFfmpegProcess != null)
                {
                    try
                    {
                        if (!currentFfmpegProcess.HasExited)
                        {
                            currentFfmpegProcess.Kill(true);
                        }
                    }
                    catch
                    {
                        try { currentFfmpegProcess.Kill(); } catch { }
                    }
                }
            }
        }

        private void TryDeleteIncompleteFile(string filePath)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch { }
        }

        // ==================== Tab 1 Logic ====================

        private void Tab1_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void Tab1_DragDrop(object sender, DragEventArgs e)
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
            cmbFps1.SelectedIndex = 0;
            isCustomOutput = false;
            progressBar.Value = 0;

            if (picPreview.Image != null)
            {
                picPreview.Image.Dispose();
                picPreview.Image = null;
            }
            lblPreviewHint.Visible = true;

            lblStatus.Text = "สถานะ: ล้างค่าเรียบร้อย พร้อมเริ่มงานใหม่";
            lblStatus.ForeColor = Color.DimGray;
        }

        private async void BtnConvert_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtImage.Text) || string.IsNullOrWhiteSpace(txtAudio.Text) || string.IsNullOrWhiteSpace(txtOutput.Text))
            {
                MessageBox.Show("กรุณาเลือกไฟล์ภาพ ไฟล์เสียง และที่เก็บไฟล์ปลายทางให้ครบถ้วน", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string ffmpegPath = GetFfmpegPath();
            string ffprobePath = GetFfprobePath();

            int width = 1920, height = 1080;
            if (cmbScale.SelectedIndex == 1) { width = 1280; height = 720; }
            else if (cmbScale.SelectedIndex == 2) { width = 854; height = 480; }

            bool isStandard25Fps = (cmbFps1.SelectedIndex == 1);
            int targetFps = isStandard25Fps ? 25 : 10;
            int gopSize = isStandard25Fps ? 50 : 50; // Keyframe every 2s (25fps) or 5s (10fps)

            // Check if audio can be stream-copied directly (.mp3, .m4a, .aac) to keep file size minimal
            string audioExt = Path.GetExtension(txtAudio.Text).ToLowerInvariant();
            bool canCopyAudio = (audioExt == ".mp3" || audioExt == ".m4a" || audioExt == ".aac");
            string audioCodecArgs = canCopyAudio ? "-c:a copy" : "-c:a aac -b:a 96k";

            SetControlsEnabled(false);
            isCancelling = false;
            progressBar.Value = 0;
            lblStatus.Text = "สถานะ: กำลังตรวจสอบความยาวเสียงที่แท้จริง (ffprobe)...";
            lblStatus.ForeColor = Color.Blue;

            try
            {
                // Fetch exact duration via ffprobe (with ffmpeg fallback) to prevent Win11 26H2 duration bug
                double exactDuration = await Task.Run(() => GetExactDuration(ffprobePath, ffmpegPath, txtAudio.Text));

                string vfFilter = $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black,setsar=1";
                string durationArg = exactDuration > 0
                    ? $"-t {exactDuration.ToString("0.###", CultureInfo.InvariantCulture)}"
                    : "-shortest";

                string args = string.Format(
                    "-y -loop 1 -framerate {0} -i \"{1}\" -i \"{2}\" -c:v libx264 -preset superfast -tune stillimage -vf \"{3}\" -g {4} -bf 0 -crf 28 -pix_fmt yuv420p {5} -movflags +faststart {6} \"{7}\"",
                    targetFps, txtImage.Text, txtAudio.Text, vfFilter, gopSize, audioCodecArgs, durationArg, txtOutput.Text);

                lblStatus.Text = $"สถานะ: กำลังแปลงไฟล์ ({targetFps}fps)... 0%";
                var result = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, args, exactDuration, (percent, currentSec) =>
                {
                    if (!isCancelling)
                    {
                        UpdateProgressUI(percent, currentSec, exactDuration, $"กำลังแปลงไฟล์ ({targetFps}fps)");
                    }
                }));

                if (isCancelling)
                {
                    TryDeleteIncompleteFile(txtOutput.Text);
                    progressBar.Value = 0;
                    lblStatus.Text = "สถานะ: ยกเลิกการแปลงไฟล์แล้ว";
                    lblStatus.ForeColor = Color.DarkOrange;
                    return;
                }

                if (result.ExitCode == 0)
                {
                    progressBar.Value = 100;
                    lblStatus.Text = "สถานะ: แปลงไฟล์สำเร็จเรียบร้อย! (100%)";
                    lblStatus.ForeColor = Color.Green;
                    MessageBox.Show("สร้างวิดีโอสำเร็จ!\n\nบันทึกที่: " + txtOutput.Text, "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(txtOutput.Text))
                        Process.Start("explorer.exe", $"/select,\"{txtOutput.Text}\"");
                }
                else
                {
                    lblStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการแปลงไฟล์ (รหัส: " + result.ExitCode + ")";
                    lblStatus.ForeColor = Color.Red;
                    MessageBox.Show("FFmpeg เกิดข้อผิดพลาด:\n\n" + GetLastLines(result.ErrorOutput, 12), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                if (!isCancelling)
                {
                    lblStatus.Text = "สถานะ: ไม่พบไฟล์ ffmpeg.exe";
                    lblStatus.ForeColor = Color.Red;
                    MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message + "\n\nกรุณานำไฟล์ ffmpeg.exe มาวางไว้ในโฟลเดอร์เดียวกับโปรแกรม", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                SetControlsEnabled(true);
            }
        }

        // ==================== Tab 2 Logic (Merge Videos Auto Mode) ====================

        private void Tab2_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void Tab2_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            Array.Sort(files);
            AddVideoFilesToList(files);
        }

        private void BtnAddVideos_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Video Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm|All Files|*.*",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                    AddVideoFilesToList(ofd.FileNames);
            }
        }

        private void AddVideoFilesToList(string[] files)
        {
            int added = 0;
            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (videoExts.Contains(ext))
                {
                    lstVideos.Items.Add(file);
                    added++;
                }
            }

            if (added > 0 && !isCustomMergeOutput && string.IsNullOrWhiteSpace(txtMergeOutput.Text))
            {
                string firstFile = lstVideos.Items[0].ToString();
                string dir = Path.GetDirectoryName(firstFile);
                string name = Path.GetFileNameWithoutExtension(firstFile);
                txtMergeOutput.Text = Path.Combine(dir, name + "_merged.mp4");
            }
        }

        private void BtnRemoveVideo_Click(object sender, EventArgs e)
        {
            if (lstVideos.SelectedItems.Count == 0) return;
            for (int i = lstVideos.SelectedIndices.Count - 1; i >= 0; i--)
                lstVideos.Items.RemoveAt(lstVideos.SelectedIndices[i]);
        }

        private void MoveListBoxItem(int direction)
        {
            if (lstVideos.SelectedItem == null || lstVideos.SelectedIndices.Count != 1) return;
            int index = lstVideos.SelectedIndex;
            int newIndex = index + direction;
            if (newIndex < 0 || newIndex >= lstVideos.Items.Count) return;

            object item = lstVideos.SelectedItem;
            lstVideos.Items.RemoveAt(index);
            lstVideos.Items.Insert(newIndex, item);
            lstVideos.SetSelected(newIndex, true);
        }

        private async void BtnMerge_Click(object sender, EventArgs e)
        {
            if (lstVideos.Items.Count < 2)
            {
                MessageBox.Show("กรุณาเพิ่มไฟล์วิดีโออย่างน้อย 2 ไฟล์ขึ้นไป", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtMergeOutput.Text))
            {
                MessageBox.Show("กรุณาระบุตำแหน่งบันทึกไฟล์วิดีโอปลายทาง", "แจ้งเตือน", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string ffmpegPath = GetFfmpegPath();
            string ffprobePath = GetFfprobePath();

            int width = 1920, height = 1080;
            if (cmbMergeScale.SelectedIndex == 1) { width = 1280; height = 720; }
            else if (cmbMergeScale.SelectedIndex == 2) { width = 854; height = 480; }

            int targetFps = (cmbFps2.SelectedIndex == 1) ? 25 : 10;
            int gopSize = 50;

            List<string> videoFiles = lstVideos.Items.Cast<string>().ToList();

            SetControlsEnabled(false);
            isCancelling = false;
            progressBar.Value = 0;
            lblStatus.Text = "สถานะ: กำลังตรวจสอบสเปกไฟล์วิดีโอทั้งหมด...";
            lblStatus.ForeColor = Color.DarkGreen;

            string tempListFile = Path.Combine(Path.GetTempPath(), $"ffmpeg_concat_{Guid.NewGuid():N}.txt");

            try
            {
                List<MediaInfo> infos = await Task.Run(() =>
                {
                    List<MediaInfo> list = new List<MediaInfo>();
                    foreach (string file in videoFiles)
                    {
                        MediaInfo mi = ProbeMediaInfo(ffmpegPath, file);
                        double exactDur = GetExactDuration(ffprobePath, ffmpegPath, file);
                        if (exactDur > 0) mi.Duration = exactDur;
                        list.Add(mi);
                    }
                    return list;
                });

                double totalDuration = infos.Sum(x => x.Duration);
                bool canFastCopy = CanUseFastCopy(infos);

                int exitCode = -1;
                string lastErrorLog = "";

                // 1. Try Fast Copy if specs match
                if (canFastCopy && !isCancelling)
                {
                    lblStatus.Text = "สถานะ: สเปกตรงกัน -> กำลังรวมไฟล์ด้วยโหมด Fast Copy (0%)...";
                    using (StreamWriter sw = new StreamWriter(tempListFile, false, new UTF8Encoding(false)))
                    {
                        foreach (string file in videoFiles)
                        {
                            string safePath = file.Replace("'", "'\\''");
                            sw.WriteLine($"file '{safePath}'");
                        }
                    }

                    string copyArgs = $"-y -f concat -safe 0 -i \"{tempListFile}\" -c copy -movflags +faststart \"{txtMergeOutput.Text}\"";
                    var copyResult = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, copyArgs, totalDuration, (percent, currentSec) =>
                    {
                        if (!isCancelling)
                            UpdateProgressUI(percent, currentSec, totalDuration, "รวมไฟล์ (โหมด Fast Copy)");
                    }));

                    exitCode = copyResult.ExitCode;
                    lastErrorLog = copyResult.ErrorOutput;
                }

                // 2. Use Normalize Mode if specs differ or Fast Copy failed (and not cancelled)
                if (exitCode != 0 && !isCancelling)
                {
                    progressBar.Value = 0;
                    string reasonText = canFastCopy ? "Fast Copy ไม่รองรับโครงสร้างไฟล์" : "ตรวจพบสเปกต่างกัน";
                    lblStatus.Text = $"สถานะ: {reasonText} -> กำลังปรับสเปกและรวมไฟล์ ({targetFps}fps) (0%)...";

                    StringBuilder inputArgs = new StringBuilder();
                    StringBuilder filterComplex = new StringBuilder();
                    StringBuilder concatInputs = new StringBuilder();

                    for (int i = 0; i < videoFiles.Count; i++)
                    {
                        inputArgs.Append($"-i \"{videoFiles[i]}\" ");
                        filterComplex.Append($"[{i}:v]scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:black,fps={targetFps},setsar=1,format=yuv420p[v{i}];");

                        if (infos[i].HasAudio)
                        {
                            filterComplex.Append($"[{i}:a]aresample=44100:async=1,aformat=sample_fmts=fltp:sample_rates=44100:channel_layouts=stereo,asetpts=PTS-STARTPTS[a{i}];");
                        }
                        else
                        {
                            double dur = infos[i].Duration > 0 ? infos[i].Duration : 1.0;
                            filterComplex.Append($"anullsrc=channel_layout=stereo:sample_rate=44100:d={dur.ToString("0.###", CultureInfo.InvariantCulture)}[a{i}];");
                        }

                        concatInputs.Append($"[v{i}][a{i}]");
                    }

                    filterComplex.Append($"{concatInputs}concat=n={videoFiles.Count}:v=1:a=1[outv][outa]");

                    string normArgs = $"-y {inputArgs}-filter_complex \"{filterComplex}\" -map \"[outv]\" -map \"[outa]\" -c:v libx264 -preset superfast -tune stillimage -crf 28 -g {gopSize} -bf 0 -c:a aac -b:a 96k -pix_fmt yuv420p -movflags +faststart \"{txtMergeOutput.Text}\"";

                    var normResult = await Task.Run(() => RunFFmpegWithProgress(ffmpegPath, normArgs, totalDuration, (percent, currentSec) =>
                    {
                        if (!isCancelling)
                            UpdateProgressUI(percent, currentSec, totalDuration, $"รวมไฟล์ (โหมด Normalize {targetFps}fps)");
                    }));

                    exitCode = normResult.ExitCode;
                    lastErrorLog = normResult.ErrorOutput;
                }

                if (isCancelling)
                {
                    TryDeleteIncompleteFile(txtMergeOutput.Text);
                    progressBar.Value = 0;
                    lblStatus.Text = "สถานะ: ยกเลิกการรวมไฟล์วิดีโอแล้ว";
                    lblStatus.ForeColor = Color.DarkOrange;
                    return;
                }

                if (exitCode == 0)
                {
                    progressBar.Value = 100;
                    string modeUsed = canFastCopy ? "Fast Copy (สเปกตรงกัน)" : $"Normalize ({width}x{height} @ {targetFps}fps)";
                    lblStatus.Text = $"สถานะ: รวมไฟล์วิดีโอสำเร็จ! [{modeUsed}] (100%)";
                    lblStatus.ForeColor = Color.Green;
                    MessageBox.Show($"รวมไฟล์วิดีโอทั้งหมด {videoFiles.Count} ไฟล์สำเร็จ!\nโหมดที่ใช้: {modeUsed}\n\nบันทึกที่: {txtMergeOutput.Text}", "สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (File.Exists(txtMergeOutput.Text))
                        Process.Start("explorer.exe", $"/select,\"{txtMergeOutput.Text}\"");
                }
                else
                {
                    lblStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการรวมไฟล์ (รหัส: " + exitCode + ")";
                    lblStatus.ForeColor = Color.Red;
                    MessageBox.Show("ไม่สามารถรวมไฟล์วิดีโอได้ (รหัส: " + exitCode + ")\n\nรายละเอียดจาก FFmpeg:\n" + GetLastLines(lastErrorLog, 12), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                if (!isCancelling)
                {
                    lblStatus.Text = "สถานะ: เกิดข้อผิดพลาดในการทำงาน";
                    lblStatus.ForeColor = Color.Red;
                    MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (File.Exists(tempListFile)) { try { File.Delete(tempListFile); } catch { } }
                SetControlsEnabled(true);
            }
        }

        // ==================== Media Inspection & FFmpeg Runner ====================

        private double GetExactDuration(string ffprobePath, string ffmpegPath, string filePath)
        {
            // 1. Primary: Use ffprobe for exact duration (prevents Win11 26H2 extra frame bug)
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = ffprobePath,
                    Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{filePath}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (Process proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd().Trim();
                    proc.WaitForExit();
                    if (double.TryParse(stdout, NumberStyles.Any, CultureInfo.InvariantCulture, out double dur) && dur > 0)
                    {
                        return dur;
                    }
                }
            }
            catch { }

            // 2. Fallback: Parse duration from ffmpeg stderr if ffprobe is unavailable
            MediaInfo info = ProbeMediaInfo(ffmpegPath, filePath);
            return info.Duration;
        }

        private bool CanUseFastCopy(List<MediaInfo> infos)
        {
            if (infos.Count < 2) return true;
            MediaInfo first = infos[0];
            if (first.Width == 0 || first.Height == 0) return false;

            for (int i = 1; i < infos.Count; i++)
            {
                MediaInfo cur = infos[i];
                if (cur.Width != first.Width || cur.Height != first.Height) return false;
                if (!string.Equals(cur.VideoCodec, first.VideoCodec, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(cur.PixFmt, first.PixFmt, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(cur.Fps, first.Fps, StringComparison.OrdinalIgnoreCase)) return false;
                if (cur.HasAudio != first.HasAudio) return false;
                if (first.HasAudio)
                {
                    if (!string.Equals(cur.AudioCodec, first.AudioCodec, StringComparison.OrdinalIgnoreCase)) return false;
                    if (!string.Equals(cur.SampleRate, first.SampleRate, StringComparison.OrdinalIgnoreCase)) return false;
                    if (!string.Equals(cur.Channels, first.Channels, StringComparison.OrdinalIgnoreCase)) return false;
                }
            }
            return true;
        }

        private MediaInfo ProbeMediaInfo(string ffmpegPath, string filePath)
        {
            MediaInfo info = new MediaInfo();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = $"-i \"{filePath}\"",
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (Process proc = Process.Start(psi))
                {
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();

                    Match durMatch = Regex.Match(stderr, @"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
                    if (durMatch.Success)
                    {
                        double h = double.Parse(durMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                        double m = double.Parse(durMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                        double s = double.Parse(durMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                        info.Duration = (h * 3600) + (m * 60) + s;
                    }

                    Match vidMatch = Regex.Match(stderr, @"Stream #\d+:\d+.*?Video:\s*([^\s,]+),\s*([^\s,(]+)[^,]*,\s*(\d+)x(\d+).*?,\s*([\d.]+)\s*fps");
                    if (vidMatch.Success)
                    {
                        info.VideoCodec = vidMatch.Groups[1].Value;
                        info.PixFmt = vidMatch.Groups[2].Value;
                        info.Width = int.Parse(vidMatch.Groups[3].Value);
                        info.Height = int.Parse(vidMatch.Groups[4].Value);
                        info.Fps = vidMatch.Groups[5].Value;
                    }

                    Match audMatch = Regex.Match(stderr, @"Stream #\d+:\d+.*?Audio:\s*([^\s,]+),\s*(\d+)\s*Hz,\s*([^,]+)");
                    if (audMatch.Success)
                    {
                        info.HasAudio = true;
                        info.AudioCodec = audMatch.Groups[1].Value;
                        info.SampleRate = audMatch.Groups[2].Value;
                        info.Channels = audMatch.Groups[3].Value.Trim();
                    }
                    else if (Regex.IsMatch(stderr, @"Stream #\d+:\d+.*?Audio:"))
                    {
                        info.HasAudio = true;
                    }
                }
            }
            catch { }
            return info;
        }

        private (int ExitCode, string ErrorOutput) RunFFmpegWithProgress(string ffmpegPath, string arguments, double totalDuration, Action<int, double> onProgress)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            StringBuilder stderrLog = new StringBuilder();
            Process process = new Process { StartInfo = psi };

            lock (processLock)
            {
                currentFfmpegProcess = process;
            }

            try
            {
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data)) return;
                    stderrLog.AppendLine(e.Data);

                    if (totalDuration > 0 && !isCancelling)
                    {
                        Match m = Regex.Match(e.Data, @"time=(\d+):(\d+):(\d+(?:\.\d+)?)");
                        if (m.Success)
                        {
                            double h = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                            double min = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                            double sec = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                            double currentSeconds = (h * 3600) + (min * 60) + sec;

                            int percent = (int)Math.Min(99, Math.Round((currentSeconds / totalDuration) * 100));
                            onProgress?.Invoke(percent, currentSeconds);
                        }
                    }
                };

                process.Start();
                process.BeginErrorReadLine();
                process.WaitForExit();
                return (process.ExitCode, stderrLog.ToString());
            }
            finally
            {
                lock (processLock)
                {
                    currentFfmpegProcess = null;
                }
                process.Dispose();
            }
        }

        private void UpdateProgressUI(int percent, double currentSec, double totalSec, string actionText)
        {
            if (this.IsDisposed || isCancelling) return;
            if (this.InvokeRequired)
            {
                try { this.BeginInvoke(new Action(() => UpdateProgressUI(percent, currentSec, totalSec, actionText))); } catch { }
                return;
            }

            progressBar.Value = Math.Max(0, Math.Min(100, percent));
            string curStr = TimeSpan.FromSeconds(Math.Min(currentSec, totalSec)).ToString(@"mm\:ss");
            string totStr = TimeSpan.FromSeconds(totalSec).ToString(@"mm\:ss");
            lblStatus.Text = $"สถานะ: {actionText}... {percent}% ({curStr} / {totStr})";
        }

        private string GetLastLines(string text, int lineCount)
        {
            if (string.IsNullOrWhiteSpace(text)) return "ไม่มีข้อความแจ้งเตือนจาก FFmpeg";
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - lineCount)));
        }

        private string GetFfmpegPath()
        {
            string localFfmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            return File.Exists(localFfmpeg) ? localFfmpeg : "ffmpeg";
        }

        private string GetFfprobePath()
        {
            string localFfprobe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffprobe.exe");
            return File.Exists(localFfprobe) ? localFfprobe : "ffprobe";
        }

        private void SetControlsEnabled(bool enabled)
        {
            // Tab 1
            btnConvert.Enabled = enabled;
            btnClear.Enabled = enabled;
            btnImage.Enabled = enabled;
            btnAudio.Enabled = enabled;
            btnOutput.Enabled = enabled;
            cmbScale.Enabled = enabled;
            cmbFps1.Enabled = enabled;
            btnCancel1.Enabled = !enabled;

            // Tab 2
            btnMerge.Enabled = enabled;
            btnAddVideos.Enabled = enabled;
            btnRemoveVideo.Enabled = enabled;
            btnMoveUp.Enabled = enabled;
            btnMoveDown.Enabled = enabled;
            btnClearVideos.Enabled = enabled;
            btnMergeOutput.Enabled = enabled;
            cmbMergeScale.Enabled = enabled;
            cmbFps2.Enabled = enabled;
            btnCancel2.Enabled = !enabled;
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
