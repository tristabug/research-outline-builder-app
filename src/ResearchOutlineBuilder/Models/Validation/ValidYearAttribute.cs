using System.ComponentModel.DataAnnotations;

namespace ResearchOutlineBuilder.Models
{
    // Checks that a year is between 1800 and the current year. A [Range] attribute
    // can't be used because the upper limit changes every year.
    public class ValidYearAttribute : ValidationAttribute
    {
        private const int MinYear = 1800;

        protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
        {
            if (value is null) return ValidationResult.Success;   // Year is optional

            int maxYear = DateTime.Now.Year;
            if (value is int year && year >= MinYear && year <= maxYear)
                return ValidationResult.Success;

            string msg = ErrorMessage ??
                $"{ctx.DisplayName} must be between {MinYear} and {maxYear}.";
            return new ValidationResult(msg);
        }
    }
}
