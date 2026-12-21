namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.ObjectModel;

using Domain.Interfaces;

using DTOs;

/// <summary>Reúne os dados conhecidos dos candidatos e das ofertas de cada inscrição para montar o conflito.</summary>
public sealed record DadosDosCandidatosDoConflito(
    IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> Identificacoes,
    IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> Ofertas,
    IReadOnlyDictionary<Guid, string> Justificativas)
{
    public static readonly DadosDosCandidatosDoConflito Vazio = new(
        ReadOnlyDictionary<Guid, IdentificacaoDoInscrito>.Empty,
        ReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>>.Empty,
        ReadOnlyDictionary<Guid, string>.Empty);
}
