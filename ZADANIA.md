# Zadania: logowanie numerem telefonu i kodem SMS

Tracker realizacji. Zadania wykonywane są **po kolei**, po jednym na raz.
Pełna analiza techniczna i uzasadnienie decyzji: <https://claude.ai/code/artifact/d96e286f-c209-422f-aa87-0dce55742560>

## Jak korzystać z tego pliku

1. Kolejne zadanie do realizacji = **pierwsze z góry ze statusem `⬜ Oczekuje`**.
2. Zadanie jest ukończone wyłącznie wtedy, gdy spełnia **wszystkie** punkty z „Ukończone, gdy”,
   w tym `dotnet test` na zielono i `dotnet build` bez ostrzeżeń.
3. Zadanie jest **zrobione dopiero po scaleniu do `main`**. Obieg: gałąź z `main` → praca →
   zielony `dotnet test` → przegląd kodu przez właściciela repozytorium → scalenie i push.
   Zielone testy nie są zgodą na scalenie, tylko warunkiem przedstawienia kodu do przeglądu.
4. Po scaleniu: status na `✅ Zrobione`, data i skrót commita w nawiasie.
5. Testy jednostkowe powstają **razem z kodem zadania**, nie w osobnym etapie na końcu.
6. Zadania 12 i 13 nie mają testów jednostkowych (weryfikacja ręczna / decyzja wdrożeniowa) —
   jest to zaznaczone jawnie, nie jest przeoczeniem.

## Ustalenia obowiązujące we wszystkich zadaniach

- Numer telefonu: **dokładnie 9 cyfr**, wzorzec `^[1-9][0-9]{8}$`, bez spacji i znaków specjalnych.
- `+48` jest stałą w kodzie (`PhoneNumber.CountryCode`), doklejaną **wyłącznie** w `ISmsSender`.
  Baza nie przechowuje kierunkowego.
- Obsługiwane są tylko numery polskie.
- Logowanie członka: numer → kod SMS (6 cyfr). Logowanie admina: login + hasło (zostaje na stałe).
- Bramka na czas developmentu: **SMS Gate** (telefon z Androidem, tryb Local Server).
  Wybór płatnej bramki to zadanie 13, przy wdrożeniu produkcyjnym.
- Role: `Administrator`, `Dostęp rozszerzony`, `Dostęp ograniczony`. Jedna rola na konto.

## Standardy kodu

Obowiązują w **każdym** zadaniu — są częścią „Ukończone, gdy”, nawet jeśli nie są tam wypisane.
Nowy kod pisany od razu zgodnie z listą; przy dotykaniu istniejącego pliku braki nadrabiane
w zakresie, który i tak jest zmieniany, bez rozszerzania zadania na cały projekt.

1. **Bez blokowania async.** Żadnego `.Result`, `.Wait()`, `async void`,
   `GetAwaiter().GetResult()`. `await` nieprzerwanie od akcji kontrolera w dół.
2. **Bez N+1 i zapytań w pętli.** Projekcja `Select` z podzapytaniami skorelowanymi zamiast
   pętli z `await` w środku; `Include` tam, gdzie potrzebny cały graf.
   *Świadomy wyjątek:* `DbInitializer` zakłada role w pętli — kilka iteracji raz przy starcie.
3. **`CancellationToken` wszędzie.** Parametr akcji kontrolera i przekazanie go do każdego
   wywołania EF (`ToListAsync`, `FirstOrDefaultAsync`, `AnyAsync`, `SaveChangesAsync`) oraz do
   `HttpClient`. Każdy nowy kontroler dostaje test refleksyjny na wzór
   `Kazda_akcja_async_ma_parametr_CancellationToken` — nowa akcja bez tokenu ma zapalić test,
   nie przejść niezauważona.
   *Świadome wyjątki:* `DbInitializer` (biegnie przy starcie, nie w żądaniu) oraz te metody
   Identity, które nie mają przeciążenia z tokenem.
4. **Bez pustych `catch`.** `catch` wyłącznie z filtrem `when` i realną obsługą; wyjątki
   nieprzewidziane muszą lecieć dalej. Anulowanie (`OperationCanceledException`) nie jest
   błędem do połknięcia.
5. **Żadnego endpointu bez autoryzacji.** Domyślnie zamknięte globalnym `AuthorizeFilter`,
   każde `[AllowAnonymous]` świadome i policzalne, każda akcja `POST`
   z `[ValidateAntiForgeryToken]`.
6. **Żadnych danych wrażliwych w logach.** Bez numerów telefonu, kodów SMS, PESEL-i, haseł
   i tokenów. Numer telefonu jest w tej aplikacji loginem, więc maskowanie (`600***200`) jest
   obowiązkowe — **najpóźniej w zadaniu 8**, razem z nową ścieżką logowania, nie w zadaniu 11.

## Stan realizacji

| # | Zadanie | Status |
|---|---|---|
| 1 | Projekt testowy | ✅ Zrobione |
| 2 | Uporządkowanie modelu członka | ✅ Zrobione |
| 3 | `PhoneNumber` i walidator numeru | ⬜ Oczekuje |
| 4 | Unikalność numeru w bazie | ⬜ Oczekuje |
| 5 | Role i powiązanie konta z członkiem | ⬜ Oczekuje |
| 6 | `ISmsSender` i SMS Gate | ⬜ Oczekuje |
| 7 | `LoginCode` i `LoginCodeService` | ⬜ Oczekuje |
| 8 | Ekrany logowania | ⬜ Oczekuje |
| 9 | Panel administratora | ⬜ Oczekuje |
| 10 | „Moje dane” | ⬜ Oczekuje |
| 11 | Utwardzenie i audyt | ⬜ Oczekuje |
| 12 | SMS Gate na środowisku dev | ⬜ Oczekuje |
| 13 | Wybór płatnej bramki | ⬜ Oczekuje |

### Zadania poza ścieżką logowania

Zlecone osobno przez właściciela repozytorium, nie są częścią logowania numerem telefonu.
Numeracja ciągnie się dalej, żeby nie mieszać dwóch list.

| # | Zadanie | Status |
|---|---|---|
| 14 | Składki: wymiar roczny i liczba osób | ✅ Zrobione |
| 15 | Składki: ekran rozliczenia roku i formularz wpłaty | ✅ Zrobione |

Status `🔎 W przeglądzie` oznacza: kod gotowy, testy zielone, gałąź czeka na przegląd
właściciela repozytorium. Zgodnie z punktem 3 „Jak korzystać z tego pliku" to **nie** jest
jeszcze `✅ Zrobione` — zrobione dopiero po scaleniu do `main`.

Zadania 14 i 15 zostały scalone **na polecenie właściciela repozytorium, bez etapu
przeglądu**. Odnotowane, bo punkt 3 przewiduje przegląd przed scaleniem — odstępstwo było
świadomą decyzją, nie przeoczeniem.

---

### Zadanie 1 — Projekt testowy

**Status:** ✅ Zrobione (2026-10-26, gałąź `zadanie-01-projekt-testowy`)

**Cel.** Każde następne zadanie kończy się zielonym `dotnet test`, więc miejsce na testy musi
istnieć przed pierwszą linią kodu produkcyjnego.

**Zakres**

- `tests/MKS.DeepWater.Web.Tests/` — xUnit, `net10.0`, referencja do projektu webowego.
- Pakiety: `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`,
  `Microsoft.EntityFrameworkCore.Sqlite`.
- Asercje: wbudowane `Assert` z xUnit. **Bez FluentAssertions** — wersje 8+ mają licencję
  komercyjną, a projekt nie potrzebuje niczego ponad standard.
- Dodanie projektu do `MKS.DeepWater.slnx`.
- Helper `TestDb.Create()` tworzący `ApplicationDbContext` na **SQLite in-memory**
  (`Microsoft.Data.Sqlite` z `Data Source=:memory:`, otwarte połączenie trzymane przez czas testu).
  Nie `EF Core InMemory`: ten provider **nie wymusza unikalnych indeksów** i nie zwraca
  `SqliteException 19`, więc testy z zadania 4 dałyby fałszywą zieloność.

**Pliki**

- `tests/MKS.DeepWater.Web.Tests/MKS.DeepWater.Web.Tests.csproj`
- `tests/MKS.DeepWater.Web.Tests/TestDb.cs`
- `tests/MKS.DeepWater.Web.Tests/TestDbTests.cs`
- `MKS.DeepWater.slnx` (modyfikacja)

**Testy jednostkowe**

- `TestDb_tworzy_baze_z_migracjami` — kontekst wstaje, `Members` i `Users` są puste.
- `TestDb_ma_unikalny_indeks_w_schemacie` — `sqlite_master` zawiera
  `IX_Members_MembershipNumber` ze słowem `UNIQUE`.
- `TestDb_wymusza_unikalny_indeks` — dwa rekordy z tym samym `MembershipNumber` dają
  `DbUpdateException` z `SqliteErrorCode 19`.
- `Bez_indeksu_ten_sam_numer_przechodzi` — kontrola negatywna: po `DROP INDEX` ten sam zapis
  przechodzi i w bazie są dwa rekordy.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 4/4 zielone
- [x] sonda potrafi dać wynik negatywny — dowiedzione automatycznie przez
      `Bez_indeksu_ten_sam_numer_przechodzi`

