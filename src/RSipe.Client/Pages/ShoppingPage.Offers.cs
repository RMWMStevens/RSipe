using System.Text.Json;
using Microsoft.AspNetCore.Components;
using RSipe.Lib;
using RSipe.Lib.Offers;
using RSipe.Lib.Shopping;

namespace RSipe.Client.Pages;

// The store names on the lines. They are asked after each change of the list, and the list never waits for them.
public partial class ShoppingPage
{
    // The chosen offer per ingredient; empty before the first answer and after a failed call.
    private Dictionary<int, RecipeOfferLine> _offers = [];

    // The request of the last question as text, so the same lines are not asked again. Null after a failed call.
    private string? _asked;

    // The number of the last question: the answer of an older one is dropped.
    private int _question;

    private bool HasStoreNames => _result is not null && _result.Lines.Any(line => _offers.ContainsKey(line.Ingredient.Id));

    private string? StoreOf(ShoppingLine line) => _offers.GetValueOrDefault(line.Ingredient.Id)?.ChainName;

    private void ToggleGroupByStore(ChangeEventArgs change) => ByStore.Grouped = change.Value is true;

    // The names stay on the lines until the new answer arrives.
    private void AskOffers()
    {
        var request = OffersListRequest.Of(_result!.Lines, Shopping.Picks);
        var asked = JsonSerializer.Serialize(request, RSipeJsonContext.Default.OffersListRequest);
        if (asked == _asked)
            return;

        _asked = asked;
        var question = ++_question;
        if (request.Lines.Length == 0)
        {
            _offers = [];
            return;
        }

        // ApiCall turns every error into a result, so nothing is lost by not awaiting it.
        _ = ReadOffersAsync(request, question);
    }

    private async Task ReadOffersAsync(OffersListRequest request, int question)
    {
        var result = await OffersCalls.ListAsync(request);
        if (question != _question)
            return;

        if (result is { IsOk: true, Value: { } answer })
        {
            _offers = answer.Lines.ToDictionary(line => line.IngredientId);
        }
        else
        {
            _offers = [];
            _asked = null;
        }

        StateHasChanged();
    }
}
