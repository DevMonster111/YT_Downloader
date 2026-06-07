using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace YT_Downloader
{
    public partial class YT_Downloader : Form
    {
        private List<FormatItem> availableFormats = new List<FormatItem>();
        private string ytdlpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
        private CancellationTokenSource cts;
        private Process currentProcess;

        public YT_Downloader()
        {
            InitializeComponent();
            button1.Enabled = true;
        }

        // --- 1. SIZES AUR RESOLUTION FORMATS FETCH KARNA (UPDATED FOR PLAYLIST RESOLUTIONS) ---
        private async void btnFetch_Click(object sender, EventArgs e)
        {
            string url = txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Please enter URL", "Stop", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return;
            }

            if (!File.Exists(ytdlpPath))
            {
                MessageBox.Show("yt-dlp.exe not found!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            lblStatus.Text = "Status: 🔍 Fetching data please wait...";
            lblStatus.ForeColor = System.Drawing.Color.Blue;
            btnFetch.Enabled = false;
            btnDownload.Enabled = false;
            btnCancel.Enabled = false;
            cmbFormats.Items.Clear();
            availableFormats.Clear();

            // Agar playlist checked hai toh --flat-playlist use karenge taake saare items jaldi parse ho jayein
            string playlistOption = rdoPlaylist.Checked ? "--flat-playlist" : "--no-playlist";
            string arguments = $"{playlistOption} -J \"{url}\"";

            string jsonOutput = await Task.Run(() => GetProcessOutput(ytdlpPath, arguments));

            if (!string.IsNullOrEmpty(jsonOutput))
            {
                try
                {
                    JObject data = JObject.Parse(jsonOutput);
                    int totalItems = 1;
                    JArray formats = null;

                    // CHECK: Kya response ek playlist hai?
                    if (data["_type"]?.ToString() == "playlist" || data["entries"] != null)
                    {
                        JArray entries = (JArray)data["entries"];
                        totalItems = entries != null ? entries.Count : 0;

                        // --- PLAYLIST RESOLUTION OPTIONS ---

                        // 1. BEST QUALITY (Auto)
                        cmbFormats.Items.Add($"⭐ Best Available Quality (Auto) - for all {totalItems} items");
                        availableFormats.Add(new FormatItem { FormatId = "bestvideo+bestaudio/best", DisplayText = "Best Quality" });

                        // 2. 1080p Full HD
                        cmbFormats.Items.Add($"🎬 1080p Full HD (MP4/MKV) - for all {totalItems} items");
                        availableFormats.Add(new FormatItem { FormatId = "bestvideo[height<=1080]+bestaudio/best[height<=1080]", DisplayText = "1080p Full HD" });

                        // 3. 720p HD
                        cmbFormats.Items.Add($"📺 720p HD Quality (MP4/MKV) - for all {totalItems} items");
                        availableFormats.Add(new FormatItem { FormatId = "bestvideo[height<=720]+bestaudio/best[height<=720]", DisplayText = "720p HD" });

                        // 4. 480p SD
                        cmbFormats.Items.Add($"📱 480p Standard Quality (MP4) - for all {totalItems} items");
                        availableFormats.Add(new FormatItem { FormatId = "bestvideo[height<=480]+bestaudio/best[height<=480]", DisplayText = "480p SD" });

                        // 5. Pure Audio MP3
                        cmbFormats.Items.Add($"🎵 Pure Audio MP3 Track (.mp3) - for all {totalItems} items");
                        availableFormats.Add(new FormatItem { FormatId = "AUDIO_MP3", DisplayText = "Pure Audio MP3" });
                    }
                    else
                    {
                        // Single video logic jaisa pehle tha (Har available format aur size list karega)
                        formats = (JArray)data["formats"];

                        cmbFormats.Items.Add("Universal Video - Best MP4 (H.264 + Audio)");
                        availableFormats.Add(new FormatItem { FormatId = "bestvideo[vcodec^=avc1]+bestaudio[ext=m4a]/best[ext=mp4]/best", DisplayText = "Best MP4" });

                        cmbFormats.Items.Add("Pure Audio - High Quality MP3 Track (.mp3)");
                        availableFormats.Add(new FormatItem { FormatId = "AUDIO_MP3", DisplayText = "Pure Audio MP3" });

                        if (formats != null)
                        {
                            foreach (var f in formats)
                            {
                                string formatId = f["format_id"]?.ToString();
                                string ext = f["ext"]?.ToString() ?? "";
                                string vcodec = f["vcodec"]?.ToString() ?? "none";
                                string acodec = f["acodec"]?.ToString() ?? "none";
                                string resolution = f["resolution"]?.ToString() ?? f["format_note"]?.ToString() ?? "Audio";

                                double? bytes = f["filesize"]?.Value<double?>() ?? f["filesize_approx"]?.Value<double?>();
                                string sizeStr = bytes.HasValue ? $"{(bytes.Value / (1024 * 1024)):F2} MB" : "Unknown Size";

                                if (vcodec != "none")
                                {
                                    if (vcodec.StartsWith("avc1") || vcodec.StartsWith("h264") || ext == "mp4")
                                    {
                                        string type = (acodec != "none") ? "Video+Audio" : "Video Only (Auto-Merge)";
                                        string display = $"[MP4 H.264] - {resolution} ({type}) - {sizeStr}";

                                        cmbFormats.Items.Add(display);
                                        availableFormats.Add(new FormatItem { FormatId = formatId, DisplayText = display });
                                    }
                                }
                            }
                        }
                    }

                    cmbFormats.SelectedIndex = 0;
                    btnDownload.Enabled = true;

                    if (rdoPlaylist.Checked)
                    {
                        lblStatus.Text = $"Status: ✅ Playlist detected! Total {totalItems} items found.";
                        lblStatus.ForeColor = System.Drawing.Color.Green;
                        MessageBox.Show($"Playlist successfully detected, Total Items: {totalItems}\nSelect a format to download.", "Playlist Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        lblStatus.Text = "Status: ✅ Fetch completed.";
                        lblStatus.ForeColor = System.Drawing.Color.Green;
                    }
                }
                catch (Exception ex)
                {
                    lblStatus.Text = "Status: ❌ Data parsing error!";
                    lblStatus.ForeColor = System.Drawing.Color.Red;
                    MessageBox.Show("Parsing Error: " + ex.Message);
                }
            }
            else
            {
                lblStatus.Text = "Status: ❌ Video data or network parse fail!";
                lblStatus.ForeColor = System.Drawing.Color.Red;
            }

            btnFetch.Enabled = true;
        }

        // --- 2. PROGRESS BAR & SPEEDS KE SATH MULTI-MODE DOWNLOAD ---
        private async void btnDownload_Click(object sender, EventArgs e)
        {
            string url = txtUrl.Text.Trim();
            if (cmbFormats.SelectedIndex == -1) return;

            string selectedFormatId = availableFormats[cmbFormats.SelectedIndex].FormatId;
            string downloadsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            string playlistOption = rdoPlaylist.Checked ? "--yes-playlist" : "--no-playlist";

            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string ffmpegCheckPath = Path.Combine(baseDir, "ffmpeg.exe");

            if (!File.Exists(ffmpegCheckPath))
            {
                MessageBox.Show($"ffmpeg.exe not found!{baseDir}","FFmpeg Missing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string arguments = "";

            if (selectedFormatId == "AUDIO_MP3")
            {
                string outputPath = Path.Combine(downloadsFolder, "%(title)s");
                arguments = $"-f \"ba/b\" --extract-audio --audio-format mp3 --audio-quality 0 --ffmpeg-location \"{baseDir}\" {playlistOption} -o \"{outputPath}.%(ext)s\" --newline \"{url}\"";
            }
            else
            {
                string outputPath = Path.Combine(downloadsFolder, "%(title)s.%(ext)s");
                string formatArg = selectedFormatId;
                if (!rdoPlaylist.Checked && cmbFormats.SelectedIndex > 1 && cmbFormats.SelectedItem.ToString().Contains("Video Only"))
                {
                    formatArg = $"{selectedFormatId}+bestaudio[ext=m4a]/best";
                }

                arguments = $"-f \"{formatArg}\" --merge-output-format mp4 --ffmpeg-location \"{baseDir}\" {playlistOption} -o \"{outputPath}\" --newline \"{url}\"";
            }

            btnDownload.Enabled = false;
            btnFetch.Enabled = false;
            btnCancel.Enabled = true;
            progressBar.Value = 0;
            lblSpeed.Text = "Download Speed: 0 KB/s";
            lblStatus.Text = "Status: ⏳ Downloading started...";
            lblStatus.ForeColor = System.Drawing.Color.DarkOrange;

            cts = new CancellationTokenSource();

            bool success = await Task.Run(() => RunDownloadWithProgress(ytdlpPath, arguments, cts.Token));

            btnFetch.Enabled = true;
            btnCancel.Enabled = false;
            btnDownload.Enabled = true;

            if (success)
            {
                progressBar.Value = 100;
                lblSpeed.Text = "Download Speed: Done";
                lblStatus.Text = "Status: ✅ Download completed, Find in 'Downloads' folder.";
                lblStatus.ForeColor = System.Drawing.Color.Green;
                txtUrl.Clear();
            }
            else
            {
                if (cts.IsCancellationRequested)
                {
                    lblStatus.Text = "Status: 🛑 Download cancel.";
                    lblStatus.ForeColor = System.Drawing.Color.Red;
                }
                else
                {
                    lblStatus.Text = "Status: ❌ Error! Please double check ffmpeg configuration.";
                    lblStatus.ForeColor = System.Drawing.Color.Red;
                }
                progressBar.Value = 0;
                lblSpeed.Text = "Download Speed: --";
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            try
            {
                if (cts != null && !cts.IsCancellationRequested)
                {
                    lblStatus.Text = "Status: ⏳ Task terminates invoked...";
                    cts.Cancel();

                    if (currentProcess != null && !currentProcess.HasExited)
                    {
                        currentProcess.Kill();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Problem in cancellation: " + ex.Message);
            }
        }

        // --- 3. BACKGROUND DOWNLOAD LOGIC WITH PLAYLIST ITEM TRACKING ---
        private bool RunDownloadWithProgress(string exePath, string arguments, CancellationToken token)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (currentProcess = new Process { StartInfo = startInfo })
                {
                    currentProcess.Start();

                    // Regex to extract: [download] Downloading item 1 of 15
                    var playlistRegex = new Regex(@"Downloading item (\d+) of (\d+)");
                    string currentPlaylistStatus = "";

                    while (!currentProcess.StandardOutput.EndOfStream)
                    {
                        if (token.IsCancellationRequested)
                        {
                            return false;
                        }

                        string line = currentProcess.StandardOutput.ReadLine();
                        if (string.IsNullOrEmpty(line)) continue;

                        // Playlist track update check karein
                        var matchPlaylist = playlistRegex.Match(line);
                        if (matchPlaylist.Success)
                        {
                            string currentNum = matchPlaylist.Groups[1].Value;
                            string totalNum = matchPlaylist.Groups[2].Value;
                            currentPlaylistStatus = $"[{currentNum}/{totalNum}] ";
                        }

                        var matchPercent = Regex.Match(line, @"\[download\]\s+([0-9.]+)%");
                        var matchSpeed = Regex.Match(line, @"at\s+([0-9.]+[KMG]iB/s|[0-9.]+B/s)");

                        bool isExtracting = line.Contains("[ExtractAudio]") || line.Contains("[ffmpeg]") || line.Contains("[Merger]");

                        this.Invoke(new Action(() =>
                        {
                            if (isExtracting)
                            {
                                lblStatus.Text = $"Status: {currentPlaylistStatus}Processing & merging streams clean up...";
                                lblStatus.ForeColor = System.Drawing.Color.Blue;
                            }

                            if (matchPercent.Success)
                            {
                                if (double.TryParse(matchPercent.Groups[1].Value, out double percent))
                                {
                                    int val = (int)Math.Round(percent);
                                    if (val >= 0 && val <= 100)
                                    {
                                        progressBar.Value = val;
                                        lblStatus.Text = $"Status: ⚡ {currentPlaylistStatus}Downloading... ({val}%)";
                                    }
                                }
                            }

                            if (matchSpeed.Success)
                            {
                                string speedStr = matchSpeed.Groups[1].Value;
                                lblSpeed.Text = $"Download Speed: {speedStr}";
                            }
                        }));
                    }

                    currentProcess.WaitForExit();
                    return currentProcess.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private string GetProcessOutput(string exePath, string arguments)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (Process process = Process.Start(startInfo))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    return output;
                }
            }
            catch
            {
                return string.Empty;
            }
        }
        private void button1_Click(object sender, EventArgs e)
        {
            string downloadsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

            if (Directory.Exists(downloadsFolder))
            {
                // Folder open karne ke liye Process.Start ka use
                Process.Start("explorer.exe", downloadsFolder);
            }
            else
            {
                MessageBox.Show("Downloads folder not found!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void link_feedback_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string url = "https://www.linkedin.com/posts/abdul-samad-4089643b5_some-time-pass-project-especially-for-youtube-share-7463202264984453120-sMpC?utm_source=share&utm_medium=member_desktop&rcm=ACoAAGVpP0gBBL01USvFX0mhKR_eQj7tpKlST_M";

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open link: " + ex.Message);
            }
        }
    }

    public class FormatItem
    {
        public string FormatId { get; set; }
        public string DisplayText { get; set; }
    }
}