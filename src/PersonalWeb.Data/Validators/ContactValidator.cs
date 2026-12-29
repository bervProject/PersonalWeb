using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class ContactValidator : AbstractValidator<Contact>
{
    public ContactValidator()
    {
        RuleFor(x => x.Title).NotEmpty();
        RuleFor(x => x.Address).NotEmpty();
    }
}
