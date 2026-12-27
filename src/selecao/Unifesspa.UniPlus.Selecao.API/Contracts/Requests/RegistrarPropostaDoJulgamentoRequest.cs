namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Proposta no julgamento de um recurso.</summary>
/// <param name="Notas">Notas propostas; quando ausentes, a proposta não informa notas.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegistrarPropostaDoJulgamentoRequest(IReadOnlyList<NotaDaPropostaRequest>? Notas = null)
{
    public override string ToString() => nameof(RegistrarPropostaDoJulgamentoRequest);
}

/// <summary>Nota de uma área do ENEM informada na proposta.</summary>
/// <param name="EdicaoCodigo">Código da edição do ENEM.</param>
/// <param name="AreaCodigo">Código da área do ENEM.</param>
/// <param name="Nota">Nota da área.</param>
/// <param name="Situacao">Situação na prova: PRESENTE ou AUSENTE.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NotaDaPropostaRequest(string? EdicaoCodigo, string? AreaCodigo, decimal? Nota, string? Situacao)
{
    internal NotaInformadaNaProposta ParaDominio() => new(EdicaoCodigo, AreaCodigo, Nota,
        CatalogoDe<SituacaoDaProvaNoEnem>.TentarObter(Situacao, out SituacaoDaProvaNoEnem situacao) ? situacao : null);

    public override string ToString() => nameof(NotaDaPropostaRequest);
}
