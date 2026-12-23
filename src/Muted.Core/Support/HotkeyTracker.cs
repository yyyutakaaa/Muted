using Muted.Core.Settings;

namespace Muted.Core.Support;

/// <summary>A shortcut that went down, or a hold key that was let go.</summary>
public readonly record struct HotkeyChange(HotkeyAction Action, bool IsPressed);

/// <summary>
/// Turns key events into shortcuts and remembers which ones are held. Windows does not
/// always report that a key came up: a UAC prompt or Win+L takes the keyboard away. So a
/// held push-to-talk key is also checked against the keyboard itself, because missing its
/// release would leave the microphone open.
/// </summary>
/// <param name="isKeyDown">Whether Windows says a virtual key is down right now.</param>
public sealed class HotkeyTracker(Func<int, bool> isKeyDown)
{
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLeftWindows = 0x5B;
    private const int VkRightWindows = 0x5C;

    private readonly Dictionary<HotkeyAction, int> _held = [];
    private HotkeyBinding[] _bindings = [];
    private bool _talkKeySeenDown;

    public bool HasBindings => _bindings.Length > 0;

    /// <summary>True while push-to-talk is open, which is when <see cref="CheckTalkKey"/> has work to do.</summary>
    public bool IsTalkKeyHeld => _held.ContainsKey(HotkeyAction.PushToTalk);

    /// <summary>Replaces the shortcuts and lets go of every hold key that was down.</summary>
    public IReadOnlyList<HotkeyChange> SetBindings(IEnumerable<HotkeyBinding> bindings)
    {
        var released = _bindings
            .Where(binding => binding.IsHold && _held.ContainsKey(binding.Action))
            .Select(binding => new HotkeyChange(binding.Action, false))
            .ToArray();
        _held.Clear();
        _bindings = bindings.Where(binding => binding.IsAssigned).ToArray();
        return released;
    }

    public IReadOnlyList<HotkeyChange> KeyChanged(int virtualKey, bool isDown)
    {
        List<HotkeyChange>? changes = null;
        foreach (var binding in _bindings)
        {
            if (binding.VirtualKey != virtualKey)
            {
                continue;
            }

            if (isDown)
            {
                // Modifiers are only checked on the way down; they are often let go first.
                if (!ModifiersMatch(binding.Modifiers) || !_held.TryAdd(binding.Action, virtualKey))
                {
                    continue;
                }

                if (binding.Action == HotkeyAction.PushToTalk)
                {
                    _talkKeySeenDown = false;
                }

                (changes ??= []).Add(new HotkeyChange(binding.Action, true));
            }
            else if (_held.Remove(binding.Action) && binding.IsHold)
            {
                (changes ??= []).Add(new HotkeyChange(binding.Action, false));
            }
        }

        return changes ?? (IReadOnlyList<HotkeyChange>)[];
    }

    /// <summary>
    /// Closes push-to-talk when its key is up although no release ever arrived. Only a key
    /// that Windows showed as down before counts: a remapping tool can hide a key, and then
    /// "up" means nothing. Push-to-mute is left alone, because guessing wrong there would
    /// open the microphone.
    /// </summary>
    public IReadOnlyList<HotkeyChange> CheckTalkKey()
    {
        if (!_held.TryGetValue(HotkeyAction.PushToTalk, out var key))
        {
            return [];
        }

        if (isKeyDown(key))
        {
            _talkKeySeenDown = true;
            return [];
        }

        if (!_talkKeySeenDown)
        {
            return [];
        }

        _held.Remove(HotkeyAction.PushToTalk);
        return [new HotkeyChange(HotkeyAction.PushToTalk, false)];
    }

    private bool ModifiersMatch(HotkeyModifiers modifiers)
    {
        // A bare key stays a bare key: people hold Shift to sprint while they talk,
        // and a push-to-talk key that dies under Shift is worse than useless.
        if (modifiers == HotkeyModifiers.None)
        {
            return true;
        }

        return (!modifiers.HasFlag(HotkeyModifiers.Control) || isKeyDown(VkControl)) &&
            (!modifiers.HasFlag(HotkeyModifiers.Shift) || isKeyDown(VkShift)) &&
            (!modifiers.HasFlag(HotkeyModifiers.Alt) || isKeyDown(VkMenu)) &&
            (!modifiers.HasFlag(HotkeyModifiers.Windows) ||
                isKeyDown(VkLeftWindows) || isKeyDown(VkRightWindows));
    }
}