**Zrealizowano inaczej, niż planowano.** Pierwotny warunek brzmiał „test unikalności czerwieni się
po usunięciu `.IsUnique()` z `OnModelCreating`, sprawdzone ręcznie raz”. To nie działa: schemat
bazy testowej powstaje z **migracji**, a nie z modelu, więc zmiana w `OnModelCreating` nie zdejmuje
indeksu z już zmigrowanej bazy. Kontrola negatywna robi to poprawnie — zdejmuje indeks z bazy
(`DROP INDEX`) i sprawdza, że zapis wtedy przechodzi. Dodatkowo doszedł test odczytujący definicję
indeksu z `sqlite_master`, który wykryje brak migracji albo utratę indeksu.

**Pakiety faktycznie użyte:** `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3,
`xunit.runner.visualstudio` 3.1.4, `Microsoft.EntityFrameworkCore.Sqlite` 10.0.13.
`coverlet.collector` ze szablonu usunięty — nieużywany.

---

### Zadanie 2 — Uporządkowanie modelu członka

**Status:** ✅ Zrobione (2026-10-26, commity `d1c26f7`, `d34ab1f`)

**Cel.** Model odzwierciedla dane, które spółka faktycznie zbiera. Wykonane **przed** pracą nad
numerem telefonu, żeby zadania 3 i 4 nie przepisywały pól, które zaraz znikają.

**Zakres**

- Usunięcie z `Member`: `NationalId` (PESEL), `Email`, `BirthDate`, `JoinDate`, `LeaveDate` —
  spółka tych danych nie zbiera.
- Jeden adres na członka, wprost na rekordzie: `Street`, `HouseNumber`, `PostalCode`, `City`.
  Bez numeru lokalu i kraju. Kod pocztowy walidowany wzorcem `^\d{2}-\d{3}$` i wymagany razem
  z resztą adresu - bez niego nie da się wysłać korespondencji listownej.
- Usunięcie encji `Address`, enuma `AddressType`, `DbSet<Address>`, filtru zapytań na adresach
  i helpera `PrimaryAddress`.
- `Member.FormatAddress` i `AddressLine` — składanie adresu w jednym miejscu, z pominięciem
  części, których nie podano.
- `MemberListItem`: adres składany **po** odczycie z bazy, nie w zapytaniu — konkatenacja w SQL-u
  z wartościami `NULL` dałaby pusty wynik dla adresu wpisanego częściowo.
- Migracja `SimplifyMemberModel`: nowe kolumny → **przeniesienie adresu podstawowego**
  (`ORDER BY Type, Id LIMIT 1`, razem z kodem pocztowym) → usunięcie tabeli `Addresses`
  i zbędnych kolumn. Kolejność jest istotna: odwrotna gubi adresy.
- `MemberStatus` zostaje bez zmian (`Active` / `Suspended` / `Former`) — status członkostwa
  nie zależał od `LeaveDate`.

**Pliki**

- `src/MKS.DeepWater.Web/Data/Migrations/…_SimplifyMemberModel.cs`
- `tests/MKS.DeepWater.Web.Tests/MemberModelTests.cs`
- (mod) `Models/Domain/Member.cs`, `Models/Domain/Enums.cs`
- (mod) `Models/ViewModels/MemberFormViewModel.cs`, `MemberListViewModel.cs`
- (mod) `Data/ApplicationDbContext.cs`, `Data/DbInitializer.cs`
- (mod) `Controllers/MembersController.cs`
- (mod) `Views/Members/_MemberForm.cshtml`, `Index.cshtml`, `Delete.cshtml`
- (usunięte) `Models/Domain/Address.cs`

**Testy jednostkowe**

- `Tabela_czlonkow_nie_ma_usunietej_kolumny` — 5 przypadków, po jednym na usunięte pole;
  czytane z `sqlite_master`, nie z modelu C#.
- `Tabela_adresow_nie_istnieje`.
- `Adres_zapisuje_sie_na_rekordzie_czlonka` — zapis i odczyt drugim kontekstem.
- `AddressLine_pomija_brakujace_czesci` — 7 przypadków układu polskiego
  („Morska 14, 81-001 Gdynia"), w tym sam adres bez miejscowości, sam kod z miejscowością
  i pusty adres.
- `Niekompletny_adres_jest_odrzucany` — podana tylko ulica → błędy na `HouseNumber`,
  `PostalCode` i `City`.
- `Sam_kod_pocztowy_wymaga_reszty_adresu` — wpisanie samego kodu uruchamia regułę kompletności.
- `Pusty_adres_jest_dozwolony`, `Kompletny_adres_przechodzi_walidacje`.
- `Lista_czlonkow_pokazuje_adres_z_pol_rekordu` — przez `MembersController.Index`.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 28/28 zielone
- [x] migracja sprawdzona na **kopii** istniejącej bazy: adresy wraz z kodami pocztowymi
      przeniesione, usunięte kolumny i tabela `Addresses` nie istnieją

---

### Zadanie 3 — `PhoneNumber` i walidator numeru

**Status:** ⬜ Oczekuje

**Cel.** Jedno miejsce w aplikacji, które wie, czym jest numer telefonu i jak wygląda `+48`.
Czysta logika, bez bazy — najtańsze do przetestowania i podstawa wszystkiego dalej.

**Zakres**

- `PhoneNumber`: `CountryCode = "+48"`, `Pattern` (`^[1-9][0-9]{8}$`), `IsValid`,
  `ToGatewayFormat`, `ToDisplay`, `LooksLikeMobile`.
- Prefiksy komórkowe UKE w jednej tablicy: `45, 50, 51, 53, 57, 60, 66, 69, 72, 73, 78, 79, 88`,
  z komentarzem, że lista jest ruchoma i służy **tylko** do ostrzeżenia.
- `[PolishMobileNumber]` — atrybut walidacji, komunikat:
  „Numer telefonu to 9 cyfr, bez spacji i znaków specjalnych.”

**Pliki**

- `src/MKS.DeepWater.Web/Services/PhoneNumber.cs`
- `src/MKS.DeepWater.Web/Models/Validation/PolishMobileNumberAttribute.cs`
- `tests/MKS.DeepWater.Web.Tests/PhoneNumberTests.cs`

**Testy jednostkowe**

- `IsValid_przyjmuje_dziewiec_cyfr` — `600100200` → `true`.
- `IsValid_odrzuca_spacje_i_znaki_specjalne` — `600 100 200`, `600-100-200`, `+48600100200`,
  `0048600100200`, `(600)100200` → wszystkie `false`.
- `IsValid_odrzuca_zla_dlugosc` — 8 cyfr, 10 cyfr, pusty, `null` → `false`.
- `IsValid_odrzuca_wiodace_zero` — `0600100200` i `012345678` → `false`.
- `IsValid_odrzuca_litery` — `60010020a` → `false`.
- `ToGatewayFormat_doklada_kierunkowy` — `600100200` → `+48600100200`.
- `ToDisplay_formatuje_w_trzy_grupy` — `600100200` → `600 100 200`; `null` → pusty string.
- `LooksLikeMobile_rozpoznaje_prefiksy` — `600100200` → `true`; `581234567` (stacjonarny Gdańsk)
  → `false`.
- `Atrybut_zwraca_komunikat_o_dziewieciu_cyfrach` — `GetValidationResult` dla `600 100 200`
  zwraca błąd z oczekiwanym tekstem.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] żadne miejsce w kodzie poza `PhoneNumber` nie zawiera literału `"+48"`

---

### Zadanie 4 — Unikalność numeru w bazie

**Status:** ⬜ Oczekuje

**Cel.** Numer telefonu staje się jednoznacznym identyfikatorem członka: unikalnym także wśród
miękko usuniętych rekordów i niemożliwym do wpisania w złym formacie.

**Zakres**

- `Member.PhoneNumber` → `[StringLength(9)]`, `[PolishMobileNumber]`.
- `ApplicationDbContext`: `HasIndex(m => m.PhoneNumber).IsUnique()`.
- Migracja `NormalizePhoneNumbers`: ręczny `Sql()` czyszczący istniejące numery
  (usunięcie separatorów, obcięcie prefiksów `0048` / `48` / `0` po długości, wyzerowanie
  tego, czego nie da się zinterpretować), **potem** założenie indeksu. Kolejność jest istotna.
- `MembersController`: `ValidatePhoneNumberAsync(numer, excludeId)` z `IgnoreQueryFilters()`,
  `IsUniqueConflict(ex, "Members.PhoneNumber")`, komunikat o zajętym numerze.
- `_MemberForm.cshtml`: pole tylko na cyfry (`maxlength="9"`, `inputmode="numeric"`,
  `pattern`), prefiks `+48` jako `input-group-text`, ostrzeżenie przy prefiksie niekomórkowym.
- `Views/Members/Index.cshtml`: wyświetlanie przez `PhoneNumber.ToDisplay`.

**Pliki**

- `src/MKS.DeepWater.Web/Models/Domain/Member.cs` (modyfikacja)
- `src/MKS.DeepWater.Web/Models/ViewModels/MemberFormViewModel.cs` (modyfikacja)
- `src/MKS.DeepWater.Web/Data/ApplicationDbContext.cs` (modyfikacja)
- `src/MKS.DeepWater.Web/Data/Migrations/…_NormalizePhoneNumbers.cs`
- `src/MKS.DeepWater.Web/Controllers/MembersController.cs` (modyfikacja)
- `src/MKS.DeepWater.Web/Views/Members/_MemberForm.cshtml`, `Index.cshtml` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/MemberPhoneUniquenessTests.cs`

