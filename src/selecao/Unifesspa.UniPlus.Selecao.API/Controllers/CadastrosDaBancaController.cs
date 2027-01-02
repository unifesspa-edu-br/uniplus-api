namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Consulta dos cadastros que uma banca de etapa recebeu para avaliar.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}")]
public sealed class CadastrosDaBancaController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private const int LimiteDoCorpoDaBuscaEmBytes = 1024;

    /// <summary>
    /// Lista os cadastros da banca, com o número e o nome de cada pessoa, a situação e com quem cada um está. Na banca que decide por
    /// votação, nenhum fica disponível nem atribuído a uma pessoa.
    /// </summary>
    [HttpGet("avaliacoes")]
    [EndpointName("ListarCadastrosDaBanca")]
    [ExigeLeituraDosCadastrosDaBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "cadastro-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CadastroDaBancaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromCursor("cadastros-da-banca", "processoSeletivoId", "faseId", "etapaId", "bancaId", RequireUserBinding = true)] PageRequest page,
        [FromQuery] PedidoDosCadastros pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(pedido);
        Result<FiltroDeCadastros> filtro = FiltroPedidoDeCadastros.Resolver(pedido.Situacao, pedido.Modalidade, pedido.ChamadaId);
        if (filtro.IsFailure) return filtro.ToActionResult(mapper);
        PaginaPedida pagina = new(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, pedido.IncluirTotal);
        Result<ListaDeCadastrosDaBanca> lista = await queryBus.Send(new ListarCadastrosDaBancaQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), filtro.Value!, pagina)
        { AtribuidaAMim = pedido.AtribuidaAMim },
            cancellationToken).ConfigureAwait(false);
        return lista.IsFailure
            ? lista.ToActionResult(mapper)
            : await this.OkPaginatedAsync(lista.Value!.Itens, lista.Value.Anterior, lista.Value.Proximo, page,
                total: lista.Value.Total, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Procura cadastros da banca pelo nome da pessoa candidata ou pelo número da inscrição, de 3 a 100 caracteres. Com algarismo no
    /// texto, procura um trecho do número; sem algarismo, cada palavra no nome de exibição, em qualquer ordem, sem distinguir acento nem
    /// maiúscula. Os filtros são os da lista. Devolve até 100 cadastros; com <c>haMais</c>, um texto mais específico alcança os demais.
    /// </summary>
    [HttpPost("avaliacoes/busca")]
    [EndpointName("BuscarCadastrosDaBanca")]
    [ExigeLeituraDosCadastrosDaBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "busca-nos-cadastros-da-banca", Versions = [1])]
    [Consumes("application/json")]
    [RequestSizeLimit(LimiteDoCorpoDaBuscaEmBytes)]
    [ProducesResponseType(typeof(ResultadoDaBuscaNosCadastrosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Buscar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromBody] PedidoDeBuscaNosCadastros pedido, CancellationToken cancellationToken)
    {
        Result<ResultadoDaBuscaNosCadastrosDto> achados = await queryBus.Send(new BuscarCadastrosDaBancaQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), pedido), cancellationToken).ConfigureAwait(false);
        return achados.IsSuccess ? Ok(achados.Value) : achados.ToActionResult(mapper);
    }

    /// <summary>Resume os cadastros da banca, sem depender de filtro nem de página.</summary>
    [HttpGet("resumo-das-avaliacoes")]
    [EndpointName("ObterResumoDosCadastrosDaBanca")]
    [ExigeLeituraDosCadastrosDaBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "resumo-dos-cadastros-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(ResumoDosCadastrosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Resumir(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ResumoDosCadastrosDto> resumo = await queryBus.Send(
            new ObterResumoDosCadastrosQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resumo.IsSuccess ? Ok(resumo.Value) : resumo.ToActionResult(mapper);
    }

    /// <summary>Lista as pessoas em exercício na banca e quantos cadastros em análise estão com cada uma; só para quem conduz a banca.</summary>
    [HttpGet("designacoes-em-exercicio")]
    [EndpointName("ListarDesignacoesEmExercicioDaBanca")]
    [ExigeAtoDaBancaEmQueSeAssumeCadastro(PermissaoSelecao.AvaliacoesConduzir)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "designacao-em-exercicio-na-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<DesignacaoEmExercicioDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarDesignacoes(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarDesignacoesEmExercicioQuery(AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Abre um cadastro, para quem o avalia ou conduz a banca e, na que decide por votação, para todos os que a compõem, depois do
    /// período de envio da chamada.
    /// </summary>
    [HttpGet("avaliacoes/{avaliacaoId:guid}")]
    [EndpointName("ObterCadastroDaBanca")]
    [ExigeLeituraDosCadastrosDaBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "cadastro-da-banca-aberto", Versions = [1])]
    [ProducesResponseType(typeof(CadastroAbertoDto), StatusCodes.Status200OK)]
    [EmiteETag(Descricao = "Versão do cadastro lido, a informar no If-Match do registro do parecer.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        Result<CadastroAbertoDto> cadastro = await queryBus.Send(
            new ObterCadastroDaBancaQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), avaliacaoId), cancellationToken).ConfigureAwait(false);
        return cadastro.IsSuccess ? ComAVersao(cadastro.Value!) : cadastro.ToActionResult(mapper);
    }

    /// <summary>
    /// Emite o endereço temporário para abrir um arquivo do cadastro, para quem pode abrir o cadastro. Só abre os arquivos que a consulta
    /// do cadastro mostra. O arquivo que não existe, o de outra inscrição, o que não cabe à banca e o que a pessoa não pode abrir
    /// respondem o mesmo 404. Os arquivos abrem depois do período de envio da chamada. O endereço vale por 300 segundos: peça um novo a cada abertura e não o guarde. Cada abertura fica no
    /// registro de acessos. Com <c>forma=PARA_VER</c>, o navegador exibe PDF, JPEG e PNG e baixa os demais; sem o parâmetro, baixa.
    /// </summary>
    [HttpGet("avaliacoes/{avaliacaoId:guid}/arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDaAvaliacao")]
    [ExigeLeituraDosCadastrosDaBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-arquivo-da-avaliacao", Versions = [1])]
    [ProducesResponseType(typeof(AcessoArquivoDoCandidatoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ObterAcessoAoArquivo(Guid processoSeletivoId, Guid avaliacaoId, Guid arquivoId,
        [FromQuery, AceitaCodigosDe<FormaDeEntregaDoArquivo>] string? forma, CancellationToken cancellationToken)
    {
        Result<FormaDeEntregaDoArquivo> entrega = FormaDeEntregaPedida.Ler(forma);
        if (entrega.IsFailure) return entrega.ToActionResult(mapper);
        Result<AcessoArquivoDoCandidatoDto> acesso = await queryBus.Send(new ObterAcessoAoArquivoDaAvaliacaoQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), avaliacaoId, arquivoId, entrega.Value), cancellationToken).ConfigureAwait(false);
        return acesso.IsSuccess ? Ok(acesso.Value) : acesso.ToActionResult(mapper);
    }

    /// <summary>
    /// Revela o CPF completo da pessoa candidata do cadastro, para quem pode abrir o cadastro e tem a permissão de revelar
    /// identificadores na unidade que cuida das bancas. Só revela o CPF dela, e não o das pessoas da família. É POST e sem corpo para que
    /// nenhum intermediário o pré-carregue ou o guarde, e sem chave de idempotência porque a resposta, com o CPF, nunca deve ser reaproveitada.
    /// Quem não pode abrir o cadastro recebe a mesma recusa da consulta dele, que só abre depois do período de envio da
    /// chamada. A falta da permissão de revelar e o CPF não informado respondem o mesmo 404 do campo. A decisão de revelar, concedida ou recusada, fica no registro de acessos, sem o número.
    /// </summary>
    [HttpPost("avaliacoes/{avaliacaoId:guid}/cpf/revelacao")]
    [EndpointName("RevelarCpfDoCadastroDaBanca")]
    [ExigeLeituraDosCadastrosDaBanca(SoDaBancaQueAnalisa = true)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "cpf-revelado-pela-banca", Versions = [1])]
    [ProducesResponseType(typeof(CampoReveladoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RevelarCpf(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        Result<CampoReveladoDto> cpf = await queryBus.Send(
            new RevelarCpfDoCadastroQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), avaliacaoId), cancellationToken).ConfigureAwait(false);
        return cpf.IsSuccess ? Ok(cpf.Value) : cpf.ToActionResult(mapper);
    }

    private OkObjectResult ComAVersao(CadastroAbertoDto cadastro)
    {
        Response.Headers.ETag = cadastro.ETag;
        return Ok(cadastro.ComCodigosPublicos(mapper));
    }
}
