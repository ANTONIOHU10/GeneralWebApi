using GeneralWebApi.Application.Features.Contracts.Commands;
using GeneralWebApi.Application.Services;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class DeleteContractFileCommandHandler : IRequestHandler<DeleteContractFileCommand>
{
    private readonly IContractFileService _fileService;

    public DeleteContractFileCommandHandler(IContractFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task Handle(DeleteContractFileCommand request, CancellationToken cancellationToken)
    {
        await _fileService.DeleteAsync(request.ContractId, request.Id, cancellationToken);
    }
}
