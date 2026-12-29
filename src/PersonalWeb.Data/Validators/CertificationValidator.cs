using FluentValidation;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Validators;

public class CertificationValidator : AbstractValidator<Certification>
{
    public CertificationValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.Link).OptionalHttpUrl();
    }
}
