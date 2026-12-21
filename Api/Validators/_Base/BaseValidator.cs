using FluentValidation;

namespace Api.Validators;

public abstract class BaseValidator<T> : AbstractValidator<T>
{
    protected BaseValidator() => RuleLevelCascadeMode = CascadeMode.Stop;
}
