using invoiceReminder.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;

namespace invoicesol
{
    public partial class ManageInvoicesWindow : Window
    {
        private int _currentInvoiceId;

        public ManageInvoicesWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadUnpaidInvoices(); // now UI is ready
        }
        private async void LoadUnpaidInvoices()
        {
            try
            {
                StatusTextBlock.Text = "Loading invoices...";

                using (var httpClient = new HttpClient())
                {
                    var response = await httpClient.GetAsync("http://localhost:5123/api/invoices/unpaid-all");

                    if (response.IsSuccessStatusCode)
                    {
                        var invoices = await response.Content.ReadFromJsonAsync<List<Invoice>>();

                        if (invoices != null && invoices.Any())
                        {
                            // Use actual Invoice objects instead of anonymous objects
                            InvoicesDataGrid.ItemsSource = invoices;
                            StatusTextBlock.Text = $"Loaded {invoices.Count} unpaid invoices";
                            UpdateRowCount(invoices.Count);
                        }
                        else
                        {
                            StatusTextBlock.Text = "No unpaid invoices found";
                            InvoicesDataGrid.ItemsSource = null; // Clear previous data
                            UpdateRowCount(0);
                        }
                    }
                    else
                    {
                        // Fallback to all invoices
                        var fallbackResponse = await httpClient.GetAsync("http://localhost:5123/api/invoices");
                        if (fallbackResponse.IsSuccessStatusCode)
                        {
                            var allInvoices = await fallbackResponse.Content.ReadFromJsonAsync<List<Invoice>>();
                            var unpaidInvoices = allInvoices?.Where(i => i.Status != invoiceStatus.Paid).ToList();

                            if (unpaidInvoices != null && unpaidInvoices.Any())
                            {
                                // Use actual Invoice objects
                                InvoicesDataGrid.ItemsSource = unpaidInvoices;
                                StatusTextBlock.Text = $"Loaded {unpaidInvoices.Count} unpaid invoices";
                                UpdateRowCount(unpaidInvoices.Count);
                            }
                            else
                            {
                                StatusTextBlock.Text = "No unpaid invoices found";
                                InvoicesDataGrid.ItemsSource = null;
                                UpdateRowCount(0);
                            }
                        }
                        else
                        {
                            StatusTextBlock.Text = $"API Error: {fallbackResponse.StatusCode}";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}\n\nMake sure your API is running at http://localhost:5123");
                StatusTextBlock.Text = $"Error: {ex.Message}";
            }
        }

        private void UpdateRowCount(int count)
        {
            RowCountTextBlock.Text = count == 1 ? "1 invoice" : $"{count} invoices";
        }

        private void LoadUnpaidButton_Click(object sender, RoutedEventArgs e)
        {
            LoadUnpaidInvoices();
        }
        private async void MarkPaidButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is int invoiceId)
            {
                try
                {
                    using (var httpClient = new HttpClient())
                    {
                        var response = await httpClient.PutAsync(
                            $"http://localhost:5123/api/invoices/{invoiceId}/mark-paid",
                            null); // no body required

                        if (response.IsSuccessStatusCode)
                        {
                            var json = await response.Content.ReadAsStringAsync();
                            StatusTextBlock.Text = $"Invoice #{invoiceId} marked as paid ✅";

                            // Refresh unpaid list so it disappears
                            LoadUnpaidInvoices();
                        }
                        else
                        {
                            StatusTextBlock.Text = $"Error marking paid: {response.StatusCode}";
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Mark Paid Failed",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void AddEmailButton_Click(object sender, RoutedEventArgs e)
        {
            // Get the button that was clicked
            Button button = sender as Button;
            if (button != null && button.Tag != null)
            {
                int invoiceId = (int)button.Tag;
                _currentInvoiceId = invoiceId;

                var invoice = (InvoicesDataGrid.ItemsSource as IEnumerable<Invoice>)?.FirstOrDefault(i => i.Id == invoiceId);
                string label = invoice?.InvoiceNumber ?? $"#{invoiceId}";

                EmailLabel.Text = $"Email for {label}:";
                EmailTextBox.Text = invoice?.ClientEmail ?? string.Empty;
                EmailInputPanel.Visibility = Visibility.Visible;
                EmailTextBox.Focus();
                StatusTextBlock.Text = $"Editing email for invoice {label}...";
            }
        }
        private async void SaveEmailButton_Click(object sender, RoutedEventArgs e)
        {
            string email = EmailTextBox.Text;
            if (!string.IsNullOrWhiteSpace(email))
            {
                try
                {
                    using (var httpClient = new HttpClient())
                    {
                        var payload = new { ClientEmail = email };
                        var response = await httpClient.PatchAsJsonAsync(
                            $"http://localhost:5123/api/invoices/{_currentInvoiceId}/update-email",
                            payload);

                        if (response.IsSuccessStatusCode)
                        {
                            StatusTextBlock.Text = $"Email saved for invoice #{_currentInvoiceId}: {email}";
                            LoadUnpaidInvoices(); // refresh grid
                        }
                        else
                        {
                            StatusTextBlock.Text = $"Failed to save email: {response.StatusCode}";
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Save Email Failed",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }

                EmailInputPanel.Visibility = Visibility.Collapsed;
                EmailTextBox.Clear();
            }
            else
            {
                MessageBox.Show("Please enter a valid email address.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        private void CancelEmailButton_Click(object sender, RoutedEventArgs e)
        {
            // Hide the email panel without saving
            EmailInputPanel.Visibility = Visibility.Collapsed;
            EmailTextBox.Clear();
            StatusTextBlock.Text = "Email edit cancelled";
        }
        private void GoBackButton_Click(object sender, RoutedEventArgs e)
        {
            // This window is opened as a dialog over the main window, so closing it returns there.
            // (Opening a new MainWindow here left two main windows open.)
            this.Close();
        }
    }

}