# AuthLab

A production-ready ASP.NET Core Web API starter with JWT authentication, Google OAuth, email OTP verification, PostgreSQL (via EF Core), FluentValidation, HybridCache, rate limiting, and Scalar API docs.

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/download/)
- An SMTP account (e.g. Gmail App Password)

### 1. Configure environment variables

The application reads its configuration from a `.env` file located in the `AuthLab/` project directory.

Copy the provided template and fill in your values:

```bash
cp AuthLab/.env.template AuthLab/.env
```

Then open `AuthLab/.env` and set each value:

```env
# PostgreSQL
DB_HOST=db_host
DB_NAME=yourdbName
DB_USERNAME=your_username
DB_PASSWORD=your_db_password
DB_PORT=5432

# SMTP (email / OTP)
SMTP_HOST=smtp.gmail.com
SMTP_PORT=587
SMTP_USERNAME=your_email@gmail.com
SMTP_PASSWORD=your_password
SMTP_FROM_EMAIL=your_email@gmail.com
SMTP_FROM_NAME=AuthLabSupport

# PII hashing (must be ≥ 64 characters)
PII_HASHING_KEY=your_minimum_of_64_characters_hashing_key_for_personal_identifiable_information

# JWT
JWT_SECRET_KEY=your_super_secure_json_web_token_signing_key_for_your_secure_auth_for_stronger_app
JWT_AUDIENCE=your_jwt_audience
JWT_ISSUER=your_jwt_issuer
```

> [!IMPORTANT]
> **Never commit `.env` to source control.** It is already listed in `.gitignore`. Only commit `.env.template`.

### 2. Apply database migrations

```bash
dotnet ef database update --project AuthLab
```

### 3. Run the API

```bash
dotnet run --project AuthLab
```

The Scalar API reference will be available at `https://localhost:{port}/scalar/v1` when running in Development mode.

## Project Structure

```
AuthLab/
├── AuthLab/                  # Main Web API project
│   ├── Features/
│   │   ├── Auth/             # JWT, Google OAuth, OTP, onboarding
│   │   ├── Email/            # MailKit email / OTP dispatch
│   │   ├── RateLimiting/     # Rate limiter configuration
│   │   ├── cache/            # HybridCache setup
│   │   └── ApiResponseFactory/
│   ├── Common/
│   │   ├── Data/             # EF Core DbContext & migrations
│   │   └── Exceptions/       # Global exception handler
│   ├── .env.template         # ← copy this to .env and fill in values
│   └── Program.cs
├── AuthLab.Test/             # xUnit unit tests
├── Directory.Packages.props  # Central Package Management
└── AuthLab.slnx
```

## License

MIT
