using System.Drawing.Drawing2D;

namespace LuckySerenity;

public partial class MainForm : Form
{
    private CancellationTokenSource? _cancellationTokenSource;
    private readonly SettingsManager _settingsManager = new();
    private readonly FileProcessor _fileProcessor = new();
    private readonly object _logLock = new();
    private bool _useLightTheme = true;
    private Font? _themeFont;
    private DateTime _lastProgressUpdateUtc = DateTime.MinValue;
    private ProgressInfo? _pendingProgressInfo;
    private const int MaxLogCharacters = 48_000;
    private const int ProgressUpdateIntervalMs = 150;

    public MainForm()
    {
        InitializeComponent();
        DoubleBuffered = true;
        Paint += MainForm_Paint;
        chkThemeSwitch.Checked = true;
        ConfigureControls();
    }

    private async void MainForm_Load(object sender, EventArgs e)
    {
        await LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        var settings = await _settingsManager.LoadAsync();

        if (!string.IsNullOrWhiteSpace(settings.LastFolder) && Directory.Exists(settings.LastFolder))
        {
            txtFolderPath.Text = settings.LastFolder;
        }

        if (!string.IsNullOrWhiteSpace(settings.ExtensionFilter))
        {
            txtExtensionFilter.Text = settings.ExtensionFilter;
        }

        chkExtensionFilter.Checked = settings.UseExtensionFilter;

        if (settings.WindowWidth >= MinimumSize.Width && settings.WindowHeight >= MinimumSize.Height)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(settings.WindowX, settings.WindowY, settings.WindowWidth, settings.WindowHeight);
        }

