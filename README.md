# HL7 Healthcare System Mock

A mock healthcare application built with **C#, ASP.NET Core Web API, and .NET 10**, designed to simulate an HL7-compliant healthcare information system.

The application serves as an HL7 destination system for integration testing, receiving, parsing, validating, and processing HL7 v2.5.1 messages through an HTTP API.

It simulates essential healthcare workflows, including patient admission, transfer, discharge, patient information updates, and medical order management.

## Key Features

- **HL7 v2.5.1 Processing:** Receives and processes HL7 messages using NHapi.
- **Message Parsing:** Parses incoming HL7 messages into structured message objects.
- **ADT Message Handling:** Processes admission, discharge, transfer, and patient information events.
- **ORM Message Handling:** Processes medical order management messages.
- **Patient Management:** Simulates patient registration and admission-related operations.
- **Order Management:** Supports creating, cancelling, discontinuing, and changing medical orders.
- **Database Persistence:** Stores processed healthcare data using Entity Framework Core and SQL Server.
- **Message Validation:** Validates incoming HL7 messages and handles processing errors.
- **Acknowledgment Generation:** Generates HL7 acknowledgment messages (ACK) to communicate processing results.

## Supported HL7 Message Types

### ADT – Admission, Discharge, and Transfer

| Event | Description |
|---|---|
| ADT^A01 | Admit Patient |
| ADT^A02 | Transfer Patient |
| ADT^A03 | Discharge Patient |
| ADT^A04 | Register Patient |
| ADT^A06 | Change Patient Class |
| ADT^A07 | Change Patient Class |
| ADT^A08 | Update Patient Information |
| ADT^A11 | Cancel Admission |
| ADT^A12 | Cancel Transfer |
| ADT^A13 | Cancel Discharge |

### ORM – Order Management

Supports ORM^O01 messages with the following order control operations:

| Control Code | Description |
|---|---|
| NW | New Order |
| CA | Cancel Order |
| DC | Discontinue Order |
| XO | Change Order |

The system supports multiple order details within a single ORM message, processing individual order groups through their corresponding ORC and OBR segments.

## HL7 Message Processing

The application uses NHapi to parse and process incoming HL7 messages.

The processing workflow includes:

1. Receive an HL7 message through the API.
2. Parse the message using NHapi.
3. Identify the message type and event.
4. Validate the message structure and required information.
5. Dispatch the message to the appropriate handler.
6. Process the healthcare operation.
7. Persist the resulting data in SQL Server.
8. Generate an HL7 acknowledgment.

### Acknowledgment Handling

The application generates HL7 ACK messages to communicate processing results.

| ACK Code | Description |
|---|---|
| AA | Application Accept |
| AE | Application Error |
| AR | Application Reject |

## API Endpoints

### HL7 Messages API

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/hl7/messages` | Receives and processes HL7 messages |

The endpoint accepts HL7 messages as plain text (`text/plain`) and returns an HL7 acknowledgment.

## Technology Stack

| Category | Technologies |
|---|---|
| Programming Language | C# |
| Framework | ASP.NET Core Web API |
| Runtime | .NET 10 |
| Healthcare Messaging | HL7 v2.5.1 |
| HL7 Library | NHapi |
| ORM | Entity Framework Core |
| Database | Microsoft SQL Server |
| API Communication | REST / HTTP |

## Getting Started

### Prerequisites

Make sure you have the following installed:

- .NET 10 SDK
- Microsoft SQL Server
- Visual Studio or Visual Studio Code

### 1. Clone the Repository

```bash
git clone <YOUR_REPOSITORY_URL>
cd <YOUR_PROJECT_DIRECTORY>
```

### 2. Configure the Database

Update the connection string in `appsettings.json` to point to your SQL Server instance.

### 3. Apply Database Migrations

```bash
dotnet ef database update
```

### 4. Run the Application

```bash
dotnet restore
dotnet run
```

Ensure the application is running and its configured API endpoint is accessible.

## Project Purpose

This project was developed to simulate an HL7-compliant healthcare system for testing healthcare interoperability and middleware integration workflows.

It demonstrates practical implementation of:

- HL7 v2.5.1 message parsing and generation.
- Healthcare message handling and validation.
- ADT and ORM message processing.
- HL7 acknowledgment generation.
- RESTful API development.
- Entity Framework Core and database persistence.
- Structured message processing and error handling.

## License

Developed for educational and software engineering purposes.
