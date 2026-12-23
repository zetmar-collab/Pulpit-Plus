# Pulpit Plus 2.2

Pulpit Plus porządkuje ikony pulpitu Windows w grupach. Przeciągnij jedną ikonę na drugą, nadaj grupie nazwę i przypnij panel do pulpitu. Pliki pozostają w swoich folderach.

**[Pobierz instalator dla Windows 10 i 11 x64](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.2.0/Pulpit-Plus-2.2-Setup-x64.exe)** · [Wydania](https://github.com/zetmar-collab/Pulpit-Plus/releases) · [Instrukcja](Program/Instrukcja.txt)

Instalator działa bez internetu i zawiera środowisko .NET. Instaluje program dla bieżącego użytkownika. Możesz wyłączyć domyślnie zaznaczony autostart podczas instalacji lub w menu **Opcje**. Instalator nie ma podpisu cyfrowego. Sumę SHA-256 znajdziesz przy wydaniu.

[EXE bez instalacji](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.2.0/Pulpit-Plus-2.2-x64.exe) · [ZIP z instrukcją](https://github.com/zetmar-collab/Pulpit-Plus/releases/download/v2.2.0/Pulpit-Plus-2.2-x64.zip) — obie wersje wymagają .NET Desktop Runtime 8 x64.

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

Projekt korzysta z C#, WPF i .NET 8. Do kompilacji na Windows potrzebny jest SDK .NET 8 lub nowszy z obsługą net8.0-windows. Wydanie jednoplikowe z poniższego polecenia wymaga .NET Desktop Runtime 8 x64.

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
Opcja --preview zapisuje obraz rzeczywistych ikon i tapety w katalogu roboczym.
Nie publikuj prywatnego podglądu. Testy znajdują się w Checks.cs.
--startup uruchamia panel po załadowaniu powłoki. --enable-autostart dodaje
skrót bieżącego EXE do folderu Autostart użytkownika. Nie używaj tej flagi
podczas testów w folderze tymczasowym.


## Instalator Windows x64

Instalator zawiera
środowisko .NET i obsługuje instalację bez uprawnień administratora.
Do zbudowania instalatora potrzebny jest kompilator Inno Setup 6 z polskim językiem.

    dotnet publish -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=8.0.31 -p:DebugType=None -o .\bin\SetupPayload
    & "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" PulpitPlus.iss

Plik wynikowy to Pulpit-Plus-2.2-Setup-x64.exe. Przed instalacją zamknij
uruchomioną wersję z menu ikony obok zegara. Instalacja standardowa aktualizuje
skrót menu Start i zgodnie z wyborem użytkownika konfiguruje autostart.
