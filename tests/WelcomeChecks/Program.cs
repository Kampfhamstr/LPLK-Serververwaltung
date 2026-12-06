using System.Globalization;
using LPLK_Welcome;

if (args is ["--calendar"])
{
    Console.InputEncoding = System.Text.Encoding.UTF8;
    int checkedDates = 0;
    while (Console.ReadLine() is { } line)
    {
        var fields = line.Split('\t');
        var date = DateOnly.ParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        string actual = FestivalGreetings.ForDate(date);
        if (fields.Length != 2 || actual != fields[1])
            throw new InvalidOperationException($"Kalenderabweichung am {date:yyyy-MM-dd}: {actual}");
        checkedDates++;
    }

    if (checkedDates == 0) throw new InvalidOperationException("Keine Kalenderdaten.");
    Console.WriteLine($"{checkedDates} Datumstage stimmen mit dem Website-Kalender überein.");
    return;
}

int checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
    checks++;
}

void Festival(int year, int month, int day, string expected) =>
    Check(FestivalGreetings.ForDate(new(year, month, day)) == expected, $"Festtag {year}-{month}-{day}");

Festival(2026, 1, 1, "Frohes neues Jahr!");
Festival(2026, 1, 2, "Frohes neues Jahr!");
Festival(2026, 1, 3, "");
Festival(2026, 2, 11, "");
Festival(2026, 2, 12, "Viel Spaß beim Karneval!");
Festival(2026, 2, 14, "Schönen Valentinstag!");
Festival(2026, 2, 17, "Viel Spaß beim Karneval!");
Festival(2026, 2, 18, "");
Festival(2026, 4, 2, "");
Festival(2026, 4, 3, "Frohe Ostern!");
Festival(2026, 4, 6, "Frohe Ostern!");
Festival(2026, 4, 7, "");
Festival(2026, 10, 31, "Happy Halloween!");
Festival(2026, 11, 26, "Happy Thanksgiving!");
Festival(2026, 11, 28, "");
Festival(2026, 11, 29, "Eine schöne Adventszeit!");
Festival(2022, 11, 27, "Eine schöne Adventszeit!");
Festival(2026, 12, 23, "Eine schöne Adventszeit!");
Festival(2026, 12, 24, "Frohe Weihnachten!");
Festival(2026, 12, 30, "Frohe Weihnachten!");
Festival(2026, 12, 31, "Guten Rutsch ins neue Jahr!");
Check(FestivalGreetings.ForInstant(new(2026, 10, 30, 22, 59, 59, TimeSpan.Zero)) == "", "Halloween begins at Berlin midnight");
Check(FestivalGreetings.ForInstant(new(2026, 10, 30, 23, 0, 0, TimeSpan.Zero)) == "Happy Halloween!", "Berlin offset in October");
Check(FestivalGreetings.ForInstant(new(2026, 12, 23, 23, 0, 0, TimeSpan.Zero)) == "Frohe Weihnachten!", "Berlin offset in December");

Check(WelcomeMessage.Compose("Testspieler", "") == "Willkommen, Testspieler!", "Personal private line");
Check(WelcomeMessage.Compose("Testspieler", "Frohe Ostern!") == "Willkommen, Testspieler! Frohe Ostern!", "One combined greeting");
Check(WelcomeMessage.Compose(" \u0003Testspieler\r\n\u202e🎮 ", "") == "Willkommen, Testspieler 🎮!", "Control characters and line separation");
Check(WelcomeMessage.Compose("\u0003\u202e", "") == "Willkommen!", "Empty sanitized name");
Check(WelcomeMessage.Compose(new string('x', 55), "") == $"Willkommen, {new string('x', 40)}!", "Bounded Unicode name");
Check(WelcomeMessage.Compose(new string('x', 39) + "🎮Z", "").EndsWith("🎮!"), "Rune boundary");

var sessions = new ConnectionGreetings();
Check(!sessions.TrySchedule(2, 1, 123, out _), "Auth alone does not greet before ConnectFull");
sessions.Observe(2, 1);
Check(!sessions.TrySchedule(2, 1, 0, out _), "Local and unsigned players cannot schedule");
Check(sessions.TrySchedule(2, 1, 123, out var first), "Delayed Steam authorization can schedule");
Check(!sessions.TrySchedule(2, 1, 123, out _), "Duplicate event is suppressed while pending");
sessions.CancelPending(2);
Check(!sessions.Complete(first, true), "Disconnect cancels delayed work");
sessions.Observe(2, 1);
Check(sessions.TrySchedule(2, 1, 123, out var retry), "Valid callback can be rescheduled");
Check(!sessions.Complete(first, true), "Superseded callback cannot claim new work");
Check(sessions.Complete(retry, true), "Connection can be greeted once");
sessions.Observe(2, 1);
Check(!sessions.TrySchedule(2, 1, 123, out _), "Map-only repeated ConnectFull does not greet again");
sessions.CancelPending(2);
sessions.Observe(2, 2);
Check(sessions.TrySchedule(2, 2, 123, out var reconnect), "Real new session receives a greeting");
sessions.Observe(2, 3);
Check(!sessions.Complete(reconnect, true), "A callback cannot greet a reused slot");
Check(sessions.TrySchedule(2, 3, 456, out var replacement), "New slot owner can schedule");
Check(!sessions.Complete(replacement, false), "Invalid active player cannot receive chat");
Check(sessions.TrySchedule(2, 3, 456, out _), "A later valid connect event can retry");
sessions.Clear();
Check(!sessions.TrySchedule(2, 3, 456, out _), "Unload invalidates callback state");

Console.WriteLine($"{checks} Prüfungen für Join, personalisierte Begrüßung und Festtage bestanden.");
