using FluentAssertions;
using GeneralWebApi.Application.Features.Employees.Validators;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.UnitTests.Features.Employees;

public class CreateEmployeeDtoValidatorTests
{
    [Theory]
    [InlineData(-400, true)]
    [InlineData(0, true)]
    [InlineData(30, true)] // The onboarding starts before the first day
    [InlineData(400, false)]
    public void HireDate_CanBeUpToOneYearAhead(int days, bool valid)
    {
        var result = new CreateEmployeeDtoValidator().Validate(new CreateEmployeeDto { HireDate = DateTime.Today.AddDays(days) });

        result.Errors.Any(e => e.PropertyName == nameof(CreateEmployeeDto.HireDate)).Should().Be(!valid);
    }
}
