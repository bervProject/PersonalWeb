using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class AnnouncementValidator : AbstractValidator<Announcement>
{
    public AnnouncementValidator() => RuleFor(x => x.Main).NotEmpty();
}
