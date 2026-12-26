namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.ProcessosSeletivos;

using Contracts.Requests;

using Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Configuração do cronograma de fases, dos documentos exigidos, do identificador legível, da localidade, do algoritmo de contagem de prazo, da referência temporal dos dados e das regras de derivação do processo seletivo.
/// </summary>
[ApiController]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos")]
[Tags("ProcessoSeletivo")]
[Authorize]
public sealed class ProcessoSeletivoPrazosEExigenciasController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IDomainErrorMapper _mapper;

    public ProcessoSeletivoPrazosEExigenciasController(
        ICommandBus commandBus,
        IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Substitui integralmente o cronograma de fases do processo:
    /// período, produtos publicados com o papel de cada um, fase que conclui o ciclo
    /// recursal, bancas requeridas, regra de recurso e regra de homologação das inscrições, por fase. As
    /// recusas da regra se acumulam, cada uma no campo da fase, da alternativa, da condição e do campo da condição que a
    /// causou. O <c>GET</c> vem do endpoint agregado (<see cref="ProcessoSeletivoController.ObterPorId"/>), que devolve
    /// <c>CronogramaFases</c> como parte do recurso — não há rota aninhada própria de leitura. O efeito da substituição
    /// sobre fases, etapas, motivos de decisão e regra de homologação está na descrição da operação, que chega ao contrato.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/cronograma-fases")]
    [EndpointName("DefinirCronogramaDeFases")]
    [EndpointDescription("Substitui o cronograma de fases do processo por inteiro: cada fase enviada toma o lugar da que existia, e a fase que não for enviada sai, junto com as etapas dela, os motivos de decisão escolhidos na fase e nas etapas e os documentos exigidos nela, com as regras de comprovação que ficarem sem documento. A gravação é recusada (422) quando a fase que sai é usada como referência por outra exigência, tem etapa usada na classificação ou tem formulário configurado para ser respondido nela. Devolva faixaDeIntegrantes e temVicePresidente na regra de cada banca para preservar essas declarações; a omissão as retira. Devolva consequenciaDaAusencia em cada banca para preservá-la; se omitida, ela é apagada. Devolva limiteDeCadastrosPorAvaliador e formaDeAtribuicaoAosAvaliadores em cada banca para preservá-los; a omissão os retira. Declare modalidadesDaConvocacao em cada banca; a lista é obrigatória e, ausente, nula ou vazia, é recusada (422). Devolva itensDeConferencia em cada banca para preservar os itens; omitir a lista retira todos os itens, a chave de cada item é única na banca e mantém a identidade dele, o texto tem até 500 caracteres. Devolva formaDaSessao e declaracaoDeParticipacao em cada banca para preservá-las; a omissão as retira. Devolva impedeQuemAvaliouDeJulgarORecurso em cada banca para preservá-lo; a omissão o retira. Em cada banca, criterioDeAtribuicaoDoRecurso, presidenciaPodeRedesignarAnalise, presidenciaPodeRedesignarRecurso e bancaQueJulgaORecurso são opcionais; os campos omitidos ficam sem declaração. Devolva formaDeAberturaDoRecurso na regra de recurso de cada fase para preservá-la; a omissão a retira. Devolva a lista integral de assinantes de cada fase, como a consulta a trouxe, para preservá-la; a omissão retira os assinantes da fase. Cada assinante é o identificador da conta da pessoa; a que ainda não confirmou que aceita ser assinante ou não está no cadastro de assinantes é recusada (422) no campo fases[n].assinantes[m]. Para preservar as chaves, devolva o tipo de cada fase e o id de cada banca que permanece. A banca devolvida com id mantém o UUID e a chave; a banca sem id é nova, e a banca omitida é retirada. As chaves da fase e da banca novas vêm na releitura pelo GET.")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirCronogramaFases(
        Guid id,
        [FromBody] IReadOnlyList<FaseCronogramaInput> fases,
        CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(
            new DefinirCronogramaFasesCommand(id, fases), cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Substitui as regras de comprovação e os documentos exigidos do processo.</summary>
    /// <remarks>Devolva a chave da exigência que permanece; a chave da exigência nova vem na releitura pelo GET. Omitir prazoDeEmissao ou validade apaga a respectiva escolha. Para cada opção, informe o código devolvido pela API.</remarks>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/documentos-exigidos")]
    [EndpointName("DefinirDocumentosExigidos")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirDocumentosExigidos(
        Guid id,
        [FromBody] IReadOnlyList<RegraDeComprovacaoInformada> regrasDeComprovacao,
        CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(
            new DefinirDocumentosExigidosCommand(id, regrasDeComprovacao), cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Declara ou troca o identificador legível do certame, de onde derivam o endereço
    /// público e a chave no acervo. Só em rascunho.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/identificador-legivel")]
    [EndpointName("DefinirIdentificadorLegivel")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O identificador legível informado já é usado por outro processo seletivo (uniplus.selecao.processo_seletivo.identificador_legivel_em_uso). Também responde 409 quando outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirIdentificadorLegivel(
        Guid id,
        [FromBody] DefinirIdentificadorLegivelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirIdentificadorLegivelCommand(id, request.IdentificadorLegivel),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Redeclara o município cujo calendário rege a contagem dos prazos do certame.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/localidade")]
    [EndpointName("DefinirLocalidadeDoProcesso")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirLocalidade(
        Guid id,
        [FromBody] DefinirLocalidadeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirLocalidadeCommand(id, request.CodigoIbge, request.Nome, request.Uf),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Declara a convenção de contagem que o certame usa nos prazos que distinguem dia
    /// útil, por código e versão do rol de regras.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/algoritmo-contagem-prazo")]
    [EndpointName("DefinirRegraDeContagemDePrazo")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirAlgoritmoContagemPrazo(
        Guid id,
        [FromBody] DefinirAlgoritmoContagemPrazoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirAlgoritmoContagemPrazoCommand(id, request.Codigo, request.Versao),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Define (ou remove) a política que vincula <c>FAIXA_ETARIA</c> na publicação. <c>Tipo</c> nulo remove a referência.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/referencia-temporal-dados")]
    [EndpointName("DefinirDataDeReferenciaDosDados")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirReferenciaTemporalDados(
        Guid id,
        [FromBody] DefinirReferenciaTemporalDadosRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await _commandBus.Send(
            new DefinirReferenciaTemporalDadosCommand(id, request.Tipo, request.Data, request.FaseId),
            cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Substitui integralmente as regras que derivam os dados derivados do processo — hoje a
    /// modalidade de concorrência. Cada configuração traz o dado derivado e a lista de
    /// regras <c>{ ordem, contribui, quando? }</c>; a regra incondicional tem <c>quando</c>
    /// nulo. Só um dado derivado com binding de regra de derivação é alvo válido — para a
    /// modalidade, cada código contribuído tem de ser uma das modalidades ofertadas pelo processo.
    /// Editável só em rascunho; o processo publicado é recusado com <c>422</c>.
    /// </summary>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPut("{id:guid}/regras-derivacao")]
    [EndpointName("DefinirRegrasDeCalculoDosDados")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirRegrasDerivacao(
        Guid id,
        [FromBody] IReadOnlyList<ConfiguracaoDerivacaoInput> configuracoes,
        CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(
            new DefinirRegrasDerivacaoCommand(id, configuracoes), cancellationToken);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
