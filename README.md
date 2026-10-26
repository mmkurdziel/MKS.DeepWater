# Ewidencja członków spółki (MKS.DeepWater)

Aplikacja webowa do zbierania i gromadzenia informacji o członkach spółki:
dane osobowe i adresowe, wpłaty składek członkowskich oraz raporty z zebranych danych.

## Technologie

| Obszar | Rozwiązanie |
|---|---|
| Framework | ASP.NET Core 10 (MVC) |
| Baza danych | SQLite – plik `App_Data/deepwater.db` (brak zewnętrznego serwera) |
| Dostęp do danych | Entity Framework Core 10 + migracje |
| Uwierzytelnianie | ASP.NET Core Identity (konta lokalne, logowanie login + hasło, role) |
| UI | Razor Views + Bootstrap 5 |

## Uruchomienie

```bash
dotnet run --project src/MKS.DeepWater.Web
```

Przy pierwszym starcie aplikacja sama:
1. tworzy plik bazy `src/MKS.DeepWater.Web/App_Data/deepwater.db` i wykonuje migracje,
2. zakłada role `Administrator` i `Pracownik`,
3. zakłada konto startowe administratora na podstawie konfiguracji `SeedAdmin`,
4. wpisuje stawkę składki na rok bieżący (180 zł za osobę), 3 przykładowych członków
   z adresami, otwiera dla nich rok składkowy i dodaje jedną wpłatę częściową.

### Konto startowe (SeedAdmin)

#### Development – hasło na sztywno

W środowisku `Development` login i hasło konta startowego są wpisane wprost
w `appsettings.Development.json`:

| | |
|---|---|
| login | `admin` |
| hasło | `Admin123!` |

To jest **świadoma decyzja na czas budowy projektu**: aplikacja nie jest nigdzie wystawiona,
a stałe hasło oszczędza zabawy z sekretami przy każdym odtworzeniu bazy. Plik ładuje się
wyłącznie przy `ASPNETCORE_ENVIRONMENT=Development`, więc na produkcji nie obowiązuje.
Przed pierwszym wystawieniem aplikacji na świat trzeba ten blok z pliku usunąć.

#### Produkcja – sekret poza repozytorium

Poza `Development` dane konta startowego **nie są trzymane w repozytorium**. Hasło trzeba
podać przed pierwszym uruchomieniem – gdy konta jeszcze nie ma, a `SeedAdmin:Password` nie
jest ustawione, aplikacja przerywa start z komunikatem, jak je ustawić. Kolejne starty hasła
już nie wymagają (konto istnieje), więc usunięcie sekretu nie wywraca działającej instancji.

Na serwerze – zmienne środowiskowe: `SeedAdmin__UserName`, `SeedAdmin__Password`,
`SeedAdmin__Email`. Lokalnie, gdyby trzeba było nadpisać wartość z pliku – user-secrets
(ładowane tylko w `Development`, mają pierwszeństwo przed `appsettings.Development.json`):

```bash
cd src/MKS.DeepWater.Web
dotnet user-secrets set "SeedAdmin:Password" "<haslo>"
```

Hasło musi spełniać politykę Identity z `Program.cs`: min. 8 znaków, wielka i mała litera,
cyfra, znak specjalny, min. 4 różne znaki. Polityka jest sprawdzana przy zakładaniu konta
i przy zmianie hasła – jej zaostrzenie **nie unieważnia haseł już zapisanych w bazie**.

#### Wymiana hasła istniejącemu kontu

Konto zakładane jest tylko wtedy, gdy nie istnieje, więc sama zmiana `SeedAdmin:Password`
**nie** podmienia hasła kontu, które już jest w bazie. Aplikacja nie ma jeszcze ekranu zmiany
hasła (patrz „Kolejne kroki”), więc na dziś zostaje odtworzenie bazy od nowa:

```bash
rm src/MKS.DeepWater.Web/App_Data/deepwater.db*
dotnet run --project src/MKS.DeepWater.Web
```

Baza wstaje pusta, z danymi demonstracyjnymi i hasłem z konfiguracji. **Kasuje to wszystkie
dane** – na etapie budowy projektu nie ma czego żałować, później będzie.

