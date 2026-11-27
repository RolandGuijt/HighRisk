using System.Linq.Expressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Test.Pages;

public static class ConcurrencyTokenHtmlExtensions
{
    /// <summary>
    /// Renders the optimistic-concurrency token as a hidden form field so it round-trips
    /// with the edit form and Duende.Storage can detect conflicting updates.
    /// </summary>
    public static IHtmlContent ConcurrencyTokenField<TModel, TResult>(
        this IHtmlHelper<TModel> html,
        Expression<Func<TModel, TResult>> expression) =>
        html.HiddenFor(expression);
}
