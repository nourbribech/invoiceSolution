using Microsoft.Win32; // For OpenFileDialog
using System.Diagnostics; // For running external processes
using System.IO; // This provides the 'File' class
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using invoiceReminder.Models;
using System.Globalization;
using System.Net.Http; // ←  for HttpClient
using System.Net.Http.Json; // for PostAsJsonAsync
namespace invoicesol

{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
        public partial class MainWindow : Window
        {
            public MainWindow()
            {
                InitializeComponent();

                // Attach event handlers
                UploadPdfButton.Click += UploadPdfButton_Click;
                ExtractDataButton.Click += ExtractDataButton_Click;
               
            }

            private void UploadPdfButton_Click(object sender, RoutedEventArgs e)
            {
                var dlg = new OpenFileDialog();
                dlg.Filter = "PDF Files (*.pdf)|*.pdf";
                bool? result = dlg.ShowDialog();
                if (result == true)
                {
                    // Show selected PDF file path somewhere (e.g. a TextBox)
                    PdfPathTextBox.Text = dlg.FileName;
                    LogTextBox.AppendText($"Loaded PDF: {dlg.FileName}\n");
                }
            }

        private async void ExtractDataButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LogTextBox.Clear();
                LogTextBox.AppendText("Starting PDF extraction and API upload...\n");

                string pdfPath = PdfPathTextBox.Text;

                // Validate PDF path
                if (string.IsNullOrEmpty(pdfPath) || !File.Exists(pdfPath))
                {
                    LogTextBox.AppendText("ERROR: Please select a valid PDF file first!\n");
                    return;
                }

                string pythonExe = @"C:\Users\dell\AppData\Local\Programs\Python\Python312\python.exe";
                string scriptPath = @"C:\Users\dell\PycharmProjects\PythonProject\parsor.py";
                string csvOutput = @"C:\Users\dell\PycharmProjects\PythonProject\invoice_data_sorted.csv";

                // Validate paths
                if (!File.Exists(pythonExe) || !File.Exists(scriptPath))
                {
                    LogTextBox.AppendText("ERROR: Python executable or script not found!\n");
                    return;
                }

                // Delete existing CSV file to ensure we're creating a new one
                if (File.Exists(csvOutput))
                {
                    try
                    {
                        File.Delete(csvOutput);
                        LogTextBox.AppendText("Deleted existing CSV file\n");
                    }
                    catch (Exception ex)
                    {
                        LogTextBox.AppendText($"Warning: Could not delete existing CSV: {ex.Message}\n");
                    }
                }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = pythonExe,
                    Arguments = $"\"{scriptPath}\" \"{pdfPath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(scriptPath),
                    StandardOutputEncoding = Encoding.UTF8,  // Handle Unicode properly
                    StandardErrorEncoding = Encoding.UTF8
                };

                StringBuilder fullOutput = new StringBuilder();
                StringBuilder fullError = new StringBuilder();

