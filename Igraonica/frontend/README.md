# Igraonica – klijentska aplikacija

React 19 + TypeScript + Vite aplikacija za zakazivanje proslava u igraonici.

## Pokretanje

```bash
npm install
npm run dev
```

Aplikacija se otvara na `http://localhost:5173`. Vite prosledjuje sve zahteve
`/api/*` serverskoj aplikaciji na `http://localhost:5197` (podesavanje u `vite.config.ts`),
pa serverski deo mora biti pokrenut (pogledati `../backend/README.md`).

## Skripte

| Komanda | Opis |
|---|---|
| `npm run dev` | razvojni server |
| `npm run build` | provera tipova i produkcijski build u `dist/` |
| `npm run lint` | staticka analiza koda (oxlint) |
| `npm run generate:api` | ponovno generisanje `src/api/generated/schema.ts` iz OpenAPI opisa |

## Struktura

```
src/
  api/            HTTP klijent, pozivi prema serveru i generisani tipovi
  components/     zajednicke komponente (layout, ui)
  features/       komponente i hook-ovi po funkcionalnostima (auth, reservations, admin, packages)
  lib/            stanje prijave, formatiranje, konstante
  pages/          stranice aplikacije
```

## Docker

```bash
docker build -t igraonica-web .
docker run -p 8080:80 igraonica-web
```

Nginx sluzi staticke fajlove i prosledjuje `/api` servisu `api` (pogledati `nginx.conf`).
