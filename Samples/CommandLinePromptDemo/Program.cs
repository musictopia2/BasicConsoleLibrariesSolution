using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BasicConsoleLibrary.Core;
using BasicConsoleLibrary.Core.Menus;
using BasicConsoleLibrary.Core.Prompts;
using CommonBasicLibraries.CollectionClasses;

const int pageSize = 3;
string[] batchNames = ["weekly report.txt", "weekly review.txt", "monthly report.txt", "notes.txt"];
Dictionary<string, string[]> savedTurns = new(StringComparer.OrdinalIgnoreCase)
{
    ["default"] = ["How many civilizations are there?", "Which have elephants?"],
    ["summaries"] = ["Which buildings have line-of-sight gear?"]
};

while (true)
{
    switch (await ChooseAsync("What would you like to do?",
        ["Ask a general question", "Work with a source", "Work with batches", "Exit"]))
    {
        case 0:
            await RunModeAsync("General question",
                [AsyncCommand("/sources", "Choose a source", "Open a source conversation.", "",
                    _ => OpenSourceAsync())],
                question => Console.WriteLine($"General question received: {question}"));
            break;
        case 1:
            await OpenSourceAsync();
            break;
        case 2:
            await RunBatchesAsync();
            break;
        default:
            return;
    }
}

async Task OpenSourceAsync()
{
    string[] sources = ["Civilization Library", "Game XML"];
    int? choice = await ChooseAsync("Choose a source", sources);
    if (choice is not int index)
    {
        return;
    }

    string source = sources[index];
    await RunModeAsync($"Source {source}",
    [
        Command("/recheck", "Recheck a question", "Use the last question or provide one.",
            "[question]", Recheck),
        Command("/history", "Show saved history", "Use the active conversation or name one.",
            "[name]", ShowHistory),
        AsyncCommand("/turn", "Open a saved turn", "Choose a conversation and turn number.",
            "<name> <number>", OpenTurn)
    ], question => Console.WriteLine($"{source} question received: {question}"));
}

async Task RunBatchesAsync()
{
    string[] results = [];
    int page = 1;
    await RunModeAsync("Batches",
    [
        Command("/list-batches", "List batch files", "Show the sample filenames.", "",
            _ => Console.WriteLine(string.Join(Environment.NewLine, batchNames))),
        Command("/copy-batch", "Copy a batch file", "Supply a source and destination filename.",
            "\"source.txt\" \"destination.txt\"", CopyBatch),
        AsyncCommand("/batch-file", "Review a batch file", "Choose a sample file to queue.",
            "<filename.txt>", ReviewBatchAsync),
        AsyncCommand("/search-batches", "Search batch files", "Choose what to search and how to match.",
            "[phrase]", SearchBatchesAsync),
        Command("/more", "Next page", "Show the next results page.", "",
            _ => ShowPage(page + 1), () => results.Length > 0),
        Command("/prev", "Previous page", "Show the previous results page.", "",
            _ => ShowPage(page - 1), () => results.Length > 0),
        Command("/page", "Jump to a page", "Enter a page number.", "<number>",
            JumpToPage, () => results.Length > 0),
        AsyncCommand("/delete-batch", "Delete a batch file", "Confirm a simulated deletion.",
            "<filename.txt>", DeleteBatch)
    ]);

    async Task SearchBatchesAsync(string? arguments)
    {
        string scope = "filenames";
        string matching = "phrase";
        string? query = arguments;
        if (query is null)
        {
            int? scopeChoice = await ChooseAsync("Where should I search?", ["Filenames", "File contents"]);
            if (scopeChoice is null)
            {
                return;
            }

            scope = scopeChoice == 0 ? "filenames" : "contents";
            query = ReadValue("Text to find");
            if (query is null)
            {
                return;
            }

            int? matchChoice = await ChooseAsync("How should the words match?", ["Exact phrase", "Every word"]);
            if (matchChoice is null)
            {
                return;
            }

            matching = matchChoice == 0 ? "phrase" : "every word";
        }

        Console.WriteLine($"Searching {scope} for [{query}] using {matching} matching.");
        string[] candidates = scope == "filenames"
            ? batchNames
            : batchNames.Select(name => $"{name} — sample report content").ToArray();
        string[] words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        results = candidates.Where(candidate => matching == "phrase"
            ? candidate.Contains(query, StringComparison.OrdinalIgnoreCase)
            : words.All(word => candidate.Contains(word, StringComparison.OrdinalIgnoreCase))).ToArray();

        if (results.Length == 0)
        {
            Console.WriteLine("No matches.");
            return;
        }

        ShowPage(1);
    }

    void JumpToPage(string? arguments)
    {
        string? value = arguments ?? ReadValue($"Page number (1–{PageCount()})");
        if (value is null)
        {
            return;
        }

        if (int.TryParse(value, out int requested))
        {
            ShowPage(requested);
        }
        else
        {
            Console.WriteLine("Enter a whole page number.");
        }
    }

    int PageCount() => (results.Length + pageSize - 1) / pageSize;

    void ShowPage(int requested)
    {
        if (requested < 1 || requested > PageCount())
        {
            Console.WriteLine($"Choose a page from 1 through {PageCount()}.");
            return;
        }

        page = requested;
        foreach (string result in results.Skip((page - 1) * pageSize).Take(pageSize))
        {
            Console.WriteLine(result);
        }
        Console.WriteLine($"Page {page} of {PageCount()}");
    }
}

