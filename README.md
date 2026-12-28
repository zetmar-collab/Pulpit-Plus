# Pulpit Plus 2.4.1

Pulpit Plus porządkuje ikony pulpitu Windows w grupach. Przeciągnij jedną ikonę na drugą, nadaj grupie nazwę i przypnij panel do pulpitu. Pliki pozostają w swoich folderach.

**[Wydanie 2.4.1 — pobierz instalator dla Windows 10 i 11 x64](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.4.1/Pulpit-Plus-2.4.1-Setup-x64.exe)** · [Wydania](https://github.com/zetmar-collab/Pulpit-Plus/releases) · [Instrukcja](Program/Instrukcja.txt)

Instalator działa bez internetu i zawiera środowisko .NET. Instaluje program dla bieżącego użytkownika. Możesz wyłączyć domyślnie zaznaczony autostart podczas instalacji lub w menu **Opcje**. Instalator nie ma podpisu cyfrowego. Sumę SHA-256 znajdziesz przy wydaniu.

[EXE 2.4.1 bez instalacji](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.4.1/Pulpit-Plus-2.4.1-x64.exe) · [ZIP z instrukcją](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.4.1/Pulpit-Plus-2.4.1-x64.zip) — obie wersje wymagają .NET Desktop Runtime 10 x64.

## Nowości w wersji 2.4

- **Bateria** obok zegara na laptopie: procent, ładowanie lub praca z baterii, czerwony kolor od 20%.
- **Klawiatura**: Enter w wyszukiwarce otwiera pierwszy wynik, strzałka w dół przechodzi do ikon, Enter otwiera, spacja zaznacza.
- **Szybka wyszukiwarka** pod Win+Alt+P, a gdy ten skrót jest zajęty, pod Ctrl+Alt+P.
- **Pliki** z menu ikony: zmiana nazwy, usuwanie do Kosza, właściwości.
- **Przeciąganie z Eksploratora** na grupę tworzy skrót.
- **Grupa z folderu** pokazuje do 200 elementów wybranego folderu.
- **Eksport i import** układu, zmiana nazwy i usuwanie profili.
- **Wygląd**: trzy rozmiary ikon i jasny motyw.
- Poprawki: przypisania nie giną po zapisie ani zmianie nazwy pliku, panel przypina się ponownie po restarcie Eksploratora, działają skróty z nazwami i domenami w Unicode, poprawiono rotację kopii.
- Aplikacja korzysta z .NET 10.
- 2.4.1: „Otwórz folder” otwiera tylko katalogi, a grupy z folderów mają limit odczytu i liczby grup.

Układ zapisany w 2.4 zawiera nowe pola. Wersja 2.3 je pominie i usunie przy zapisie, więc przed powrotem zrób eksport.

## Nowości w wersji 2.3

- **＋ Skrót** tworzy skrót do pliku, folderu albo witryny HTTP lub HTTPS. Wybierz nazwę i grupę. Istniejące pliki pozostaną na miejscu.
- **Wybrano** pokazuje listę ikon. Filtr i drugi monitor nie rozszerzają zakresu operacji. Cofnij i Ponów dotyczą układu, nie operacji dyskowych.
- **Opcje** zawierają profile, edytor priorytetów reguł z podglądem, porównanie kopii i naprawę nieaktualnych powiązań.
- W menu grupy wybierz **Ukryj podczas prezentacji**. F8 w aktywnym panelu przełącza pokaz. Tryb działa tylko w panelach Pulpit Plus.
- Układ przechowuje identyfikatory plików, jeśli są dostępne. Wersja 2.3 czyta wcześniejsze układy. Zrób kopię przed powrotem do starszego programu.

## Nowości w wersji 2.2

- **Usuń z grupy** przenosi jedną lub kilka ikon do sekcji **Bez grupy**. Pliki pozostają na dysku. Możesz cofnąć zmianę lub przywrócić automatyczne sortowanie.
- **Podgląd lokalizacji** pokazuje pełną ścieżkę i pozwala ją skopiować lub zaznaczyć element w Eksploratorze. Dla skrótów .lnk pokazuje osobno plik skrótu i jego cel, jeśli jest dostępny.

Obie opcje znajdziesz po kliknięciu ikony prawym przyciskiem myszy.

## Funkcje

- Automatyczne grupowanie, własne reguły i wyszukiwanie ikon.
- Zaznaczanie wielu elementów klawiszami Ctrl i Shift, zwijanie i zmiana kolejności grup.
- Systemowa tapeta, regulowane krycie grup, duży zegar i data po polsku.
- Obsługa dwóch monitorów i przypisywanie grup do ekranów.
- Cofanie zmian, lokalne kopie układu i przegląd niedostępnych skrótów.

Strzałki skrótów znikają tylko w panelu. Przycisk **Wróć do okna** przywraca zwykły widok Windows. Ustawienia i kopie pozostają w folderze `%LOCALAPPDATA%\Pulpit Plus` po odinstalowaniu.

## Dla programistów

Projekt korzysta z C#, WPF i .NET 10. Do kompilacji na Windows potrzebny jest SDK .NET 10. Wydanie jednoplikowe z poniższego polecenia wymaga .NET Desktop Runtime 10 x64.

## Budowanie w PowerShell

    dotnet build -c Release -warnaserror
    dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o .\wydanie

## Testy

    $exe = (Resolve-Path '.\wydanie\Pulpit Plus.exe').Path
    $dir = [IO.Directory]::CreateTempSubdirectory().FullName
    $p = Start-Process $exe -WorkingDirectory $dir -ArgumentList '--test --bench' -WindowStyle Hidden -PassThru -Wait
    $p.ExitCode
    Get-ChildItem $dir

Testy używają fikcyjnych wpisów oraz tymczasowego JSON. Kod 0 oznacza powodzenie.
Opcja --attach na krótko przypina panel testowy na prawdziwych ekranach,
--minimized sprawdza start zminimalizowany, --wallpaper wymaga tapety obrazkowej.
Opcja --preview zapisuje przykładowy widok na neutralnym tle w folderze tymczasowym wskazanym w wyniku.
Nie publikuj prywatnego podglądu. Testy znajdują się w Checks.cs, Regressions.cs i FeatureChecks.cs.
--startup uruchamia panel po załadowaniu powłoki. --enable-autostart dodaje
skrót bieżącego EXE do folderu Autostart użytkownika. Nie używaj tej flagi
podczas testów w folderze tymczasowym.


## Instalator Windows x64

Instalator zawiera
środowisko .NET i obsługuje instalację bez uprawnień administratora.
Do zbudowania instalatora potrzebny jest kompilator Inno Setup 6 z polskim językiem.

    dotnet publish -c Release -r win-x64 --self-contained true -p:DebugType=None -o .\bin\SetupPayload
    & "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DProductVersion=2.4.1 PulpitPlus.iss

Plik wynikowy to Pulpit-Plus-2.4.1-Setup-x64.exe. Przed instalacją zamknij
uruchomioną wersję z menu ikony obok zegara. Instalacja standardowa aktualizuje
skrót menu Start i zgodnie z wyborem użytkownika konfiguruje autostart.

## Pakiety i opcjonalne podpisywanie

Uruchom w PowerShell 7 z katalogu projektu. Wymaga Inno Setup 6 z językiem polskim i SDK .NET z obsługą WPF.

    .\Release.ps1

Numer wersji skrypt bierze z PulpitPlus.csproj. Tworzy osobny EXE, ZIP z instrukcją, instalator i plik SHA256SUMS. Aby podpisać oba pliki aplikacji i instalator, przekaż identyfikator zaufanego certyfikatu wydawcy z magazynu Windows oraz adres serwera znacznika czasu.

    .\Release.ps1 -CertificateThumbprint $odcisk -TimestampServer $serwer

Bez certyfikatu skrypt tworzy pliki niepodpisane. Podpisy są sprawdzane przed obliczeniem sum kontrolnych. Skrypt nie publikuje plików ani nie instaluje aplikacji.

## Licencja

[MIT](LICENSE) © 2026 Marek Zettel