**Testy jednostkowe**

- `Dwoch_czlonkow_nie_moze_miec_tego_samego_numeru` — drugi zapis → `DbUpdateException` z kodem 19.
- `Numer_usunietego_czlonka_nadal_blokuje` — członek z numerem miękko usunięty, nowy z tym samym
  numerem → kolizja. Test chroni przed pominięciem `IgnoreQueryFilters()`.
- `Walidacja_wykrywa_zajety_numer_przed_zapisem` — `ModelState` ma błąd na `PhoneNumber`,
  bez wyjątku z bazy.
- `Walidacja_pomija_wlasny_rekord_przy_edycji` — zapis członka bez zmiany numeru przechodzi.
- `Pusty_numer_nie_blokuje_innych` — dwóch członków z `null` zapisuje się bez kolizji
  (członkowie archiwalni bez konta).
- `Migracja_czysci_numery` — dane wejściowe `600 100 200`, `+48600100200`, `0048600100200`,
  `0600100200`, `12345` → odpowiednio czterokrotnie `600100200` i `null`.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] `dotnet ef database update` przechodzi na kopii istniejącej bazy `App_Data/deepwater.db`
- [ ] próba wpisania numeru ze spacją w formularzu daje komunikat walidacji, nie wyjątek

---

### Zadanie 5 — Role i powiązanie konta z członkiem

**Status:** ⬜ Oczekuje

**Cel.** Konto wie, którego członka dotyczy, a dostęp do stron wynika z roli. Nadal logowanie
hasłem — ten etap nie dotyka uwierzytelniania.

**Zakres**

- `ApplicationUser.MemberId` (`int?`) + relacja 1:1 z `Member`, unikalny indeks,
  `DeleteBehavior.Restrict`.
- `Data/Roles.cs` — stałe trzech rół.
- `MemberAccountService`: `CreateAccountAsync`, `SyncPhoneAsync`, `SetRoleAsync`,
  `DisableAccountAsync`. Jedyne miejsce dotykające `UserManager`.
- Polityki w `Program.cs`: `PelnaEwidencja`, `WlasneDane`, `ZarzadzanieKontami`.
- `ApplicationUserClaimsPrincipalFactory` — claim `MemberId`.
- `DbInitializer`: trzy role, usunięcie nieużywanej roli `Pracownik`.
- `_Layout.cshtml`: zakładki warunkowane rolą.
- Migracja `PhoneAsLoginIdentity`.

**Pliki**

- `src/MKS.DeepWater.Web/Data/ApplicationUser.cs`, `Roles.cs`,
  `ApplicationUserClaimsPrincipalFactory.cs`, `DbInitializer.cs`, `ApplicationDbContext.cs`
- `src/MKS.DeepWater.Web/Services/MemberAccountService.cs`
- `src/MKS.DeepWater.Web/Data/Migrations/…_PhoneAsLoginIdentity.cs`
- `src/MKS.DeepWater.Web/Program.cs`, `Views/Shared/_Layout.cshtml` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/MemberAccountServiceTests.cs`

**Testy jednostkowe**

- `Tworzy_konto_z_numerem_jako_loginem` — `UserName` i `PhoneNumber` konta = numer członka,
  `MemberId` ustawione.
- `Nie_tworzy_konta_bez_numeru` — członek z `null` → `IdentityResult` nieudany, czytelny błąd.
- `Nie_tworzy_drugiego_konta_dla_tego_samego_czlonka` — unikalność `MemberId`.
- `Zmiana_numeru_czlonka_przenosi_login` — po `SyncPhoneAsync` stary numer nie loguje,
  nowy wskazuje to samo konto.
- `Konto_ma_dokladnie_jedna_role` — po `SetRoleAsync` na inną rolę poprzednia jest usunięta.
- `Zablokowane_konto_ma_lockout_w_przyszlosci` — `DisableAccountAsync` ustawia `LockoutEnd`.
- `Claim_MemberId_trafia_do_tozsamosci` — fabryka claimów dodaje `MemberId`; konto admina
  (bez członka) nie dostaje claimu.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] logowanie kontem startowym admina nadal działa
- [ ] rola `Pracownik` nie istnieje, trzy nowe role są zakładane przy starcie

---

### Zadanie 6 — `ISmsSender` i SMS Gate

**Status:** ⬜ Oczekuje

**Cel.** Wysyłka SMS jako szczegół konfiguracyjny: `Log` na czas pracy bez telefonu,
`SmsGate` na development, czwarty provider dopisywany przy wdrożeniu.

**Zakres**

- `ISmsSender`, `SmsResult`, `SmsOptions`.
- `SmsGateSender` — `POST {BaseUrl}/message`, ciało `{ phoneNumbers, message }`, Basic auth,
  nazwany `HttpClient`. Wzorzec przeniesiony z `Moricom.OneHotel.Logic/Sms/SmsService.cs`.
- `LogSmsSender` — kod do logu i `App_Data/sms-outbox.txt`. `DisabledSmsSender` — kontrolowany błąd.
- Guardy: pusty `BaseUrl`, `BaseUrl` nieabsolutny lub nie-http(s), timeout jako odrzucenie wysyłki.
- `+48` doklejane **tylko tutaj**, przez `PhoneNumber.ToGatewayFormat`.
- `Sms:MonthlyLimit` — bezpiecznik przed pętlą.
- **Guard startowy** w `Program.cs`: `Provider` równy `Log` lub `Disabled` w środowisku
  `Production` przerywa start z komunikatem, co ustawić. Wzorzec z istniejącego guardu na
  `SeedAdmin:Password`.
- Sekcja `Sms` w `appsettings.json`, sekrety w user-secrets.
- Bez webhooków i bez rejestracji przy starcie — potrzebny jest tylko ruch wychodzący.

**Pliki**

- `src/MKS.DeepWater.Web/Services/Sms/ISmsSender.cs`, `SmsGateSender.cs`, `LogSmsSender.cs`,
  `DisabledSmsSender.cs`, `SmsOptions.cs`
- `src/MKS.DeepWater.Web/Program.cs`, `appsettings.json` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/SmsGateSenderTests.cs`

**Testy jednostkowe** (na podstawionym `HttpMessageHandler`, bez sieci)

- `Wysylka_trafia_pod_sciezke_message` — URL kończy się na `/message`.
- `Numer_jedzie_z_kierunkowym` — ciało żądania zawiera `+48600100200` dla wejścia `600100200`.
- `Uzywa_Basic_auth` — nagłówek `Authorization` = `Basic` z poświadczeniami z konfiguracji.
- `Pusty_BaseUrl_nie_wysyla` — wynik nieudany, **żadnego** żądania HTTP, brak wyjątku.
- `Nieabsolutny_BaseUrl_nie_wysyla` — jak wyżej dla `"localhost:8080"`.
- `Timeout_to_odrzucenie_nie_anulowanie` — `TaskCanceledException` bez anulowania przez wołającego
  → wynik nieudany, nie wyjątek.
- `Odczytuje_identyfikator_wiadomosci` — odpowiedź `{"id":"abc"}` → `SmsResult` z `abc`.
- `Dwa_xx_bez_id_nie_jest_bledem` — 2xx bez rozpoznanego `id` → wynik udany z ostrzeżeniem w logu.
- `Przekroczony_MonthlyLimit_blokuje_wysylke` — wynik nieudany, zero żądań HTTP.
- `LogSmsSender_zapisuje_kod_do_pliku` — plik zawiera numer i kod.
- `Produkcja_z_providerem_Log_przerywa_start` — walidacja konfiguracji rzuca wyjątek
  z komunikatem wskazującym `Sms:Provider`.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] żaden test nie wykonuje realnego żądania sieciowego

---

### Zadanie 7 — `LoginCode` i `LoginCodeService`

**Status:** ⬜ Oczekuje

**Cel.** Serce bezpieczeństwa logowania: kod sześciocyfrowy, krótko ważny, jednorazowy,
z limitem prób i limitem wysyłki. Najważniejsze testy w całym projekcie.

**Zakres**

- Encja `LoginCode`: `UserId`, `CodeHash`, `CreatedAt`, `ExpiresAt`, `ConsumedAt`,
  `FailedAttempts`, `RequestIp`. Migracja `LoginCodes`.
- `LoginCodeService.RequestAsync(user, ip)` — unieważnia poprzednie kody, generuje nowy przez
  `RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6")`, zapisuje **skrót** (nigdy kod
  jawnie), zleca wysyłkę.
- `LoginCodeService.VerifyAsync(user, kod)` — sprawdza skrót, ważność, jednorazowość i licznik prób.
- Parametry z `appsettings.json`: `Digits`, `LifetimeMinutes` (5), `MaxAttempts` (5),
  `MaxCodesPerPhonePer15Min` (3), `ResendCooldownSeconds` (60).
- Treść SMS bez polskich znaków, kod na początku (podpowiedź `one-time-code` w Androidzie).
- Czas wstrzykiwany (`TimeProvider`), żeby testy wygaśnięcia nie musiały czekać.

