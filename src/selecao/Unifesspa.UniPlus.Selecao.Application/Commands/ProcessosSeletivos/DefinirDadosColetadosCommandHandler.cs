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
        if (codigo.IsFailure)
        {
            return Result.Failure(codigo.Error!);
        }

        ColetaMesclada coleta = SecaoDadosBasicosDoProcesso.Mesclar(processo, codigo.Value!, command);
        ColetaResolvida resolvida = await ResolverNoCatalogoAsync(processo, coleta, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        return GravarOuRecusar(codigo.Value!, command, processo, coleta, resolvida);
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
        CodigoDoFormulario codigo, DefinirDadosColetadosCommand command, ProcessoSeletivo processo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        if (resolvida.Erros.Count == 0) return Gravar(codigo, command, processo, coleta, resolvida);
        ColetaEnviada enviada = PrepararColeta(command, processo, codigo, coleta, resolvida);
        IReadOnlyList<FieldError> codigos = ConferenciaDaGravacaoComPartesRecusadas.RecusasDosCodigosEnviados(processo.Declaracao(), codigo,
            enviada, resolvida.Catalogo);
        IReadOnlyList<FieldError> citacoes = coleta.Itens is null ? [] : ConferenciaDaGravacaoComPartesRecusadas.ConferirCitacoesDosItensAceitos(processo.Declaracao(), codigo,
            resolvida.Dados, GruposAGravar(command, coleta, resolvida), resolvida.Catalogo, PosicoesDasPartesAceitas(command, coleta, resolvida), resolvida.CodigosRecusados);
        IReadOnlyList<FieldError> estruturais = ConferenciaDaGravacaoComPartesRecusadas.ConferirEstrutura(processo.Declaracao(), codigo, enviada,
            resolvida.Catalogo, [.. codigos, .. citacoes]);
        return Result.ValidationFailure([.. resolvida.Erros, .. estruturais]);
    }

    private static ColetaEnviada PrepararColeta(DefinirDadosColetadosCommand command, ProcessoSeletivo processo,
        CodigoDoFormulario codigo, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        IReadOnlyList<ItemEnviado> itens = [.. (coleta.Itens ?? []).Select((item, i) => ParaEnviado(item, resolvida.Impedimentos[i]))];
        IReadOnlyList<GrupoEnviado>? grupos = GravaGrupos(command, coleta) ? [.. coleta.Grupos.Select(ParaEnviado)] : null;
        return ConferenciaDaGravacaoComPartesRecusadas.PrepararColeta(processo.Declaracao(), codigo, itens, grupos, PosicoesDoPedido(command, coleta));
    }

    private static ItemEnviado ParaEnviado(DadoColetadoInput item, Impedimento? impedimento) =>
        new(item.DadoCodigo ?? "", item.Ordem, item.PaginaCodigo, impedimento);

    private static GrupoEnviado ParaEnviado(GrupoColetadoInput grupo) => new(grupo.Codigo ?? "", grupo.Ordem, grupo.PaginaCodigo,
        [.. (grupo.Subitens ?? []).Select(static campo => ParaEnviado(campo, null))]);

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

    private static PosicoesEnviadas PosicoesDoPedido(DefinirDadosColetadosCommand command, ColetaMesclada coleta) => PosicoesEnviadas.DosItensEnviados(
        [.. (coleta.Itens ?? []).Take(command.Itens?.Count ?? 0).Select(PosicaoDoItem)],
        [.. coleta.Grupos.Take(command.Grupos?.Count ?? 0).Select(PosicaoDoGrupo)],
        [.. coleta.Grupos.Take(command.Grupos?.Count ?? 0).Select(PosicoesDosCampos)]);

    private static PosicoesEnviadas PosicoesDasPartesAceitas(DefinirDadosColetadosCommand command, ColetaMesclada coleta, ColetaResolvida resolvida)
    {
        HashSet<int> itens = [.. resolvida.IndicesAceitos.Itens];
        HashSet<int> grupos = [.. resolvida.IndicesAceitos.Grupos];
        return PosicoesEnviadas.DosItensEnviados(
            [.. (coleta.Itens ?? []).Take(command.Itens?.Count ?? 0).Select((item, indice) => itens.Contains(indice) ? PosicaoDoItem(item) : ("", null))],
            [.. coleta.Grupos.Take(command.Grupos?.Count ?? 0).Select((grupo, indice) => grupos.Contains(indice) ? PosicaoDoGrupo(grupo) : ("", null))],
            [.. coleta.Grupos.Take(command.Grupos?.Count ?? 0).Select(PosicoesDosCampos)]);
    }

    private static (string, int?) PosicaoDoItem(DadoColetadoInput? item) => (item?.DadoCodigo ?? "", item?.Ordem);

    private static (string, int?) PosicaoDoGrupo(GrupoColetadoInput? grupo) => (grupo?.Codigo ?? "", grupo?.Ordem);

    private static IReadOnlyList<(string, int?)> PosicoesDosCampos(GrupoColetadoInput? grupo) =>
        [.. (grupo?.Subitens ?? []).Select(PosicaoDoItem)];
}
