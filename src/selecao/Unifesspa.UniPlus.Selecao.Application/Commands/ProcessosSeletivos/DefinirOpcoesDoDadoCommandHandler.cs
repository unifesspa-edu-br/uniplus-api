namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;
using Domain.ProcessosSeletivos.Opcoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// Handler do <see cref="DefinirOpcoesDoDadoCommand"/>: monta as opções do pedido, lê no catálogo como o dado
/// recebe as opções e entrega tudo ao agregado, que confere as regras e substitui as opções inteiras ou recusa
/// tudo, sem gravação parcial.
/// </summary>
public static class DefinirOpcoesDoDadoCommandHandler
{
    public static async Task<Result> Handle(
        DefinirOpcoesDoDadoCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao
            .ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure
            ? Result.Failure(obtido.Error!)
            : await DefinirAsync(command, obtido.Value!, dadoCandidatoReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirAsync(
        DefinirOpcoesDoDadoCommand command,
        ProcessoSeletivo processo,
        IDadoCandidatoReader dadoCandidatoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        // Sem as opções montadas, o agregado não tem o que conferir: as recusas de código e rótulo saem sozinhas.
        Result<IReadOnlyList<OpcaoDoDado>> opcoes = ConferirOpcoes(command);
        if (opcoes.IsFailure)
        {
            return Result.ValidationFailure(opcoes.Errors);
        }

        DadoDoCatalogoParaOpcoes? dado = await DadoNoCatalogoAsync(command.DadoCodigo, dadoCandidatoReader, cancellationToken).ConfigureAwait(false);
        Result definida = processo.DefinirOpcoesDoDado(
            command.DadoCodigo, opcoes.Value!, command.QuantidadeMinimaDeEscolhas, command.QuantidadeMaximaDeEscolhas,
            dado, CatalogoDeLeiautesDoInep.Padrao);
        return definida.IsFailure ? definida : await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result<IReadOnlyList<OpcaoDoDado>> ConferirOpcoes(DefinirOpcoesDoDadoCommand command) =>
        command.Opcoes is { } opcoes
            ? ConferirCadaOpcao(command.DadoCodigo, opcoes)
            : Result<IReadOnlyList<OpcaoDoDado>>.ValidationFailure([new FieldError(
                "opcoes", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe as opções do dado."))]);

    private static Result<IReadOnlyList<OpcaoDoDado>> ConferirCadaOpcao(string dadoCodigo, IReadOnlyList<OpcaoDoDadoInput> opcoes)
    {
        List<(int Ordem, Result<OpcaoDoDado> Opcao)> criadas =
            [.. opcoes.Select((input, ordem) => (ordem, OpcaoDoDado.Criar(dadoCodigo, input.Codigo, input.Rotulo, ordem)))];
        FieldError[] erros = [.. criadas.SelectMany(static c => c.Opcao.Errors.Select(e => e.NoCaminhoDoItem($"opcoes[{c.Ordem}]")))];
        return erros.Length > 0
            ? Result<IReadOnlyList<OpcaoDoDado>>.ValidationFailure(erros)
            : Result<IReadOnlyList<OpcaoDoDado>>.Success([.. criadas.Select(static c => c.Opcao.Value!)]);
    }

    private static async Task<DadoDoCatalogoParaOpcoes?> DadoNoCatalogoAsync(
        string dadoCodigo, IDadoCandidatoReader dadoCandidatoReader, CancellationToken cancellationToken)
    {
        DadoCandidatoView? dado = await dadoCandidatoReader.ObterPorCodigoAsync(dadoCodigo, cancellationToken).ConfigureAwait(false);
        if (dado is null)
        {
            return null;
        }

        // O dado agregado sobre grupo repetível recebe as opções do dado de membro, não do processo.
        bool opcoesDoProcesso = VocabularioDeDados.OpcoesDoProcesso(dado) && !VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.ResumoDeGrupo);
        IReadOnlyCollection<string> agregados = await AgregadosDoDadoAsync(dado, dadoCandidatoReader, cancellationToken).ConfigureAwait(false);
        return new DadoDoCatalogoParaOpcoes(opcoesDoProcesso, dado.CardinalidadeValor == QuantidadeDeValores.VariosValores, agregados);
    }

    private static async Task<IReadOnlyCollection<string>> AgregadosDoDadoAsync(
        DadoCandidatoView dado, IDadoCandidatoReader dadoCandidatoReader, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false);
        return [.. VocabularioDeDados.MembroPorAgregado(catalogo)
            .Where(a => string.Equals(a.Value, dado.Codigo, StringComparison.Ordinal))
            .Select(static a => a.Key)];
    }

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            // A rota exige chave de idempotência: a falha volta como resultado, sem o rastreamento pendente.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                ProcessoSeletivoErrorCodes.ConflitoDeConcorrencia, "O processo foi alterado concorrentemente. Tente novamente."));
        }
    }
}
