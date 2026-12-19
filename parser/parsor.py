import pdfplumber
import csv
from datetime import datetime
import requests
import json
import time
import sys
import os
from urllib3.util.retry import Retry
from requests.adapters import HTTPAdapter

# Define bounding boxes
bboxes = {
    "invoice_n": (21.0, 144.748, 58.158, 153.749),
    "date": (99.24, 144.74892863000002, 134.477577144, 153.74901863000002),
    "vat": (171.96, 145.46892863000005, 239.348191332, 154.46901863000005),
    "company": (317.76, 121.58892863000005, 373.430331948, 130.58901863000006),
    "client": (317.76, 136.46892863000005, 372.19134681599996, 145.46901863000005),
    "address": (317.76, 154.10892863000004, 417.78979962799997, 163.10901863000004),
    "postalcode": (317.76, 178.10892863000004, 376.801291496, 187.10901863000004),
    "email": (317.76, 213.26892863, 388.89814633199995, 222.26901863),
    "echeance": (336.94488498000004, 682.2289286299999, 372.18946204, 691.2290186299999),
    "ttc": (396.36, 658.70892863, 431.59957712, 667.70901863)
}

API_URL = "http://localhost:5123/api/invoices"


def get_pdf_path():
    """Get PDF path from command line arguments or use default"""
    if len(sys.argv) > 1:
        pdf_path = sys.argv[1]
        print(f"Using PDF path from command line: {pdf_path}")

        # Validate the file exists
        if not os.path.exists(pdf_path):
            print(f"ERROR: PDF file not found: {pdf_path}")
            sys.exit(1)

        if not pdf_path.lower().endswith('.pdf'):
            print(f"ERROR: File is not a PDF: {pdf_path}")
            sys.exit(1)

        return pdf_path
    else:
        # Fallback to hardcoded path for direct script execution
        default_path = "C:\\Users\\dell\\Downloads\\testwoemail.pdf"
        print(f"No command line argument provided. Using default: {default_path}")

        if not os.path.exists(default_path):
            print(f"ERROR: Default PDF file not found: {default_path}")
            print("Usage: python script.py <pdf_path>")
            sys.exit(1)

        return default_path


def wait_for_api(max_retries=10, retry_delay=2):
    """Wait for API to become available with retries"""
    session = create_session_with_retries()

    for attempt in range(max_retries):
        try:
            print(f"Checking API connection (attempt {attempt + 1}/{max_retries})...")
            response = session.get(API_URL, timeout=5)

            if response.status_code == 200:
                print("SUCCESS: API is now accessible!")
                return True
            else:
                print(f"API returned status: {response.status_code}, retrying...")

        except Exception as e:
            print(f"API not ready yet: {e}")

        if attempt < max_retries - 1:
            print(f"Waiting {retry_delay} seconds before retry...")
            time.sleep(retry_delay)

    print(f"ERROR: API failed to become available after {max_retries} attempts")
    return False


def create_session_with_retries():
    """Create requests session with retry logic"""
    session = requests.Session()
    retry_strategy = Retry(
        total=3,
        backoff_factor=0.1,
        status_forcelist=[429, 500, 502, 503, 504],
    )
    adapter = HTTPAdapter(max_retries=retry_strategy)
    session.mount("http://", adapter)
    session.mount("https://", adapter)
    return session


def extract_pdf_data(pdf_path, bboxes):
    """Extract data from ALL pages of PDF using predefined bounding boxes"""
    all_data = []
    print(f"Extracting data from PDF: {pdf_path}")

    try:
        with pdfplumber.open(pdf_path) as pdf:
            total_pages = len(pdf.pages)
            print(f"Found {total_pages} pages in PDF")

            for page_num, page in enumerate(pdf.pages, start=1):
                print(f"Processing page {page_num}/{total_pages}...")
                page_data = {"page": page_num}

                for field_name, bbox in bboxes.items():
                    try:
                        cropped = page.crop(bbox)
                        text = cropped.extract_text()
                        extracted_text = text.strip() if text else ""
                        page_data[field_name] = extracted_text
                        if field_name in ["date", "echeance"]:
                            page_data[field_name] = parse_date(extracted_text)

                        # DEBUG: Print what was extracted for dates
                        '''if field_name in ["date", "echeance"]:
                            print(f"  {field_name}: '{extracted_text}'")'''

                    except:
                        page_data[field_name] = ""

                if any(page_data.values()):
                    page_data["extraction_time"] = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
                    all_data.append(page_data)

        print(f"Extracted data from {len(all_data)} pages with content")
        return all_data

    except Exception as e:
        print(f"ERROR: Failed to process PDF: {e}")
        sys.exit(1)
