namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public static class AtualizarDadoCandidatoCommandHandler
{
    public static Task<Result> Handle(
        AtualizarDadoCandidatoCommand command,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        CodigoInformado<ComponenteDeExibicao> componente = CodigoInformado<ComponenteDeExibicao>.Ler(command.ComponenteExibicao);
        return MutacaoDoDado.AplicarAsync(
            command.Id, DadoCandidato.RecusasDoDescritivo(command.Nome, command.Descricao, componente), dado => dado.AlterarDescritivo(command.Nome, command.Descricao, componente), repository, unitOfWork, cancellationToken);
    }
}
