namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// As páginas lidas pela forma, sem leitura externa, na posição da entrada, incluindo os atributos conhecidos das páginas recusadas, com a
/// exibição de cada posição.
/// </summary>
internal sealed record PaginasDoFormularioLidas(
    IReadOnlyList<PaginaEnviada> ComoEnviadas, IReadOnlyList<PredicadoDnf?> Exibicoes, IReadOnlyList<FieldError> Erros, bool Enviadas)
{
    /// <summary>A lista que o pedido não enviou: nenhuma página lida e a recusa da lista ausente.</summary>
    public static PaginasDoFormularioLidas Ausentes { get; } = new(
        [], [], [new FieldError(EstruturaFormulario.CaminhoDasPaginas, new DomainError(CodigosDeValidacao.Obrigatorio, "Informe as páginas do formulário."))],
        Enviadas: false);

    public IReadOnlyList<PaginaDoFormulario?> PorPosicao => [.. ComoEnviadas.Select(static p => p.Pagina)];

    public IReadOnlyList<RegraNaoDeclarada> NaoMontadas { get; init; } = [];

    public PaginasEnviadas? ParaAConferencia => Enviadas ? new(ComoEnviadas, NaoMontadas) : null;

    /// <summary>As páginas que a forma aceitou, sem a posição das recusadas.</summary>
    public IReadOnlyList<PaginaDoFormulario> Montadas => [.. PorPosicao.OfType<PaginaDoFormulario>()];
}

/// <summary>A página lida de uma posição da entrada: a página criada, a exibição lida e as recusas das duas.</summary>
internal sealed record PaginaLida(PaginaDoFormulario? Pagina, PredicadoDnf? Exibicao, IReadOnlyList<FieldError> Erros, PaginaLidaNaEstrutura Reconhecida);

/// <summary>
/// A escrita das páginas do formulário do processo, sem ler nem mudar o processo: a forma de cada
/// página, sem I/O, e a semântica das exibições contra o catálogo. A estrutura das páginas e a
/// posição das citações são do agregado.
/// </summary>
internal static class EscritaDasPaginasDoFormulario
{
    public static PosicoesEnviadas Posicoes(IReadOnlyList<PaginaDoFormularioInput?> entradas, IReadOnlyList<PaginaDoFormulario?> lidas) =>
        PosicoesEnviadas.DasPaginasEnviadas(
            [.. entradas.Select((_, i) => (pagina: lidas[i], i)).Where(static x => x.pagina is not null).Select(static x => new OcorrenciaEnviada(x.pagina!.Codigo, x.pagina.Ordem, x.i))],
            new PaginasNaoMontadas(
                entradas.Select((entrada, i) => (entrada, i)).Where(x => lidas[x.i] is null && FormaDaPagina.CodigoTemFormaValida(x.entrada?.Codigo)).Select(static x => x.entrada!.Codigo),
                entradas.Select((entrada, i) => (entrada, i)).Any(x => lidas[x.i] is null && !FormaDaPagina.CodigoTemFormaValida(x.entrada?.Codigo))));

    public static PaginasDoFormularioLidas Ler(IReadOnlyList<PaginaDoFormularioInput?>? entradas)
    {
        if (entradas is null)
        {
            return PaginasDoFormularioLidas.Ausentes;
        }

        List<PaginaLida> lidas = [.. entradas.Select((entrada, i) => LerPagina(entrada, $"{EstruturaFormulario.CaminhoDasPaginas}[{i}]"))];
        return new PaginasDoFormularioLidas(
            [.. lidas.Select(static l => l.Pagina is { } pagina ? PaginaEnviada.Montada(pagina) : PaginaEnviada.NaoMontada(l.Reconhecida))],
            [.. lidas.Select(static l => l.Exibicao)],
            [.. lidas.SelectMany(static l => l.Erros)], Enviadas: true)
        { NaoMontadas = NaoMontadas(entradas, lidas) };
    }

    private static IReadOnlyList<RegraNaoDeclarada> NaoMontadas(IReadOnlyList<PaginaDoFormularioInput?> entradas, List<PaginaLida> lidas) =>
        [.. entradas.SelectMany((entrada, indice) =>
            entrada is { Ordem: { } ordem } && lidas[indice] is { Pagina: null, Exibicao: { } exibicao } && FormaDaPagina.CodigoTemFormaValida(entrada.Codigo)
                ? [RegraNaoDeclarada.DaPagina(indice, entrada.Codigo, ordem, exibicao)]
                : Array.Empty<RegraNaoDeclarada>())];