To nie jest jedyny technicznie możliwy sposób: `UserManager.RemovePasswordAsync` +
`AddPasswordAsync` podmienia hasło bez ruszania danych i przy okazji odświeża znacznik
bezpieczeństwa, unieważniając stare sesje. Brakuje tylko miejsca, z którego dałoby się to
wywołać – stąd pozycja „zmiana własnego hasła” w kolejnych krokach.

## Struktura projektu

```
MKS.DeepWater.slnx
src/MKS.DeepWater.Web/
  Program.cs                 # konfiguracja: SQLite, Identity, globalne [Authorize], routing
  appsettings.json           # connection string (SeedAdmin poza repozytorium)
  Data/
    ApplicationDbContext.cs  # DbContext (Identity + domena), indeksy, mapowanie decimal->double
    ApplicationUser.cs       # konto użytkownika obsługi
    DbInitializer.cs         # migracje, role, konto admina, dane demo
    ICurrentUser.cs          # autor zapisu dla pól audytowych (HTTP / import / seed)
    Migrations/              # migracje EF Core
  Services/
    MembershipFeeService.cs  # otwarty rok, otwieranie roku, liczba osób w wymiarze
  Models/
    Domain/                  # model danych: Member, MemberFeeYear, FeePayment, FeeRate, Enums
    ViewModels/              # modele widoków: LoginViewModel, MemberListViewModel
    ErrorViewModel.cs
  Controllers/
    AccountController.cs     # logowanie / wylogowanie / brak dostępu
    MembersController.cs     # lista + CRUD członków, miękkie usuwanie i przywracanie
    HomeController.cs        # przekierowanie na listę + strona błędu
  Views/
    Shared/_Layout.cshtml    # szablon z zakładką "Lista członków"
    Account/Login.cshtml     # strona logowania
    Members/Index.cshtml     # lista członków z menu akcji w wierszu
    Members/_MemberForm.cshtml  # wspólny formularz dla dodawania i edycji
    Members/Create.cshtml, Edit.cshtml, Delete.cshtml
  wwwroot/                   # Bootstrap, jQuery, CSS
```

## Model danych

Członek spółki to **gospodarstwo domowe**, a członek jest jego reprezentantem. Składka to
stawka za osobę pomnożona przez liczbę osób w gospodarstwie.

- **Member** – numer członkowski (unikalny), imię, nazwisko, telefon, adres (ulica, nr domu,
  kod pocztowy, miejscowość), status (aktywny / zawieszony / były), **liczba osób**
  (`decimal`, dopuszczalne połówki, nigdy mniej od zera), uwagi, audyt i miękkie usuwanie.
- **MemberFeeYear** – **wymiar składki na członka i rok**: liczba osób i stawka za osobę
  skopiowane w chwili otwarcia roku, kwota docelowa jako ich iloczyn. Para (członek, rok)
  jest unikalna.
- **FeePayment** – wpłata składki: rok składkowy, data wpłaty, kwota, forma, numer dokumentu,
  uwagi, liczba osób zadeklarowana przez wpłacającego oraz ślad pochodzenia z wyciągu
  bankowego (daty operacji i księgowania, wpłacający, rachunek, tytuł, hasz wiersza).
- **FeeRate** – stawka składki **za osobę** w danym roku. Najwyższy rok w tej tabeli wyznacza
  **otwarty rok składkowy**.

Relacje: `Member 1—* MemberFeeYear`, `Member 1—* FeePayment`,
`MemberFeeYear 1—* FeePayment` (przez parę kolumn `MemberId` + `FeeYear`).

### Dlaczego liczba osób jest w dwóch miejscach

`Member.PersonCount` to wartość **na dziś**. `MemberFeeYear.PersonCount` to **kopia z chwili
otwarcia roku** i podstawa rozliczenia tego roku. Dzięki temu zmiana liczby osób na karcie
członka przelicza wyłącznie rok otwarty, a lata archiwalne zostają takie, jakie były –
inaczej rozliczenie sprzed roku pokazywałoby zaległość, której nigdy nie było.

