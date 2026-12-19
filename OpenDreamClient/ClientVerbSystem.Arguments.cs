using System.Threading.Tasks;
using OpenDreamShared.Dream;

namespace OpenDreamClient;

// Asks the player for the arguments of verbs
public sealed partial class ClientVerbSystem {
    private readonly Dictionary<int, TaskCompletionSource<VerbChoicesEvent>> _choiceRequests = new();
    private int _nextChoiceRequest;

    /// <summary>
    /// Open prompt windows for the user to enter the arguments to a verb
    /// </summary>
    /// <param name="src">The target of the verb</param>
    /// <param name="verbId">ID of the verb to get arguments for</param>
    /// <param name="given">The first arguments, which the user already gave</param>
    /// <returns>The values the user gives, or null if the verb shouldn't run</returns>
    private async Task<object?[]?> PromptVerbArguments(ClientObjectReference src, int verbId, IReadOnlyList<object?> given) {
        var verbInfo = _verbs[verbId];
        var arguments = new object?[verbInfo.Arguments.Length];

        if (given.Count < arguments.Length)
            _interfaceManager.ClearCommandProblem();

        for (int i = 0; i < arguments.Length; i++) {
            if (i < given.Count) {
                arguments[i] = given[i];
                continue;
            }

            var (answered, value) = verbInfo.Arguments[i].List == VerbArgList.None
                ? await PromptValue(verbInfo, verbInfo.Arguments[i])
                : await PromptChoice(src, verbId, arguments[..i]);
            if (!answered)
                return null;

            arguments[i] = value;
        }

        return arguments;
    }

    /// <summary>
    /// Asks the user to enter an argument
    /// </summary>
    /// <returns>Whether there's a value, and the value</returns>
    private async Task<(bool Answered, object? Value)> PromptValue(VerbInfo verbInfo, VerbArg arg) {
        const DreamValueType canPrompt = DreamValueType.Text | DreamValueType.Num | DreamValueType.Message |
                                         DreamValueType.Color | DreamValueType.CommandText;

        if ((arg.Types & canPrompt) == 0) {
            if (arg.Types == DreamValueType.Null)
                return (true, null);

            if ((arg.Types & FileUpload.Types) != 0) {
                var file = await _interfaceManager.PickFile(arg.Types);
                return (file != null, file is { } picked ? _uploadManager.Add(picked.Name, picked.Data) : null);
            }

            var type = (arg.Types & ~DreamValueType.Null).ToString().ToLowerInvariant();
            _interfaceManager.ShowCommandProblem($"{verbInfo.Name} can't run: OpenDream can't ask for \"{arg.Name}\" ({type}) yet.", null, true);
            return (false, null);
        }

        var (responseType, value) = await Prompt(arg.Types, verbInfo.Name, arg.Name, null);
        return (responseType != DreamValueType.Null, value);
    }

    /// <summary>
    /// Asks the user to pick an argument from its list. Without asking if there's only one thing in it, as BYOND does.
    /// </summary>
    /// <param name="src">The target of the verb</param>
    /// <param name="verbId">ID of the verb</param>
    /// <param name="previous">The arguments before this one</param>
    /// <returns>Whether there's a value, and the value</returns>
    private async Task<(bool Answered, object? Value)> PromptChoice(ClientObjectReference src, int verbId, object?[] previous) {
        var verbInfo = _verbs[verbId];
        var arg = verbInfo.Arguments[previous.Length];
        var filter = string.Empty;

        while (true) {
            var choices = await RequestChoices(src, verbId, previous, filter);
            if (choices.Names == null)
                return (false, null);

            DreamValueType responseType;
            object? value;
            string message;
            if (choices.HasMore) {
                message = $"{arg.Name}: over {VerbChoicesEvent.MaxNames} to choose from. Enter part of the name.";
            } else if (choices.Names.Length != 0) {
                if (choices.Names.Length == 1 && filter == string.Empty && (arg.Types & DreamValueType.Null) == 0)
                    return (true, new VerbArgChoice(choices.Names[0], choices.RequestId));

                (responseType, value) = await Prompt(arg.Types, verbInfo.Name, arg.Name, choices.Names);
                return (responseType != DreamValueType.Null, value is float index ? new VerbArgChoice(choices.Names[(int)index], choices.RequestId) : null);
            } else if (filter != string.Empty) {
                message = $"{arg.Name}: nothing has \"{filter}\" in its name. Enter part of the name.";
            } else {
                _interfaceManager.ShowCommandProblem($"{verbInfo.Name}: there's nothing to choose from.", null, true);
                return (false, null);
            }

            // Too many to send or to look through
            (responseType, value) = await Prompt(DreamValueType.Text | (arg.Types & DreamValueType.Null), verbInfo.Name, message, null);
            if (value is not string text)
                return (responseType != DreamValueType.Null, null);

            filter = text.Trim();
        }
    }

    private Task<(DreamValueType ResponseType, object? Value)> Prompt(DreamValueType types, string title, string message, string[]? choices) {
        var tcs = new TaskCompletionSource<(DreamValueType, object?)>();

        _taskManager.RunOnMainThread(() => {
            _interfaceManager.PromptVerbArgument(types, title, message, choices, (responseType, value) => {
                tcs.SetResult((responseType, value));
            });
        });

        return tcs.Task;
    }

    private Task<VerbChoicesEvent> RequestChoices(ClientObjectReference src, int verbId, object?[] previous, string filter) {
        var tcs = new TaskCompletionSource<VerbChoicesEvent>();
        var requestId = _nextChoiceRequest++;

        _choiceRequests.Add(requestId, tcs);
        RaiseNetworkEvent(new RequestVerbChoicesEvent(requestId, src, verbId, previous, filter));
        return tcs.Task;
    }

    private void OnVerbChoicesEvent(VerbChoicesEvent e) {
        if (_choiceRequests.Remove(e.RequestId, out var request))
            request.SetResult(e);
    }

    private void OnInvalidVerbArgumentEvent(InvalidVerbArgumentEvent e) {
        if (_verbs.TryGetValue(e.VerbId, out var verbInfo))
            _interfaceManager.ShowCommandProblem($"Sorry, the following is not valid: {e.Argument}", $"usage: {CommandArguments.GetUsage(verbInfo)}", true);
    }
}
