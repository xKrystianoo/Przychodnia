# Co mówić i co pokazać

Krystian prowadzi rezerwację i reguły. Igor prowadzi role, ekran, kartotekę i kolejkę. Przy swoim punkcie ta osoba klika i mówi. Druga nie wchodzi w słowo.

## Kto co zrobił

**Krystian Świąder — rezerwacja**

- model wizyty, slotu i godzin pracy oraz maszyna stanów w `src/Przychodnia.Domain`,
- rezerwacja w transakcji z `FOR UPDATE` w `ClinicStore.cs`,
- testy reguł w `tests/Przychodnia.Domain.Tests`,
- diagram stanu `02-stan.png` i sekwencji `03-sekwencja.png`.

**Igor Styczeń — role, ekran i powiadomienia**

- role pacjenta, lekarza i recepcji oraz REST API w `src/Przychodnia.Api`,
- ekrany React w `web`,
- kartoteka: diagnoza, zalecenia i historia pacjenta,
- RabbitMQ i panel „Powiadomienia z kolejki”,
- diagram przypadków `01-przypadki.png` i architektury `04-architektura.png`.

## Zanim wejdzie prowadzący

W katalogu `Przychodnia`, trzy terminale:

```powershell
docker compose up -d
dotnet run --project src/Przychodnia.Api
```

```powershell
cd web
npm run dev
```

Zostawcie otwarte:

- przeglądarkę na http://localhost:5173, wylogowaną, na stronie logowania,
- Visual Studio Code z folderem `Przychodnia`,
- rysunki z `docs/figures`.

Hasło wszędzie: `demo123`.

## 1. Wejście, około minuty

Pokażcie stronę logowania, jeszcze bez klikania.

Krystian:

„Temat to rezerwacja wizyt i zarządzanie przychodnią. Zależało nam na regułach, nie na samym CRUD. Ja zrobiłem model wizyty i slotu oraz regułę, że pacjent rezerwuje tylko wolny termin z godzin pracy lekarza. Konflikt dwóch rezerwacji rozstrzyga transakcja w bazie. Wizyta ma maszynę stanów: zaplanowana, zakończona, anulowana albo nieobecność.”

Igor:

„Ja zrobiłem trzy role: pacjent, lekarz i recepcja, ekran w React i API. Po zakończeniu wizyty lekarz zapisuje diagnozę i zalecenia, a pacjent widzi to w kartotece. Stos jest z karty: .NET 8, React, PostgreSQL i RabbitMQ. Warstwy to Domain, Application, Infrastructure i API. Powiadomienie idzie przez RabbitMQ i nie blokuje ekranu.”

Jeśli zapytają o poprzednią aplikację Laravel, mówi Igor: „To była wcześniejsza wersja. Na tę kartę zrobiliśmy projekt od nowa, bo tam brakowało recepcji, kartoteki, nieobecności, warstw, kolejki i testów reguł.”

## 2. Diagramy i dokumentacja

Otwierajcie po kolei pliki PNG z `docs/figures`. Przy każdym jednym zdaniem.

1. `04-architektura.png`, mówi Igor.  
   „React woła tylko API. Przypadki użycia są w Application i korzystają z reguł Krystiana w Domain. Baza i RabbitMQ są w Infrastructure, więc domena nie zna SQL ani kolejki.”

2. `01-przypadki.png`, mówi Igor.  
   „Pacjent rezerwuje i anuluje. Lekarz kończy wizytę i zapisuje kartotekę. Recepcja widzi całą przychodnię, może anulować i oznaczyć nieobecność, ale nie wpisuje diagnozy.”

3. `02-stan.png`, mówi Krystian.  
   „Ze stanu zaplanowana da się przejść tylko w zakończoną, anulowaną albo nieobecność. Zakończenie wymaga diagnozy i zaleceń. Anulowanie zwraca slot do grafiku. Nieobecność slotu nie zwalnia. Z powrotem nie ma przejścia.”

4. `03-sekwencja.png`, mówi Krystian.  
   „Rezerwacja blokuje wiersz slotu przez `SELECT FOR UPDATE`. Jak slot jest wolny, zapisujemy wizytę i od razu zwracamy odpowiedź do ekranu. Dopiero potem idzie komunikat do RabbitMQ. Ekran na kolejkę nie czeka.”

Dokumentacja uruchomienia i ograniczenia są w `README.md`. Ograniczenia mówcie dopiero na końcu, nie na wstępie.

## 3. Co jest zrobione

Krystian pokazuje w drzewie projektu:

- `src/Przychodnia.Domain` — wizyta, slot, godziny pracy, maszyna stanów,
- `src/Przychodnia.Application` — rezerwacja i zmiana statusu,
- `tests/Przychodnia.Domain.Tests` — testy reguł.

Igor pokazuje:

