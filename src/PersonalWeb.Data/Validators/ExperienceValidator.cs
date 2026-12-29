using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class ExperienceValidator : AbstractValidator<Experience>
{
    public ExperienceValidator()
    {
        RuleFor(x => x.Job).NotEmpty();
        RuleFor(x => x.Department).NotEmpty();
        RuleFor(x => x.DepartmentLink).OptionalHttpUrl();
        RuleFor(x => x.EndDate)
            .Must((m, end) => end is null || end.Value >= m.StartDate)
            .WithMessage("'EndDate' must not be before 'StartDate'.");
    }
}
