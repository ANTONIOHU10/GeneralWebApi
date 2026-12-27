using AutoMapper;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Contract;

namespace GeneralWebApi.Application.Mappings;

public class ContractMappingProfile : Profile
{
    public ContractMappingProfile()
    {
        CreateMap<Contract, ContractDto>()
            .ForMember(dest => dest.DepartmentName, opt => opt.MapFrom(src => src.Employee != null && src.Employee.Department != null ? src.Employee.Department.Name : null))
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? $"{src.Employee.FirstName} {src.Employee.LastName}" : null));

        CreateMap<CreateContractDto, Contract>();

        // ContractService counts the extensions
        CreateMap<UpdateContractDto, Contract>().ForMember(dest => dest.ExtensionCount, opt => opt.Ignore());
        CreateMap<ContractTermsDto, Contract>().ForMember(dest => dest.ExtensionCount, opt => opt.Ignore());

        CreateMap<Contract, ContractListDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? $"{src.Employee.FirstName} {src.Employee.LastName}" : null));
    }
}





