namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public static class CriarDadoAgregadoCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarDadoAgregadoCommand command,
        IDadoCandidatoRepository repository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(precedenciaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        IReadOnlyList<DadoCandidato> dados = await repository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrecedenciaFase> precedencias = await precedenciaRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);
        Result<DadoCandidato> criar = Montar(command, new CatalogoDeDados(dados, precedencias));
        if (criar.IsFailure)
        {
            return Result<Guid>.ValidationFailure(criar.Errors);
        }

        return await NovoDado.GravarAsync(criar.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // O agregado infere o domínio, a cardinalidade, a fonte e o escopo do dado de membro: a definição traz só o resto.
    private static Result<DadoCandidato> Montar(CriarDadoAgregadoCommand command, CatalogoDeDados catalogo) =>
        CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado(command.Codigo, command.Nome, command.Descricao, CodigoInformado<ComponenteDeExibicao>.Ler(command.ComponenteExibicao)),
            command.DadoDeMembro,
            catalogo,
            new DefinicaoDoDado(
                Dominio: null,
                Cardinalidade: null,
                FonteValores: null,
                Formato: null,
                command.PontoResolucao,
                Escopo: null,
                CodigoInformado<ClassificacaoDeProtecao>.Ler(command.ClassificacaoProtecao),
                command.FinalidadeTratamento,
                CodigoInformado<HipoteseLegalTratamento>.Ler(command.HipoteseLegal)));
}