async Task ReviewBatchAsync(string? arguments)
{
    string? name = await SelectBatchAsync(arguments, "Choose a batch to review");
    if (name is null)
    {
        return;
    }

    bool finished = false;
    await RunModeAsync($"Queued batch {name}",
    [
        Command("/preview", "Preview queued lines", "Show the simulated batch contents.", "",
            _ => Console.WriteLine("1. List the saved conversations" + Environment.NewLine + "2. Show their history")),
        Command("/edit", "Edit the batch", "Show which queued file would open in the editor.", "",
            _ => Console.WriteLine($"Would edit [{name}] (simulation).")),
        Command("/reload", "Reload the batch", "Simulate rereading the queued file.", "",
            _ => Console.WriteLine($"Reloaded [{name}] (simulation).")),
        Command("/run", "Run the batch", "Simulate running the queued lines and return.", "",
            _ =>
            {
                Console.WriteLine($"Ran [{name}] (simulation).");
                finished = true;
            })
    ], backLabel: "Back to batches", finished: () => finished);
}

void CopyBatch(string? arguments)
{
    string? source;
    string? destination;
    if (arguments is null)
    {
        source = ReadValue("Source batch filename");
        if (source is null)
        {
            return;
        }

        destination = ReadValue("Destination batch filename");
        if (destination is null)
        {
            return;
        }
    }
    else
    {
        Match match = Regex.Match(arguments, """^"([^"]+)"\s+"([^"]+)"$""");
        if (!match.Success)
        {
            Console.WriteLine("""Use /copy-batch "source.txt" "destination.txt", or enter /copy-batch to be prompted.""");
            return;
        }

        source = match.Groups[1].Value;
        destination = match.Groups[2].Value;
    }

    Console.WriteLine($"Copy requested from [{source}] to [{destination}] (simulation).");
}

async Task<string?> SelectBatchAsync(string? arguments, string title)
{
    if (arguments is null)
    {
        int? choice = await ChooseAsync(title, batchNames);
        return choice is int index ? batchNames[index] : null;
    }

    string? filename = batchNames.FirstOrDefault(name =>
        name.Equals(arguments.Trim('"'), StringComparison.OrdinalIgnoreCase));
    if (filename is null)
    {
        Console.WriteLine("That sample file is unavailable. Use /list-batches to see the sample filenames.");
    }
    return filename;
}

async Task DeleteBatch(string? arguments)
{
    string? name = await SelectBatchAsync(arguments, "Choose a batch to delete");
    if (name is null)
    {
        return;
    }

    Console.Write($"Delete [{name}]? Type y to confirm: ");
    Console.WriteLine(Console.ReadLine() == "y" ? "Deletion simulated." : "Deletion canceled.");
}

void Recheck(string? arguments)
{
    string question = arguments ?? savedTurns["default"][^1];
    Console.WriteLine(arguments is null ? $"Rechecking the last question: {question}" : $"Rechecking: {question}");
}

