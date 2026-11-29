# Igraonica – serverski deo

ASP.NET Core 10 Web API za rezervaciju termina proslava u igraonici JoyLand.
Projekat je organizovan po principima Onion arhitekture:

| Projekat | Sadrzaj | Zavisi od |
|---|---|---|
| `src/Igraonica.Domain` | entiteti, poslovna pravila, domenski izuzeci, interfejsi repozitorijuma | – |
| `src/Igraonica.Application` | servisi, DTO objekti, validatori, sabloni poruka | Domain |
| `src/Igraonica.Infrastructure` | EF Core i PostgreSQL, repozitorijumi, JWT, BCrypt, SMTP, pozadinski poslovi | Application, Domain |
| `src/Igraonica.WebAPI` | kontroleri, obrada gresaka, autentikacija, ulazna tacka | Application, Infrastructure |
| `tests/Igraonica.UnitTests` | testovi domena i servisa (bez baze) | Domain, Application |
| `tests/Igraonica.IntegrationTests` | testovi API-ja nad pravom PostgreSQL bazom | svi slojevi |

## Potrebno

- .NET SDK 10
- PostgreSQL 16 ili noviji (lokalno ili kroz Docker)
- Docker Desktop – za integracione testove i pokretanje u kontejnerima

## Pokretanje u razvoju

1. Pokrenuti bazu i Mailpit:
   ```bash
   cp .env.example .env        # upisati DB_PASSWORD i JWT_KEY
   docker compose up -d db mail
   ```
   Lozinka iz `.env` mora da se poklapa sa lozinkom u `appsettings.Development.json`
   (ili se connection string zadaje kroz `dotnet user-secrets`).
2. Pokrenuti API:
   ```bash
   dotnet run --project src/Igraonica.WebAPI
   ```
   API je dostupan na `http://localhost:5197`, a dokumentacija na `http://localhost:5197/scalar`.
   U razvojnom okruzenju migracije i pocetni podaci se primenjuju automatski.
3. Poslate poruke se pregledaju u Mailpit-u na `http://localhost:8025`.

### Probni nalozi

| Uloga | Adresa | Lozinka |
|---|---|---|
| Administrator | admin@joyland.local | Administrator123! |
| Klijent | roditelj@example.com | Roditelj123! |

## Pokretanje u kontejnerima

```bash
docker compose up --build
```

API: `http://localhost:5000`, posta: `http://localhost:8025`.
Za celu aplikaciju zajedno sa klijentskim delom koristi se `docker-compose.yml` u folderu iznad.

Van razvojnog okruzenja migracije se primenjuju samo ako je `Database__ApplyMigrations=true`,
a pocetni podaci samo ako je `Database__Seed=true`.

## Migracije

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add NazivMigracije --project src/Igraonica.Infrastructure --startup-project src/Igraonica.WebAPI --output-dir Persistence/Migrations
dotnet ef database update --project src/Igraonica.Infrastructure --startup-project src/Igraonica.WebAPI
```

## Testovi

```bash
dotnet test tests/Igraonica.UnitTests
dotnet test tests/Igraonica.IntegrationTests
```

Integracioni testovi za svako pokretanje podizu novu PostgreSQL instancu pomocu biblioteke
Testcontainers, pa Docker mora biti pokrenut. Ako treba da se koristi vec postojeca (prazna) baza,
connection string se zadaje promenljivom `IGRAONICA_TEST_DB`:

```bash
IGRAONICA_TEST_DB="Host=localhost;Port=5432;Database=igraonica_test;Username=postgres;Password=..." dotnet test tests/Igraonica.IntegrationTests
```

Pokrivenost koda:

```bash
dotnet test --collect:"XPlat Code Coverage"
```

## Slanje poste u produkciji

Za Gmail je potrebna lozinka za aplikacije (App Password). `Email__Username` i `Email__Password`
se zadaju kao promenljive okruzenja i ne cuvaju se u repozitorijumu.