                using (Process process = new Process { StartInfo = psi })
                {
                    process.OutputDataReceived += (s, ea) =>
                    {
                        if (!string.IsNullOrEmpty(ea.Data))
                        {
                            fullOutput.AppendLine(ea.Data);
                            // Filter out Unicode issues for cleaner display
                            string cleanData = ea.Data.Replace("✓", "SUCCESS:").Replace("✗", "ERROR:");
                            Dispatcher.Invoke(() => LogTextBox.AppendText(cleanData + Environment.NewLine));
                        }
                    };

                    process.ErrorDataReceived += (s, ea) =>
                    {
                        if (!string.IsNullOrEmpty(ea.Data))
                        {
                            fullError.AppendLine(ea.Data);
                            // Skip Unicode encoding errors as they're just display issues
                            if (!ea.Data.Contains("UnicodeEncodeError") && !ea.Data.Contains("charmap"))
                            {
                                Dispatcher.Invoke(() => LogTextBox.AppendText("ERROR: " + ea.Data + Environment.NewLine));
                            }
                        }
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    await Task.Run(() => process.WaitForExit());

                    // Wait a bit for file system to catch up
                    await Task.Delay(1000);

                    // Check results
                    int exitCode = process.ExitCode;
                    LogTextBox.AppendText($"\nPython process completed with exit code: {exitCode}\n");

                    // Check if CSV was created (for reference/backup)
                    if (File.Exists(csvOutput))
                    {
                        FileInfo fileInfo = new FileInfo(csvOutput);
                        LogTextBox.AppendText($"CSV backup created: {fileInfo.Length} bytes\n");
                        LogTextBox.AppendText($"Location: {csvOutput}\n");
                    }

                    // Determine success based on exit code and output
                    if (exitCode == 0 || fullOutput.ToString().Contains("SUCCESS: API is now accessible"))
                    {
                        LogTextBox.AppendText("\n=== EXTRACTION & UPLOAD COMPLETE ===\n");
                        LogTextBox.AppendText("Python script has processed the PDF and sent invoices to the API.\n");
                        LogTextBox.AppendText("Check your database - invoices should now be stored!\n");
                        LogTextBox.AppendText("n8n will automatically process these invoices for reminders.\n");

                        // Optional: Verify data was sent to API
                        await VerifyApiData();
                    }
                    else
                    {
                        LogTextBox.AppendText("\n=== PROCESS COMPLETED WITH ISSUES ===\n");
                        LogTextBox.AppendText("The PDF was processed but there may have been API connection issues.\n");
                        LogTextBox.AppendText("Check the output above for details.\n");

                        if (File.Exists(csvOutput))
                        {
                            LogTextBox.AppendText("CSV file was created as backup.\n");
                        }

                        // Show relevant errors (skip Unicode issues)
                        var relevantErrors = fullError.ToString()
                            .Split('\n')
                            .Where(line => !string.IsNullOrEmpty(line) &&
                                          !line.Contains("UnicodeEncodeError") &&
                                          !line.Contains("charmap"))
                            .ToArray();

                        if (relevantErrors.Length > 0)
                        {
                            LogTextBox.AppendText("\nRelevant errors:\n");
                            foreach (var error in relevantErrors.Take(5)) // Show first 5 relevant errors
                            {
                                LogTextBox.AppendText($"- {error}\n");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogTextBox.AppendText($"Unhandled exception: {ex.Message}\n");
                LogTextBox.AppendText("Please check that your API is running and accessible.\n");
            }
        }

        private async Task VerifyApiData()
        {
            try
            {
                using (var httpClient = new HttpClient())
                {
                    httpClient.BaseAddress = new Uri("http://localhost:5123");
                    httpClient.Timeout = TimeSpan.FromSeconds(5);

                    var response = await httpClient.GetAsync("/api/invoices");

                    if (response.IsSuccessStatusCode)
                    {
                        var content = await response.Content.ReadAsStringAsync();
                        if (content.Contains("totalInvoices"))
                        {
                            LogTextBox.AppendText("SUCCESS: Verified invoices are now in the database!\n");
                        }
                        else
                        {
                            LogTextBox.AppendText("INFO: API accessible, check database for invoice data.\n");
                        }
                    }
                    else
                    {
                        LogTextBox.AppendText($"INFO: Could not verify API data (Status: {response.StatusCode})\n");
                    }
                }
            }
            catch (Exception ex)
            {
                LogTextBox.AppendText($"INFO: Could not verify API data: {ex.Message}\n");
            }
        }


        //  Manage Invoices Button Click Handler
        private void ManageInvoicesButton_Click(object sender, RoutedEventArgs e)
        {
            var manageWindow = new ManageInvoicesWindow();
            manageWindow.Owner = this;
            manageWindow.ShowDialog();

            LogTextBox.AppendText($"[{DateTime.Now}] Opened invoice management window{Environment.NewLine}");
        }
        private void ClearLogButton_Click(object sender, RoutedEventArgs e)
        {
            LogTextBox.Clear();
            LogTextBox.AppendText($"[{DateTime.Now}] Log cleared\n");
        }



    }

}
