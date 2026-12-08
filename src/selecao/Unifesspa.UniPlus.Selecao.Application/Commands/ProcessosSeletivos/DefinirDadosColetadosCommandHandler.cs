namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;


using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// Substitui os itens do formulário e reúne todas as recusas na mesma resposta (ADR-0125).
/// Se a leitura ou o catálogo recusar algo, ainda confere as citações das partes aceitas,
/// sem julgar as que dependem de dados recusados. Como o agregado é rastreado,
/// o caminho de recusa não pode alterá-lo.
/// </summary>
public static class DefinirDadosColetadosCommandHandler
{
    public static async Task<Result> Handle(
        DefinirDadosColetadosCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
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
            : await EscreverESalvarAsync(command, obtido.Value!, dadoCandidatoReader, modalidadeReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> EscreverESalvarAsync(
        DefinirDadosColetadosCommand command, ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result escrita = await EscreverAsync(command, processo, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        if (escrita.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return escrita;
    }

    private static async Task<Result> EscreverAsync(
        DefinirDadosColetadosCommand command, ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        if (RecusaDaQuantidade(command) is { } recusa)
        {
            return recusa;
        }

        Result<CodigoDoFormulario> codigo = RegrasDosFormularios.CodigoDoCaminho(command.FormularioCodigo);
        ColetaMesclada coleta = SecaoDadosBasicosDoProcesso.Mesclar(processo, codigo.Value, command);
        ColetaResolvida resolvida = await ResolverNoCatalogoAsync(processo, coleta, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        return GravarOuRecusar(codigo, command, processo, coleta, resolvida);
    }

    /// <summary>
    /// Acima do teto a lista não é lida item a item, e a recusa da quantidade sai antes de resolver o vocabulário
    /// cross-módulo, sem pagar o I/O do reader. A ausência da lista de itens não depende da quantidade e sai junto.
    /// </summary>
    private static Result? RecusaDaQuantidade(DefinirDadosColetadosCommand command) =>
        FormaDoItem.ValidarQuantidade(command.QuantidadeNoTeto) is { Count: > 0 } excesso
            ? Result.ValidationFailure(command.Itens is null ? [LeituraDosItensDoFormulario.RecusaDaListaAusente(), .. excesso] : excesso)
            : null;

    /// <summary>
    /// A leitura da forma dos itens e dos grupos usa só o formato do dado no catálogo, lido depois da recusa por quantidade;
    /// o item recusado na leitura só não segue para a resolução contra o catálogo. As recusas da leitura, da resolução, da
    /// seção dos dados básicos e do vínculo novo acumulam no mesmo <c>errors[]</c> (ADR-0125).
    /// </summary>
    private static async Task<ColetaResolvida> ResolverNoCatalogoAsync(
        ProcessoSeletivo processo, ColetaMesclada coleta, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> dadosDoCatalogo = await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false);
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, dadosDoCatalogo, await DescricoesDasModalidades.LerAsync(modalidadeReader, cancellationToken).ConfigureAwait(false));
        return ResolucaoDosItensNoCatalogo.Resolver(processo, coleta, contexto);
    }

    private static Result GravarOuRecusar(
        Result<CodigoDoFormulario> codigo, DefinirDadosColetadosCommand command, ProcessoSeletivo processo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        if (codigo.IsFailure || processo.FormularioDe(codigo.Value!) is null)
        {
            return RecusarFormularioAusente(command, processo, coleta, resolvida);
        }

        return resolvida.Erros.Count == 0 ? Gravar(codigo.Value!, command, processo, coleta, resolvida)
            : ConferirRecusas(codigo.Value!, command, processo, coleta, resolvida);
    }

    private static Result RecusarFormularioAusente(
        DefinirDadosColetadosCommand command, ProcessoSeletivo processo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        ColetaEnviada enviada = new(ItensEnviados(coleta, resolvida), GruposEnviados(command, coleta) ?? [], PosicoesDoPedido(command, coleta));
        IReadOnlyList<FieldError> erros = [.. resolvida.Erros, .. RegrasDaColeta.RecusasSemOFormulario(processo.Declaracao(), enviada, resolvida.Catalogo)];
        DomainError ausente = RegrasDosFormularios.FormularioNaoEncontrado();
        return erros.Count == 0 ? Result.Failure(ausente) : Result.ValidationFailure([.. erros, new FieldError(null, ausente)]);
    }

    private static Result ConferirRecusas(
        CodigoDoFormulario codigo, DefinirDadosColetadosCommand command, ProcessoSeletivo processo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        ColetaEnviada enviada = PrepararColeta(command, processo, codigo, coleta, resolvida);
        IReadOnlyList<FieldError> codigos = ConferenciaDaGravacaoComPartesRecusadas.RecusasDosCodigosEnviados(processo.Declaracao(), codigo,
            enviada, resolvida.Catalogo);
        IReadOnlyList<FieldError> citacoes = ConferenciaDaGravacaoComPartesRecusadas.ConferirCitacoesDosItensAceitos(processo.Declaracao(), codigo,
            resolvida.Dados, GruposAGravar(command, coleta, resolvida), resolvida.Catalogo, resolvida.IndicesAceitos.Filtrar(PosicoesDoPedido(command, coleta)), resolvida.CodigosRecusados);
        IReadOnlyList<FieldError> estruturais = ConferenciaDaGravacaoComPartesRecusadas.ConferirEstrutura(processo.Declaracao(), codigo, enviada,
            resolvida.Catalogo, [.. codigos, .. citacoes]);
        return Result.ValidationFailure([.. resolvida.Erros, .. estruturais]);
    }

    private static ColetaEnviada PrepararColeta(DefinirDadosColetadosCommand command, ProcessoSeletivo processo,
        CodigoDoFormulario codigo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        IReadOnlyList<ItemEnviado> itens = ItensEnviados(coleta, resolvida);
        IReadOnlyList<GrupoEnviado>? grupos = GruposEnviados(command, coleta);
        return ConferenciaDaGravacaoComPartesRecusadas.PrepararColeta(processo.Declaracao(), codigo, itens, grupos, PosicoesDoPedido(command, coleta));
    }

    private static IReadOnlyList<ItemEnviado> ItensEnviados(ColetaMesclada coleta, ColetaResolvida resolvida) =>
        [.. (coleta.Itens ?? []).Select((item, i) => ConversorDaColetaEnviada.ParaEnviado(item, resolvida.Impedimentos[i]))];

    private static IReadOnlyList<GrupoEnviado>? GruposEnviados(DefinirDadosColetadosCommand command, ColetaMesclada coleta) =>
        GravaGrupos(command, coleta) ? [.. coleta.Grupos.Select(ConversorDaColetaEnviada.ParaEnviado)] : null;

    private static Result Gravar(
        CodigoDoFormulario codigo, DefinirDadosColetadosCommand command, ProcessoSeletivo processo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        Result gravado = processo.DefinirDadosColetados(codigo, resolvida.Dados, resolvida.Catalogo,
            GruposAGravar(command, coleta, resolvida), PosicoesDoPedido(command, coleta));
        return gravado.IsFailure ? Result.ValidationFailure(gravado.Errors) : Result.Success();
    }

    private static List<GrupoColetado>? GruposAGravar(DefinirDadosColetadosCommand command, ColetaMesclada coleta, ColetaResolvida resolvida) =>
        GravaGrupos(command, coleta) ? resolvida.Grupos : null;

    private static bool GravaGrupos(DefinirDadosColetadosCommand command, ColetaMesclada coleta) =>
        command.Grupos is not null || coleta.GruposOmitidosRegravados;

    private static PosicoesEnviadas PosicoesDoPedido(DefinirDadosColetadosCommand command, ColetaMesclada coleta)
    {
        GrupoColetadoInput[] grupos = [.. coleta.Grupos.Take(command.Grupos?.Count ?? 0)];
        return PosicoesEnviadas.DasOcorrencias(
            [.. (coleta.Itens ?? []).Take(command.Itens?.Count ?? 0).Select(OcorrenciaDoItem)],
            [.. grupos.Select(OcorrenciaDoGrupo)],
            [.. grupos.Select(static grupo => (IReadOnlyList<OcorrenciaEnviada>)[.. (grupo?.Subitens ?? []).Select(OcorrenciaDoItem)])]);
    }

    private static OcorrenciaEnviada OcorrenciaDoItem(DadoColetadoInput? item, int indice) => new(item?.DadoCodigo ?? "", item?.Ordem, indice);

    private static OcorrenciaEnviada OcorrenciaDoGrupo(GrupoColetadoInput? grupo, int indice) => new(grupo?.Codigo ?? "", grupo?.Ordem, indice);
}
