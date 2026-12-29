using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class BlogValidator : AbstractValidator<Blog>
{
    public BlogValidator()
    {
        RuleFor(x => x.Title).NotEmpty();
        RuleFor(x => x.Link).NotEmpty().RequiredHttpUrl();
    }
}