def send_to_api(session, invoice_data):
    """Send invoice data to .NET API with proper status handling"""
    api_payload = {
        "InvoiceNumber": invoice_data.get("invoice_n", ""),
        "PageNumber": invoice_data.get("page", 1),
        "ClientName": invoice_data.get("client", ""),
        "Company": invoice_data.get("company", ""),
        "VAT": invoice_data.get("vat", ""),
        "Address": invoice_data.get("address", ""),
        "PostalCode": invoice_data.get("postalcode", ""),
        "ClientEmail": invoice_data.get("email", ""),
        "IssueDate": invoice_data.get("date", ""),
        "DueDate": invoice_data.get("echeance", ""),
        "Total": parse_amount(invoice_data.get("ttc", "")),
        "Status": "MissingInfo" if not invoice_data.get("email") else "Unpaid",
        "ProblemDescription": "Missing client email address" if not invoice_data.get("email") else ""
    }

    try:
        response = session.post(API_URL, json=api_payload, headers={
            "Content-Type": "application/json"
        }, timeout=10)

        if response.status_code == 201:
            print(f"SUCCESS: Successfully sent invoice {api_payload['InvoiceNumber']} to API")
            return True
        else:
            print(
                f"ERROR: Failed to send invoice {api_payload['InvoiceNumber']}: {response.status_code} - {response.text}")
            return False

    except Exception as e:
        print(f"ERROR: Error sending to API: {e}")
        return False


def parse_date(date_str):
    """Convert various date formats to a consistent ISO yyyy-mm-dd format"""
    if not date_str:
        return ""

    # Try multiple common formats
    possible_formats = ["%d/%m/%Y", "%d/%m/%y", "%d/%m/%Y", "%-d/%-m/%Y", "%-d/%-m/%y"]

    for fmt in possible_formats:
        try:
            return datetime.strptime(date_str, fmt).strftime("%Y-%m-%d")
        except ValueError:
            continue

    # If parsing fails, return original (for debugging)
    return date_str



def parse_amount(amount_str):
    """Convert amount string to decimal"""
    try:
        clean_amount = amount_str.replace('€', '').replace(' ', '').replace(',', '.')
        return float(clean_amount)
    except:
        return 0.0


def save_to_csv_grouped(data, output_file="invoice_data_sorted.csv"):
    """Save extracted data sorted/grouped by client"""
    if not data:
        print("No data found to save!")
        return

    data.sort(key=lambda x: (x.get("client", "").lower(), x.get("invoice_n", "")))

    grouped = {}
    for row in data:
        client = row.get("client", "UNKNOWN")
        if client not in grouped:
            grouped[client] = []
        grouped[client].append(row)

    with open(output_file, mode="w", newline="", encoding="utf-8") as f:
        fieldnames = ["client", "invoice_n", "date", "vat", "company", "address",
                      "postalcode", "email", "echeance", "ttc", "page", "extraction_time"]

        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()

        for client, rows in grouped.items():
            for row in rows:
                writer.writerow(row)

    print(f"Saved sorted/grouped data to {output_file}")


# Main execution
if __name__ == "__main__":
    print("Starting PDF extraction...")
    print(f"Command line arguments: {sys.argv}")

    # Get PDF path from command line arguments
    pdf_path = get_pdf_path()

    # Extract data from the specified PDF
    all_pages_data = extract_pdf_data(pdf_path, bboxes)

    if not all_pages_data:
        print("No data found in the PDF! Exiting.")
        sys.exit(1)

    # Save to CSV first
    save_to_csv_grouped(all_pages_data)

    # NOW wait for API to be ready (after extraction is done)
    print("\nPDF extraction complete. Waiting for API to be ready...")

    if not wait_for_api(max_retries=10, retry_delay=3):
        print("\nAPI connection failed. Please make sure:")
        print("1. Your .NET API is running: dotnet run")
        print("2. app.UseHttpsRedirection() is COMMENTED OUT in Program.cs")
        print("3. CORS is enabled in Program.cs")
        print("4. The API is listening on port 5123")
        print("\nData has been saved to CSV. You can upload to API later.")
        sys.exit(1)

    # Create session and send data
    session = create_session_with_retries()

    print("\nSending invoices to API...")
    success_count = 0
    failure_count = 0

    for invoice_data in all_pages_data:
        if send_to_api(session, invoice_data):
            success_count += 1
        else:
            failure_count += 1
        time.sleep(0.1)  # Small delay between requests

    print(f"\nAPI upload summary:")
    print(f"✓ Successful: {success_count}")
    print(f"✗ Failed: {failure_count}")

    if failure_count > 0:
        print("\nSome invoices failed to send. The data has been saved to CSV.")

    print(f"\nPDF processing complete: {pdf_path}")