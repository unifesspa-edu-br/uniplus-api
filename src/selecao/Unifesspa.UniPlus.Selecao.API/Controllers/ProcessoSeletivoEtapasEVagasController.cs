namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.ProcessosSeletivos;
using Application.DTOs;
using Application.Queries.ProcessosSeletivos;

using Contracts.Requests;

using Http;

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
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Configuração das etapas, das opções declaradas, do atendimento especializado e da distribuição de vagas do processo seletivo, além da simulação das vagas e da pré-visualização do processo.
/// </summary>
[ApiController]
[Route("processos-seletivos")]
[Tags("ProcessoSeletivo")]
[Authorize]
public sealed class ProcessoSeletivoEtapasEVagasController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public ProcessoSeletivoEtapasEVagasController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Substitui integralmente as etapas pontuadas do processo. Devolva o <c>id</c> de cada etapa que continua: a etapa
    /// omitida, ou devolvida sem <c>id</c>, sai do processo e leva junto os motivos de decisão escolhidos nela.
    /// </summary>
    /// <remarks>
    /// A operação substitui as etapas e as bancas de cada etapa inteiras: o que o corpo não traz deixa de existir no processo.
    /// A regra de deliberação de uma banca é opcional neste pedido, e a banca que a omite apaga a regra que já estava gravada.
    /// A obrigatoriedade da regra de deliberação é conferida na publicação.
    /// </remarks>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/etapas")]
    [EndpointName("DefinirEtapasDoProcesso")]
    [EndpointSummary("Substitui as etapas e as bancas do processo")]
    [EndpointDescription("Devolva faixaDeIntegrantes e temVicePresidente na regra de cada banca para preservar essas declarações; a omissão as retira. Devolva consequenciaDaAusencia em cada banca para preservá-la; se omitida, ela é apagada. Devolva limiteDeCadastrosPorAvaliador e formaDeAtribuicaoAosAvaliadores em cada banca para preservá-los; a omissão os retira. Devolva modalidadesDaConvocacao em cada banca para preservá-las; omitir a lista retira a declaração e a banca passa a atender todas as modalidades, e a lista vazia ([]) declara que a banca não atende nenhuma, o que é diferente de omitir. Devolva itensDeConferencia em cada banca para preservar os itens; omitir a lista retira todos os itens, a chave de cada item é única na banca e mantém a identidade dele, o texto tem até 500 caracteres, e a lista modalidadesDaConvocacao de um item só pode citar modalidades que a própria banca atende (omitida, o item vale para toda a banca; vazia, para nenhuma). Devolva formaDaSessao e declaracaoDeParticipacao em cada banca para preservá-las; a omissão as retira. Devolva formaDeAberturaDoRecurso em cada recurso da etapa para preservá-la; a omissão a retira. Devolva regraDeDivisaoDeVotos em cada etapa para preservá-la; a omissão a retira. Devolva faseProdutoraChave, etapaProdutoraChave e etapaDePreAnaliseChave em cada etapa para preservar os vínculos da pré-análise; a omissão os retira. Substitui as etapas e as bancas de cada etapa inteiras: o que o corpo não traz deixa de existir no processo. A regra de deliberação de uma banca é opcional neste pedido, e a banca que a omite apaga a regra que já estava gravada. A obrigatoriedade da regra de deliberação é conferida na publicação. Para preservar as chaves, devolva o id de cada etapa, item e banca que permanece e a chave de cada nível que permanece. A banca devolvida com id mantém o UUID e a chave; a banca sem id é nova, e a banca omitida é retirada. A banca devolvida com id mantém o UUID e a chave; a banca sem id é nova, e a banca omitida é retirada. As chaves novas vêm na releitura pelo GET.")]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirEtapas(
        Guid id,
        [FromBody] IReadOnlyList<EtapaProcessoInput> etapas,
        CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(
            new DefinirEtapasCommand(id, etapas), cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Substitui integralmente as opções e as quantidades mínima e máxima de escolhas que o processo configura
    /// para um dado cujas opções vêm do processo — por exemplo, as edições do ENEM aceitas —, congeladas no edital
    /// na publicação. As opções dos dados de atendimento especializado vêm do que o processo define nele.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/dados/{dadoCodigo}/opcoes")]
    [EndpointName("DefinirOpcoesDoDado")]
    [EndpointSummary("Substitui as opções e as quantidades de escolhas de um dado do processo")]
    [EndpointDescription("Substitui a configuração inteira do dado: as opções que o corpo não traz deixam de existir, e a quantidade omitida fica sem configuração. As recusas são devolvidas juntas.")]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirOpcoesDoDado(
        Guid id,
        string dadoCodigo,
        [FromBody] DefinirOpcoesDoDadoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirOpcoesDoDadoCommand(
                id, dadoCodigo, OpcoesDoPedido(request.Opcoes), request.QuantidadeMinimaDeEscolhas, request.QuantidadeMaximaDeEscolhas),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Define (ou substitui) o atendimento especializado do
    /// processo — tipo de deficiência só é aceito sob a condição PcD
    /// (ADR-0067).
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/atendimento-especializado")]
    [EndpointName("DefinirAtendimentoEspecializado")]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirAtendimentoEspecializado(
        Guid id,
        [FromBody] DefinirAtendimentoEspecializadoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirAtendimentoEspecializadoCommand(id, request.CondicaoIds, request.RecursoIds, request.TipoDeficienciaIds),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Substitui integralmente a distribuição de vagas do processo: uma configuração por oferta de curso. O <c>QuadroDeVagas</c>
    /// (quantidade calculada por modalidade — Lei 12.711 na reserva federal,
    /// fixa no institucional) é materializado na mesma operação pelo serviço
    /// de cálculo, e devolvido no corpo da resposta — o mesmo shape que <see cref="SimularDistribuicaoVagas"/>
    /// (pré-visualização sem persistir) e o <c>GET</c> do processo devolvem.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/distribuicao-vagas")]
    [EndpointName("DefinirDistribuicaoDeVagas")]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirDistribuicaoVagas(
        Guid id,
        [FromBody] IReadOnlyList<ConfiguracaoDistribuicaoVagasInput> distribuicaoVagas,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>> resultado = await _commandBus.Send(
            new DefinirDistribuicaoVagasCommand(id, distribuicaoVagas), cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Calcula, sem persistir, o quadro de vagas por modalidade que o
    /// <see cref="DefinirDistribuicaoVagas"/> produziria para o mesmo
    /// corpo da requisição — pré-visualização para o admin conferir/ajustar
    /// as vagas ofertadas base, o percentual da reserva legal ou as modalidades antes de confirmar a gravação real.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Despachado via <see cref="_queryBus"/>, não <see cref="_commandBus"/>:
    /// é uma leitura (CQRS), nunca uma mutação. POST é só o veículo — o
    /// corpo da requisição (Guids em lista, quadro declarado) é grande demais para
    /// querystring de um GET idiomático. Por isso não leva
    /// <c>[RequiresIdempotencyKey]</c> (reservado a mutação com efeito
    /// cumulativo, ADR-0027).
    /// </para>
    /// <para>
    /// <b>Ids do corpo da resposta são efêmeros</b> — gerados em memória para
    /// a simulação, nunca gravados; não referenciam nenhum recurso real e
    /// mudam a cada chamada, mesmo com o mesmo corpo da requisição.
    /// </para>
    /// <para>
    /// <b>Cada oferta é validada isoladamente</b> — as mesmas invariantes que
    /// <c>ConfiguracaoDistribuicaoVagas.Criar</c> aplica por item. Invariantes
    /// de nível de agregado, que só <see cref="DefinirDistribuicaoVagas"/>
    /// verifica com a lista inteira do processo (ex.: oferta duplicada entre
    /// itens do corpo da requisição, <c>AcaoQuandoIndeferido</c> inconsistente entre
    /// ofertas do mesmo processo), não são checadas aqui — só apareceriam no
    /// PUT real. Decisão de escopo, não lacuna.
    /// </para>
    /// </remarks>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPost("{id:guid}/distribuicao-vagas/simulacao")]
    [EndpointName("SimularDistribuicaoDeVagas")]
    [VendorMediaType(Resource = "simulacao-distribuicao-vagas", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SimularDistribuicaoVagas(
        Guid id,
        [FromBody] IReadOnlyList<ConfiguracaoDistribuicaoVagasInput> distribuicaoVagas,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>> resultado = await _queryBus
            .Send(new SimularDistribuicaoVagasQuery(id, distribuicaoVagas), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Pré-visualiza o processo diante de um perfil simulado de candidato (UNI-REQ-0144,
    /// UNI-REQ-0145, UNI-REQ-0064): o que cada formulário mostra e exige e os documentos que as
    /// regras de comprovação exigiriam. Avalia a configuração viva — o rascunho —, não o envelope publicado, e não grava nada: o perfil, que carrega dados
    /// sensíveis simulados, não é persistido nem registrado.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPost("{id:guid}/pre-visualizacao")]
    [EndpointName("PreVisualizarProcessoSeletivo")]
    [VendorMediaType(Resource = "pre-visualizacao-processo-seletivo", Versions = [1])]
    [ProducesResponseType(typeof(PreVisualizacaoDoProcessoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PreVisualizar(
        Guid id,
        [FromBody] PreVisualizacaoDoProcessoInput simulacao,
        CancellationToken cancellationToken)
    {
        Result<PreVisualizacaoDoProcessoDto> resultado = await _queryBus
            .Send(new PreVisualizarProcessoSeletivoQuery(id, simulacao), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    // A lista nula segue para o handler, que a recusa com 422, e um item nulo segue para o validator —
    // desreferenciar aqui responderia 500 antes de o comando existir.
    private static IReadOnlyList<OpcaoDoDadoInput>? OpcoesDoPedido(IReadOnlyList<OpcaoDoDadoRequest>? opcoes) =>
        opcoes is null ? null : [.. opcoes.Select(static o => o is null ? null! : new OpcaoDoDadoInput(o.Codigo, o.Rotulo))];
}