void ShowHistory(string? arguments)
{
    string name = arguments ?? "default";
    if (savedTurns.TryGetValue(name, out string[]? turns))
    {
        Console.WriteLine($"Conversation {name}");
        for (int i = 0; i < turns.Length; i++)
        {
            Console.WriteLine($"{i + 1}. {turns[i]}");
        }
    }
    else
    {
        Console.WriteLine($"Conversation [{name}] was not found.");
    }
}

async Task OpenTurn(string? arguments)
{
    string name;
    string? number;
    if (arguments is null)
    {
        string[] names = savedTurns.Keys.OrderBy(value => value).ToArray();
        int? choice = await ChooseAsync("Choose a conversation", names);
        if (choice is not int index)
        {
            return;
        }

        name = names[index];
        number = ReadValue($"Turn number for {name} (1–{savedTurns[name].Length})");
        if (number is null)
        {
            return;
        }
    }
    else
    {
        string[] parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            Console.WriteLine("Use /turn <name> <number>, or enter /turn to be prompted.");
            return;
        }

        name = parts[0];
        number = parts[1];
    }

    if (!savedTurns.TryGetValue(name, out string[]? turns))
    {
        Console.WriteLine($"Conversation [{name}] was not found.");
    }
    else if (!int.TryParse(number, out int turn) || turn < 1 || turn > turns.Length)
    {
        Console.WriteLine($"Choose a turn from 1 through {turns.Length} for {name}.");
    }
    else
    {
        Console.WriteLine($"{name}, turn {turn}: {turns[turn - 1]}");
    }
}

async Task RunModeAsync(string label, DemoCommand[] commands, Action<string>? plainInput = null,
    string backLabel = "Back to main actions", Func<bool>? finished = null)
{
    DemoCommand[] entries =
    [
        .. commands,
        Command("/back", backLabel, backLabel + ".", "", _ => { }),
        Command("/help", "Show command help", "Show syntax for this prompt.", "", _ => { }),
        Command("/cls", "Clear the screen", "Clear the display and stay at this prompt.", "",
            _ =>
            {
                if (!Console.IsOutputRedirected)
                {
                    AnsiConsole.Clear();
                }
            })
    ];

    while (finished?.Invoke() != true)
    {
        DemoCommand[] active = entries.Where(command => command.IsAvailable?.Invoke() != false).ToArray();
        string? input = ReadCommandLine($"{label} (/ for actions, Esc to go back):", active);
        if (input is null)
        {
            return;
        }

        string trimmed = input.Trim();
        if (trimmed.Length == 0)
        {
            continue;
        }

        DemoCommand? action;
        string? arguments = null;
        if (trimmed == "/")
        {
            string[] labels = active.Select(command => command.Title).ToArray();
            int? selection = await ChooseAsync($"{label} — choose an action", labels);
            if (selection is not int index)
            {
                continue;
            }

            action = active[index];
        }
        else if (trimmed.StartsWith('/'))
        {
            string[] parts = trimmed.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            action = active.FirstOrDefault(command => command.Name.Equals(parts[0], StringComparison.OrdinalIgnoreCase));
            arguments = parts.Length == 2 ? parts[1] : null;
            if (action is null)
            {
                ExplainUnavailable(parts[0], entries, active);
                continue;
            }
        }
        else
        {
            if (plainInput is null)
            {
                Console.WriteLine("Type / and press Enter to choose an action.");
            }
            else
            {
                plainInput(input);
            }
            continue;
        }

        if (action.Name == "/back")
        {
            return;
        }

        if (action.Name == "/help")
        {
            foreach (DemoCommand entry in active)
            {
                Console.WriteLine($"{entry.Name} {entry.Syntax}".TrimEnd() + $"  {entry.Description}");
            }
            continue;
        }

        await action.Run(arguments);
    }
}

