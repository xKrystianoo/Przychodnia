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
- `tests/Przychodnia.Infrastructure.Tests` — dwie równoległe rezerwacje jednego slotu, tylko przy `CLINIC_IT=1`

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
| ewa@demo.pl | pacjentka, ma zaplanowaną wizytę u Anny i jedną zakończoną w kartotece |
| anna@demo.pl | lekarz, kardiologia, pn–pt 08:00–12:00, Warszawa |
| piotr@demo.pl | lekarz, medycyna rodzinna, pn–pt 12:00–16:00, Warszawa |
| recepcja@demo.pl | recepcja |

Pozostali lekarze też mają hasło `demo123`. Wyszukiwarka na koncie pacjenta filtruje ich po specjalizacji, mieście i nazwisku.

| E-mail | Specjalizacja | Godziny | Miasto |
|---|---|---|---|
| katarzyna@demo.pl | dermatologia | pn–pt 09:00–13:00 | Kraków |
| tomasz@demo.pl | ortopedia | pn–pt 10:00–15:00 | Warszawa |
| magdalena@demo.pl | pediatria | pn–pt 08:00–13:00 | Gdańsk |
| adam@demo.pl | neurologia | pn–pt 11:00–16:00 | Wrocław |
| joanna@demo.pl | laryngologia | pn–pt 08:00–12:00 | Poznań |
| marek@demo.pl | ginekologia | pn–pt 14:00–18:00 | Warszawa |

Baza tworzy się przy pierwszym starcie API. Żeby wyczyścić dane: zatrzymaj API, potem `docker compose down -v` i uruchom ponownie.

Testy reguł, bez Dockera:

```powershell
dotnet test tests/Przychodnia.Domain.Tests
```

Test dwóch równoległych rezerwacji tego samego slotu, przy działającym PostgreSQL:

```powershell
$env:CLINIC_IT = "1"
dotnet test tests/Przychodnia.Infrastructure.Tests
```

## Co pokazać

1. Zaloguj Jana. Wyszukaj kardiologię albo kliknij Annę Lewandowską. Godziny pracy są na karcie lekarza, a lista zawiera tylko sloty z tych godzin.
2. Kliknij wolny termin. Odpowiedź wraca od razu. Po chwili w panelu „Powiadomienia z kolejki” pojawia się wpis z RabbitMQ. Ekran nie czekał na kolejkę.
3. Kliknij „Zajęty — pokaż odmowę” przy wizycie Ewy. API zwraca 409, bo rezerwacja bierze blokadę wiersza w transakcji i odrzuca zajęty slot.
4. Wyloguj się. Zaloguj `anna@demo.pl`. W kalendarzu dokończ wizytę: diagnoza i zalecenia. Bez obu pól domena odrzuca zakończenie. Potem albo oznacz inną wizytę jako nieobecność.
5. Wróć na Jana. W kartotece widać diagnozę i zalecenia tylko zakończonej wizyty.
6. Zaloguj recepcję. Widzi wizyty obu lekarzy i może anulować albo oznaczyć nieobecność. Nie zapisuje diagnozy.

## Maszyna stanów

Ścieżka: `Scheduled → Completed / Cancelled / NoShow`.

- Zakończenie (`Completed`) zapisuje lekarz prowadzący i wymaga diagnozy oraz zaleceń. Slot zostaje zajęty.
- Anulowanie (`Cancelled`) może zrobić pacjent (swoją wizytę), lekarz (swoją) albo recepcja. Slot wraca do grafiku.
- Nieobecność (`NoShow`) oznacza lekarz albo recepcja. Slot zostaje zajęty, bo termin już przepadł.
- Ze stanu końcowego nie ma powrotu. Drugie zakończenie, anulowanie albo nieobecność domena odrzuca.

Rysunek: `docs/figures/02-stan.png`.

## Konflikt slotu w transakcji

Rezerwacja w `ClinicStore.InTransactionAsync` otwiera transakcję, a `LockSlotAsync` wykonuje w niej `SELECT "Id" FROM time_slots WHERE "Id" = … FOR UPDATE`. Drugie żądanie tego samego terminu czeka na blokadzie. Po odczycie wiersza albo zapisujemy wizytę i oznaczamy slot jako zajęty, albo wycofujemy transakcję i API zwraca 409. Odpowiedź HTTP wraca po commicie, a komunikat do RabbitMQ idzie dopiero potem — ekran nie czeka na kolejkę.

Rysunek: `docs/figures/03-sekwencja.png`.

## Ograniczenia

- Powiadomienie jest zapisem konsumenta kolejki, nie e-mailem ani SMS-em.
- Konsument działa w procesie API. Broker RabbitMQ jest osobnym kontenerem. Wydzielenie workera do drugiego procesu jest tym samym kontraktem kolejki.
- Grafik na najbliższe dni powstaje przy starcie z godzin pracy. W interfejsie nie ma jeszcze urlopu ani edycji godzin.
- Nie ma samodzielnej rejestracji. Konta są w seederze.
- Płatności nie wchodzą w kartę oceny i ich tu nie ma.
- Konflikt jest zabezpieczony transakcją i `SELECT … FOR UPDATE`. Testy domeny sprawdzają regułę bez bazy. Test dwóch połączeń jest w `tests/Przychodnia.Infrastructure.Tests` i startuje tylko przy `CLINIC_IT=1`.
