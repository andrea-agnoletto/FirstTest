# TODO list — .NET 11

A two-project TODO list app:

- **TodoList.Web**: Blazor WebAssembly interface
- **TodoList.Api**: ASP.NET Core Minimal Web API
- **Storage**: `src/TodoList.Api/Data/todos.json` (no database)

## Run

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), then start the API and web client in two terminals:

```powershell
dotnet run --project .\src\TodoList.Api
dotnet run --project .\src\TodoList.Web
```

Open `https://localhost:5002`. The API runs at `https://localhost:7001`; update `src/TodoList.Web/wwwroot/appsettings.json` if you use a different API URL.

## API

`GET`, `POST` `/api/todos` and `GET`, `PUT`, `DELETE` `/api/todos/{id}` are available. Changes are serialized safely to the JSON file by the API process.

## Credential verification

Create `src/TodoList.Api/Data/credential.json` as a JSON array of accounts. Generate each password hash locally with:

```powershell
dotnet run --project .\src\TodoList.Api -- --hash-password
```

Enter the password at the prompt; it is not echoed. Copy the resulting hash into the file:

```json
[
  { "email": "user@example.com", "passwordHash": "paste-generated-hash-here" }
]
```

The credential file is ignored by Git. Keep it private and provision it separately for each deployment. Email matching ignores case and surrounding whitespace; passwords are matched exactly. A missing or malformed credential file is a server error.

Send `POST /api/auth/login` with JSON containing `email` and `password` over HTTPS. Success returns a bearer access token, incorrect credentials return 401, and missing values return 400. Pass the access token in the `Authorization: Bearer <token>` header for TODO endpoints. Tokens expire after 30 minutes.

The web app stores the token in session storage for the current browser tab, restores it on refresh, and clears it on sign-out or expiry. Sign-out removes the local token; a copied token remains valid until it expires. Protect the API with HTTPS in deployments. The API uses ASP.NET Core Data Protection keys to protect tokens; keep the key ring private and persistent across restarts, and share it securely between API instances. See [Data Protection configuration](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview) for deployment options. The API's login response also contains a refresh token, but this application does not expose a refresh endpoint or use it.