static void ExplainUnavailable(string typed, DemoCommand[] entries, DemoCommand[] active)
{
    if (entries.Any(command => command.Name.Equals(typed, StringComparison.OrdinalIgnoreCase)))
    {
        Console.WriteLine($"{typed} is available after a search returns results.");
    }
    else if (typed.Equals("/recheck", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("Recheck needs a source. Choose Work with a source from main actions.");
    }
    else
    {
        string[] matches = active.Where(command => command.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
            .Select(command => command.Name).ToArray();
        if (matches.Length > 0)
        {
            Console.WriteLine($"Matching commands: {string.Join(", ", matches)}. Use Tab to complete one.");
            return;
        }

        string[] corrections = active.Where(command => IsLikelyTypo(typed, command.Name))
            .Select(command => command.Name).ToArray();
        Console.WriteLine(corrections.Length > 0
            ? $"Unknown command [{typed}]. Did you mean {string.Join(" or ", corrections)}?"
            : $"Unknown command [{typed}]. Enter / to choose an action or /help for syntax.");
    }
}

static bool IsLikelyTypo(string typed, string candidate)
{
    typed = typed.ToUpperInvariant();
    candidate = candidate.ToUpperInvariant();
    if (typed.Length > candidate.Length)
    {
        (typed, candidate) = (candidate, typed);
    }

    if (candidate.Length - typed.Length > 1)
    {
        return false;
    }

    int firstDifference = 0;
    while (firstDifference < typed.Length && typed[firstDifference] == candidate[firstDifference])
    {
        firstDifference++;
    }

    if (candidate.Length > typed.Length)
    {
        return typed[firstDifference..] == candidate[(firstDifference + 1)..];
    }

    return firstDifference < typed.Length &&
        (typed[(firstDifference + 1)..] == candidate[(firstDifference + 1)..] ||
        (firstDifference + 1 < typed.Length &&
         typed[firstDifference] == candidate[firstDifference + 1] &&
         typed[firstDifference + 1] == candidate[firstDifference] &&
         typed[(firstDifference + 2)..] == candidate[(firstDifference + 2)..]));
}

static string? ReadCommandLine(string label, DemoCommand[] choices)
{
    if (Console.IsInputRedirected || Console.IsOutputRedirected)
    {
        Console.Write(label + " ");
        return Console.ReadLine();
    }

    BasicList<string> names = [];
    foreach (DemoCommand choice in choices)
    {
        names.Add(choice.Name);
    }

    return new ConsoleComboBox(names, allowCustom: true)
    {
        PromptString = label,
        SuggestionPrefix = "/",
        SuggestionDescriptions = choices.ToDictionary(choice => choice.Name, choice => choice.Description)
    }.Show();
}

static async Task<int?> ChooseAsync(string title, string[] choices)
{
    if (Console.IsInputRedirected || Console.IsOutputRedirected)
    {
        Console.WriteLine(title + " (choose a number or press Enter to go back)");
        for (int i = 0; i < choices.Length; i++)
        {
            Console.WriteLine($"{i + 1}. {choices[i]}");
        }

        return int.TryParse(Console.ReadLine(), out int choice) && choice >= 1 && choice <= choices.Length
            ? choice - 1
            : null;
    }

    int? selected = null;
    var menu = new ComboMenu(title + " (Esc to go back)", Math.Min(choices.Length, 5));
    for (int i = 0; i < choices.Length; i++)
    {
        int index = i;
        menu.Items.Add(new MenuItem
        {
            Title = choices[index],
            Action = () =>
            {
                selected = index;
                return Task.CompletedTask;
            }
        });
    }

    await AnsiConsole.ShowMenuAsync(menu);
    return selected;
}

static string? ReadValue(string label)
{
    Console.Write($"{label} (Enter to cancel): ");
    string? value = Console.ReadLine()?.Trim();
    return string.IsNullOrEmpty(value) ? null : value;
}

static DemoCommand Command(string name, string title, string description, string syntax, Action<string?> run,
    Func<bool>? isAvailable = null)
{
    return new DemoCommand(name, title, description, syntax, arguments =>
    {
        run(arguments);
        return Task.CompletedTask;
    }, isAvailable);
}

static DemoCommand AsyncCommand(string name, string title, string description, string syntax, Func<string?, Task> run)
{
    return new DemoCommand(name, title, description, syntax, run, null);
}

sealed record DemoCommand(string Name, string Title, string Description, string Syntax,
    Func<string?, Task> Run, Func<bool>? IsAvailable);
