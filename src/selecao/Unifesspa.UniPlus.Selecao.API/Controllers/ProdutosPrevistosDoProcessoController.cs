namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Application.DTOs;
using Application.Queries.ProdutosPrevistos;

using Contracts.Requests;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;

/// <summary>
/// Os itens que o edital vigente declara publicar em cada fase e etapa do cronograma, com a situação
/// de cada um na visão administrativa, e a publicação deles.
/// </summary>
[ApiController]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos")]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public; sem isso o MVC ignora a classe e nenhum endpoint é registrado.")]
public sealed class ProdutosPrevistosDoProcessoController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public ProdutosPrevistosDoProcessoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Lista os itens previstos no edital vigente, agrupados pela fase do cronograma. Cada item diz
    /// se está aberto ou publicado e, quando não pode ser publicado agora, o motivo. Quem acompanha o processo na
    /// unidade dona recebe todas as fases; quem publica os documentos de uma fase na unidade dela recebe só essa fase; e quem
    /// consulta a classificação na unidade da fase recebe só os itens que a decidem.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarPublicacoesPrevistasDoProcesso")]
    [VendorMediaType(Resource = "produtos-previstos-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(ProdutosPrevistosDoProcessoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
            Description = "O processo não existe, ou a pessoa não o acompanha, nem publica ou consulta a classificação na unidade de alguma fase dele (uniplus.selecao.processo_seletivo.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<ProdutosPrevistosDoProcessoDto> resultado = await _queryBus
            .Send(new ListarProdutosPrevistosDoProcessoQuery(processoSeletivoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    [HttpGet("{produtoId:guid}/chamadas/{chamadaId:guid}/bancas/{bancaId:guid}/ciclos/{ciclo:int}/publicacao")]
    [EndpointName("ObterPublicacaoPrevistaDaBanca")]
    [VendorMediaType(Resource = "publicacao-prevista-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<AtoDoProcessoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
            Description = "A publicação não existe, ou a pessoa não acompanha o processo nem publica na unidade da fase do item (uniplus.selecao.ato_do_processo.nao_encontrado); as duas situações respondem igual, inclusive no processo inexistente.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterDaBanca(Guid processoSeletivoId, Guid produtoId, Guid chamadaId, Guid bancaId, int ciclo, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await _queryBus.Send(
            new ObterPublicacaoDaOcorrenciaQuery(processoSeletivoId, produtoId, chamadaId, bancaId, ciclo), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    [HttpGet("{produtoId:guid}/chamadas/{chamadaId:guid}/ciclos/{ciclo:int}/publicacao")]
    [EndpointName("ObterPublicacaoPrevistaConsolidada")]
    [VendorMediaType(Resource = "publicacao-prevista-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<AtoDoProcessoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
            Description = "A publicação não existe, ou a pessoa não acompanha o processo nem publica na unidade da fase do item (uniplus.selecao.ato_do_processo.nao_encontrado); as duas situações respondem igual, inclusive no processo inexistente.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterConsolidada(Guid processoSeletivoId, Guid produtoId, Guid chamadaId, int ciclo, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await _queryBus.Send(
            new ObterPublicacaoDaOcorrenciaQuery(processoSeletivoId, produtoId, chamadaId, null, ciclo), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Publica um item que o edital vigente declara, com o PDF e os anexos já enviados. O administrador
    /// escolhe o item, e o tipo do ato vem dele. Quando o item é resultado, a publicação exige a
    /// confirmação de que o PDF segue a política de divulgação do certame, e a confirmação fica no
    /// registro. A correção de um item publicado, por errata ou retificação do ato, também passa por aqui,
    /// com o ato corrigido e o motivo, e não esbarra na unicidade da primeira publicação. Publica quem tem a
    /// permissão de publicar os documentos da fase na unidade responsável pela fase do item.
    /// </summary>
    /// <remarks>
    /// Responde 201 com o ato publicado e divulgado: o ato entra no registro central na mesma transação que o grava, e a
    /// cópia dos documentos ao acervo público é o único efeito posterior, por mensagem durável. O definitivo só sai
    /// depois do preliminar da mesma matéria, e o preliminar não se corrige depois que o definitivo que fecha o ciclo
    /// dele foi publicado. A vaga do objeto já ocupada e o ato já retificado respondem 409, com a série, o número e o ano
    /// do ato que a ocupa.
    /// </remarks>
    [ExigePublicarItemDaFase]
    [HttpPost("{produtoId:guid}/publicacoes")]
    [EndpointName("PublicarPublicacaoPrevista")]
    [EndpointDescription("Publica um item que o edital vigente declara. O resultado preliminar que admite recurso abre o prazo de recurso na mesma gravação, contado pela versão vigente do edital. Se o calendário de dias úteis dessa versão não cobrir o prazo inteiro, a publicação é recusada, e o edital precisa ser retificado com o calendário atualizado. A correção de um item já publicado não abre nem altera o prazo.")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(AtoPublicadoDto), StatusCodes.Status201Created)]
    [EmiteHeader("Location", AtosDoProcessoController.DescricaoDoLocationDoAtoPublicado, Status = "201")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
            Description = "O objeto já tem ato vivo do tipo (uniplus.publicacoes.ato_normativo.objeto_ja_tem_ato_vivo_do_tipo), o ato que se corrige já foi retificado (uniplus.publicacoes.ato_normativo.ato_ja_retificado) ou outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "Entre as recusas: o documento do resultado não foi gerado, está desatualizado ou não se aplica (uniplus.selecao.documento_do_resultado.documento_nao_gerado, uniplus.selecao.documento_do_resultado.documento_desatualizado, uniplus.selecao.documento_do_resultado.lista_nao_se_aplica); faltam arquivos assinados, o arquivo informado não é uma parte do documento ou o assinado foi substituído (uniplus.selecao.documento_do_resultado.sem_arquivo_assinado, uniplus.selecao.documento_do_resultado.arquivo_informado_invalido, uniplus.selecao.documento_do_resultado.arquivo_assinado_substituido); o assinante foi informado junto com o documento (uniplus.selecao.documento_do_resultado.assinante_definido_na_geracao); e os arquivos do documento contam no limite de anexos e não podem ter o nome de um anexo enviado (uniplus.selecao.ato_do_processo.quantidade_de_anexos_excedida, uniplus.selecao.ato_do_processo.anexo_nome_repetido).")]
    public async Task<IActionResult> Publicar(
            Guid processoSeletivoId,
            Guid produtoId,
            [FromBody] PublicarProdutoDoEditalRequest request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<AtoPublicadoDto> resultado = await _commandBus
            .Send(request.ParaComando(processoSeletivoId, produtoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? CreatedAtAction(nameof(AtosDoProcessoController.Obter), "AtosDoProcesso", new { processoSeletivoId, atoId = resultado.Value!.AtoId }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Publica o resultado preliminar de uma chamada, com o texto do ato e a lista do resultado gerada e assinada. O resultado é o da versão
    /// do edital que a chamada fixou. Publica quem tem a permissão de publicar os documentos da fase na unidade que a conduz na versão
    /// vigente.
    /// </summary>
    /// <remarks>
    /// Responde 201 com o ato publicado e divulgado, gravado com o que sustenta cada resultado e com o prazo de recurso que a publicação
    /// abre. A correção do ato é feita pela publicação do item e não abre nem altera o prazo.
    /// </remarks>
    [ExigePublicarResultadoDaChamada]
    [HttpPost("{produtoId:guid}/chamadas/{chamadaId:guid}/publicacoes")]
    [EndpointName("PublicarResultadoDaChamada")]
    [EndpointDescription("Publica o resultado preliminar de uma chamada, com a lista gerada e assinada. Os nomes de quem assina vêm da lista. A lista precisa ser a da chamada, estar atual e ter o PDF assinado de cada parte. As recusas independentes vêm juntas; com envio, encaminhamento ou análise por concluir, a lista não é conferida.")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(AtoPublicadoDto), StatusCodes.Status201Created)]
    [EmiteHeader("Location", AtosDoProcessoController.DescricaoDoLocationDoAtoPublicado, Status = "201")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta publica os documentos da fase, mas está inscrita no processo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "O processo, a chamada ou o resultado não existe, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O objeto já tem ato vivo do tipo (uniplus.publicacoes.ato_normativo.objeto_ja_tem_ato_vivo_do_tipo) ou outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "Entre as recusas: o envio ainda está aberto, há convocado sem banca ou falta avaliação (uniplus.selecao.resultado_da_chamada.envio_em_aberto, uniplus.selecao.resultado_da_chamada.encaminhamento_pendente, uniplus.selecao.resultado_da_chamada.avaliacao_pendente); o resultado da chamada já foi publicado (uniplus.selecao.ato_do_processo.produto_ja_publicado); a lista não foi gerada ou está desatualizada (uniplus.selecao.documento_do_resultado.documento_nao_gerado, uniplus.selecao.documento_do_resultado.documento_desatualizado); falta o PDF assinado, o assinado foi substituído, o arquivo informado não é uma parte da lista ou um arquivo não está mais disponível (uniplus.selecao.documento_do_resultado.sem_arquivo_assinado, uniplus.selecao.documento_do_resultado.arquivo_assinado_substituido, uniplus.selecao.documento_do_resultado.arquivo_informado_invalido, uniplus.selecao.documento_do_resultado.arquivo_apagado); e a política de divulgação não foi confirmada (uniplus.selecao.ato_do_processo.politica_de_divulgacao_nao_confirmada).")]
    public async Task<IActionResult> PublicarResultadoDaChamada(
        Guid processoSeletivoId,
        Guid produtoId,
        Guid chamadaId,
        [FromBody] PublicarResultadoDaChamadaRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<AtoPublicadoDto> resultado = await _commandBus
            .Send(request.ParaComando(processoSeletivoId, chamadaId, produtoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? CreatedAtAction(nameof(AtosDoProcessoController.Obter), "AtosDoProcesso", new { processoSeletivoId, atoId = resultado.Value!.AtoId }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }
}
