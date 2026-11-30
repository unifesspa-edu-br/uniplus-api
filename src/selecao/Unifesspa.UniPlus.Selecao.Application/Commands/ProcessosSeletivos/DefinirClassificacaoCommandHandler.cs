namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Opcoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>Define a classificação de um processo a partir das regras e dos pesos cadastrados.</summary>
public static class DefinirClassificacaoCommandHandler
{
    public static async Task<Result> Handle(
        DefinirClassificacaoCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IRegraCatalogoReader regraCatalogoReader,
        IPesoAreaEnemReader pesoAreaEnemReader,
        IFatoCandidatoReader fatoCandidatoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(regraCatalogoReader);
        ArgumentNullException.ThrowIfNull(pesoAreaEnemReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(fatoCandidatoReader);
        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao
            .ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure
            ? Result.Failure(obtido.Error!)
            : await DefinirEGravarAsync(obtido.Value!, command, new CadastrosDaClassificacao(regraCatalogoReader, pesoAreaEnemReader),
                unitOfWork, fatoCandidatoReader, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirEGravarAsync(
        ProcessoSeletivo processo, DefinirClassificacaoCommand command, CadastrosDaClassificacao cadastros,
        IUnitOfWork unitOfWork, IFatoCandidatoReader fatos, CancellationToken cancellationToken)
    {
        Result definido = await DefinirAsync(processo, command, cadastros, fatos, cancellationToken).ConfigureAwait(false);
        if (definido.IsFailure)
        {
            return definido;
        }

        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static async Task<Result> DefinirAsync(
        ProcessoSeletivo processo, DefinirClassificacaoCommand command, CadastrosDaClassificacao cadastros, IFatoCandidatoReader fatos, CancellationToken cancellationToken)
    {
        RegrasCitadasNaClassificacao regras = await cadastros.ResolverRegrasAsync(command, cancellationToken).ConfigureAwait(false);
        QuadroDePesosResolvido quadro = await cadastros.ResolverQuadroAsync(regras.Calculo, command, cancellationToken).ConfigureAwait(false);

        if (!regras.TodasResolvidas)
        {
            return Result.ValidationFailure(RecusasDoPedido(regras.Campos(command, quadro), regras, quadro));
        }

        return await ValidarEDefinirAsync(processo, regras.Declaracao(command, quadro), quadro, fatos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ValidarEDefinirAsync(
        ProcessoSeletivo processo, DeclaracaoDaClassificacao declaracao, QuadroDePesosResolvido quadro, IFatoCandidatoReader fatos, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoClassificacao> configuracao = ConfiguracaoClassificacao.Criar(declaracao);
        List<FieldError> erros = quadro.RecusasJuntoCom(configuracao.IsFailure ? configuracao.Errors : []);
        if (erros.Count > 0)
        {
            return Result.ValidationFailure(erros);
        }

        string[] agregados = RegrasDasOpcoesDoDado.ProcessoUsaEdicoesDoEnem(processo.Identidade.OrigemCandidatos.GetValueOrDefault(), configuracao.Value!)
            ? [] : await AgregadosDoEnemAsync(fatos, cancellationToken).ConfigureAwait(false);
        Result definido = processo.DefinirClassificacao(configuracao.Value!, agregados);
        return definido.IsFailure ? Result.ValidationFailure(definido.Errors) : definido;
    }

    private static async Task<string[]> AgregadosDoEnemAsync(IFatoCandidatoReader fatos, CancellationToken cancellationToken)
    {
        IReadOnlyList<FatoCandidatoView> catalogo = await fatos.ListarAsync(cancellationToken).ConfigureAwait(false);
        return [.. VocabularioDeFatos.MembroPorAgregado(catalogo)
            .Where(static par => string.Equals(par.Value, EdicaoDoEnem.Fato, StringComparison.Ordinal))
            .Select(static par => par.Key)];
    }

    // Os campos primeiro, depois o cadastro de Pesos por Área, depois o catálogo; nada é criado nem gravado.
    private static List<FieldError> RecusasDoPedido(CamposDaClassificacao campos, RegrasCitadasNaClassificacao regras, QuadroDePesosResolvido quadro) =>
    [
        .. quadro.RecusasJuntoCom(ConfiguracaoClassificacao.ConferirCampos(campos)),
        .. regras.Recusas,
    ];
}
