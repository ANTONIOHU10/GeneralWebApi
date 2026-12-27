using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// The Excel file to import employees: how to write the template and how to read it back
/// </summary>
public static class EmployeeImportFile
{
    public const long MaxSize = 5 * 1024 * 1024;
    public const int MaxRows = 1000;
    // An Excel file is a ZIP: a small one can become huge when it is opened
    private const long MaxUnpackedSize = 100 * 1024 * 1024;

    public const string EmployeeNumber = "employeeNumber";
    public const string FirstName = "firstName";
    public const string LastName = "lastName";
    public const string Email = "email";
    public const string Phone = "phone";
    public const string TaxCode = "taxCode";
    public const string HireDate = "hireDate";
    public const string EmploymentType = "employmentType";
    public const string Department = "department";
    public const string Position = "position";
    public const string Manager = "manager";
    public const string Salary = "salary";
    public const string SalaryCurrency = "salaryCurrency";
    public const string Street = "street";
    public const string City = "city";
    public const string ZipCode = "zipCode";
    public const string Country = "country";
    public const string ContactName = "contactName";
    public const string ContactRelation = "contactRelation";
    public const string ContactPhone = "contactPhone";

    private static readonly string[] Languages = ["en", "it", "es", "zh"];

    /// <param name="Names">In the order of <see cref="Languages"/>, then other usual names. A file can use any of them</param>
    private sealed record Column(string Field, bool Required, params string[] Names);

    private static readonly Column[] Columns =
    [
        new(EmployeeNumber, false, "Employee number", "Numero dipendente", "Número de empleado", "员工编号", "Matricola", "工号"),
        new(FirstName, true, "First name", "Nome", "Nombre", "名"),
        new(LastName, true, "Last name", "Cognome", "Apellidos", "姓"),
        new(Email, true, "Email", "E-mail", "Correo electrónico", "邮箱"),
        new(Phone, false, "Phone", "Telefono", "Teléfono", "电话"),
        new(TaxCode, true, "Tax code", "Codice fiscale", "Código fiscal", "税号"),
        new(HireDate, true, "Hire date", "Data di assunzione", "Fecha de contratación", "入职日期"),
        new(EmploymentType, true, "Employment type", "Tipo di impiego", "Tipo de empleo", "雇佣类型"),
        new(Department, false, "Department", "Dipartimento", "Departamento", "部门"),
        new(Position, false, "Position", "Posizione", "Posición", "职位", "Puesto"),
        new(Manager, false, "Manager (email or number)", "Responsabile (e-mail o numero)", "Gerente (correo o número)", "经理（邮箱或员工编号）",
            "Manager", "Responsabile", "Gerente", "经理"),
        new(Salary, false, "Salary", "Stipendio", "Salario", "薪资"),
        new(SalaryCurrency, false, "Currency", "Valuta", "Moneda", "货币"),
        new(Street, false, "Street", "Via", "Calle", "街道"),
        new(City, false, "City", "Città", "Ciudad", "城市"),
        new(ZipCode, false, "Postal code", "CAP", "Código postal", "邮编"),
        new(Country, false, "Country", "Paese", "País", "国家"),
        new(ContactName, false, "Emergency contact", "Contatto di emergenza", "Contacto de emergencia", "紧急联系人"),
        new(ContactRelation, false, "Emergency relationship", "Relazione emergenza", "Relación emergencia", "紧急联系人关系"),
        new(ContactPhone, false, "Emergency phone", "Telefono emergenza", "Teléfono de emergencia", "紧急联系电话")
    ];

    private static readonly (string Value, string[] Names)[] EmploymentTypes =
    [
        ("FullTime", ["Full time", "Tempo pieno", "Tiempo completo", "全职"]),
        ("PartTime", ["Part time", "Tempo parziale", "Tiempo parcial", "兼职"]),
        ("Contract", ["Contract", "Contratto", "Contrato", "合同", "合同工"]),
        ("Intern", ["Intern", "Stagista", "Prácticas", "实习生", "Tirocinante", "Becario"])
    ];

