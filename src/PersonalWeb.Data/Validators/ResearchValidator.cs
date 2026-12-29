using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class ResearchValidator : AbstractValidator<Research>
{
    public ResearchValidator()
    {
        RuleFor(x => x.Title).NotEmpty();
        RuleFor(x => x.AbstractUrl).OptionalHttpUrl();
        RuleFor(x => x.PaperUrl).OptionalHttpUrl();
    }
}