**Pliki**

- `src/MKS.DeepWater.Web/Models/Domain/LoginCode.cs`
- `src/MKS.DeepWater.Web/Services/LoginCodeService.cs`, `LoginCodeOptions.cs`
- `src/MKS.DeepWater.Web/Data/Migrations/…_LoginCodes.cs`
- `src/MKS.DeepWater.Web/Data/ApplicationDbContext.cs`, `appsettings.json` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/LoginCodeServiceTests.cs`

**Testy jednostkowe**

- `Kod_ma_szesc_cyfr` — 1000 wywołań, każdy wynik pasuje do `^[0-9]{6}$` (łapie też `D6`
  gubiące wiodące zera).
- `Kod_nie_jest_zapisywany_jawnie` — w bazie nie ma kolumny z kodem w postaci czytelnej.
- `Poprawny_kod_loguje` — `VerifyAsync` → sukces.
- `Kod_dziala_tylko_raz` — druga weryfikacja tego samego kodu → porażka.
- `Wygasly_kod_nie_dziala` — po przesunięciu czasu o 5 min i 1 s → porażka.
- `Szosta_bledna_proba_spala_kod` — 5 błędnych prób, potem **poprawny** kod → porażka.
- `Nowy_kod_uniewaznia_poprzedni` — stary kod po `RequestAsync` → porażka.
- `Czwarty_kod_w_kwadransie_nie_wychodzi` — czwarte `RequestAsync` nie zleca wysyłki.
- `Ponowna_wysylka_przed_60_s_odrzucona` — cooldown działa.
- `Kod_innego_uzytkownika_nie_dziala` — kod wydany koncie A nie loguje konta B.
- `Tresc_sms_bez_polskich_znakow` — wiadomość w całości w ASCII (ochrona limitu 160 znaków).

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] w logach aplikacji nie pojawia się kod ani pełny numer telefonu

---

### Zadanie 8 — Ekrany logowania

**Status:** ⬜ Oczekuje

**Cel.** Członek loguje się numerem i kodem; admin zachowuje ścieżkę hasłową.

**Zakres**

- `AccountController`: `Login` (GET/POST, 9 cyfr), `VerifyCode` (GET/POST), `ResendCode` (POST),
  `LoginAdmin` (GET/POST, dotychczasowa logika hasłowa).
- Numer między krokami w **zaszyfrowanym, krótkożyciowym ciasteczku** (Data Protection),
  nigdy w URL.
- Jednolita odpowiedź niezależnie od istnienia konta (brak możliwości sprawdzenia, kto jest
  członkiem).
- Nieudana weryfikacja → `AccessFailedAsync` (lockout z polityki Identity).
- `AddRateLimiter` na endpointach logowania: limit per IP obok limitu per numer.
- **Maskowanie numeru w logach** (`600***200`) — przeniesione tu z zadania 11: od tego zadania
  loginem jest numer telefonu, więc `AccountController` zacząłby zapisywać dane osobowe
  (standard 6). Kod SMS nie trafia do logu nigdy poza `Provider = "Log"`.
- Widoki: `Login.cshtml` (pole 9 cyfr z prefiksem `+48`), `VerifyCode.cshtml`
  (`inputmode="numeric"`, `autocomplete="one-time-code"`, licznik ważności, „wyślij ponownie”
  po 60 s), `LoginAdmin.cshtml`.

**Pliki**

- `src/MKS.DeepWater.Web/Controllers/AccountController.cs` (modyfikacja)
- `src/MKS.DeepWater.Web/Models/ViewModels/PhoneLoginViewModel.cs`, `VerifyCodeViewModel.cs`
- `src/MKS.DeepWater.Web/Views/Account/Login.cshtml` (modyfikacja), `VerifyCode.cshtml`,
  `LoginAdmin.cshtml`
- `src/MKS.DeepWater.Web/Program.cs` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/AccountControllerTests.cs`

**Testy jednostkowe**

- `Numer_ze_spacja_nie_przechodzi_walidacji` — widok z błędem, zero wysyłek.
- `Nieistniejacy_numer_daje_ta_sama_odpowiedz_co_istniejacy` — identyczny wynik akcji,
  przy nieistniejącym zero wysyłek.
- `Zablokowane_konto_nie_dostaje_kodu` — zero wysyłek.
- `Poprawny_kod_loguje_i_przekierowuje` — `SignInAsync` wywołane raz.
- `Bledny_kod_zwieksza_licznik_i_zostaje_na_stronie` — `AccessFailedAsync` wywołane.
- `Numer_nie_pojawia_sie_w_adresie_url` — przekierowanie do `VerifyCode` bez numeru w query.
- `ReturnUrl_zewnetrzny_jest_odrzucany` — przekierowanie na listę członków
  (regresja istniejącego `SafeReturnUrl`).
- `Logowanie_admina_haslem_dziala` — ścieżka hasłowa nietknięta.
- `Maskowanie_numeru_zostawia_gwiazdki` — `600100200` → `600***200`.
- `Log_nie_zawiera_pelnego_numeru_ani_kodu` — wpis z udanego logowania bez numeru i bez kodu.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] pełne logowanie członka przechodzi ręcznie z `Provider = "Log"` (kod odczytany z pliku)

---

### Zadanie 9 — Panel administratora

**Status:** ⬜ Oczekuje

**Cel.** Admin zakłada konta członkom i nadaje im rolę. Plus dwa wyjścia awaryjne: ręczny kod
i podgląd zużycia wysyłki.

**Zakres**

- `UsersController` (`[Authorize(Policy = "ZarzadzanieKontami")]`): `Index` (numer, członek, rola,
  stan, ostatnie logowanie), `Create` (wybór członka bez konta + **select roli**), `Edit`
  (zmiana roli, blokada), `Delete` (blokuje, nie usuwa).
- Checkbox „Konto w systemie” + select roli w `_MemberForm.cshtml`; numer wymagany warunkowo,
  gdy checkbox zaznaczony.
- „Wyślij SMS testowy” — sonda konfiguracji bramki.
- „Wygeneruj kod ręcznie” — kod pokazany adminowi do przekazania telefonicznie.
- Licznik „wysłane w tym miesiącu / limit” z ostrzeżeniem przy zbliżaniu się do limitu.
- Miękkie usunięcie członka blokuje jego konto.

**Pliki**

- `src/MKS.DeepWater.Web/Controllers/UsersController.cs`
- `src/MKS.DeepWater.Web/Models/ViewModels/UserFormViewModel.cs`, `UserListViewModel.cs`
- `src/MKS.DeepWater.Web/Views/Users/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml`
- `src/MKS.DeepWater.Web/Controllers/MembersController.cs`,
  `Views/Members/_MemberForm.cshtml` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/UsersControllerTests.cs`

**Testy jednostkowe**

- `Tworzenie_konta_nadaje_wybrana_role`.
- `Tworzenie_konta_bez_roli_jest_odrzucane`.
- `Konto_dla_czlonka_bez_numeru_jest_odrzucane` — komunikat o wymaganym numerze.
- `Lista_wyboru_pomija_czlonkow_z_kontem`.
- `Zmiana_roli_zastepuje_poprzednia`.
- `Usuniecie_konta_blokuje_a_nie_usuwa` — rekord istnieje, `LockoutEnd` ustawione.
- `Miekkie_usuniecie_czlonka_blokuje_konto`.
- `Reczny_kod_jest_weryfikowalny` — kod z panelu przechodzi `VerifyAsync`.
- `Rola_nieadministracyjna_nie_wchodzi_do_panelu` — polityka odrzuca.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] przejście ręczne: dodanie członka z kontem i rolą, zalogowanie się tym kontem

---

### Zadanie 10 — „Moje dane”

**Status:** ⬜ Oczekuje

**Cel.** Rola `Dostęp ograniczony` widzi wyłącznie własną kartę i własne wpłaty.

**Zakres**

- `MyProfileController` (`[Authorize(Policy = "WlasneDane")]`) — dane członka z claimu `MemberId`.
- Widok „Moje dane”: dane osobowe, adres, wpłaty składek.
- Zakładka w `_Layout` dla wszystkich zalogowanych.
- `MembersController` niedostępny dla `Dostęp ograniczony` (polityka `PelnaEwidencja`).

**Pliki**

- `src/MKS.DeepWater.Web/Controllers/MyProfileController.cs`
- `src/MKS.DeepWater.Web/Views/MyProfile/Index.cshtml`
- `src/MKS.DeepWater.Web/Views/Shared/_Layout.cshtml` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/MyProfileControllerTests.cs`

**Testy jednostkowe**

- `Widzi_tylko_swoje_dane` — konto z `MemberId = 1` dostaje członka 1.
- `Nie_da_sie_podejrzec_innego_czlonka` — brak parametru `id` w akcji; podmiana claimu nie daje
  dostępu do obcego rekordu.
- `Konto_bez_czlonka_dostaje_404` — admin bez `MemberId`.
- `Dostep_ograniczony_nie_wchodzi_na_liste_czlonkow` — polityka `PelnaEwidencja` odrzuca.
- `Usuniety_czlonek_nie_widzi_danych` — globalny filtr zapytań działa także tutaj.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone

---

### Zadanie 11 — Utwardzenie i audyt

**Status:** ⬜ Oczekuje

