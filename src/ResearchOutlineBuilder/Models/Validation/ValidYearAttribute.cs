using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // IClientModelValidator

namespace ResearchOutlineBuilder.Models
{
    // Checks that a year is between 1800 and the current year. A [Range] attribute
    // can't be used because the upper limit changes every year.
    //
    // It's checked on the server, and in the browser too: the field gets the same attributes
    // a [Range] would, which jQuery's unobtrusive validation checks with the same message. (Not
    // min and max on the input: jQuery Validate would check those first, with its own wording.)
    // The current year is worked out when the form is drawn.
    public class ValidYearAttribute : ValidationAttribute, IClientModelValidator
    {
        public const int MinYear = 1800;

        public static int MaxYear => DateTime.Now.Year;

        protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
        {
            if (value is null) return ValidationResult.Success;   // Year is optional

            if (value is int year && year >= MinYear && year <= MaxYear)
                return ValidationResult.Success;

            // name the field, so the error belongs to Year wherever the model is validated
            return new ValidationResult(Message(ctx.DisplayName),
                ctx.MemberName == null ? null : [ctx.MemberName]);
        }

        public void AddValidation(ClientModelValidationContext context)
        {
            string message = Message(context.ModelMetadata.GetDisplayName());
            Set(context, "data-val", "true");
            Set(context, "data-val-range", message);
            Set(context, "data-val-range-min", MinYear.ToString());
            Set(context, "data-val-range-max", MaxYear.ToString());
        }

        private string Message(string displayName) =>
            ErrorMessage ?? $"{displayName} must be between {MinYear} and {MaxYear}.";

        private static void Set(ClientModelValidationContext context, string key, string value) =>
            context.Attributes.TryAdd(key, value);
    }
}
