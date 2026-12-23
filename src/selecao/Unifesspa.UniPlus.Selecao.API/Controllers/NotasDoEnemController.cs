namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using Application.Commands.NotasDoEnem;
using Application.DTOs.Administrativos;
using Application.DTOs.NotasDoEnem;
using Application.Queries.NotasDoEnem;

using Domain.Leiautes;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Importação das notas que o INEP devolve, consulta dos lotes importados e lista dos leiautes de arquivo. As operações da
/// edição decidem o acesso no ato da banca que consulta o INEP, na unidade responsável pela fase: importar exige a presidência
/// da banca, e consultar, a designação a ela. A lista de leiautes, que não é de um processo, aceita a permissão institucional
/// ou a de consulta numa unidade.
/// </summary>
[ApiController]
[EmiteEsperaEsgotadaPelaTrava]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public; sem isso o MVC ignora a classe e nenhum endpoint é registrado.")]
public sealed class NotasDoEnemController : ControllerBase
{
    private const string CampoDoEnvioId = "envioId";
    private const string CampoDaParte = "numeroDaParte";
    private const string CampoDoLeiauteCodigo = "leiauteCodigo";
    private const string CampoDoLeiauteVersao = "leiauteVersao";

    private static readonly string[] TiposDeConteudoAceitos =
    [
        "text/plain", "text/csv", "application/csv", "application/vnd.ms-excel", "application/octet-stream",
    ];

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public NotasDoEnemController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Lista os leiautes de arquivo do INEP ativos, para escolher na geração do envio e na
    /// importação do retorno. Sem o filtro <c>tipo</c> (<c>Envio</c> ou <c>Retorno</c>), devolve os dois tipos.
    /// </summary>
    [HttpGet("leiautes-de-arquivo-do-inep")]
    [EndpointName("ListarLeiautesDeArquivoDoInep")]
    [ExigePermissao<PermissaoSelecao>(
        PermissaoSelecao.LeiautesInepConsultar,
        OuEmAlgumaUnidade = PermissaoSelecao.LeiautesInepConsultarNaUnidade,
        OuTambemEmAlgumaUnidade = PermissaoSelecao.ProcessosConfigurar,
        ResourceTipo = ResourceTiposSelecao.LeiauteInep)]
    [VendorMediaType(Resource = "leiaute-de-arquivo-do-inep", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<LeiauteDoInepDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarLeiautes(
        [FromQuery(Name = "tipo"), AceitaCodigosDe<TipoDeLeiauteDoInep>] string? tipo,
        CancellationToken cancellationToken)
    {
        Result<TipoDeLeiauteDoInep?> filtro = FiltroDeTipoDosLeiautesDoInep.Ler(tipo);
        if (filtro.IsFailure)
        {
            return filtro.ToActionResult(_mapper);
        }

        IReadOnlyList<LeiauteDoInepDto> leiautes = await _queryBus
            .Send(new ListarLeiautesDoInepQuery(filtro.Value), cancellationToken)
            .ConfigureAwait(false);

        return Ok(leiautes);
    }

    /// <summary>
    /// Importa o arquivo de retorno do INEP da edição, no leiaute escolhido: confere o arquivo contra a
    /// estrutura do leiaute e, se confere, registra as pessoas presentes. Um arquivo que não confere
    /// é recusado inteiro, sem nenhuma nota gravada.
    /// </summary>
    /// <remarks>
    /// Responde 201 com o lote e o recebimento criado, ou 200 com o lote e o recebimento original quando não há efeito novo. O corpo inclui <c>recebimento</c> e o Location do 201 aponta para o lote.
    /// O arquivo tem no máximo 10 MiB e a requisição inteira, com os campos do formulário, 64 KiB a mais: acima disso a recusa é
    /// do limite de corpo da operação (413, <c>uniplus.requisicao.corpo_acima_do_limite</c>). Com o tamanho declarado acima do limite, ela vem antes de
    /// verificar o acesso e de ler o conteúdo; sem tamanho declarado (conteúdo em partes), a leitura é interrompida ao passar do
    /// limite, e a verificação de acesso pode recusar antes disso. O arquivo acima dos 10 MiB dentro dessa folga é recusado pelo tamanho do arquivo. Sem <c>Idempotency-Key</c>: reenviar o mesmo arquivo é
    /// idempotente pelo hash dele. O formulário tem os campos <c>arquivo</c>, <c>leiauteCodigo</c> e
    /// <c>leiauteVersao</c>, <c>envioId</c> (Guid) e <c>numeroDaParte</c> (inteiro; o número que não existe no envio é recusado como parte não encontrada); o nome do arquivo enviado nunca é gravado nem logado.
    /// </remarks>
    [HttpPost(RotasDaEdicaoDoEnem.Base + "/lotes-de-notas")]
    [EndpointName("ImportarNotasDoEnem")]
    [ExigeAtoDaBanca(PermissaoSelecao.NotasEnemImportar)]
    [Consumes("multipart/form-data")]
    [CorpoMultipart(LeitorDeArquivoDoInep.CampoDoArquivo, CamposDeTexto = [CampoDoLeiauteCodigo, CampoDoLeiauteVersao, CampoDoEnvioId, CampoDaParte])]
    [DesligaOVinculoDoFormulario]
    [RequestSizeLimit(LimitesDoArquivoDoInep.TamanhoMaximoDaRequisicaoEmBytes)]
    // O formulário fica em memória até o tamanho máximo que a rota aceita, e não no limiar padrão.
    [RequestFormLimits(
        MultipartBodyLengthLimit = LimitesDoArquivoDoInep.TamanhoMaximoDaRequisicaoEmBytes,
        MemoryBufferThreshold = (int)LimitesDoArquivoDoInep.TamanhoMaximoDaRequisicaoEmBytes)]
    [VendorMediaType(Resource = "lote-de-notas-do-enem", Versions = [1])]
    [ProducesResponseType(typeof(ImportacaoDeNotasDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ImportacaoDeNotasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge,
        Description = "A requisição passa de 10 MiB mais 64 KiB de folga para os campos do formulário (uniplus.requisicao.corpo_acima_do_limite), ou o arquivo passa de 10 MiB (uniplus.selecao.notas_do_enem.arquivo_grande_demais).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status415UnsupportedMediaType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ImportarNotas(
        Guid processoSeletivoId, Guid etapaId, string edicao, CancellationToken cancellationToken)
    {
        (IFormCollection? formulario, IActionResult? recusa) = await LerFormularioDoRetornoAsync(cancellationToken).ConfigureAwait(false);
        if (recusa is not null)
        {
            return recusa;
        }
        IFormFile? arquivo = formulario!.Files.GetFile(LeitorDeArquivoDoInep.CampoDoArquivo);
        recusa = ValidarArquivoDoRetorno(arquivo);
        if (recusa is not null)
        {
            return recusa;
        }

        byte[] conteudo = await LerArquivoDoRetornoAsync(arquivo!, cancellationToken).ConfigureAwait(false);
        return await ImportarRetornoAsync(processoSeletivoId, etapaId, edicao, formulario, conteudo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(IFormCollection? Formulario, IActionResult? Recusa)> LerFormularioDoRetornoAsync(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
        {
            return (null, Recusa(RecusasDoArquivoDoInep.NaoEhFormulario));
        }

        return await LerFormularioAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(IFormCollection? Formulario, IActionResult? Recusa)> LerFormularioAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await Request.ReadFormAsync(cancellationToken).ConfigureAwait(false), null);
        }
        catch (InvalidDataException ex)
        {
            return (null, RecusaDoFormulario(ex));
        }
    }

    private IActionResult RecusaDoFormulario(InvalidDataException excecao) =>
        excecao.Message.Contains("limit", StringComparison.OrdinalIgnoreCase)
            ? Recusa(RecusasDoArquivoDoInep.GrandeDemais)
            : BadRequest(new ProblemDetails { Title = "Formulário malformado", Status = StatusCodes.Status400BadRequest });

    private IActionResult? ValidarArquivoDoRetorno(IFormFile? arquivo)
    {
        if (arquivo is null || arquivo.Length == 0)
        {
            return Recusa(RecusasDoArquivoDoInep.Vazio);
        }

        if (arquivo.Length > LimitesDoArquivoDoInep.TamanhoMaximoEmBytes)
        {
            return Recusa(RecusasDoArquivoDoInep.GrandeDemais);
        }

        return TipoDeConteudoAceito(arquivo.ContentType) ? null : Recusa(RecusasDoArquivoDoInep.NaoEhTexto);
    }

    private static async Task<byte[]> LerArquivoDoRetornoAsync(IFormFile arquivo, CancellationToken cancellationToken)
    {
        byte[] conteudo = new byte[arquivo.Length];
        await using Stream leitura = arquivo.OpenReadStream();
        await leitura.ReadExactlyAsync(conteudo, cancellationToken).ConfigureAwait(false);
        return conteudo;
    }

    private async Task<IActionResult> ImportarRetornoAsync(
        Guid processoSeletivoId, Guid etapaId, string edicao, IFormCollection formulario, byte[] conteudo, CancellationToken cancellationToken)
    {
        Result<ImportacaoDeNotasDto> resultado = await _commandBus
            .Send(ComandoDeImportar(processoSeletivoId, etapaId, edicao, formulario, conteudo), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsFailure
            ? resultado.ToActionResult(_mapper)
            : RespostaDaImportacao(processoSeletivoId, etapaId, edicao, resultado.Value!);
    }

    private ImportarNotasDoEnemCommand ComandoDeImportar(
        Guid processoSeletivoId, Guid etapaId, string edicao, IFormCollection formulario, byte[] conteudo) =>
        new(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.Ato(HttpContext),
            formulario[CampoDoLeiauteCodigo].ToString(), formulario[CampoDoLeiauteVersao].ToString(), conteudo,
            new ParteDoEnvioEmTexto(formulario[CampoDoEnvioId].ToString(), formulario[CampoDaParte].ToString()));

    private IActionResult RespostaDaImportacao(Guid processoSeletivoId, Guid etapaId, string edicao, ImportacaoDeNotasDto importacao) =>
        importacao.Criado
            ? CreatedAtAction(nameof(ObterLote), new { processoSeletivoId, etapaId, edicao, loteId = importacao.Id }, importacao)
            : Ok(importacao);

    /// <summary>Lista os lotes de notas da edição, do mais recente para o mais antigo, sem as ocorrências.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/lotes-de-notas")]
    [EndpointName("ListarImportacoesDeNotasDoEnem")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [VendorMediaType(Resource = "lote-de-notas-do-enem", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<LoteDeNotasDoEnemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarLotes(
        Guid processoSeletivoId, Guid etapaId, string edicao, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<LoteDeNotasDoEnemDto>> resultado = await _queryBus
            .Send(
                new ListarLotesDeNotasQuery(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.VersaoConfiguracaoAutorizada(HttpContext)),
                cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>Obtém um lote de notas com tudo o que não virou nota: linhas sem inscrito, conflitos e ausentes.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/lotes-de-notas/{loteId:guid}")]
    [EndpointName("ObterImportacaoDeNotasDoEnem")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [VendorMediaType(Resource = "lote-de-notas-do-enem", Versions = [1])]
    [ProducesResponseType(typeof(LoteDeNotasDoEnemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterLote(
        Guid processoSeletivoId, Guid etapaId, string edicao, Guid loteId, CancellationToken cancellationToken)
    {
        Result<LoteDeNotasDoEnemDto> resultado = await _queryBus
            .Send(
                new ObterLoteDeNotasQuery(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.VersaoConfiguracaoAutorizada(HttpContext), loteId),
                cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>Lista as inscrições que ainda não apareceram em nenhum arquivo da edição.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/inscricoes-ainda-sem-linha")]
    [EndpointName("ListarInscricoesAindaSemLinhaDoEnem")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [VendorMediaType(Resource = "inscricao-ainda-sem-linha-do-enem", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<InscricaoDoProcessoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarInscricoesAindaSemLinha(
        Guid processoSeletivoId, Guid etapaId, string edicao,
        [FromCursor("inscricoes-ainda-sem-linha-do-enem", "processoSeletivoId", "etapaId", "edicao")] PageRequest page,
        [FromQuery(Name = "include_total")]
        [Description(
            "Inclui em X-Total-Count o total exato das inscrições ainda sem linha da edição. "
            + "A contagem exata é custosa; ausente ou false, nenhum total é emitido.")]
        bool includeTotal = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        Response.Headers.CacheControl = "no-store";
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await _queryBus.Send(
            new ListarInscricoesAindaSemLinhaQuery(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.Ato(HttpContext),
                page.AfterSortKey, page.AfterId, page.Limit, page.Direction, includeTotal), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }
        ListarInscricoesAindaSemLinhaResult pagina = resultado.Value!;
        return await this.OkPaginatedAsync(pagina.Items, pagina.Anterior, pagina.Proximo, page,
            total: pagina.Total, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private IActionResult Recusa(Result recusa) => recusa.ToActionResult(_mapper);

    private static bool TipoDeConteudoAceito(string? tipoDeConteudo)
    {
        if (string.IsNullOrWhiteSpace(tipoDeConteudo))
        {
            return true;
        }

        string tipo = tipoDeConteudo.Split(';', 2)[0].Trim();
        return TiposDeConteudoAceitos.Contains(tipo, StringComparer.OrdinalIgnoreCase);
    }
}
