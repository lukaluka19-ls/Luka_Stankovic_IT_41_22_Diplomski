# Igraonica JoyLand – sistem za rezervaciju proslava

Diplomski rad: *Sistem za rezervaciju zakupa igraonice za malu decu i njihove roditelje*.

```
final/
├── backend/            ASP.NET Core 10 Web API (Onion arhitektura) + testovi
├── frontend/           React 19 + TypeScript + Vite klijentska aplikacija
├── docker-compose.yml  pokretanje cele aplikacije u kontejnerima
└── dijagrami/          slike i specifikacija dijagrama iz rada
```

---

## 1. Sta je potrebno instalirati

| Alat | Verzija | Za sta |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0 | serverski deo i testovi |
| [Node.js](https://nodejs.org/) | 20 ili noviji | klijentski deo |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | najnoviji | baza, Mailpit, integracioni testovi, pokretanje u kontejnerima |

Provera:

```bash
dotnet --list-sdks   # mora postojati 10.0.x
# ako ga nema: winget install Microsoft.DotNet.SDK.10
node --version       # v20 ili vise
docker --version
```

---

## 2. Najbrze: cela aplikacija u Docker-u

Iz foldera `final`:

```bash
cp backend/.env.example backend/.env     # Windows: copy backend\.env.example backend\.env
```

U `backend/.env` upisati sopstvenu lozinku baze (`DB_PASSWORD`) i JWT kljuc od najmanje 32 znaka (`JWT_KEY`), pa pokrenuti:

```bash
docker compose --env-file backend/.env up --build
```

| Adresa | Sta je |
|---|---|
| http://localhost:3000 | aplikacija |
| http://localhost:5000/scalar | dokumentacija API-ja |
| http://localhost:8025 | Mailpit – sve poslate poruke (potvrda naloga, rezervacije...) |

Zaustavljanje: `Ctrl+C`, pa `docker compose down`. Za brisanje i podataka baze: `docker compose down -v`.

---

## 3. Pokretanje u razvoju (backend i frontend odvojeno)

### 3.1 Baza i Mailpit

Iz foldera `final/backend`:

```bash
cp .env.example .env            # upisati DB_PASSWORD=igraonica_dev_2026 i JWT_KEY
docker compose up -d db mail
```

`DB_PASSWORD` mora biti isti kao lozinka u `src/Igraonica.WebAPI/appsettings.Development.json`
(podrazumevano `igraonica_dev_2026`).

> Bez Docker-a: instalirati PostgreSQL 16+, napraviti bazu `igraonica` i korisnika
> `igraonica_user` sa lozinkom `igraonica_dev_2026`. Poruke se tada ne salju dok se ne pokrene
> neki SMTP server na portu 1025, ali ostaju sacuvane u tabeli `OutboxMessages` i aplikacija radi normalno.

### 3.2 Backend

```bash
cd backend
dotnet run --project src/Igraonica.WebAPI
```

- API: http://localhost:5197
- dokumentacija: http://localhost:5197/scalar
- pri prvom pokretanju automatski se prave tabele i probni podaci (administrator, probni roditelj, paketi, termini)

### 3.3 Frontend

U drugom terminalu:

```bash
cd frontend
npm install
npm run dev
```

Aplikacija: http://localhost:5173. Zahtevi ka `/api` se automatski prosledjuju backend-u na portu 5197.

### 3.4 Probni nalozi

| Uloga | Adresa | Lozinka |
|---|---|---|
| Administrator | admin@joyland.local | Administrator123! |
| Roditelj (klijent) | roditelj@example.com | Roditelj123! |

Novi nalog: registracija → poruka za potvrdu u Mailpit-u (http://localhost:8025) → klik na link → prijava.

---

## 4. Testovi

```bash
cd backend
dotnet test tests/Igraonica.UnitTests          # 134 jedinicna testa, ne treba baza
dotnet test tests/Igraonica.IntegrationTests   # 66 integracionih testova, Docker Desktop mora biti pokrenut
dotnet test                                    # svi testovi
```

Integracioni testovi sami podizu privremenu PostgreSQL bazu u kontejneru (Testcontainers) i brisu je na kraju.
Ako Docker nije dostupan, moze se koristiti postojeca prazna baza:

```bash
# PowerShell
$env:IGRAONICA_TEST_DB="Host=localhost;Port=5432;Database=igraonica_test;Username=igraonica_user;Password=igraonica_dev_2026"
dotnet test tests/Igraonica.IntegrationTests
```

Pokrivenost koda:

```bash
dotnet test tests/Igraonica.UnitTests --collect:"XPlat Code Coverage"
```

Frontend (provera tipova, build i lint):

```bash
cd frontend
npm run build
npm run lint
```

---

## 5. Cesti problemi

| Problem | Resenje |
|---|---|
| `MSB1003: Specify a project or solution file` ili `A compatible .NET SDK was not found` | nije instaliran .NET 10 SDK (stariji SDK ne prepoznaje `.slnx`): `winget install Microsoft.DotNet.SDK.10`, zatvoriti i ponovo otvoriti terminal |
| `Jwt:Key mora biti podesen` | u `.env` (Docker) ili `appsettings.Development.json` kljuc mora imati bar 32 znaka |
| backend ne moze da se poveze na bazu | proveriti da li radi `docker compose ps` i da li se lozinke poklapaju |
| port 5432 je zauzet | lokalno je vec pokrenut PostgreSQL – zaustaviti ga ili promeniti port u `backend/docker-compose.yml` |
| frontend prikazuje greske 404/500 za `/api` | backend nije pokrenut na portu 5197 |
| ne stize poruka za potvrdu | otvoriti http://localhost:8025; u razvoju se poruke ne salju na prave adrese |
| integracioni testovi: `Docker is either not running` | pokrenuti Docker Desktop ili koristiti `IGRAONICA_TEST_DB` |

Detaljnije: `backend/README.md` i `frontend/README.md`.