- `src/Przychodnia.Api` — REST i role,
- `web` — ekran pacjenta, lekarza i recepcji,
- fragment RabbitMQ w `src/Przychodnia.Infrastructure/Notifications`.

Igor, jeśli padnie pytanie o endpointy: „Pełne API jest pod http://localhost:5080/swagger.”

## 4. Pokaz działania

### Pacjent — klika i mówi Krystian

Zaloguj `jan@demo.pl` / `demo123`.

„Jan jest pacjentem. Szuka lekarza po specjalizacji albo mieście. Anna przyjmuje rano, Piotr po południu. Sloty są tylko z godzin pracy, co 30 minut. To jest mój model grafiku.”

Kliknij Annę, potem wolny przycisk **Rezerwuj**.

Krystian: „Wizyta od razu jest na liście jako zaplanowana. Zapis przeszedł w transakcji.”

Igor, wskazując panel po prawej: „Ten wpis «Nowa rezerwacja» nie jest częścią odpowiedzi HTTP. Dochodzi, gdy konsument odbierze komunikat z RabbitMQ. Ekran na to nie czekał.”

Krystian klika **Zajęty — pokaż odmowę**.

„Druga osoba tego samego slotu dostaje odmowę: termin jest już zajęty. To jest wynik transakcji, nie sprawdzenia tylko na ekranie.”

### Lekarz — klika i mówi Igor

Wyloguj się. Zaloguj `anna@demo.pl` / `demo123`.

„Anna widzi tylko swój kalendarz, nie wizyty Piotra. To jest ograniczenie roli lekarza.”

Przy wizycie, która jest jeszcze zaplanowana, najpierw kliknij **Zakończ i zapisz kartotekę** z pustymi polami.

Krystian: „Bez diagnozy i zaleceń moja reguła domeny nie pozwala zakończyć wizyty.”

Igor wpisuje diagnozę „Nadciśnienie” i zalecenia „Kontrola za miesiąc”, potem **Zakończ i zapisz kartotekę**.

„To ja podłączam ten formularz. Po zapisie wpis trafia do historii pacjenta.”

Jeśli zostanie druga zaplanowana wizyta, Igor klika **Nieobecność**. Krystian: „To jest status NoShow. Slot zostaje zajęty, bo termin już przepadł.”

### Kartoteka — mówi Igor

Wyloguj się. Znów `jan@demo.pl`. Zjedź na dół do **Kartoteka**.

„Jan widzi diagnozę i zalecenia tylko zakończonej wizyty. Anulowanej i nieobecności tu nie ma. To jest historia pacjenta, nie opinia o lekarzu.”

### Recepcja — mówi Igor

Wyloguj się. Zaloguj `recepcja@demo.pl` / `demo123`.

„Recepcja widzi wizyty obu lekarzy. Może anulować albo oznaczyć nieobecność. Nie ma formularza diagnozy, bo kartotekę zapisuje lekarz.”

## 5. Gdy zapytają o kod

Transakcja, odpowiada Krystian. Otwórz `src/Przychodnia.Infrastructure/Persistence/ClinicStore.cs` i pokaż `SELECT "Id" FROM time_slots ... FOR UPDATE` wewnątrz `BeginTransaction`.

„Najpierw blokujemy wiersz. Drugie żądanie czeka. Po odczycie statusu albo zapisujemy wizytę i oznaczamy slot jako zajęty, albo wycofujemy transakcję.”

Reguły bez bazy, też Krystian. Otwórz `tests/Przychodnia.Domain.Tests/AppointmentRulesTests.cs`.

„Testy domeny nie dotykają PostgreSQL. Sprawdzają zajęty slot, termin poza godzinami pracy, brak diagnozy, anulowanie i nieobecność. Osobny test dwóch połączeń jest w Infrastructure.Tests i wymaga CLINIC_IT=1.”

Jeśli zdążycie, w terminalu VS Code:

```powershell
dotnet test tests/Przychodnia.Domain.Tests
```

Osiem testów, wszystkie przechodzą.

RabbitMQ, tylko jeśli padnie pytanie. Odpowiada Igor. Przeglądarka http://localhost:15672, login `guest` / `guest`, kolejka `appointment.events`.

„Broker jest osobnym kontenerem. API publikuje zdarzenie po commitcie i nie czeka, aż ktoś wyśle maila.”

## 6. Zamknięcie

Krystian: „Od mojej strony na kartę są reguły rezerwacji, maszyna stanów i testy tych reguł.”

Igor: „Od mojej strony są role, ekran, kartoteka i kolejka, która nie blokuje interfejsu. Świadomie nie ma jeszcze maila, edycji urlopu w grafiku ani rejestracji konta. Powiadomienie jest zapisem z kolejki, a godziny pracy biorą się z danych startowych.”

Nie obiecujcie, że mail wychodzi, że grafik da się zmienić z ekranu i że Laravel z GitHuba spełnia tę kartę.
