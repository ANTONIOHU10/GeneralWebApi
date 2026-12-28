using AutoMapper;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class ContractService : IContractService
{
    private readonly IContractRepository _contractRepository;
    private readonly IContractApprovalRepository _approvalRepository;
    private readonly ICompanySettingsService _settingsService;
    private readonly IMapper _mapper;
    private readonly ILogger<ContractService> _logger;

    public ContractService(
        IContractRepository contractRepository,
        IContractApprovalRepository approvalRepository,
        ICompanySettingsService settingsService,
        ILogger<ContractService> logger,
        IMapper mapper)
    {
        _contractRepository = contractRepository;
        _approvalRepository = approvalRepository;
        _settingsService = settingsService;
        _logger = logger;
        _mapper = mapper;
    }

    public async Task<ContractDto> CreateAsync(CreateContractDto createDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating contract for employee: {EmployeeId}", createDto.EmployeeId);

        var contract = _mapper.Map<Contract>(createDto);
        await RequireLegalTermsAsync(contract, cancellationToken);
        var createdContract = await _contractRepository.AddAsync(contract, cancellationToken);

        _logger.LogInformation("Successfully created contract with ID: {ContractId}", createdContract.Id);
        return _mapper.Map<ContractDto>(createdContract);
    }

    public async Task<ContractDto> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting contract with ID: {ContractId}", id);

        var contract = await _contractRepository.GetByIdAsync(id, cancellationToken);
        if (contract == null)
        {
            _logger.LogWarning("Contract with ID {ContractId} not found", id);
            throw new KeyNotFoundException($"Contract with ID {id} not found");
        }

        // Its approvals are deleted with it
        await SaveAsync(() => _contractRepository.DeleteAsync(id, cancellationToken));

        _logger.LogInformation("Successfully deleted contract with ID: {ContractId}", id);
        return _mapper.Map<ContractDto>(contract);
    }

    public async Task<ContractDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting contract by ID: {ContractId}", id);

        var contract = await _contractRepository.GetByIdAsync(id, cancellationToken);
        if (contract == null)
        {
            _logger.LogWarning("Contract with ID {ContractId} not found", id);
            throw new KeyNotFoundException($"Contract with ID {id} not found");
        }

        return _mapper.Map<ContractDto>(contract);
    }

    public async Task<PagedResult<ContractListDto>> GetPagedAsync(ContractSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting paged contracts with search term: {SearchTerm}", searchDto.SearchTerm);

        var result = await _contractRepository.GetPagedAsync(
            searchDto.PageNumber,
            searchDto.PageSize,
            searchDto.SearchTerm,
            searchDto.EmployeeId,
            searchDto.ContractType,
            searchDto.Status,
            searchDto.SortBy,
            searchDto.SortDescending,
            cancellationToken);

        var contractListDtos = _mapper.Map<List<ContractListDto>>(result.Items);

        return new PagedResult<ContractListDto>(contractListDtos, result.TotalCount, result.PageNumber, result.PageSize);
    }

    public async Task<ContractDto> UpdateAsync(int id, UpdateContractDto updateDto, bool isAdmin, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating contract with ID: {ContractId}", id);

        var contract = await _contractRepository.GetByIdAsync(id, cancellationToken);
        if (!isAdmin)
            await ApplyApprovalRulesAsync(contract, updateDto, cancellationToken);
        if (updateDto.EndDate?.Date != contract.EndDate?.Date || updateDto.RenewalReminderDate?.Date != contract.RenewalReminderDate?.Date)
            contract.RenewalReminderSentAt = null;
        var termsBefore = LegalTerms(contract);
        var extensions = CountExtensions(contract, updateDto.EndDate, updateDto.ExtensionCount);
        _mapper.Map(updateDto, contract);
        contract.ExtensionCount = extensions;
        // Other changes of a contract from before these rules stay possible
        if (!LegalTerms(contract).Equals(termsBefore))
            await RequireLegalTermsAsync(contract, cancellationToken);
        var updatedContract = await SaveAsync(() => _contractRepository.UpdateAsync(contract, cancellationToken));

        _logger.LogInformation("Successfully updated contract with ID: {ContractId}", id);
        return _mapper.Map<ContractDto>(updatedContract);
    }

    private async System.Threading.Tasks.Task ApplyApprovalRulesAsync(Contract contract, UpdateContractDto updateDto, CancellationToken cancellationToken)
    {
        var staysActive = IsActive(updateDto.Status);
        if (staysActive && !IsActive(contract.Status))
            throw new InvalidOperationException("Only an approval makes a contract active. Submit it for approval");

        var termsChanged = updateDto.EmployeeId != contract.EmployeeId || updateDto.ContractType != contract.ContractType ||
            updateDto.StartDate.Date != contract.StartDate.Date || updateDto.EndDate?.Date != contract.EndDate?.Date ||
            updateDto.Salary != contract.Salary ||
            updateDto.CollectiveAgreement != contract.CollectiveAgreement || updateDto.JobLevel != contract.JobLevel ||
            updateDto.ProbationLength != contract.ProbationLength || updateDto.ProbationUnit != contract.ProbationUnit ||
            updateDto.FixedTermReason != contract.FixedTermReason || updateDto.FixedTermReasonDetails != contract.FixedTermReasonDetails ||
            updateDto.IsSeasonal != contract.IsSeasonal;
        if (!termsChanged)
            return;

        // The approvers must not approve something else than what they were asked for
        if (await _approvalRepository.GetPendingByContractIdAsync(contract.Id, cancellationToken) != null)
            throw new InvalidOperationException("The contract is waiting for approval. Its terms cannot be changed now");
        if (staysActive)
            updateDto.Status = "Pending";
    }

    private static async Task<Contract> SaveAsync(Func<Task<Contract>> save)
    {
        try
        {
            return await save();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Someone else saved the contract or its approval after it was read here: nothing of this change is saved
            throw new InvalidOperationException("The contract was changed by someone else. Please refresh the page", ex);
        }
    }

    private static bool IsActive(string? status) => string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);

    public async Task<List<ContractDto>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting contracts by employee ID: {EmployeeId}", employeeId);

        var contracts = await _contractRepository.GetByEmployeeIdAsync(employeeId, cancellationToken);
        return _mapper.Map<List<ContractDto>>(contracts);
    }

    public async Task<List<ContractDto>> GetExpiringContractsAsync(DateTime expiryDate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting expiring contracts before: {ExpiryDate}", expiryDate);

        var contracts = await _contractRepository.GetExpiringContractsAsync(expiryDate, cancellationToken);
        return _mapper.Map<List<ContractDto>>(contracts);
    }

    public async Task<List<ContractDto>> GetExpiringContractsAsync(int daysFromNow, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting expiring contracts within {DaysFromNow} days", daysFromNow);

        var contracts = await _contractRepository.GetExpiringContractsAsync(daysFromNow, cancellationToken);
        return _mapper.Map<List<ContractDto>>(contracts);
    }

    public async Task<PagedResult<ContractDto>> GetExpiredContractsAsync(int pageNumber, int pageSize, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting expired contracts");

        var page = await _contractRepository.GetExpiredContractsAsync(
            Math.Max(1, pageNumber), Math.Clamp(pageSize, 1, 100), sortBy, sortDescending, cancellationToken);
        return new PagedResult<ContractDto>(_mapper.Map<List<ContractDto>>(page.Items), page.TotalCount, page.PageNumber, page.PageSize);
    }

    public async Task<List<ContractDto>> GetContractsByStatusAsync(string status, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting contracts by status: {Status}", status);

        var contracts = await _contractRepository.GetContractsByStatusAsync(status, cancellationToken);
        return _mapper.Map<List<ContractDto>>(contracts);
    }

    public async Task<ContractDto> RenewAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Renewing contract with ID: {ContractId}", id);

        var contract = await _contractRepository.GetByIdAsync(id, cancellationToken);

        if (contract.Status is "Pending" or "Terminated")
            throw new InvalidOperationException("Only an active or expired contract can be renewed");

        ApplyRenewal(contract);
        await RequireLegalTermsAsync(contract, cancellationToken);

        var updatedContract = await SaveAsync(() => _contractRepository.UpdateAsync(contract, cancellationToken));

        _logger.LogInformation("Successfully renewed contract with ID: {ContractId}. New end date: {EndDate}", id, contract.EndDate);
        return _mapper.Map<ContractDto>(updatedContract);
    }

    private static void ApplyRenewal(Contract contract)
    {
        if (contract.EndDate is not { } endDate)
            throw new InvalidOperationException("A contract without an end date does not need to be renewed");

        var today = DateTime.Today;
        var newEndDate = (endDate > today ? endDate : today).AddYears(1);

        contract.EndDate = newEndDate;
        contract.ExtensionCount++;
        contract.Status = "Active";
        contract.RenewalReminderDate = newEndDate.AddDays(-30);
        contract.RenewalReminderSentAt = null;
    }

    public async Task<List<ContractTermIssue>> CheckTermsAsync(ContractTermsDto terms, CancellationToken cancellationToken = default)
    {
        var contract = _mapper.Map<Contract>(terms);
        contract.ExtensionCount = terms.ExtensionCount ?? 0;
        if (terms.Id is { } id)
        {
            var saved = await _contractRepository.GetByIdAsync(id, cancellationToken);
            contract.ExtensionCount = CountExtensions(saved, terms.EndDate, terms.ExtensionCount);
            if (LegalTerms(contract).Equals(LegalTerms(saved))) return []; // As in UpdateAsync
        }
        return await CheckAsync(contract, DateTime.Today, cancellationToken);
    }

    public async Task<List<ContractTermIssue>> CheckTermsAsync(int id, bool renewed, CancellationToken cancellationToken = default)
    {
        var contract = await _contractRepository.GetByIdAsync(id, cancellationToken);
        if (!renewed)
            return await CheckAsync(contract, contract.CreatedAt, cancellationToken);

        // A copy that is not tracked, so that nothing can save it
        contract = (await _contractRepository.GetForComparisonAsync(contract.EmployeeId, cancellationToken)).FirstOrDefault(c => c.Id == id)
            ?? throw new KeyNotFoundException($"Contract with ID {id} not found");
        var ended = contract.EndDate < DateTime.Today;
        ApplyRenewal(contract);
        var issues = await CheckAsync(contract, DateTime.Today, cancellationToken);
        if (ended && ContractTermRules.IsFixedTerm(contract))
            issues.Add(new ContractTermIssue("alreadyEnded", false, []));
        return issues;
    }

    private async Task<List<ContractTermIssue>> CheckAsync(Contract contract, DateTime signedOn, CancellationToken cancellationToken) =>
        ContractTermRules.Check(contract, await _contractRepository.GetForComparisonAsync(contract.EmployeeId, cancellationToken), signedOn,
            (await _settingsService.GetAsync(cancellationToken)).OwnReasonsUntil);

    private async System.Threading.Tasks.Task RequireLegalTermsAsync(Contract contract, CancellationToken cancellationToken)
    {
        // The form shows these before, in the language of the user
        var messages = (await CheckAsync(contract, DateTime.Today, cancellationToken)).Where(i => i.IsError).Select(i => i.Code switch
        {
            "reasonMissing" => "A fixed term of more than 12 months in total needs a reason",
            "tooManyExtensions" => "A fixed term can be extended at most 4 times",
            "probationTooLong" => $"The probation can last at most {i.Values["max"]} {i.Values["unit"].ToLowerInvariant()}",
            _ => i.Code
        }).ToList();
        if (messages.Count > 0)
            throw new InvalidOperationException(string.Join(". ", messages));
    }

    /// <summary>
    /// A later end of a contract that was approved is an extension, unless the user corrects the number
    /// </summary>
    private static int CountExtensions(Contract before, DateTime? endDate, int? given)
    {
        if (given is { } number && number != before.ExtensionCount) return number;
        var extended = before.Status != "Pending" && ContractTermRules.IsFixedTerm(before) && endDate?.Date > before.EndDate?.Date;
        return before.ExtensionCount + (extended ? 1 : 0);
    }

    private static object LegalTerms(Contract c) =>
        (c.EmployeeId, c.ContractType, c.StartDate.Date, c.EndDate?.Date, c.JobLevel, (c.ProbationLength, c.ProbationUnit), c.FixedTermReason, (c.IsSeasonal, c.ExtensionCount));
}





