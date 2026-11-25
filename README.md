# Przychodnia — rezerwacja wizyt

Projekt na spotkanie i pod ocenę 5.0. Autorzy: Krystian Świąder (rezerwacja, stany, transakcja, testy) i Igor Styczeń (role, API, ekran, kartoteka, RabbitMQ).

Stos: **.NET 8**, **React**, **PostgreSQL**, **RabbitMQ**.

Warstwy:

- `src/Przychodnia.Domain` — Patient, Doctor, Appointment, godziny pracy, slot, maszyna stanów
- `src/Przychodnia.Application` — przypadki użycia, bez bazy i bez kolejki
- `src/Przychodnia.Infrastructure` — EF Core, transakcja `FOR UPDATE`, publisher i konsument RabbitMQ
- `src/Przychodnia.Api` — REST API
- `web` — ekran pacjenta, lekarza i recepcji
- `tests/Przychodnia.Domain.Tests` — reguły rezerwacji i przejść statusu

## Uruchomienie na spotkanie

Trzy terminale, katalog `Przychodnia`.

```powershell
docker compose up -d
```

```powershell
dotnet run --project src/Przychodnia.Api
```

```powershell
cd web
npm install
npm run dev
```

Aplikacja: http://localhost:5173  
API i Swagger: http://localhost:5080/swagger  
RabbitMQ: http://localhost:15672 (guest / guest)

Hasło wszystkich kont: `demo123`

| E-mail | Rola |
|---|---|
| jan@demo.pl | pacjent |
| ewa@demo.pl | pacjentka, ma już jedną wizytę |
| anna@demo.pl | lekarz, kardiologia, pn–pt 08:00–12:00 |
| piotr@demo.pl | lekarz, medycyna rodzinna, pn–pt 12:00–16:00 |
| recepcja@demo.pl | recepcja |

Baza tworzy się przy pierwszym starcie API. Żeby wyczyścić dane: zatrzymaj API, potem `docker compose down -v` i uruchom ponownie.

Testy reguł, bez Dockera:

```powershell
dotnet test tests/Przychodnia.Domain.Tests
```

## Co pokazać

1. Zaloguj Jana. Wybierz Annę Lewandowską. Godziny pracy są na karcie lekarza, a lista zawiera tylko sloty z tych godzin.
2. Kliknij wolny termin. Odpowiedź wraca od razu. Po chwili w panelu „Powiadomienia z kolejki” pojawia się wpis z RabbitMQ. Ekran nie czekał na kolejkę.
3. Kliknij „Zajęty — pokaż odmowę” przy wizycie Ewy. API zwraca 409, bo rezerwacja bierze blokadę wiersza w transakcji i odrzuca zajęty slot.
4. Wyloguj się. Zaloguj `anna@demo.pl`. W kalendarzu dokończ wizytę: diagnoza i zalecenia. Bez obu pól domena odrzuca zakończenie. Potem albo oznacz inną wizytę jako nieobecność.
5. Wróć na Jana. W kartotece widać diagnozę i zalecenia tylko zakończonej wizyty.
6. Zaloguj recepcję. Widzi wizyty obu lekarzy i może anulować albo oznaczyć nieobecność. Nie zapisuje diagnozy.

Ścieżka statusu: `Scheduled → Completed / Cancelled / NoShow`. Anulowanie zwalnia slot. Nieobecność i zakończenie go nie zwalniają. Ze stanu końcowego nie ma powrotu.

## Ograniczenia

- Powiadomienie jest zapisem konsumenta kolejki, nie e-mailem ani SMS-em.
- Konsument działa w procesie API. Broker RabbitMQ jest osobnym kontenerem. Wydzielenie workera do drugiego procesu jest tym samym kontraktem kolejki.
- Grafik na najbliższe dni powstaje przy starcie z godzin pracy. W interfejsie nie ma jeszcze urlopu ani edycji godzin.
- Nie ma samodzielnej rejestracji. Konta są w seederze.
- Płatności nie wchodzą w kartę oceny i ich tu nie ma.
- Konflikt jest zabezpieczony transakcją i `SELECT … FOR UPDATE`. Testy pokrywają regułę domeny. Osobnego testu dwóch równoległych połączeń do PostgreSQL jeszcze nie ma.
