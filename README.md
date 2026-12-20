# Invoice Solution

A small invoice-management system that reads invoices from PDF files, stores them in a SQL Server database, and sends AI-written payment reminders for unpaid invoices through an n8n workflow.

## Screenshots

**Main window**: import a PDF, send its invoices to the API, and follow progress in the activity log.

![Main window](docs/screenshots/main-window.png)

**Invoice Manager**: unpaid invoices with their status. Mark an invoice as paid, or add the missing client email so reminders can go out.

![Invoice Manager](docs/screenshots/manage-invoices.png)

**Adding a missing email**: saving it moves the invoice from *Missing info* to *Unpaid*.

![Adding a client email](docs/screenshots/add-email.png)

<sub>The screenshots use made-up sample data.</sub>

## How it works

```
 PDF invoice
     │
     ▼
 WPF desktop app (invoicesol) ──runs──► Python parser (pdfplumber)
     │                                       │
     │                                       ▼  POST /api/invoices
     │                              ASP.NET Core API (api) ──► SQL Server LocalDB
     │                                       ▲
     └──── view / mark paid / fix emails ────┘
                                             ▲
                                             │ GET /api/invoices/unpaid (via ngrok)
                                             │
                          n8n (Docker) ── Gemini writes reminder ──► SMTP email
```

1. **Import**: pick a PDF in the desktop app. It runs a Python script that extracts each invoice's fields (number, client, company, VAT, address, email, dates, total) and posts them to the API.
2. **Store**: the API saves invoices with a status: `Unpaid`, `Paid` or `MissingInfo` (no client email, so it needs manual review).
3. **Manage**: the desktop app's *Invoice Manager* screen lists unpaid invoices, lets you mark them as paid, and lets you add a missing client email (which moves the invoice from `MissingInfo` to `Unpaid`).
4. **Remind**: an n8n workflow running in Docker regularly fetches unpaid invoices, asks Google Gemini to write a reminder email for each one, and sends it over SMTP. ngrok exposes the local API so the n8n container can reach it.

## Repository layout

| Folder | What it is |
| --- | --- |
| `api/` | ASP.NET Core 8 Web API with EF Core 9 and SQL Server, Swagger UI, and migrations |
| `invoicereminder.Models/` | Shared model classes: `Invoice` and `invoiceStatus` |
| `invoicesol/` | WPF desktop app (.NET 8) for importing PDFs and managing invoices |
| `parser/` | Python PDF parser (`parsor.py`): reads invoice fields from fixed positions on each page with pdfplumber, writes them to a CSV, and posts them to the API |
| `interface/` | Early WinForms prototype (not used) |
| `My workflow.json` | n8n workflow export: schedule → HTTP request → loop → Gemini → email |

## Requirements

- Windows with the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server LocalDB (installed with Visual Studio)
- Python 3.12, for the PDF parser
- Docker Desktop, for n8n
- ngrok
- A Google Gemini API key and an SMTP account, configured in n8n

## Getting started

### 1. Create the database and run the API

```powershell
dotnet tool install --global dotnet-ef
cd api
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5123`, and Swagger is at `http://localhost:5123/swagger`. The connection string is in `api/appsettings.json`. By default it points to `(localdb)\mssqllocaldb`, database `InvoiceReminderDb`.

### 2. Run the desktop app

Open `invoicesol/invoicesol.sln` in Visual Studio and start it, or run:

```powershell
dotnet run --project invoicesol
```

Install the parser's dependencies:

```powershell
pip install -r parser/requirements.txt
```

> **Note:** the app finds the Python interpreter and `parsor.py` through hard-coded paths in `invoicesol/MainWindow.xaml.cs` (`pythonExe`, `scriptPath` and `csvOutput`). Point them at your Python install and at this repo's `parser/` folder.
>
> The parser reads each field from a fixed position on the page, so it only works with PDFs in the same layout as the original invoices. You can also run it on its own: `python parser/parsor.py path\to\invoices.pdf`

### 3. Start n8n and expose the API

```powershell
docker run -it --rm --name n8n -p 5678:5678 -v n8n_data:/home/node/.n8n docker.n8n.io/n8nio/n8n
```

```powershell
ngrok http 5123
```

Open n8n at `http://localhost:5678` and import `My workflow.json`. Then:

- In the **HTTP Request** node, replace the ngrok address with the one ngrok just printed. Free ngrok addresses change every time ngrok restarts.
- Create your own **SMTP** and **Google Gemini** credentials and attach them to the **Send email** and **Google Gemini Chat Model** nodes.
- In the **Send email** node, set the sender and recipient addresses.

## API reference

Base route: `/api/invoices`

| Method | Route | Description |
| --- | --- | --- |
| GET | `/` | All invoices, newest first |
| GET | `/{id}` | One invoice |
| GET | `/by-number/{invoiceNumber}` | Invoices with a given number |
| GET | `/unpaid` | Unpaid invoices (used by n8n) |
| GET | `/unpaid-all` | Unpaid and `MissingInfo` invoices |
| GET | `/pending-reminders` | Invoices past their due date |
| GET | `/requires-manual-review` | Unpaid invoices with no client email |
| POST | `/` | Create an invoice. Dates are `dd/MM/yyyy` strings. Returns 409 if the invoice number and page already exist |
| PUT / PATCH | `/{id}/mark-paid` | Mark an invoice as paid |
| PATCH | `/{id}/update-email` | Set the client email (`{ "clientEmail": "..." }`) |
| DELETE | `/{id}` | Delete one invoice |
| DELETE | `/by-number/{invoiceNumber}` | Delete every invoice with a given number |
| DELETE | `/by-status/{status}` | Delete every invoice with a given status |
| DELETE | `/clear-all` | Delete every invoice |

> The API has no authentication and allows all CORS origins. It is meant for local development only. Don't leave it exposed through ngrok when you aren't using it.

## Tech stack

C# / .NET 8 · ASP.NET Core · Entity Framework Core · SQL Server · WPF · Python (pdfplumber) · n8n · Google Gemini · Docker · ngrok
