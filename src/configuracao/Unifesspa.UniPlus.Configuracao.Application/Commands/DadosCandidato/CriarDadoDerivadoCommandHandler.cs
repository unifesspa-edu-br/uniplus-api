namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public static class CriarDadoDerivadoCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarDadoDerivadoCommand command,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<DadoCandidato> criar = Montar(command);
        return criar.IsFailure
            ? Result<Guid>.ValidationFailure(criar.Errors)
            : await NovoDado.GravarAsync(criar.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Ausente é "não informado" e token desconhecido é "fora do vocabulário": o agregado recusa cada um no campo.
    private static Result<DadoCandidato> Montar(CriarDadoDerivadoCommand command) =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado(command.Codigo, command.Nome, command.Descricao, CodigoInformado<ComponenteDeExibicao>.Ler(command.ComponenteExibicao)),
            new DefinicaoDoDado(
                CodigoInformado<TipoDoDado>.Ler(command.Dominio),
                Cardinalidade: null,
                FonteValores: null,
                Formato: null,
                command.PontoResolucao,
                CodigoInformado<EscopoDado>.Ler(command.Escopo),
                CodigoInformado<ClassificacaoDeProtecao>.Ler(command.ClassificacaoProtecao),
                command.FinalidadeTratamento,
                CodigoInformado<HipoteseLegalTratamento>.Ler(command.HipoteseLegal)));
}