        if (settings.WindowMaximized)
        {
            WindowState = FormWindowState.Maximized;
        }
    }

    private void ConfigureControls()
    {
        txtPassword.UseSystemPasswordChar = true;
        txtConfirmPassword.UseSystemPasswordChar = true;
        txtExtensionFilter.Text = ".txt";
        chkExtensionFilter.Checked = true;
        btnCancel.Enabled = false;
        btnDeleteOriginals.Text = "Удалить оригиналы";
        progressBar.Value = 0;
        lblStatus.Text = "Готово";
        UpdateAboutText();
    }

    private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (_cancellationTokenSource is not null && !_cancellationTokenSource.IsCancellationRequested)
        {
            _cancellationTokenSource.Cancel();
        }

        SaveWindowSettings();
    }

    private void SaveWindowSettings()
    {
        try
        {
            var bounds = WindowState == FormWindowState.Maximized ? RestoreBounds : Bounds;
            var settings = new AppSettings(
                txtFolderPath.Text?.Trim() ?? string.Empty,
                bounds.Width,
                bounds.Height,
                bounds.X,
                bounds.Y,
                WindowState == FormWindowState.Maximized,
                txtExtensionFilter.Text?.Trim() ?? string.Empty,
                chkExtensionFilter.Checked);

            _settingsManager.Save(settings);
        }
        catch
        {
        }
    }

    private void btnBrowse_Click(object sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog();
        dialog.Description = "Выберите папку для шифрования или расшифровки";
        dialog.UseDescriptionForTitle = true;

        if (!string.IsNullOrWhiteSpace(txtFolderPath.Text) && Directory.Exists(txtFolderPath.Text))
        {
            dialog.SelectedPath = txtFolderPath.Text;
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            txtFolderPath.Text = dialog.SelectedPath;
            LogMessage($"Выбрана папка: {dialog.SelectedPath}");
        }
    }

    private void chkShowPassword_CheckedChanged(object sender, EventArgs e)
    {
        if (chkShowPassword.Checked)
        {
            txtPassword.UseSystemPasswordChar = false;
            txtConfirmPassword.UseSystemPasswordChar = false;
            txtPassword.PasswordChar = '\0';
            txtConfirmPassword.PasswordChar = '\0';
        }
        else
        {
            txtPassword.UseSystemPasswordChar = true;
            txtConfirmPassword.UseSystemPasswordChar = true;
            txtPassword.PasswordChar = '•';
            txtConfirmPassword.PasswordChar = '•';
        }
    }

    private void chkThemeSwitch_CheckedChanged(object sender, EventArgs e)
    {
        _useLightTheme = chkThemeSwitch.Checked;
        ApplyTheme(_useLightTheme);
        Invalidate();
    }

    private async void btnEncrypt_Click(object sender, EventArgs e)
    {
        if (!ValidateFolderPath())
        {
            return;
        }

        if (!ValidatePassword(isEncryption: true))
        {
            return;
        }

        if (!ValidateExtensionFilter())
        {
            return;
        }

        await StartProcessingAsync(encrypt: true);
    }

    private async void btnDecrypt_Click(object sender, EventArgs e)
    {
        if (!ValidateFolderPath())
        {
            return;
        }

        if (!ValidatePassword(isEncryption: false))
        {
            return;
        }

        await StartProcessingAsync(encrypt: false);
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        if (_cancellationTokenSource is null)
        {
            return;
        }

        if (!_cancellationTokenSource.IsCancellationRequested)
        {
            _cancellationTokenSource.Cancel();
            LogMessage("Запрошена отмена операции...");
            btnCancel.Enabled = false;
        }
    }

    private void UpdateAboutText()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var name = assembly.GetName();
        var version = name.Version?.ToString() ?? "1.0.0.0";
        rtbAbout.Text = $"LuckySerenity\n" +
                        $"Версия: {version}\n" +
                        "Разработчик: Lucky\n" +
                        "Алгоритм: AES-256-GCM\n" +
                        "Выработка ключа: Argon2id (PBKDF2-SHA256 резерв)\n" +
                        "Подход: аутентифицированное шифрование с проверкой целостности\n\n" +
                        "- AES-256-GCM обеспечивает конфиденциальность, целостность и аутентификацию данных.\n" +
                        "- Режим GCM генерирует аутентификационный тег, который обнаруживает любое изменение зашифрованного содержимого.\n" +
                        "- Argon2id используется для детерминированного вывода ключа из пароля с защитой от атак по подбору.\n" +
                        "- Соль гарантирует уникальность ключа и защищает от радужных таблиц.\n" +
                        "- В заголовке файла сохраняются параметры KDF, соль, nonce-префикс и исходный размер для корректной расшифровки.\n" +
                        "- При расшифровке проводится проверка формата, консистентности заголовка и длины результата.\n\n" +
                        "Технические особенности:\n" +
                        "- Обработка выполняется блочно, чтобы снизить нагрузку на память и обеспечить масштабируемость.\n" +
                        "- Запись производится во временный файл, который заменяет исходный только после завершения операции.\n" +
                        "- В случае ошибки или отмены временный файл удаляется, что исключает частичные результаты.\n\n" +
                        "Использование:\n" +
                        "1. Выберите папку с файлами.\n" +
                        "2. Укажите пароль и, при шифровании, подтвердите его.\n" +
                        "3. Запустите операцию \"Зашифровать\" или \"Расшифровать\".\n" +
                        "4. Используйте \"Удалить оригиналы\" только после успешного завершения и проверки результата.\n";
    }

    private async Task StartProcessingAsync(bool encrypt)
    {
        UpdateControlsForRunning(isRunning: true);
        lblStatus.Text = encrypt ? "Шифрование запущено..." : "Расшифровка запущена...";

        _cancellationTokenSource = new CancellationTokenSource();
        var token = _cancellationTokenSource.Token;

        var folder = txtFolderPath.Text?.Trim() ?? string.Empty;
        var password = txtPassword.Text;
        var useExtensionFilter = chkExtensionFilter.Checked;
        var extensionFilters = useExtensionFilter ? GetSanitizedExtensions(txtExtensionFilter.Text) : Array.Empty<string>();
        var progress = new Progress<ProgressInfo>(UpdateStatistics);
        IReadOnlyList<string> errors = Array.Empty<string>();

        try
        {
            errors = await Task.Run(async () =>
                await _fileProcessor.ProcessDirectoryAsync(folder, encrypt, password, useExtensionFilter, extensionFilters, message => LogMessage(message), progress, token), token);

            if (errors.Count > 0)
            {
                LogMessage($"Операция завершена с ошибками: {errors.Count} файлов не удалось обработать.", isError: true);
                foreach (var error in errors)
                {
                    LogMessage(error, isError: true);
                }
            }
            else
            {
                LogMessage(encrypt ? "Шифрование завершено успешно." : "Расшифровка завершена успешно.");
            }
        }
        catch (OperationCanceledException)
        {
            LogMessage("Операция отменена пользователем.");
            lblStatus.Text = "Операция отменена.";
        }
        catch (Exception exception)
        {
            LogMessage($"Неожиданная ошибка: {exception.Message}", isError: true);
            lblStatus.Text = "Ошибка при обработке.";
        }
        finally
        {
            if (_pendingProgressInfo is not null)
            {
                ApplyProgressInfo(_pendingProgressInfo);
            }

            UpdateControlsForRunning(isRunning: false);
            if (errors.Count == 0)
            {
                lblStatus.Text = encrypt ? "Шифрование завершено. Все ok." : "Расшифровка завершена. Все ok.";
            }
            else if (lblStatus.Text == "Операция отменена." || lblStatus.Text == "Ошибка при обработке.")
            {
                // статус уже установлен в блоке catch
            }
            else
            {
                lblStatus.Text = "Операция завершена с ошибками.";
            }
            progressBar.Value = 0;
            _pendingProgressInfo = null;
            _lastProgressUpdateUtc = DateTime.MinValue;
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }
    }

    private bool ValidateFolderPath()
    {
        var folder = txtFolderPath.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            MessageBox.Show(this, "Укажите существующую папку для обработки.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return true;
    }

    private bool ValidatePassword(bool isEncryption)
    {
        if (string.IsNullOrWhiteSpace(txtPassword.Text))
        {
            MessageBox.Show(this, "Укажите пароль для шифрования или расшифровки.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        if (string.IsNullOrWhiteSpace(txtConfirmPassword.Text))
        {
            MessageBox.Show(this, "Подтвердите пароль в поле подтверждения.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        if (txtPassword.Text != txtConfirmPassword.Text)
        {
            MessageBox.Show(this, "Пароли не совпадают. Повторите ввод.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return true;
    }

    private bool ValidateExtensionFilter()
    {
        if (!chkExtensionFilter.Checked)
        {
            return true;
        }

        var extensions = GetSanitizedExtensions(txtExtensionFilter.Text);
        if (extensions.Count == 0)
        {
            MessageBox.Show(this, "Укажите одно или несколько расширений для фильтрации (например: .txt, .log).", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtExtensionFilter.Focus();
            return false;
        }

        return true;
    }

    private static IReadOnlyList<string> GetSanitizedExtensions(string extensionsText)
    {
        if (string.IsNullOrWhiteSpace(extensionsText))
        {
            return Array.Empty<string>();
        }

        var extensions = extensionsText
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(ext => ext.Trim())
            .Where(ext => !string.IsNullOrWhiteSpace(ext))
            .Select(ext => ext.StartsWith('.') ? ext : "." + ext)
            .Select(ext => ext.ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return extensions;
    }

    private void UpdateControlsForRunning(bool isRunning)
    {
        if (InvokeRequired)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(() => UpdateControlsForRunning(isRunning)));
            }

            return;
        }

        btnBrowse.Enabled = !isRunning;
        btnEncrypt.Enabled = !isRunning;
        btnDecrypt.Enabled = !isRunning;
        btnDeleteOriginals.Enabled = !isRunning;
        btnCancel.Enabled = isRunning;
        txtFolderPath.ReadOnly = isRunning;
        txtPassword.ReadOnly = isRunning;
        txtConfirmPassword.ReadOnly = isRunning;
        chkShowPassword.Enabled = !isRunning;
        chkExtensionFilter.Enabled = !isRunning;
        txtExtensionFilter.ReadOnly = isRunning;
    }

    private void UpdateStatistics(ProgressInfo info)
    {
        if (InvokeRequired)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(() => UpdateStatistics(info)));
            }

            return;
        }

        var now = DateTime.UtcNow;
        if ((now - _lastProgressUpdateUtc).TotalMilliseconds < ProgressUpdateIntervalMs
            && info.ProcessedFiles < info.TotalFiles
            && info.ProcessedBytes < info.TotalBytes)
        {
            _pendingProgressInfo = info;
            return;
        }

        ApplyProgressInfo(info);
    }

    private void ApplyProgressInfo(ProgressInfo info)
    {
        _lastProgressUpdateUtc = DateTime.UtcNow;
        _pendingProgressInfo = null;

        lblFilesCountValue.Text = info.TotalFiles.ToString();
        lblProcessedValue.Text = info.ProcessedFiles.ToString();
        lblTotalSizeValue.Text = FormatBytes(info.ProcessedBytes) + " / " + FormatBytes(info.TotalBytes);
        lblSpeedValue.Text = FormatBytes((long)info.SpeedBytesPerSecond) + "/с";
        lblCurrentFileValue.Text = string.IsNullOrWhiteSpace(info.CurrentFile) ? "—" : info.CurrentFile;
        lblRemainingValue.Text = info.Remaining == TimeSpan.Zero ? "—" : FormatTimeSpan(info.Remaining);
        lblPercentValue.Text = $"{info.PercentComplete:F1}%";
        progressBar.Value = Math.Min(100, Math.Max(0, (int)Math.Round(info.PercentComplete)));

        if (!string.IsNullOrWhiteSpace(info.CurrentFile))
        {
            lblStatus.Text = $"Обрабатывается: {info.CurrentFile}";
        }
    }

    private void LogMessage(string message, bool isError = false)
    {
        if (InvokeRequired)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(() => LogMessage(message, isError)));
            }

            return;
        }

        lock (_logLock)
        {
            var timeStamp = DateTime.Now.ToString("HH:mm:ss");
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor = isError
                ? Color.OrangeRed
                : _useLightTheme
                    ? Color.SeaGreen
                    : Color.LightGreen;
            rtbLog.AppendText($"[{timeStamp}] {message}{Environment.NewLine}");
            rtbLog.SelectionColor = rtbLog.ForeColor;

            if (rtbLog.TextLength > MaxLogCharacters)
            {
                var removeCount = rtbLog.TextLength - (MaxLogCharacters * 3 / 4);
                rtbLog.Select(0, removeCount);
                rtbLog.SelectedText = string.Empty;
            }

            rtbLog.SelectionStart = rtbLog.Text.Length;
            rtbLog.ScrollToCaret();
        }
    }

    private void MainForm_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
            if (files is { Length: > 0 } && files.Any(Directory.Exists))
            {
                e.Effect = DragDropEffects.Copy;
                return;
            }
        }

        e.Effect = DragDropEffects.None;
    }

    private void MainForm_DragDrop(object sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true)
        {
            return;
        }

        var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
        var folder = files?.FirstOrDefault(Directory.Exists);

        if (folder is not null)
        {
            txtFolderPath.Text = folder;
            LogMessage($"Папка назначена: {folder}");
        }
    }

    private void ApplyTheme(bool useLightTheme)
    {
        BackColor = useLightTheme ? Color.FromArgb(242, 244, 248) : Color.FromArgb(24, 24, 24);
        ForeColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
        _themeFont?.Dispose();
        _themeFont = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
        Font = _themeFont;

        foreach (var control in GetAllControls(this))
        {
            switch (control)
            {
                case Label:
                case GroupBox:
                    control.ForeColor = useLightTheme ? Color.FromArgb(40, 40, 40) : Color.WhiteSmoke;
                    control.BackColor = useLightTheme ? Color.FromArgb(242, 244, 248) : Color.FromArgb(24, 24, 24);
                    break;
                case TextBox:
                    control.BackColor = useLightTheme ? Color.White : Color.FromArgb(20, 20, 20);
                    control.ForeColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
                    break;
                case RichTextBox:
                    control.BackColor = useLightTheme ? Color.FromArgb(255, 255, 255) : Color.FromArgb(14, 14, 14);
                    control.ForeColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
                    break;
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = useLightTheme ? Color.FromArgb(200, 200, 200) : Color.FromArgb(70, 70, 70);
                    button.BackColor = useLightTheme ? Color.FromArgb(245, 245, 245) : Color.FromArgb(45, 45, 45);
                    button.ForeColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
                    break;
                case CheckBox checkBox:
                    checkBox.BackColor = useLightTheme ? Color.FromArgb(242, 244, 248) : Color.FromArgb(24, 24, 24);
                    checkBox.ForeColor = useLightTheme ? Color.FromArgb(40, 40, 40) : Color.WhiteSmoke;
                    break;
                case ProgressBar p:
                    p.BackColor = useLightTheme ? Color.FromArgb(220, 220, 220) : Color.FromArgb(32, 32, 32);
                    p.ForeColor = useLightTheme ? Color.FromArgb(0, 120, 215) : Color.FromArgb(0, 150, 255);
                    break;
                case TableLayoutPanel:
                case Panel:
                    control.BackColor = useLightTheme ? Color.FromArgb(242, 244, 248) : Color.FromArgb(28, 28, 28);
                    break;
            }
        }

        rtbLog.BackColor = useLightTheme ? Color.FromArgb(255, 255, 255) : Color.FromArgb(14, 14, 14);
        rtbLog.ForeColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
        rtbLog.BorderStyle = BorderStyle.FixedSingle;
        rtbLog.SelectionColor = useLightTheme ? Color.FromArgb(30, 30, 30) : Color.WhiteSmoke;
    }

    private void MainForm_Paint(object? sender, PaintEventArgs e)
    {
        using var brush = new LinearGradientBrush(ClientRectangle,
            _useLightTheme ? Color.FromArgb(252, 252, 252) : Color.FromArgb(20, 20, 34),
            _useLightTheme ? Color.FromArgb(236, 242, 249) : Color.FromArgb(12, 12, 22),
            LinearGradientMode.Vertical);

        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    private static IEnumerable<Control> GetAllControls(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            yield return control;
            foreach (var child in GetAllControls(control))
            {
                yield return child;
            }
        }
    }

    private static string FormatBytes(long bytes)
    {
        const long OneKilobyte = 1024;
        const long OneMegabyte = OneKilobyte * 1024;
        const long OneGigabyte = OneMegabyte * 1024;

        return bytes switch
        {
            >= OneGigabyte => $"{bytes / (double)OneGigabyte:F2} ГБ",
            >= OneMegabyte => $"{bytes / (double)OneMegabyte:F2} МБ",
            >= OneKilobyte => $"{bytes / (double)OneKilobyte:F2} КБ",
            _ => $"{bytes} Б",
        };
    }

    private static string FormatTimeSpan(TimeSpan interval)
    {
        if (interval.TotalHours >= 1)
        {
            return $"{(int)interval.TotalHours:D2}:{interval.Minutes:D2}:{interval.Seconds:D2}";
        }

        return $"{interval.Minutes:D2}:{interval.Seconds:D2}";
    }

    private async void btnDeleteOriginals_Click(object sender, EventArgs e)
    {
        var folder = txtFolderPath.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            MessageBox.Show(this, "Укажите существующую папку.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Проверяем наличие .enc файлов
        var encryptedFiles = Directory.EnumerateFiles(folder, "*.enc", SearchOption.AllDirectories).ToList();
        if (encryptedFiles.Count == 0)
        {
            MessageBox.Show(this, "В выбранной папке не найдено зашифрованных файлов (.enc).", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var result = MessageBox.Show(this, 
            $"Найдено {encryptedFiles.Count} зашифрованных файлов.\n\n" +
            "Это удалит все исходные файлы (без расширения .enc), для которых существуют .enc копии.\n\n" +
            "Продолжить?", 
            "Подтверждение удаления", 
            MessageBoxButtons.YesNo, 
            MessageBoxIcon.Question);

        if (result != DialogResult.Yes)
        {
            return;
        }

        UpdateControlsForRunning(isRunning: true);
        lblStatus.Text = "Удаление оригинальных файлов...";

        _cancellationTokenSource = new CancellationTokenSource();
        var token = _cancellationTokenSource.Token;
        try
        {
            var cleanupService = new OriginalFileCleanupService();
            var deletedCount = await cleanupService.DeleteOriginalFilesAsync(folder, token);
            
            LogMessage($"Удалено оригиналов: {deletedCount}");
            MessageBox.Show(this, $"Успешно удалено {deletedCount} оригиналов.", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            LogMessage("Удаление отменено пользователем.");
        }
        catch (Exception exception)
        {
            LogMessage($"Ошибка при удалении: {exception.Message}", isError: true);
            MessageBox.Show(this, $"Ошибка: {exception.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UpdateControlsForRunning(isRunning: false);
            lblStatus.Text = "Готово";
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }
    }
}
