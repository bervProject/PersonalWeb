using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class EducationValidator : AbstractValidator<Education>
{
    public EducationValidator()
    {
        RuleFor(x => x.Degree).NotEmpty();
        RuleFor(x => x.DepartmentLink).OptionalHttpUrl();
    }
}