    public static byte[] CreateTemplate(string? language)
    {
        var index = Math.Max(0, Array.IndexOf(Languages, language));
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Accordo");

        for (var i = 0; i < Columns.Length; i++)
        {
            var (field, required, names) = Columns[i];
            var column = sheet.Column(i + 1);
            column.Width = Math.Max(16, names[index].Length + 4);
            // As text, or Excel removes the zeros in front of phone numbers and postal codes
            column.Style.NumberFormat.Format = field switch
            {
                HireDate => "dd/mm/yyyy",
                Salary => "#,##0.00",
                _ => "@"
            };
            if (field == EmploymentType)
            {
                sheet.Range(2, i + 1, MaxRows + 1, i + 1).CreateDataValidation()
                    .List($"\"{string.Join(',', EmploymentTypes.Select(t => t.Names[index]))}\"");
            }

            var header = sheet.Cell(1, i + 1);
            header.Value = names[index] + (required ? " *" : "");
            header.Style.Font.Bold = true;
        }
        sheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static string? FindEmploymentType(string text) =>
        EmploymentTypes.FirstOrDefault(t => Same(t.Value, text) || t.Names.Any(name => Same(name, text))).Value;

    /// <returns>The filled rows by their number in Excel, or why the file cannot be used</returns>
    public static (EmployeeImportPreviewDto? Problem, List<EmployeeImportFileRow> Rows) Read(Stream content)
    {
        XLWorkbook workbook;
        try
        {
            using (var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (archive.Entries.Sum(e => e.Length) > MaxUnpackedSize)
                    return Fail(EmployeeImportProblems.Unreadable);
            }
            content.Position = 0;
            workbook = new XLWorkbook(content);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // Whatever a damaged or renamed file makes the library throw
            return Fail(EmployeeImportProblems.Unreadable);
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault(s => s.Visibility == XLWorksheetVisibility.Visible);
            var header = sheet?.FirstRowUsed(XLCellsUsedOptions.Contents);
            if (sheet == null || header == null)
                return Fail(EmployeeImportProblems.Empty);

            var numbers = new Dictionary<string, int>();
            foreach (var cell in header.CellsUsed(XLCellsUsedOptions.Contents))
            {
                var name = GetText(cell).Replace("*", "").Trim();
                if (Columns.FirstOrDefault(c => c.Names.Any(n => Same(n, name))) is { } column)
                    numbers.TryAdd(column.Field, cell.Address.ColumnNumber);
            }

            var missing = Columns.Where(c => c.Required && !numbers.ContainsKey(c.Field)).Select(c => c.Field).ToList();
            if (missing.Count > 0)
                return (new EmployeeImportPreviewDto { Problem = EmployeeImportProblems.MissingColumns, MissingColumns = missing }, []);

            var rows = new List<EmployeeImportFileRow>();
            foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(r => r.RowNumber() > header.RowNumber()))
            {
                var cells = numbers
                    .Select(n => (Field: n.Key, Value: GetValue(row.Cell(n.Value))))
                    .Where(c => ToText(c.Value).Length > 0)
                    .ToDictionary(c => c.Field, c => c.Value);
                if (cells.Count == 0)
                    continue;
                if (rows.Count == MaxRows)
                    return Fail(EmployeeImportProblems.TooManyRows);
                rows.Add(new EmployeeImportFileRow(row.RowNumber(), cells));
            }
            return rows.Count == 0 ? Fail(EmployeeImportProblems.Empty) : (null, rows);
        }
    }

    // The result that Excel saved, formulas are not calculated again
    private static XLCellValue GetValue(IXLCell cell) => cell.HasFormula ? cell.CachedValue : cell.Value;

    private static string GetText(IXLCell cell) => ToText(GetValue(cell));

    internal static string ToText(XLCellValue value) => value.Type switch
    {
        XLDataType.Blank => string.Empty,
        XLDataType.Text => value.GetText().Trim(),
        XLDataType.Number => value.GetNumber().ToString("0.##########", CultureInfo.InvariantCulture),
        _ => value.ToString(CultureInfo.InvariantCulture).Trim()
    };

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static (EmployeeImportPreviewDto?, List<EmployeeImportFileRow>) Fail(string problem) =>
        (new EmployeeImportPreviewDto { Problem = problem }, []);
}

/// <summary>
/// The cells of a row that are not empty
/// </summary>
public sealed class EmployeeImportFileRow(int number, Dictionary<string, XLCellValue> cells)
{
    private static readonly string[] DateFormats = ["d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d", "yyyy/M/d"];

    public int Number => number;

    public string Text(string field) => cells.TryGetValue(field, out var value) ? EmployeeImportFile.ToText(value) : string.Empty;

    /// <summary>
    /// Excel turns 00100 into the number 100 unless the column is formatted as text. Italian postal codes have five digits
    /// </summary>
    public string ZipCode()
    {
        var text = Text(EmployeeImportFile.ZipCode);
        return cells.TryGetValue(EmployeeImportFile.ZipCode, out var value) && value.IsNumber
            && Text(EmployeeImportFile.Country).ToLowerInvariant() is "" or "it" or "italia" or "italy" or "意大利"
                ? text.PadLeft(5, '0')
                : text;
    }

    /// <returns>False if there is something that is not a date, or not clearly one</returns>
    public bool TryGetDate(string field, out DateTime? date)
    {
        date = null;
        if (!cells.TryGetValue(field, out var value))
            return true;
        if (value.IsDateTime)
            date = value.GetDateTime().Date;
        else if (value.IsText && DateTime.TryParseExact(value.GetText().Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            date = parsed;
        return date?.Year >= 1950;
    }

    /// <returns>False if there is something that is not an amount. 30.000 as text is refused: it can mean 30 or 30000</returns>
    public bool TryGetAmount(string field, out decimal? amount)
    {
        amount = null;
        if (!cells.TryGetValue(field, out var value))
            return true;
        if (value.IsNumber && value.GetNumber() is >= 0 and < 1e12)
            amount = Math.Round((decimal)value.GetNumber(), 2);
        else if (value.IsText && System.Text.RegularExpressions.Regex.IsMatch(value.GetText().Trim(), @"^[0-9]{1,12}([.,][0-9]{1,2})?$"))
            amount = decimal.Parse(value.GetText().Trim().Replace(',', '.'), CultureInfo.InvariantCulture);
        return amount != null;
    }
}