**Cel.** Ślad po logowaniach, sprzątanie i dokumentacja.

**Zakres**

- Encja `LoginAttempt`: kto, kiedy, skąd, z jakim skutkiem. Migracja.
- Usuwanie wygasłych kodów przy starcie (`DbInitializer`).
- Krótszy `ExpireTimeSpan` ciasteczka dla rół nieadministracyjnych.
- `README.md`: logowanie numerem, role, konfiguracja bramki, uruchomienie testów.

**Pliki**

- `src/MKS.DeepWater.Web/Models/Domain/LoginAttempt.cs`
- `src/MKS.DeepWater.Web/Data/Migrations/…_LoginAttempts.cs`
- `src/MKS.DeepWater.Web/Data/DbInitializer.cs`, `Program.cs` (modyfikacja)
- `README.md` (modyfikacja)
- `tests/MKS.DeepWater.Web.Tests/LoginAuditTests.cs`

**Testy jednostkowe**

- `Udane_logowanie_zapisuje_wpis`.
- `Nieudane_logowanie_zapisuje_wpis_z_przyczyna`.
- `Audyt_nie_zapisuje_kodu`.
- `Sprzatanie_usuwa_tylko_wygasle` — ważny kod zostaje.

**Ukończone, gdy**

- [ ] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [ ] `dotnet test` — wszystkie zielone
- [ ] `README.md` opisuje aktualny sposób logowania

---

### Zadanie 12 — SMS Gate na środowisku dev

**Status:** ⬜ Oczekuje

**Cel.** Realna wysyłka SMS na środowisku developerskim.
**Bez testów jednostkowych** — to konfiguracja urządzenia, nie kod. Weryfikacja ręczna.

**Zakres**

- SMS Gate na telefonie z Androidem, tryb **Local Server**, ustawione login i hasło.
- Wariant zalecany — Wi-Fi: `Sms:BaseUrl` = `http://<IP-telefonu>:8080`, rezerwacja DHCP.
  Wariant zapasowy — USB: `adb forward tcp:8080 tcp:8080`, `BaseUrl` = `http://localhost:8080`.
- Poświadczenia w user-secrets, **kopiowane ze schowka** (znaki `I` / `l` / `1`).
  Po każdej zmianie restart aplikacji — sekrety wczytują się tylko przy starcie.
- Wyłączona optymalizacja baterii dla aplikacji bramki, telefon w zasilaniu.

**Weryfikacja**

- [ ] `curl -s -o /dev/null -w "%{http_code}" http://<host>:8080/health` → `200`
- [ ] `curl -s -o /dev/null -w "%{http_code}" -u sms:HASLO http://<host>:8080/message` → `200`
      (`401` = złe poświadczenia, `404` = zła ścieżka)
- [ ] `Sms:Provider = "SmsGate"`, „wyślij SMS testowy” z panelu kont dociera na telefon
- [ ] pełne logowanie członka realnym SMS-em
- [ ] `dotnet test` nadal zielony (testy nie dotykają sieci)

---

### Zadanie 13 — Wybór płatnej bramki

**Status:** ⬜ Oczekuje

**Cel.** Wdrożenie produkcyjne. **Osobna decyzja biznesowa**, nie część budowy — do podjęcia,
gdy znany będzie realny wolumen logowań i kto ponosi koszt.

**Do rozstrzygnięcia przy tym zadaniu**

- Dostawca. Przy kilkunastu SMS-ach miesięcznie koszt to 1–2,60 zł; odnawialnego darmowego limitu
  na numery polskie nie ma u nikogo (analiza: sekcja 5.3 dokumentu).
- Czy wysyłka na dowolny numer odbiorcy jest dozwolona na wybranym koncie.
- Nazwa nadawcy: narzucona czy firmowa (rejestracja u dostawcy, zwykle płatna).
- `Sms:MonthlyLimit` ustawiony świadomie — chroni już rachunek, nie pulę kredytów.

**Zakres**

- Nowa klasa `ISmsSender` dla wybranego dostawcy (~60 linii) + wpis w rejestracji providerów.
- `Provider` i sekrety przez zmienne środowiskowe na serwerze.

**Testy jednostkowe**

- Ten sam zestaw co w zadaniu 6, dla nowego providera: ścieżka, numer z kierunkowym,
  uwierzytelnianie, guardy, timeout, odczyt identyfikatora wiadomości.

**Ukończone, gdy**

- [ ] `dotnet test` — wszystkie zielone
- [ ] próba uruchomienia produkcji z `Provider = "Log"` **przerywa start** (guard z zadania 6)
- [ ] SMS testowy dociera przez produkcyjnego dostawcę

---

### Zadanie 14 — Składki: wymiar roczny i liczba osób

**Status:** ✅ Zrobione (2026-10-27, commit `2241ffd`, gałąź `zadanie-14-skladki-wymiar-roczny`)

**Cel.** Model składek odwzorowujący rzeczywistość spółki: członek to gospodarstwo domowe,
składka to stawka za osobę razy liczba osób, a historia lat archiwalnych jest nietykalna.

**Ustalenia podjęte przy analizie**

