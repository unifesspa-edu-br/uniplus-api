namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Application.Commands.ProcessosSeletivos;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Corpo de <see cref="FormulariosController.DefinirFormulario"/> — o processo e o código do formulário
/// vêm da rota. Dizer se o formulário é obrigatório e enviar a lista de páginas são obrigatórios no corpo: o que
/// falta é recusado com o código de campo obrigatório (422), junto das demais recusas. O formulário termina sempre na revisão e aceite. A consequência da
/// falta de envio, a etapa produtora e a permissão de enviar com o cadastro em análise são opcionais, e a ausência delas retira as que o formulário tinha (a permissão ausente vale Sim).
/// </summary>
public sealed record DefinirFormularioRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] bool? Obrigatorio,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422). Envie [] quando não houver nenhuma.")]
    IReadOnlyList<PaginaDoFormularioInput>? Paginas,
    Guid? FaseId = null,
    string? Titulo = null,
    [property: AceitaCodigosDe<ConsequenciaDoDescumprimento>] string? ConsequenciaDaFaltaDeEnvio = null,
    [property: Description("Opcional; a ausência retira o prazo próprio. Para mantê-lo, devolva os valores.")] DateTimeOffset? InicioDoEnvio = null,
    [property: Description("Opcional; a ausência retira o prazo próprio. Para mantê-lo, devolva os valores.")] DateTimeOffset? FimDoEnvio = null,
    [property: Description("Opcional; chave local da etapa que produz os dados do formulário. Só etapa produz formulário. A ausência retira a declaração.")] string? EtapaProdutoraChave = null)
{
    [Description("Permite enviar com o cadastro em análise. Omitir retira a declaração; ausente vale Sim.")]
    public bool? PermiteEnviarComOCadastroEmAnalise { get; init; }
}

/// <summary>
/// Corpo de <see cref="FormulariosController.DefinirItens"/>. A lista de itens é obrigatória: só a
/// lista vazia explícita remove os itens, e o corpo sem ela é recusado com o código de campo obrigatório (422). Os grupos repetíveis
/// (UNI-REQ-0146) são opcionais: sem eles, os grupos do formulário ficam como estão, e só a lista
/// vazia explícita os remove.
/// </summary>
public sealed record DefinirItensDoFormularioRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422). Envie [] quando não houver nenhum.")]
    IReadOnlyList<DadoColetadoInput>? Itens,
    IReadOnlyList<GrupoColetadoInput>? Grupos = null);

/// <summary>
/// Corpo de <see cref="FormulariosController.DefinirTermos"/>. A lista é obrigatória: só a lista
/// vazia explícita remove os termos, e o corpo sem ela é recusado (422).
/// </summary>
public sealed record DefinirTermosDoFormularioRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422). Envie [] quando não houver nenhum.")]
    IReadOnlyList<TermoExigidoInput>? Termos);