    /// <summary>
    /// A página criada pela forma e a exibição lida, que a semântica confere depois contra o catálogo; as recusas saem
    /// na ordem exibição, tipo, bloco e forma da página.
    /// </summary>
    private static PaginaLida LerPagina(PaginaDoFormularioInput? entrada, string campo)
    {
        if (entrada is null)
        {
            return new(null, null, [new(campo, new DomainError(EstruturaFormularioErrorCodes.PaginaCodigoInvalido, "A página veio nula."))], new(null, null, null, null));
        }

        PredicadoLido exibicao = EntradaDeRegras.LerPredicado(entrada.Exibicao);
        (PaginaDoFormulario? pagina, IReadOnlyList<FieldError> recusas, PaginaLidaNaEstrutura reconhecida) = CriarPagina(entrada, exibicao, campo);
        return new(pagina, exibicao.ParaAConferencia, recusas, reconhecida);
    }

    /// <summary>
    /// Com a exibição, o tipo ou o bloco recusado a página não é montada, mas a forma dela é conferida e as recusas saem
    /// juntas; só a regra da exibição, que depende do tipo, deixa de ser conferida quando o tipo foi recusado.
    /// </summary>
    private static (PaginaDoFormulario? Pagina, IReadOnlyList<FieldError> Recusas, PaginaLidaNaEstrutura Reconhecida) CriarPagina(
        PaginaDoFormularioInput entrada, PredicadoLido exibicao, string campo)
    {
        Result<TipoPaginaFormulario> tipo = TipoEBlocoDaEntrada.LerTipo(entrada.Tipo);
        Result<BlocoSistema?> bloco = TipoEBlocoDaEntrada.LerBloco(entrada.Bloco);
        FieldError[] recusas = [.. exibicao.Recusas.Select(erro => erro.NoCaminhoDoItem($"{campo}.exibicao")), .. Recusa(tipo, $"{campo}.tipo"), .. Recusa(bloco, $"{campo}.bloco")];
        PaginaLidaNaEstrutura reconhecida = PaginaLidaNaEstrutura.DaEntrada(entrada.Codigo, entrada.Ordem,
            tipo.IsSuccess && bloco.IsSuccess ? tipo.Value : null, bloco.IsSuccess ? bloco.Value : null);
        (PaginaDoFormulario? pagina, IReadOnlyList<FieldError> erros) = recusas.Length > 0
            ? (null, [.. recusas, .. FormaDaPaginaNaoMontada(entrada, tipo.IsSuccess ? tipo.Value : null, campo)])
            : MontarPagina(entrada, tipo.Value, bloco.Value, exibicao.Completo, campo);
        return (pagina, erros, reconhecida);
    }

    private static IEnumerable<FieldError> FormaDaPaginaNaoMontada(PaginaDoFormularioInput entrada, TipoPaginaFormulario? tipo, string campo) =>
        FormaDaPagina.ConferirEntrada(entrada, tipo).Select(erro => erro.NoCaminhoDe(campo));

    private static (PaginaDoFormulario? Pagina, IReadOnlyList<FieldError> Recusas) MontarPagina(
        PaginaDoFormularioInput entrada, TipoPaginaFormulario tipo, BlocoSistema? bloco, PredicadoDnf? exibicao, string campo)
    {
        Result<PaginaDoFormulario> pagina = PaginaDoFormulario.Criar(
            new PaginaEstrutura(entrada.Codigo, entrada.Ordem, tipo, bloco),
            entrada.Apresentacao?.Titulo ?? string.Empty,
            entrada.Apresentacao?.Descricao,
            entrada.Apresentacao?.Aviso,
            exibicao);
        return (pagina.IsSuccess ? pagina.Value : null, [.. pagina.Errors.Select(erro => erro.NoCaminhoDe(campo))]);
    }

    private static IEnumerable<FieldError> Recusa<T>(Result<T> lido, string campo) =>
        lido.IsFailure ? [new(campo, lido.Error!)] : [];

    /// <summary>A exibição de cada seção pelo vocabulário e pelos domínios do processo.</summary>
    public static IEnumerable<FieldError> ConferirExibicoes(PaginasDoFormularioLidas lidas, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(lidas);
        ArgumentNullException.ThrowIfNull(contexto);
        for (int i = 0; i < lidas.Exibicoes.Count; i++)
        {
            foreach (FieldError recusa in ConferenciaDoItemNoCatalogo.SemanticaDoPredicado(
                $"{EstruturaFormulario.CaminhoDasPaginas}[{i}].exibicao", lidas.Exibicoes[i], contexto))
            {
                yield return recusa;
            }
        }
    }
}
