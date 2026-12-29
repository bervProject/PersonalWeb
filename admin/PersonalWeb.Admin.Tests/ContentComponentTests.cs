using Bunit;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using PersonalWeb.Admin.Components.Pages;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Data.Services;
using PersonalWeb.Data.Validators;

namespace PersonalWeb.Admin.Tests;

/// <summary>
/// bUnit tests for the shared list and edit pages, exercised through the entity pages
/// with <see cref="InMemoryContentRepository{T}"/>.
/// Validates: Requirements 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 7.3, 7.4
/// </summary>
public class ContentComponentTests : BunitContext, IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor services only implement IAsyncDisposable, so dispose asynchronously.
    async Task IAsyncLifetime.DisposeAsync() => await ((IAsyncDisposable)this).DisposeAsync();

    private readonly InMemoryContentRepository<Blog> _blogs = new();

    public ContentComponentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<IHtmlSanitizerService, HtmlSanitizerService>();
        Services.AddSingleton<IValidator<Blog>, BlogValidator>();
        Services.AddSingleton<IValidator<Announcement>, AnnouncementValidator>();
        AddRepo<Announcement>();
        AddRepo<Certification>();
        AddRepo<Contact>();
        AddRepo<Education>();
        AddRepo<Experience>();
        AddRepo<Research>();
        Services.AddSingleton<IContentRepository<Blog>>(_blogs);
    }

    private void AddRepo<T>() where T : ContentModel =>
        Services.AddSingleton<IContentRepository<T>>(new InMemoryContentRepository<T>());

    private IRenderedComponent<MudDialogProvider> RenderProviders()
    {
        Render<MudPopoverProvider>();
        return Render<MudDialogProvider>();
    }

    private static Blog NewBlog(string title = "First", string link = "https://example.com/a") =>
        new() { Title = title, Link = link };

    [Fact]
    public async Task List_renders_existing_items()
    {
        await _blogs.CreateAsync(NewBlog("Alpha"));
        await _blogs.CreateAsync(NewBlog("Beta", "https://example.com/b"));

        var cut = Render<Blogs>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Alpha", cut.Markup);
            Assert.Contains("Beta", cut.Markup);
        });
    }

    [Fact]
    public void List_shows_empty_state_with_create_action()
    {
        var cut = Render<Blogs>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("No blogs yet.", cut.Markup);
            Assert.Contains("Create the first one", cut.Markup);
        });
    }

    [Theory]
    [InlineData(typeof(Announcements))]
    [InlineData(typeof(Blogs))]
    [InlineData(typeof(Certifications))]
    [InlineData(typeof(Contacts))]
    [InlineData(typeof(Educations))]
    [InlineData(typeof(Experiences))]
    [InlineData(typeof(Researches))]
    public void Every_list_page_renders_empty_state(Type page)
    {
        var cut = Render<DynamicComponent>(p => p.Add(d => d.Type, page));

        cut.WaitForAssertion(() => Assert.Contains("Create the first one", cut.Markup));
    }

    [Fact]
    public async Task List_shows_loading_indicator_until_data_arrives()
    {
        var gate = new GatedRepository(_blogs);
        Services.AddSingleton<IContentRepository<Blog>>(gate);

        var cut = Render<Blogs>();
        Assert.NotEmpty(cut.FindAll(".mud-progress-linear"));
        Assert.DoesNotContain("No blogs yet.", cut.Markup);

        gate.Release();
        cut.WaitForAssertion(() => Assert.Contains("No blogs yet.", cut.Markup));
        await Task.CompletedTask;
    }

    [Fact]
    public void List_shows_generic_error_when_store_fails()
    {
        Services.AddSingleton<IContentRepository<Blog>>(new FailingRepository());

        var cut = Render<Blogs>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(ContentStoreException.SafeMessage, cut.Find(".mud-alert").TextContent);
            Assert.DoesNotContain("secret-detail", cut.Markup);
        });
    }

    [Fact]
    public async Task Create_saves_valid_item_and_navigates_to_list()
    {
        var cut = Render<BlogEdit>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("input")));

        SetValue(cut.FindAll("input")[0], "My post");
        SetValue(cut.FindAll("input")[1], "https://example.com/post");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Single(_blogs.ListAsync().Result));
        var saved = Assert.Single(await _blogs.ListAsync());
        Assert.Equal("My post", saved.Title);
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.EndsWith("/blogs", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Edit_updates_item_and_advances_updated_at()
    {
        var created = await _blogs.CreateAsync(NewBlog("Old"));
        var before = created.UpdatedAt;

        var cut = Render<BlogEdit>(p => p.Add(c => c.Id, created.Id));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("input")));
        SetValue(cut.FindAll("input")[0], "New");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Equal("New", _blogs.GetAsync(created.Id).Result!.Title));
        var stored = await _blogs.GetAsync(created.Id);
        Assert.True(stored!.UpdatedAt > before);
    }

    [Fact]
    public void Edit_shows_not_found_for_unknown_id()
    {
        var cut = Render<BlogEdit>(p => p.Add(c => c.Id, Guid.NewGuid()));

        cut.WaitForAssertion(() => Assert.Contains("This item was not found.", cut.Markup));
    }

    [Fact]
    public async Task Delete_removes_item_only_after_confirmation()
    {
        var item = await _blogs.CreateAsync(NewBlog("Doomed"));
        var dialogs = RenderProviders();
        var cut = Render<Blogs>();
        cut.WaitForAssertion(() => Assert.Contains("Doomed", cut.Markup));

        // Cancel first: nothing is deleted.
        cut.Find("button[aria-label=Delete]").Click();
        dialogs.WaitForAssertion(() => Assert.Contains("Delete Doomed?", dialogs.Markup));
        ClickDialogButton(dialogs, "Cancel");
        Assert.NotNull(await _blogs.GetAsync(item.Id));

        // Confirm: item is removed and the row disappears.
        cut.Find("button[aria-label=Delete]").Click();
        dialogs.WaitForAssertion(() => Assert.Contains("Delete Doomed?", dialogs.Markup));
        ClickDialogButton(dialogs, "Delete");

        cut.WaitForAssertion(() => Assert.DoesNotContain("Doomed", cut.Markup));
        Assert.Null(await _blogs.GetAsync(item.Id));
    }

    [Fact]
    public async Task Delete_failure_shows_generic_error_banner()
    {
        var failing = new FailingRepository(failList: false);
        Services.AddSingleton<IContentRepository<Blog>>(failing);
        var dialogs = RenderProviders();
        var cut = Render<Blogs>();
        cut.WaitForAssertion(() => Assert.Contains("Seeded", cut.Markup));

        cut.Find("button[aria-label=Delete]").Click();
        dialogs.WaitForAssertion(() => Assert.Contains("Delete Seeded?", dialogs.Markup));
        ClickDialogButton(dialogs, "Delete");

        cut.WaitForAssertion(() =>
            Assert.Contains(ContentStoreException.SafeMessage, cut.Find(".mud-alert").TextContent));
        await Task.CompletedTask;
    }

    [Fact]
    public void Invalid_input_shows_messages_and_does_not_write()
    {
        var counting = new CountingRepository(_blogs);
        Services.AddSingleton<IContentRepository<Blog>>(counting);

        var cut = Render<BlogEdit>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("input")));
        SetValue(cut.FindAll("input")[1], "not a url");
        Save(cut);

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("must not be empty", cut.Markup);
            Assert.Contains("absolute http/https URL", cut.Markup);
        });
        Assert.Equal(0, counting.Writes);
    }

    [Fact]
    public void Store_failure_on_save_shows_generic_error_banner()
    {
        Services.AddSingleton<IContentRepository<Blog>>(new FailingRepository(failList: false));

        var cut = Render<BlogEdit>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("input")));
        var inputs = cut.FindAll("input");
        SetValue(cut.FindAll("input")[0], "T");
        SetValue(cut.FindAll("input")[1], "https://example.com");
        Save(cut);

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(ContentStoreException.SafeMessage, cut.Find(".mud-alert").TextContent);
            Assert.DoesNotContain("secret-detail", cut.Markup);
        });
    }

    [Fact]
    public async Task Edit_page_shows_loading_indicator_until_item_loads()
    {
        var item = await _blogs.CreateAsync(NewBlog("Slow"));
        var gate = new GatedRepository(_blogs);
        Services.AddSingleton<IContentRepository<Blog>>(gate);

        var cut = Render<BlogEdit>(p => p.Add(c => c.Id, item.Id));
        Assert.NotEmpty(cut.FindAll("[aria-label=Loading]"));

        gate.Release();
        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("[aria-label=Loading]"));
            Assert.NotEmpty(cut.FindAll("input"));
        });
    }

    [Fact]
    public async Task Announcement_html_is_sanitized_before_saving()
    {
        var repo = Services.GetRequiredService<IContentRepository<Announcement>>();

        var cut = Render<AnnouncementEdit>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("textarea")));
        SetValue(cut.Find("textarea"), "<p onclick=\"x()\">Hi</p><script>alert(1)</script>");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Single(repo.ListAsync().Result));
        var saved = Assert.Single(await repo.ListAsync());
        Assert.Contains("Hi", saved.Main);
        Assert.DoesNotContain("script", saved.Main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", saved.Main, StringComparison.OrdinalIgnoreCase);
    }

    private static void SetValue(AngleSharp.Dom.IElement element, string value)
    {
        element.Change(value);
        element.Blur();
    }

    private static void Save<TComponent>(IRenderedComponent<TComponent> cut) where TComponent : IComponent =>
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Save").Click();

    private static void ClickDialogButton(IRenderedComponent<MudDialogProvider> dialogs, string text) =>
        dialogs.FindAll("button").First(b => b.TextContent.Trim() == text).Click();

    /// <summary>Delegates to an inner repository but blocks reads until released.</summary>
    private sealed class GatedRepository(IContentRepository<Blog> inner) : IContentRepository<Blog>
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _gate.SetResult();

        public async Task<IReadOnlyList<Blog>> ListAsync(CancellationToken ct = default)
        {
            await _gate.Task;
            return await inner.ListAsync(ct);
        }

        public async Task<Blog?> GetAsync(Guid id, CancellationToken ct = default)
        {
            await _gate.Task;
            return await inner.GetAsync(id, ct);
        }

        public Task<Blog> CreateAsync(Blog item, CancellationToken ct = default) => inner.CreateAsync(item, ct);
        public Task<Blog> UpdateAsync(Blog item, CancellationToken ct = default) => inner.UpdateAsync(item, ct);
        public Task DeleteAsync(Guid id, CancellationToken ct = default) => inner.DeleteAsync(id, ct);
    }

    /// <summary>Counts create, update, and delete calls.</summary>
    private sealed class CountingRepository(IContentRepository<Blog> inner) : IContentRepository<Blog>
    {
        public int Writes { get; private set; }

        public Task<IReadOnlyList<Blog>> ListAsync(CancellationToken ct = default) => inner.ListAsync(ct);
        public Task<Blog?> GetAsync(Guid id, CancellationToken ct = default) => inner.GetAsync(id, ct);

        public Task<Blog> CreateAsync(Blog item, CancellationToken ct = default)
        {
            Writes++;
            return inner.CreateAsync(item, ct);
        }

        public Task<Blog> UpdateAsync(Blog item, CancellationToken ct = default)
        {
            Writes++;
            return inner.UpdateAsync(item, ct);
        }

        public Task DeleteAsync(Guid id, CancellationToken ct = default)
        {
            Writes++;
            return inner.DeleteAsync(id, ct);
        }
    }

    /// <summary>Throws a store exception with a safe message and a sensitive inner exception.</summary>
    private sealed class FailingRepository(bool failList = true) : IContentRepository<Blog>
    {
        private static ContentStoreException Fail() =>
            new(ContentStoreException.SafeMessage, new InvalidOperationException("secret-detail"));

        public Task<IReadOnlyList<Blog>> ListAsync(CancellationToken ct = default) =>
            failList
                ? throw Fail()
                : Task.FromResult<IReadOnlyList<Blog>>([new Blog { Id = Guid.NewGuid(), Title = "Seeded", Link = "https://example.com" }]);

        public Task<Blog?> GetAsync(Guid id, CancellationToken ct = default) => throw Fail();
        public Task<Blog> CreateAsync(Blog item, CancellationToken ct = default) => throw Fail();
        public Task<Blog> UpdateAsync(Blog item, CancellationToken ct = default) => throw Fail();
        public Task DeleteAsync(Guid id, CancellationToken ct = default) => throw Fail();
    }
}
