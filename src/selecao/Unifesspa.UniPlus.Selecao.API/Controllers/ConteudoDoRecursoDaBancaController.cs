namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// O que a banca lê do recurso que julga: quem recorreu, o texto, as respostas, os documentos, o resultado contestado e os arquivos.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}/julgamentos-de-recurso/{julgamentoId:guid}")]
public sealed class ConteudoDoRecursoDaBancaController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Consulta quem recorreu e o texto, as respostas e os documentos dos recursos do julgamento, cada um na última versão enviada
    /// no prazo. No recurso contra o resultado de uma chamada, traz também o resultado contestado, como o ato que abriu o prazo o
    /// publicou, sem quem avaliou nem como votou, com os documentos que a decisão avaliou. No recurso contra a classificação, o
    /// resultado contestado traz os cursos da pessoa que recorreu, como o cálculo publicado por esse ato a deixou em cada um, e o
    /// parecer sobre o cálculo. Só abre depois do fim do prazo de recurso. Na banca que vota, abre para toda pessoa designada; onde
    /// uma só pessoa decide, para quem está com o recurso e para quem conduz a banca. Os nomes são de exibição e os CPFs são
    /// mascarados. O acesso à inscrição é registrado antes da entrega, sem o valor dos dados.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("conteudo")]
    [EndpointName("ObterConteudoDoRecursoDaBanca")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "conteudo-do-recurso-para-a-banca", Versions = [1])]
    [ProducesResponseType(typeof(ConteudoDoRecursoParaABancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        Result<ConteudoDoRecursoParaABancaDto> resultado = await queryBus.Send(
            new ObterConteudoDoRecursoDaBancaQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Emite o endereço temporário para abrir um arquivo enviado no recurso ou avaliado pela decisão contestada, para quem pode
    /// abrir o recurso. Só abre os arquivos que o conteúdo mostra: do documento trocado depois da decisão, os que a decisão avaliou.
    /// O arquivo que não existe, o de versão anterior, o que entrou depois da decisão, o de outra inscrição e o que a pessoa não pode
    /// abrir respondem o mesmo 404. O endereço vale por 300 segundos: peça um novo a cada abertura e não o guarde. Cada abertura fica
    /// no registro de acessos. Com <c>forma=PARA_VER</c>, o navegador exibe PDF, JPEG e PNG e baixa os demais; sem o parâmetro,
    /// baixa.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="arquivoId">O arquivo.</param>
    /// <param name="forma">A forma de entrega.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDoRecursoDaBanca")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-arquivo-do-recurso-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(AcessoArquivoDoCandidatoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ObterAcessoAoArquivo(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId,
        Guid arquivoId, [FromQuery, AceitaCodigosDe<FormaDeEntregaDoArquivo>] string? forma, CancellationToken cancellationToken)
    {
        Result<FormaDeEntregaDoArquivo> entrega = FormaDeEntregaPedida.Ler(forma);
        if (entrega.IsFailure) { return entrega.ToActionResult(mapper); }
        Result<AcessoArquivoDoCandidatoDto> acesso = await queryBus.Send(new ObterAcessoAoArquivoDoRecursoDaBancaQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId, arquivoId, entrega.Value),
            cancellationToken).ConfigureAwait(false);
        return acesso.IsSuccess ? Ok(acesso.Value) : acesso.ToActionResult(mapper);
    }
}