- Stawka na dziś: **180 zł za osobę**. Domyślna liczba osób: **1**.
- `Member.SharesCount` („liczba udziałów") znaczyło w praktyce to samo co liczba osób, więc
  zostało **przemianowane** na `PersonCount`, a nie zdublowane nowym polem.
  `FeeRate.AmountPerShare` → `AmountPerPerson`.
- Liczba osób jest `decimal`, nie `int`: w danych banku jest realny przypadek gospodarstwa
  rozliczanego za **2,5 osoby**, z kwotą dokładnie 2,5 × stawka.
- Liczba osób **za rok** nie może siedzieć tylko we wpłatach. Członek bez wpłaty nie miałby
  wtedy ani zapisu wymiaru, ani kwoty docelowej, czyli nie wyszedłby w zaległościach — a to
  jest dokładnie ten członek, dla którego zaległości się liczy. Dlatego osobna encja
  `MemberFeeYear`. Pierwotnie wybrany układ jednotabelowy został **porzucony** po tym, jak
  doprecyzowanie wymagań pokazało, że historia ma być pełna dla każdego roku.
- Otwarty rok składkowy = **najwyższy rok w `FeeRates`**, nie `DateTime.Today.Year`.
  Powód z danych: 6 z 26 wpłat przychodzących wpłynęło w 2026 za rok składkowy 2025, ratami
  do czerwca. Rok z kalendarza w styczniu wskazywałby rok bez stawki i bez wpłat, a kaskada
  liczby osób trafiłaby w pustkę, nie dając żadnego sygnału.
- Wpłaty **na lata wcześniejsze wolno** dodawać i poprawiać. Guard zamkniętego roku pilnuje
  wymiaru, nie wpłat — blokada wpłat uniemożliwiłaby księgowanie zaległości.
- Kwota wpłaty **nie jest** wiązana walidacją z kwotą docelową: w danych jest wpłata zaległa
  niebędąca wielokrotnością stawki.
- Zawieszeni dostają wymiar (zawieszenie wstrzymuje prawa, nie obowiązek składkowy);
  byli członkowie nie.
- `FeePayment.DeclaredPersonCount` (liczba osób wg wpłacającego, z tytułu przelewu) jest
  odrębna od `MemberFeeYear.PersonCount` i **nigdy** nie jest nadpisywana kaskadą z karty.

**Zakres**

- `Member`: `PersonCount` (`decimal`, `[Range(0, 999.99)]` + `CHECK` w bazie), `CreatedBy`,
  `UpdatedBy`, implementacja `IAuditable` i `ISoftDeletable`, kolekcja `FeeYears`.
- `MemberFeeYear`: nowa encja, klucz alternatywny `(MemberId, Year)`, `PersonCount`,
  `BaseFeeAmount`, `TargetAmount` jako właściwość wyliczana, audyt, miękkie usuwanie, `CHECK`-i.
- `FeePayment`: audyt, miękkie usuwanie, `DeclaredPersonCount`, kolumny pochodzenia importu
  (`Source`, `ImportedAt`, `BankOperationDate`, `BankBookingDate`, `CounterpartyName`,
  `CounterpartyAccount`, `BankTitle`, `BankRowHash`), złożony klucz obcy do wymiaru roku.
- `ApplicationDbContext`: stemplowanie audytu w `SaveChanges`/`SaveChangesAsync`, guard
  zamkniętego roku (`ClosedFeeYearException`), filtry miękkiego usuwania, indeks unikalny
  na haszu wiersza filtrowany po `NOT NULL`.
- `ICurrentUser` + `HttpContextCurrentUser` + `FixedCurrentUser` (aktorzy: użytkownik HTTP,
  `import:bank-csv`, `system:seed`).
- `MembershipFeeService`: `GetOpenFeeYearAsync`, `OpenFeeYearAsync` (idempotentne),
  `SyncOpenYearPersonCountAsync`.
- `MembersController`: kaskada liczby osób na otwarty rok w jednej transakcji z edycją,
  komunikat mówiący wprost co się zmieniło, naprawa sumy wpłat przy „pokaż usunięte".
- Migracja `AddMemberFeeYearAndPaymentAudit`.

**Pliki**

- `Models/Domain/IAuditable.cs`, `MemberFeeYear.cs`
- `Data/ICurrentUser.cs`, `ClosedFeeYearException.cs`
- `Services/MembershipFeeService.cs`
- `Data/Migrations/…_AddMemberFeeYearAndPaymentAudit.cs`
- `tests/…/MemberFeeYearTests.cs`, `FeePaymentTests.cs`, `TestData.cs`
- (mod) `Models/Domain/Member.cs`, `FeePayment.cs`, `FeeRate.cs`, `Enums.cs`,
  `MemberStatusExtensions.cs`
- (mod) `Data/ApplicationDbContext.cs`, `DbInitializer.cs`, `Program.cs`
- (mod) `Models/ViewModels/MemberFormViewModel.cs`, `MemberListViewModel.cs`
- (mod) `Controllers/MembersController.cs`
- (mod) `Views/Members/_MemberForm.cshtml`, `Index.cshtml`, `Delete.cshtml`
- (mod) `tests/…/TestDb.cs`, `MemberModelTests.cs`, `MembersControllerCancellationTests.cs`
- (mod) `README.md`

**Migracja — kolejność kroków jest istotna**

Wersja wygenerowana przez `dotnet ef` **gubiła dane** i była przepisana ręcznie:
usuwała `SharesCount` przed dodaniem `PersonCount`, a klucz obcy z wpłat na wymiar roku
zakładała bez wcześniejszego założenia samych wymiarów, czyli przewracała się na pierwszej
istniejącej wpłacie. Poprawna kolejność: nowe kolumny → `UPDATE` przenoszący liczbę osób →
usunięcie `SharesCount` → `CHECK` → tabela wymiarów → **backfill wymiarów dla każdej pary
(członek, rok) mającej wpłaty** → klucz obcy. `Down()` ma tę samą pułapkę odwrotnie
i też jest przestawiony; liczba osób wraca do udziałów zaokrąglona w górę.

**Testy jednostkowe** — 78/78 zielone (było 28, doszło 50)

- kwota docelowa = stawka × liczba osób, 4 przypadki, w tym 2,5 osoby i zero osób;
- liczba osób ujemna odrzucona przez walidację **oraz** osobno przez `CHECK` w bazie
  (na `Members` i na `MemberFeeYears`), zero przechodzi;
- **zmiana liczby osób aktualizuje tylko otwarty rok** — sprawdzone przez serwis i osobno
  przez `MembersController.Edit`, z odczytem drugim kontekstem;
- zmiana i miękkie usunięcie wymiaru zamkniętego roku → `ClosedFeeYearException`;
- członek bez wpłat ma wymiar i kwotę docelową;
- otwarcie roku idempotentne; obejmuje zawieszonych, pomija byłych członków; bez uchwalonej
  stawki odrzucone; otwarty rok to najwyższa stawka, bez stawek nie ma otwartego roku;
- drugi wymiar na ten sam rok odrzucony przez klucz alternatywny;
- wpłata na rok wcześniejszy przechodzi, na rok bez wymiaru odbita kluczem obcym;
- deklaracja wpłacającego nie jest nadpisywana kaskadą;
- miękko usunięta wpłata znika z zapytań, zostaje w bazie, ma autora usunięcia;
  przywrócenie czyści autora;
- usunięta wpłata nie wchodzi do sumy na liście — oba warianty `showDeleted`;
- audyt: dodanie stempluje autora, edycja nie rusza pól „utworzono" nawet przy jawnej
  próbie ich podmiany;
- hasz wiersza banku: duplikat odrzucony, wiele wpłat bez hasza przechodzi, definicja
  indeksu czytana z `sqlite_master` zawiera `UNIQUE` i `IS NOT NULL`;
- kontrola negatywna przez `DROP INDEX` na indeksie hasza;
- kolumny czytane z `pragma_table_info`, nie z modelu C# (17 przypadków) + brak `SharesCount`.

**Zrealizowano inaczej, niż planowano.** Kontrola negatywna dla unikalności pary
(członek, rok) miała działać przez `DROP INDEX`, wzorem zadania 1. Nie da się: klucz
alternatywny jest w SQLite częścią `CREATE TABLE`, a jego automatyczny indeks
(`sqlite_autoindex_*`) nie jest usuwalny. Zamiast tego test czyta definicję tabeli
z `sqlite_master` — utrata ograniczenia przy przyszłej migracji zapali się tak samo.
Zdolność sondy do dawania wyniku negatywnego jest dowiedziona osobno, na indeksie hasza.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 78/78 zielone
- [x] migracja sprawdzona na **kopii** istniejącej bazy: liczby osób przeniesione z udziałów
      (2, 1, 1), `SharesCount` nie istnieje, stawka zachowana, wymiar dobackfillowany dla
      pary mającej wpłaty, `PRAGMA foreign_key_check` i `integrity_check` czyste
- [x] wycofanie migracji sprawdzone na tej samej kopii: udziały wracają bez utraty wartości
- [x] scalenie do `main` (fast-forward, 2026-10-27)
- [ ] ~~przegląd kodu przez właściciela repozytorium~~ — pominięty na polecenie właściciela

---

### Zadanie 15 — Składki: ekran rozliczenia roku i formularz wpłaty

**Status:** ✅ Zrobione (2026-10-27, commity `8c674fd` i `0138c6b`, gałąź `zadanie-15-ekran-wplat`)

**Cel.** Jeden ekran, na którym widać kto ile wpłacił za wybrany rok, a przede wszystkim
**kto nie wpłacił nic** — oraz formularz, którym wpłatę da się wpisać, poprawić i wycofać.
Zadanie 14 dało schemat; tu powstaje widok i ewidencja.

**Ustalenia podjęte przy analizie**

- Lista jest **płaska**: jeden wiersz na członka, kolumny Nr, Imię, Nazwisko, Stawka, Osób,
  Kwota łącznie, Kwota aktualna, Pozostało, Stan. Kliknięcie w wiersz rozwija wpłaty
  z datami i kwotami.
- **Trzy stany wyróżnienia, nie dwa.** „Nic nie wpłacił" (czerwony) i „nie dopłacił"
  (żółty) to różne sprawy i w obu robi się co innego. Opłacone i nadpłata bez wyróżnienia.
  Do tego filtr „tylko zalegający", bo przy kilkudziesięciu członkach samo kolorowanie
  przestaje wystarczać, gdy trzeba zrobić listę do obdzwonienia.
- Lista jest napędzana **wymiarem roku**, nie wpłatami — dlatego członek bez ani jednej
  wpłaty nie znika z zestawienia. To jest fundament wymagania.
- **Rok domyślny = otwarty rok składkowy**, nie rok z kalendarza. 1 stycznia rok
  kalendarzowy wskazywałby rok bez stawki i bez wpłat, a ekran otwierałby się pusty.
- **Lata w filtrze liczone z wymiarów, nie z wpłat.** Rok dopiero otwarty, w którym nikt
  nie zapłacił, przy liczeniu z wpłat zniknąłby z listy — a to jest ten rok, który
  w styczniu interesuje najbardziej. Otwarty rok dokładany nawet bez wymiarów, żeby dało
  się na niego wejść i nacisnąć „Otwórz rok".
- **Podsumowanie liczone z całego roku**, nie z przefiltrowanej listy — inaczej zaznaczenie
  filtra zmieniałoby sumy i nie dałoby się ich czytać.
- Członek **bez wymiaru** na dany rok (dopisany po otwarciu roku) nie wchodzi do tabeli,
  tylko do paska ostrzegawczego z przyciskiem „Otwórz rok". To inny stan niż brak wpłaty
  i nie miesza się z nim w jednej tabeli.
- Rozwijanie szczegółów w wierszu **zastąpiło** planowany wcześniej osobny ekran składek
  członka — wszystko jest na jednym widoku, zakres zadania zmalał.

**Zakres**

- `FeesController` — `Index` (filtr roku, filtr zalegających, pokaż usunięte),
  `OpenYear`, oraz ewidencja wpłat: `Create`, `Edit`, `Delete`, `Restore`.
- `FeePaymentFormViewModel` + `Views/Fees/_PaymentForm.cshtml`, `Create.cshtml`, `Edit.cshtml`
  — formularz wpłaty z kontekstem rozliczenia (stawka, osoby, kwota docelowa, ile już
  wpłacono bez tej pozycji, ile pozostaje).
- `FeeYearListViewModel`, `FeeYearRow`, `FeePaymentRow` — stany wiersza i klasy wyróżnienia
  w modelu widoku, nie w Razorze.
- `Views/Fees/Index.cshtml` — tabela z wierszami rozwijanymi przez Bootstrap `collapse`,
  podsumowanie, pasek brakujących wymiarów, stan pusty.
- `MembershipFeeService` — `GetFeeYearsAsync`, `CountMissingDimensionsAsync`, `HasRateAsync`.
- `PaymentExtensions` — opisy form wpłaty i źródeł rekordu.
- `_Layout.cshtml` — zakładka „Wpłaty”.
- `site.css` — kursor wiersza i obrót strzałki.
- Lista członków: wolne pole roku zamienione na listę rozwijaną z lat, które istnieją;
  rok domyślny ujednolicony z ekranem wpłat. Wcześniej dało się wpisać rok 1823 i dostać
  pustą kolumnę wpłat bez żadnego komunikatu.
- Dane startowe rozbudowane tak, żeby pokazywały wszystkie stany ekranu.

**Reguły formularza wpłaty**

- Rok i członek sprawdzane **po stronie serwera**, nie na podstawie tego, co przyszło
  z formularza. Rok bez wymiaru daje **błąd walidacji z czytelnym komunikatem**, a nie
  wyjątek z klucza obcego.
- Lista lat w formularzu zawiera wyłącznie lata, które **ten członek** ma otwarte.
- Wpłaty na lata wcześniejsze wolno dodawać i poprawiać — guard zamkniętego roku pilnuje
  wymiaru, nie wpłat.
- Kwota **bez** powiązania walidacyjnego z kwotą docelową: raty, dopłaty i zaległości nie są
  wielokrotnością stawki.
- Data wpłaty nie może być z przyszłości — łapie literówki w roku.
- Usuwanie jest **miękkie**; usunięta wpłata wypada z sumy, zostaje w bazie i wraca
  przyciskiem „Przywróć" po zaznaczeniu „pokaż usunięte wpłaty".
- Tryb „pokaż usunięte" odsłania usunięte **wpłaty**, nie usuniętych członków. Filtry globalne
  działają na wszystko naraz, więc zapytanie idzie przez `IgnoreQueryFilters()` z jawnymi
  warunkami na członka i wymiar.
- Suma wpłat **nigdy** nie wlicza usuniętych — niezależnie od tego, czy są pokazywane.
- Wpłata z importu wyciągu jest na formularzu oznaczona ostrzeżeniem: ręczna zmiana
  rozjedzie ją z tym, co przyszło z banku.

**Jedno zapytanie na ekran**

Cała tabela razem z rozwijanymi wpłatami pobiera się **jednym** zapytaniem — sprawdzone
sondą liczącą polecenia SQL przez `DbCommandInterceptor`. Iloczyn stawki i liczby osób liczy
baza (`"PersonCount" * "BaseFeeAmount"`). Właściwości wyliczanej `MemberFeeYear.TargetAmount`
**nie da się** przetłumaczyć na SQL — `OrderBy(y => y.TargetAmount)` rzuca
`InvalidOperationException`, więc w zapytaniu stoi iloczyn kolumn.

Suma wpłat jest jedynym podzapytaniem. Pierwsza wersja miała trzy (suma, saldo, liczba rat);
saldo to odejmowanie dwóch wartości, które już są, a liczba rat to `Count` z listy, która
i tak jest pobierana — więc dwa podzapytania zniknęły.

Filtr „tylko zalegający" działa po materializacji: w SQL-u wymagałby powtórzenia podzapytania
o sumę wpłat, a lista liczy dziesiątki wierszy.

**Testy jednostkowe** — 119/119 zielone (było 78, doszło 41)

- rok domyślny to otwarty rok składkowy; wybrany rok ma pierwszeństwo;
- filtr pokazuje wszystkie lata malejąco; **rok bez ani jednej wpłaty jest w filtrze**;
- kwota łącznie = stawka × osoby; kwota aktualna = suma wpłat; pozostało = różnica;
- **rok archiwalny pokazuje stawkę i liczbę osób z wymiaru**, nie dzisiejsze;
- **członek bez wpłat jest na liście i wyróżniony** (`table-danger`, „Brak wpłat”);
- niedopłata wyróżniona inaczej (`table-warning`); opłacone i nadpłata nie są zaległością;
- szczegóły pokazują każdą wpłatę z datą i kwotą, po kolei; bez wpłat — pusta lista;
- usunięta miękko wpłata nie wchodzi ani do sumy, ani do szczegółów;
- filtr zalegających zawęża listę, ale **nie rusza sum**;
- członek dopisany po otwarciu roku jest policzony w ostrzeżeniu i nie ma go w tabeli;
- „Otwórz rok" z ekranu zakłada brakujące wymiary;
- rok bez uchwalonej stawki nie daje się otworzyć;
- `Kazda_akcja_async_ma_parametr_CancellationToken` i test anulowania;
- `Kazda_akcja_POST_ma_ValidateAntiForgeryToken` — nowa straż refleksyjna.

Formularz wpłaty:

- zapisana wpłata wchodzi do rozliczenia, ma źródło `Manual` i autora w audycie;
- wpłata na rok wcześniejszy przechodzi;
- **rok bez wymiaru daje błąd walidacji, nie wyjątek** — i nic nie trafia do bazy;
- data z przyszłości odrzucona; wejście na formularz dla roku bez wymiaru wraca na listę
  z komunikatem;
- formularz pokazuje wymiar roku i dotychczasowe wpłaty **z bazy**, nie z formularza;
- kwota ≤ 0 i ujemna deklaracja liczby osób odrzucone przez atrybuty walidacji;
- edycja zmienia kwotę i datę oraz stempluje autora zmiany; edycja na rok bez wymiaru
  odrzucona; nieistniejąca wpłata → `NotFound`; niezgodne `id` → `BadRequest`;
- usunięta wpłata wypada z sumy, zostaje w bazie i ma autora usunięcia; przywrócona wraca
  do sumy; przywracanie nieusuniętej → `NotFound`;
- tryb „pokaż usunięte" odsłania wpłatę, ale **nie wlicza jej do sumy**, i **nie odsłania
  usuniętych członków**.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 119/119 zielone
- [x] ekran sprawdzony na działającej aplikacji: trzy stany wyróżnienia, rozwijane raty,
      filtr zalegających, rok archiwalny ze stawką historyczną
- [x] formularz sprawdzony po HTTP: zapis wpłaty przesuwa członka z „Brak wpłat" na
      „Niedopłatę" i przelicza sumy; rok bez wymiaru odbity komunikatem walidacji;
      `POST` bez tokenu antyforgery odrzucony kodem 400
- [x] scalenie do `main` (fast-forward, 2026-10-27)
- [ ] ~~przegląd kodu przez właściciela repozytorium~~ — pominięty na polecenie właściciela

---

### Zadanie 16 — adresy wpłat członka

**Status:** ✅ Zrobione (2026-12-09, commity `4d9b81b` i `71315ba`, gałąź `zadanie-16-adresy-wplat`)

**Cel.** Powiązać wpłatę z wyciągu bankowego z właściwym członkiem, gdy przelew przychodzi
spod innego adresu niż adres członka. Część członków mieszka poza obszarem spółki, a za część
— głównie starszych — płacą dzieci z zupełnie innego miejsca. Jeden adres na karcie członka
tego nie obsłuży, więc członek musi mieć wiele znanych adresów wpłat.

**Ustalenia podjęte przy analizie**

- Nie wracamy do skasowanej w zadaniu 2 tabeli `Addresses`. Tamta była adresem
  korespondencyjnym; ta jest **kluczem dopasowania importu**. Inny cel, inne życie rekordu.
- Adres główny członka **nie** jest duplikowany jako wiersz nowej tabeli — po edycji karty
  kopia natychmiast by się rozjechała. Zamiast tego adres główny dostaje własną kolumnę klucza
  dopasowania na `Member`, a nowa tabela trzyma adresy dodatkowe.
- Dopasowanie nie może porównywać surowych napisów: wyciąg podaje adres wielkimi literami,
  bez diakrytyków, raz z „UL." raz bez, kod pocztowy raz z myślnikiem. Dlatego znormalizowany
  `MatchKey` w postaci `81001|GDYNIA|MORSKA|14A`.
- Klucz jest **kolumną w bazie**, nie wartością liczoną w pamięci: dopasowanie importu ma być
  jednym zapytaniem po indeksie, a nie wczytaniem wszystkich członków i pętlą.
- Indeks na samym `MatchKey` jest **nieunikalny**. Dwóch członków pod jednym adresem (bracia,
  jedno gospodarstwo rozdzielone) to rzeczywistość, nie błąd. Rozstrzygnięcie 0 / 1 / wiele
  trafień należy do kodu importu: tylko jedno trafienie daje automat, pozostałe idą do ręcznego
  powiązania przez administratora.
- `PayerName` jest polem opcjonalnym, bo w scenariuszu „płaci dziecko" nazwisko na przelewie
  **nie** jest nazwiskiem członka — i to ono, nie adres, bywa jedyną przesłanką dla człowieka.
- `Source` (`Manual` / `LearnedFromImport`) zakładany od razu, żeby ręczne powiązanie wpłaty
  mogło w przyszłości dopisać adres „na przyszłość" i żeby było widać, skąd się wziął.
- Numery rachunków nadawców **poza zakresem**. IBAN dopasowuje mocniej niż adres i jest wart
  dołożenia później, ale to osobna decyzja, także o przechowywaniu danych wrażliwych.

**Zakres**

- `AddressMatchKey` — klasa statyczna, czysta logika normalizacji adresu do klucza.
- `MemberPaymentAddress` — nowa encja: `MemberId`, `Street`, `HouseNumber`, `PostalCode`,
  `City` (długości jak na `Member`), `PayerName?`, `Label?`, `Notes?`, `MatchKey`, `Source`,
  audyt, miękkie usuwanie.
- `Member`: kolekcja `PaymentAddresses`, kolumna `AddressMatchKey`.
- `ApplicationDbContext`: `DbSet`, indeksy `(MemberId, MatchKey)` unikalny i `MatchKey`
  nieunikalny, filtr miękkiego usuwania spójny z resztą, stemplowanie kluczy
  w `SaveChanges`/`SaveChangesAsync` obok audytu.
- Migracja `AddMemberPaymentAddresses` wraz z wypełnieniem `AddressMatchKey` dla istniejących
  członków.
- `PaymentAddressesController` + widoki `Index`, `Create`, `Edit`, `_AddressForm`: ekran
  adresów wpłat w kontekście jednego członka, z adresem z karty i jego kluczem w nagłówku,
  miękkim usuwaniem i przywracaniem oraz pozycją „Adresy wpłat" w menu listy członków.

**Testy**

- normalizacja: wielkie litery, diakrytyki, prefiksy ulicy, kod pocztowy z myślnikiem i bez,
  numer domu ze spacją, adres pusty;
- klucz stemplowany przy zapisie i aktualizowany przy edycji adresu;
- dwa adresy wpłat jednego członka;
- ten sam adres u dwóch członków **dozwolony**;
- duplikat tego samego adresu u jednego członka **odrzucony**;
- usunięty adres niewidoczny w zapytaniach; adresy usuniętego członka niewidoczne.

Ekran adresów wpłat:

- lista pokazuje adresy z kluczem dopasowania, a adres z karty członka **w nagłówku**,
  nie jako wiersz listy;
- usunięty adres wchodzi na listę tylko po włączeniu archiwum;
- nieistniejący i miękko usunięty członek → `NotFound`;
- zapisany adres dostaje klucz, źródło `Manual` i autora w audycie; białe znaki obcięte;
- duplikat adresu to **błąd walidacji, nie wyjątek** z indeksu bazy — rozpoznawany po kluczu,
  nie po zapisie pól;
- adres przepisany z karty członka odrzucony z komunikatem;
- edycja przelicza klucz; podmiana `MemberId` w żądaniu **nie** przenosi adresu pod innego
  członka; niezgodne `id` → `BadRequest`; nieistniejący adres → `NotFound`;
- usunięty adres zostaje w bazie z autorem usunięcia; przywrócony wraca na listę;
  przywracanie nieusuniętego → `NotFound`; przywracanie adresu wpisanego w tym czasie
  ponownie nie dubluje wiersza;
- wymagane: numer domu, kod pocztowy, miejscowość; ulica opcjonalna (wsie bez nazw ulic);
  zły format kodu odrzucony;
- straże refleksyjne: `CancellationToken` w każdej akcji async, `ValidateAntiForgeryToken`
  w każdej akcji POST.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 186/186 zielone
- [x] migracja sprawdzona na **kopii** istniejącej bazy
- [x] ekran sprawdzony na działającej aplikacji: dodanie adresu („ul. Kwiatowa" + „3 B" →
      klucz `02495|WARSZAWA|KWIATOWA|3B`), duplikat w innym zapisie odrzucony komunikatem
      walidacji, klucz adresu z karty dopełniony przy starcie dla rekordu sprzed migracji
- [x] przegląd kodu przez właściciela repozytorium
- [x] scalenie do `main` (fast-forward, 2026-12-09)

---

---

### Zadanie 17 — bez numeru członkowskiego

**Status:** ✅ Zrobione (2026-12-09, commit `cb7f1d0`, gałąź `zadanie-17-bez-numeru-czlonkowskiego`)

**Cel.** Usunąć z modelu pole, które niczego nie opisuje. Spółka nie posługuje się numerem
członkowskim; „numer" to po prostu kolejny rekord w bazie. Dziś `MembershipNumber` jest
wymagany, unikalny i wpisywany ręcznie w formularzu, więc przy dodawaniu członka trzeba
wymyślać wartość, a przy imporcie — generować ją sztucznie.

**Ustalenia podjęte przy analizie**

- W kolumnie „Nr" na ekranach pokazujemy `Id` rekordu. To jest dokładnie ten „kolejny numer
  przypisany do rekordu", o którym mowa.
- Dziury w numeracji przy twardym usunięciu rekordu są akceptowane. Miękkie usuwanie dziur
  nie robi — rekord zostaje z własnym `Id`.
- Numer zależy od kolejności zapisu, więc po imporcie będzie zgodny z kolejnością wierszy
  w arkuszu, ale nie jest to gwarancja na przyszłość.
- Wraz z polem znika cała maszyneria jego pilnowania: walidacja unikalności w kontrolerze,
  przechwytywanie kolizji indeksu i komunikat „numer zajęty".

**Zakres**

- `Member`: usunięcie `MembershipNumber` i indeksu unikalnego.
- `MembersController`: usunięcie `ValidateMembershipNumberAsync`, `IsMembershipNumberConflict`,
  `AddMembershipNumberTakenError` i `TrySaveAsync` sprowadzony do zwykłego zapisu.
- Modele widoków i widoki (`Members`, `Fees`, `PaymentAddresses`): „Nr" z `Id`.
- `DbInitializer`: dane demonstracyjne bez numerów.
- Migracja `RemoveMembershipNumber`.

**Testy**

- aktualizacja istniejących testów korzystających z numeru (`TestData.Member`);
- kolumna `MembershipNumber` nie istnieje w tabeli `Members`;
- dodanie dwóch członków o tych samych danych przechodzi — nie ma już czego pilnować;
- lista członków pokazuje `Id` w kolumnie „Nr".

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 188/188 zielone
- [x] migracja sprawdzona na **kopii** istniejącej bazy (na SQLite usunięcie kolumny przebudowuje tabelę, więc migracja nie idzie w transakcji)
- [x] przegląd kodu przez właściciela repozytorium
- [x] scalenie do `main` (fast-forward, 2026-12-09)

---

### Zadanie 18 — import listy członków z CSV

**Status:** ✅ Zrobione (2026-12-09, commit `c702b21`, gałąź `zadanie-18-import-czlonkow`)

**Cel.** Wczytać prawdziwą listę członków spółki wraz z adresami, z których przychodzą
wpłaty — podstawa pod import potwierdzeń z banku.

**Ustalenia podjęte przy analizie**

- Plik: `czlonkowie-z-wyciagu.csv`, UTF-8 z BOM, separator `;`, 24 wiersze danych,
  14 kolumn. **Plik zostaje poza repozytorium** — nie trafia do gita ani do testów.
- Kolumny: `Nr`, `Nazwisko`, `Imię`, `Ulica`, `Nr domu`, `Kod pocztowy`, `Miejscowość`,
  `Dawny adres`, `Udziały`, `Telefon`, `Pewność`, `Uwagi`, `Osoby powiązane`,
  `Adres płatności`.
- `Nr` to numer porządkowy arkusza, nie identyfikator — po zadaniu 17 nie ma go gdzie zapisać
  i nie jest potrzebny.
- `Dawny adres` to **sam stary numer domu** (16 z 24 wierszy). Miejscowość niedawno dostała
  nazewnictwo ulic i numery domów się zmieniły, więc zlecenia stałe i szablony przelewów
  w bankowości klientów niosą stary adres. Dlatego stary numer wchodzi jako **adres wpłaty**
  z miejscowością i kodem pocztowym przepisanym z adresu aktualnego — inaczej te przelewy
  nie dopasują się po stronie importu wyciągu.
- `Telefon` jest pusty we wszystkich 24 wierszach.
- `Osoby powiązane` + `Adres płatności` → `MemberPaymentAddress` z `PayerName`.
- Import jednorazowy, uruchamiany z linii poleceń, **domyślnie w trybie podglądu**; zapis
  dopiero po jawnym `--apply`. Ekran importu w aplikacji jest świadomie poza zakresem —
  listę członków wczytuje się raz. Cykliczny będzie dopiero import wyciągów bankowych.
- Logika parsowania i mapowania w testowalnym serwisie; testy na danych wymyślonych.

**Do rozstrzygnięcia przed realizacją**

- Znaczenie kolumny `Pewność` (wypełniona we wszystkich wierszach).
- Znaczenie jednowyrazowych wartości w `Adres płatności` (13 z 16 wypełnionych).
- Czym jest wartość w `Osoby powiązane` — nazwisko, imię i nazwisko, czy opis pokrewieństwa.
- Co wpisać w `PersonCount` dla 3 wierszy z pustymi `Udziałami`.

**Ukończone, gdy**

- [x] `dotnet build` — 0 błędów, 0 ostrzeżeń
- [x] `dotnet test` — 209/209 zielone
- [x] podgląd importu przejrzany i zaakceptowany przed zapisem (24 członków, 20 adresów wpłat, 2 ostrzeżenia)
- [ ] dane w bazie sprawdzone na ekranie listy członków i adresów wpłat
- [x] przegląd kodu przez właściciela repozytorium
- [x] scalenie do `main` (fast-forward, 2026-12-09)

**Poza zakresem — zostaje do zrobienia**

- **Import wyciągu bankowego.** Kolumny pochodzenia i deduplikacja haszem wiersza są
  w `FeePayment` od zadania 14; brakuje parsera CSV, dopasowywania wpłat do członków
  i tabeli pośredniej na wiersze niedopasowane.
- **Potwierdzenie przed zapisem** przy zmianie liczby osób na karcie członka — dziś
  komunikat pojawia się po zapisie.
- **Raport zaległości** jako osobny wydruk/eksport; dziś zaległości widać na ekranie,
  ale nie da się ich wyeksportować.
