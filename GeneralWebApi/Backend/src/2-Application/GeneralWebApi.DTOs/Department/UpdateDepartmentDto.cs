namespace GeneralWebApi.DTOs.Department;

public class UpdateDepartmentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    // Level and path are set from the parent department
    public int? ParentDepartmentId { get; set; }
}





