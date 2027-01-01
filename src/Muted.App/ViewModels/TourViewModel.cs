using System.ComponentModel;
using Muted.App.Infrastructure;

namespace Muted.App.ViewModels;

/// <summary>
/// The tour of what you use most. It is offered once after an update, and the question mark in
/// the title bar starts it again or explains one page.
/// </summary>
internal sealed class TourViewModel : ObservableObject
{
    /// <summary>Raise it when the tour has enough new to show it to everyone again.</summary>
    public const int Edition = 1;

    private static readonly TourStep Welcome = new(
        "See what Muted can do",
        "A short tour of what you use most. If you skip it, you can still find it under the question mark at the top.",
        "HelpButton");

    private readonly MainViewModel _model;
    private IReadOnlyList<(AppPage Page, TourStep Step)> _steps = [];
    private int _index;
    private bool _isOpen;
    private bool _isTour;
    private bool _turning;

    public TourViewModel(MainViewModel model)
    {
        _model = model;
        StartCommand = new RelayCommand<TourTopic>(Start);
        NextCommand = new RelayCommand(Next);
        BackCommand = new RelayCommand(() => Show(_index - 1), () => CanGoBack);
        SkipCommand = new RelayCommand(Close);
        model.PropertyChanged += OnModelChanged;
    }

    /// <summary>Raised when there is another card, or none any more.</summary>
    public event EventHandler? Changed;

    /// <summary>No gliding from card to card, and no cards about what Minimal mode leaves out.</summary>
    public bool IsMinimal => _model.IsMinimal;

    /// <summary>Starts one topic, or the tour without one.</summary>
    public RelayCommand<TourTopic> StartCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand BackCommand { get; }

    public RelayCommand SkipCommand { get; }

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>The card that asks if you want the tour at all.</summary>
    public bool IsWelcome => _steps.Count == 0;

    public TourStep Step => IsWelcome ? Welcome : _steps[_index].Step;

    /// <summary>Such as "3 of 7"; empty when there is only one card.</summary>
    public string Progress => _steps.Count > 1 ? $"{_index + 1} of {_steps.Count}" : string.Empty;

    public bool CanGoBack => _index > 0;

    /// <summary>The last card has Done, and then there is nothing left to skip.</summary>
    public bool CanSkip => IsWelcome || _index < _steps.Count - 1;

    public string NextText => IsWelcome ? "Show me" : CanSkip ? "Next" : "Done";

    /// <summary>Asks if you want the tour.</summary>
    public void Offer()
    {
        if (!IsOpen)
        {
            _steps = [];
            _index = 0;
            IsOpen = true;
            RaiseStep();
        }
    }

    private void Start(TourTopic? topic)
    {
        _model.RememberTour();
        _isTour = topic is null;
        _steps = topic is null ? TourTopic.TourFor(IsMinimal) : topic.Cards.ToArray();

        // After one topic you stay on its page, and Back goes to where you asked for it.
        Turn(() => _model.OpenPage(_steps[0].Page));
        IsOpen = true;
        Show(0);
    }

    private void Next()
    {
        if (IsWelcome)
        {
            Start(null);
        }
        else if (CanSkip)
        {
            Show(_index + 1);
        }
        else
        {
            Close();
        }
    }

    private void Show(int index)
    {
        _index = Math.Clamp(index, 0, _steps.Count - 1);
        Turn(() => _model.SelectedPage = _steps[_index].Page);
        RaiseStep();
    }

    private void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _model.RememberTour();
        IsOpen = false;
        if (!IsWelcome && _isTour)
        {
            _model.OpenPage(AppPage.Home);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Turn(Action open)
    {
        _turning = true;
        try
        {
            open();
        }
        finally
        {
            _turning = false;
        }
    }

    /// <summary>Something else opened a page, such as the tray menu: the card would be about the wrong one.</summary>
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedPage) && IsOpen && !IsWelcome && !_turning)
        {
            IsOpen = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RaiseStep()
    {
        OnPropertyChanged(nameof(IsWelcome));
        OnPropertyChanged(nameof(Step));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanSkip));
        OnPropertyChanged(nameof(NextText));
        BackCommand.RaiseCanExecuteChanged();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
