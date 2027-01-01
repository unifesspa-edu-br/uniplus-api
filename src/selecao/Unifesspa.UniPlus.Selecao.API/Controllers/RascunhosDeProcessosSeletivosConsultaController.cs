namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.DTOs;
using Application.Queries.Rascunhos;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

/// <summary>
/// Lista, exporta e confere rascunhos de processos seletivos. A exportação devolve o documento da configuração,
/// e cada revisão do rascunho tem um <c>ETag</c>.
/// </summary>
[ApiController]
[Route("rascunhos-de-processos-seletivos")]
[Tags("RascunhoDeProcessoSeletivo")]
[Authorize]
public sealed class RascunhosDeProcessosSeletivosConsultaController(
    IQueryBus queryBus, IDomainErrorMapper mapper, IResourceLinksBuilder<RascunhoDeProcessoSeletivoResumoDto> linksBuilder) : ControllerBase
{
    internal const string NomeDoController = "RascunhosDeProcessosSeletivosConsulta";

    private const string DescricaoDaExportacao =
        "Exporta o documento do rascunho. Traz o id do rascunho na raiz e, ao lado dos códigos, os descritivos só de leitura que o Uni+ "
        + "já guarda nos cadastros. Em cada distribuição de vagas, traz o quadro de vagas por modalidade e o total de vagas do edital, "
        + "calculados dos cadastros no momento da exportação; a distribuição que não puder ser calculada permanece no documento sem esses dois campos. O descritivo cujo cadastro "
        + "não resolve também é omitido. Não traz versao nem publicadoEm, que não existem antes da publicação.";

    /// <summary>O cabeçalho com a revisão do rascunho em que o painel e a conformidade legal foram calculados.</summary>
    public const string CabecalhoDaRevisaoDoRascunho = "X-Revisao-Do-Rascunho";

    private const string DescricaoDaRevisaoDoRascunho =
        "A revisão do rascunho em que a resposta foi calculada, a mesma que o ETag da exportação do documento informa. Não há ETag: o resultado "
        + "muda também quando um cadastro citado muda, e por isso a resposta nunca é guardada (Cache-Control: no-store).";

    /// <summary>Lista os rascunhos das unidades em que a pessoa pode configurar processos seletivos.</summary>
    [HttpGet]
    [EndpointName("ListarRascunhosDeProcessosSeletivos")]
    [EndpointSummary("Lista os rascunhos de processos seletivos")]
    [EndpointDescription("Retorna os rascunhos das unidades em que a pessoa autenticada pode configurar processos, em páginas por cursor.")]
    [VendorMediaType(Resource = "resumo-de-rascunho-de-processo-seletivo", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<RascunhoDeProcessoSeletivoResumoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(
        [FromCursor("rascunhos-de-processos-seletivos", RequireUserBinding = true)] PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ListarRascunhosDeProcessosSeletivosResult resultado = await queryBus
            .Send(new ListarRascunhosDeProcessosSeletivosQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);
        RascunhoDeProcessoSeletivoResumoDto[] comLinks = [.. resultado.Items.Select(r => r with { Links = linksBuilder.Build(r) })];
        return await this.OkPaginatedAsync(comLinks, resultado.Anterior, resultado.Proximo, page, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Exporta o documento do rascunho. Traz o <c>id</c> do rascunho na raiz e, ao lado dos códigos de identificação, os
    /// descritivos só de leitura que o Uni+ já guarda nos cadastros: nomes das unidades, dos tipos, das categorias, das ofertas
    /// de curso, das modalidades, do atendimento e da base legal da FADA, o nome e a UF da localidade, o nome de cada município de
    /// prova no Geo (omitido se o Geo não responde ou se há mais municípios distintos que o limite), o quadro de pesos por área do
    /// Enem da resolução citada na classificação e o rótulo de cada valor de código e da participação da reserva de cada chamada.
    /// O descritivo cujo cadastro não resolve é omitido. Não traz <c>versao</c> nem <c>publicadoEm</c>, que não existem
    /// antes da publicação. Em cada distribuição de vagas traz o quadro por modalidade e o total de vagas do edital, calculados
    /// dos cadastros vivos no momento da exportação; a distribuição que não pode ser calculada permanece no documento sem esses dois campos. O <c>ETag</c> da resposta
    /// identifica a revisão exportada.
    /// </summary>
    [HttpGet("{id:guid}")]
    [EndpointName("ObterRascunhoDeProcessoSeletivo")]
    [EndpointSummary("Exporta o documento do rascunho")]
    [EndpointDescription(DescricaoDaExportacao)]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "rascunho-de-processo-seletivo", Versions = [1])]
    [RespostaJson(EsquemaPublicadoDoDocumento.Componente)]
    [EmiteETag(Descricao = RascunhosDeProcessosSeletivosController.DescricaoDoETag)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<RascunhoExportadoDto> resultado = await queryBus
            .Send(new ObterRascunhoDeProcessoSeletivoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(resultado.Value.Documento);
    }

    /// <summary>
    /// O painel de conformidade do rascunho, calculado sobre o documento dele pela mesma leitura, a mesma formação do processo e a
    /// mesma conferência da publicação. Mostra as mesmas pendências que a publicação recusaria, inclusive as da identificação (nome,
    /// tipo de processo, unidade administradora e origem dos candidatos) e cada parte do documento que a leitura recusou. Não grava
    /// nada e não muda a revisão do rascunho.
    /// </summary>
    /// <remarks>
    /// Sem <c>ETag</c>: o painel muda também quando um cadastro citado muda, sem que a revisão mude. O cabeçalho
    /// <c>X-Revisao-Do-Rascunho</c> informa a revisão em que ele foi calculado, e a resposta nunca é guardada.
    /// </remarks>
    [HttpGet("{id:guid}/conformidade")]
    [EndpointName("VerificarConformidadeDoRascunho")]
    [EndpointSummary("Painel de conformidade do rascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "conformidade-processo-seletivo", Versions = [1])]
    [EmiteHeader(CabecalhoDaRevisaoDoRascunho, DescricaoDaRevisaoDoRascunho)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ConformidadeProcessoSeletivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "O rascunho não existe, já virou processo ou a pessoa não configura processos na unidade dele; a resposta é a mesma nos três casos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O Geo não respondeu e a localidade ou os municípios de prova não puderam ser conferidos.")]
    public async Task<IActionResult> ObterConformidade(Guid id, CancellationToken cancellationToken)
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> resultado = await queryBus
            .Send(new ObterConformidadeDoRascunhoQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return ComRevisaoDoRascunho(resultado);
    }

    /// <summary>
    /// A conformidade legal do rascunho: as obrigatoriedades legais vigentes para o tipo de processo do documento, avaliadas sobre ele
    /// pelo mesmo caminho da consulta do processo gravado. A data de referência é opcional; sem ela, vale o dia que a publicação usaria.
    /// </summary>
    /// <remarks>
    /// A identificação incompleta não impede a resposta quando o tipo de processo está declarado. Sem tipo de processo, ou com um tipo
    /// que o cadastro não conhece, a resposta é 422 com essa causa, somada à do dia de referência que não se deriva. Sem <c>ETag</c> e com
    /// <c>X-Revisao-Do-Rascunho</c>, como o painel de conformidade.
    /// </remarks>
    [HttpGet("{id:guid}/conformidade-legal")]
    [EndpointName("VerificarConformidadeLegalDoRascunho")]
    [EndpointSummary("Conformidade legal do rascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "conformidade-legal-processo-seletivo", Versions = [1])]
    [EmiteHeader(CabecalhoDaRevisaoDoRascunho, DescricaoDaRevisaoDoRascunho)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ConformidadeLegalProcessoSeletivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "O rascunho não existe, já virou processo ou a pessoa não configura processos na unidade dele; a resposta é a mesma nos três casos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O Geo não respondeu e a localidade ou os municípios de prova não puderam ser conferidos.")]
    public async Task<IActionResult> ObterConformidadeLegal(
        Guid id, [FromQuery] DateOnly? dataReferencia, CancellationToken cancellationToken)
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await queryBus
            .Send(new ObterConformidadeLegalDoRascunhoQuery(id, dataReferencia), cancellationToken)
            .ConfigureAwait(false);

        return ComRevisaoDoRascunho(resultado);
    }

    /// <summary>
    /// Lista as pessoas elegíveis para assinar por uma fase do rascunho. Quem consulta fica registrado antes de a
    /// lista ser entregue; sem o registro, nenhum nome é entregue.
    /// </summary>
    [HttpGet("{id:guid}/fases/{chave}/assinantes-elegiveis")]
    [EndpointName("ListarAssinantesElegiveisDoRascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "assinantes-elegiveis", Versions = [1])]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(IEnumerable<AssinanteElegivelDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, Description = "Não foi possível registrar a consulta agora. Tente de novo em alguns minutos.")]
    public async Task<IActionResult> ListarAssinantesElegiveis(Guid id, string chave, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await queryBus
            .Send(new AssinantesElegiveisDoRascunhoQuery(id, chave), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : Ok(resultado.Value);
    }

    private IActionResult ComRevisaoDoRascunho<T>(Result<RespostaComRevisaoDoRascunho<T>> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers[CabecalhoDaRevisaoDoRascunho] = resultado.Value!.Revisao;
        return Ok(resultado.Value.Corpo);
    }
}
