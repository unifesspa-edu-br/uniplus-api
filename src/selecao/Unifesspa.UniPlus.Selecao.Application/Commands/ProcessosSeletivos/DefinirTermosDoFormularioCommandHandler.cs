namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;


using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// Confere a forma de todos os termos antes de qualquer leitura externa e acumula as recusas por
/// termo (ADR-0125). Depois resolve as versões no catálogo de termos e valida as condições contra
/// os dados que o processo disponibiliza para as condições.
/// </summary>
public static class DefinirTermosDoFormularioCommandHandler
{
    private const string CampoDosTermos = "termos";

    public static async Task<Result> Handle(
        DefinirTermosDoFormularioCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        ITermoConsentimentoReader termoConsentimentoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);
        ArgumentNullException.ThrowIfNull(termoConsentimentoReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao
            .ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure
            ? Result.Failure(obtido.Error!)
            : await DefinirAsync(command, obtido.Value!, dadoCandidatoReader, modalidadeReader, termoConsentimentoReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirAsync(
        DefinirTermosDoFormularioCommand command,
        ProcessoSeletivo processo,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        ITermoConsentimentoReader termoConsentimentoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (command.Termos is not { } termos)
        {
            return RecusaDaListaAusente(command.FormularioCodigo, processo);
        }

        TermosResolvidosNoCatalogo resolvidos =
            await ResolverNoCatalogoAsync(termos, processo, dadoCandidatoReader, modalidadeReader, termoConsentimentoReader, cancellationToken).ConfigureAwait(false);
        if (resolvidos.Erros.Count > 0)
        {
            return ConferirRecusas(command, processo, resolvidos);
        }

        return await GravarAsync(command, processo, resolvidos, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A lista de termos é obrigatória, e a vazia os remove; a recusa vem antes de consultar cadastros.</summary>
    private static Result RecusaDaListaAusente(string codigoDoFormulario, ProcessoSeletivo processo)
    {
        List<FieldError> recusas = [new FieldError(
            CampoDosTermos,
            new DomainError(TermoExigidoFormularioErrorCodes.EntradaMalformada, "A lista de termos é obrigatória; a lista vazia remove os termos."))];
        Result<CodigoDoFormulario> codigo = RegrasDosFormularios.CodigoDoCaminho(codigoDoFormulario);
        if (codigo.IsFailure || processo.FormularioDe(codigo.Value!) is null)
            recusas.Add(new FieldError(null, RegrasDosFormularios.FormularioNaoEncontrado()));
        return Result.ValidationFailure(recusas);
    }

    /// <summary>
    /// A forma vem antes das leituras externas; as recusas da forma, do catálogo e da unicidade acumulam no mesmo
    /// <c>errors[]</c> (ADR-0125).
    /// </summary>
    private static async Task<TermosResolvidosNoCatalogo> ResolverNoCatalogoAsync(
        IReadOnlyList<TermoExigidoInput?> entradas,
        ProcessoSeletivo processo,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        ITermoConsentimentoReader termoConsentimentoReader,
        CancellationToken cancellationToken)
    {
        TermosLidos lidos = EscritaDosTermos.Ler(entradas);
        IReadOnlyList<VersaoTermoConsentimentoView> versoes = await termoConsentimentoReader
            .ListarVersoesAsync([.. entradas.OfType<TermoExigidoInput>().Select(static t => t.Termo?.VersaoId).OfType<Guid>().Distinct()], cancellationToken)
            .ConfigureAwait(false);
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false),
            await DescricoesDasModalidades.LerAsync(modalidadeReader, cancellationToken).ConfigureAwait(false));
        (List<TermoExigidoFormulario> termos, List<FieldError> erros) =
            EscritaDosTermos.Resolver(lidos, contexto, versoes.ToDictionary(static v => v.VersaoId));
        IReadOnlyList<TermoDeclarado?> declarados = EscritaDosTermos.DeclaradosComLacunas(lidos);
        return new TermosResolvidosNoCatalogo(contexto, termos, [.. declarados.OfType<TermoDeclarado>()], PosicoesEnviadas.DosTermosEnviados(declarados), erros);
    }

    private static Result ConferirRecusas(DefinirTermosDoFormularioCommand command, ProcessoSeletivo processo, TermosResolvidosNoCatalogo resolvidos)
    {
        Result<CodigoDoFormulario> codigo = RegrasDosFormularios.CodigoDoCaminho(command.FormularioCodigo);
        if (codigo.IsFailure) return Result.ValidationFailure([.. resolvidos.Erros, .. codigo.Errors]);
        Result conferencia = RegrasDosFormularios.ConferirTermos(processo.Declaracao(), codigo.Value!, resolvidos.Declarados,
            CatalogoDosDadosCitadosDoVivo.De(resolvidos.Contexto.Dados.Values), resolvidos.Posicoes);
        return Result.ValidationFailure([.. resolvidos.Erros, .. conferencia.Errors.Where(recusa =>
            recusa.Error.Code != TermoFormularioErrorCodes.CodigoDuplicado
            && recusa.Error.Code != TermoFormularioErrorCodes.OrdemDuplicada
            && !resolvidos.Erros.Any(erro => MesmoCampo(recusa, erro)))]);
    }

    private static bool MesmoCampo(FieldError recusa, FieldError anterior) =>
        recusa.Field is { } campo && anterior.Field is { } lido && campo.StartsWith(lido, StringComparison.Ordinal);

    private static async Task<Result> GravarAsync(
        DefinirTermosDoFormularioCommand command,
        ProcessoSeletivo processo,
        TermosResolvidosNoCatalogo resolvidos,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result vinculoNovo = ConferirVinculoNovo(processo, resolvidos);
        if (vinculoNovo.IsFailure)
        {
            return vinculoNovo;
        }

        Result definido = Definir(command, processo, resolvidos);
        if (definido.IsFailure)
        {
            return Result.ValidationFailure(definido.Errors);
        }

        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static Result Definir(DefinirTermosDoFormularioCommand command, ProcessoSeletivo processo, TermosResolvidosNoCatalogo resolvidos)
    {
        Result<CodigoDoFormulario> codigo = RegrasDosFormularios.CodigoDoCaminho(command.FormularioCodigo);
        return codigo.IsFailure ? Result.Failure(codigo.Error!) : processo.DefinirTermosDoFormulario(codigo.Value!, resolvidos.Termos, CatalogoDosDadosCitadosDoVivo.De(resolvidos.Contexto.Dados.Values), resolvidos.Posicoes);
    }

    private static Result ConferirVinculoNovo(ProcessoSeletivo processo, TermosResolvidosNoCatalogo resolvidos) =>
        ConferenciaDeVinculoNovo.Conferir(
            resolvidos.Contexto.Dados,
            ReferenciasVivas.Vinculos(processo.Declaracao()),
            VinculosDeDados.De([], resolvidos.Termos.SelectMany(static t => t.Condicoes).Select(static c => (c.Dado, c.Valor))));

    /// <summary>Os termos resolvidos contra o catálogo, o contexto que os conferiu e as recusas de toda a leitura.</summary>
    private sealed record TermosResolvidosNoCatalogo(ContextoDoCatalogo Contexto, List<TermoExigidoFormulario> Termos, IReadOnlyList<TermoDeclarado> Declarados, PosicoesEnviadas Posicoes, List<FieldError> Erros);
}
