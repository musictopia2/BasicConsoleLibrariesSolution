using System;
using System.Threading.Tasks;
using BasicConsoleLibrary.Core;
using BasicConsoleLibrary.Core.Menus;
using BasicConsoleLibrary.Core.Prompts;
using CommonBasicLibraries.CollectionClasses;

const string copyCommand = "/copy-batch";
const string copyDescription = "Copy an existing batch file.";

BasicList<string> commands =
[
    "/",
    "/help",
    "/batch-file",
    copyCommand,
    "/list-batches",
    "/rename-batch"
];

var prompt = new ConsoleComboBox(commands, allowCustom: true)
{
    PromptString = "General question (/ for actions, Esc to exit):",
    SuggestionPrefix = "/"
};

while (true)
{
    string? input = prompt.Show();

    switch (input)
    {
        case null:
            return;

        case "/":
            bool copySelected = false;
            var menu = new ComboMenu("What would you like to do?", pageSize: 1);

            menu.Items.Add(new MenuItem
            {
                Title = copyDescription,
                Action = () =>
                {
                    copySelected = true;
                    return Task.CompletedTask;
                }
            });

            await AnsiConsole.ShowMenuAsync(menu);

            if (copySelected)
            {
                PromptForCopy();
            }

            break;

        case "/help":
            Console.WriteLine("/  Open the action menu.");
            Console.WriteLine($"{copyCommand}  {copyDescription}");
            break;

        case copyCommand:
            PromptForCopy();
            break;

        case "/batch-file":
        case "/list-batches":
        case "/rename-batch":
            Console.WriteLine($"Selected sample action [{input}].");
            break;

        default:
            Console.WriteLine($"Submitted: [{input}]");
            break;
    }
}

static void PromptForCopy()
{
    Console.Write("Source batch filename: ");
    string? source = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(source))
    {
        return;
    }

    Console.Write("Destination batch filename: ");
    string? destination = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(destination))
    {
        return;
    }

    Console.WriteLine($"Copy requested from [{source}] to [{destination}].");
}