Próba zmiany wymiaru za rok inny niż otwarty kończy się `ClosedFeeYearException`. Reguła stoi
w `ApplicationDbContext`, nie w kontrolerze, więc nie obejdzie jej żadna przyszła ścieżka
zapisu – import wyciągu włącznie.

Wymiar istnieje niezależnie od wpłat, więc członek, który nie wpłacił nic, też ma zapisaną
liczbę osób i kwotę docelową – i wychodzi w zaległościach.

### Audyt

`CreatedAt` / `CreatedBy`, `UpdatedAt` / `UpdatedBy` i `DeletedAt` / `DeletedBy` wypełnia
`ApplicationDbContext.SaveChangesAsync`, a nie kod wywołujący – inaczej każda nowa ścieżka
zapisu musiałaby o tym pamiętać. Autora podaje `ICurrentUser`: zalogowany użytkownik
w żądaniu HTTP, `import:bank-csv` przy imporcie, `system:seed` przy danych startowych.
Przy edycji pola „utworzono" są jawnie cofane do wartości z bazy.

### Miękkie usuwanie

Usunięcie członka ustawia `DeletedAt` i `DeletedBy` – wiersz, jego wymiary i wpłaty zostają
w bazie. Globalny filtr zapytań (`HasQueryFilter`) na `Member`, `MemberFeeYear` i `FeePayment`
sprawia, że usunięte dane nie pojawiają się w żadnym zwykłym zapytaniu; lista pokazuje je
dopiero z filtrem „pokaż usunięte" (`IgnoreQueryFilters()`), skąd można je przywrócić.

Pojedyncze wpłaty też usuwa się miękko. Uwaga na pułapkę: `IgnoreQueryFilters()` zdejmuje
filtry **wszystkim** encjom w zapytaniu, więc suma wpłat na liście członków powtarza warunek
`DeletedAt == null` wprost – bez tego przy „pokaż usunięte" wliczałaby wpłaty skasowane.

`DeletedAt` to wycofanie rekordu z ewidencji i nie ma nic wspólnego ze statusem
`MemberStatus.Former` („były członek"), który opisuje stan członkostwa.

Numer członkowski jest unikalny także wśród usuniętych rekordów – przy dodawaniu zajęty
numer zwraca błąd walidacji zamiast wyjątku z indeksu bazy.

## Stan realizacji

Zrealizowane (definition of done):
- projekt się buduje (`dotnet build` – 0 błędów, 0 ostrzeżeń),
- cała aplikacja wymaga zalogowania, anonim jest przekierowany na `/Account/Login`,
- logowanie kontem startowym (`SeedAdmin`) działa,
- po zalogowaniu widoczny szablon z jedną zakładką **Lista członków** (dane z bazy,
  filtr: szukaj / status / rok składkowy / pokaż usunięte, kolumna wpłat za wybrany rok),
- CRUD członków: dodawanie i edycja (dane członka wraz z adresem i liczbą osób),
  miękkie usuwanie ze strony potwierdzenia i przywracanie – akcje dostępne z menu
  „trzykropek" w wierszu listy,
- wymiar składki na członka i rok z nietykalnymi latami archiwalnymi, audyt zapisów
  i miękkie usuwanie wpłat.

Kolejne kroki (model danych i baza są już przygotowane):
- ekrany składek: wprowadzanie wpłat i prezentacja z wyborem roku (zadanie 15),
- import wpłat z pliku CSV historii operacji banku – kolumny pochodzenia i deduplikacja
  haszem wiersza są już w `FeePayment`, brakuje parsera i dopasowywania do członków,
- raporty: zaległości składkowe za rok (na podstawie `MemberFeeYear`),
  lista adresowa do korespondencji, eksport do CSV/XLSX,
- zarządzanie kontami użytkowników, zmiana własnego hasła i podział uprawnień między role
  `Administrator` / `Pracownik`.

## Migracje

```bash
dotnet ef migrations add <Nazwa> -p src/MKS.DeepWater.Web -o Data/Migrations
```

Migracje wykonują się automatycznie przy starcie aplikacji (`DbInitializer`).
