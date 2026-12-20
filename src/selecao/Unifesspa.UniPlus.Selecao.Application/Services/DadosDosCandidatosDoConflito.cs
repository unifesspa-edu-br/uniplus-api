namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.ObjectModel;

using Domain.Interfaces;

using DTOs;

/// <summary>Reúne os dados conhecidos dos candidatos e das ofertas de cada inscrição para montar o conflito.</summary>
public sealed record DadosDosCandidatosDoConflito(
    IReadOnlyDictionary<Guid, InscritoDoLote> Inscritos,
    IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> Ofertas)
{
    public static readonly DadosDosCandidatosDoConflito Vazio = new(
        ReadOnlyDictionary<Guid, InscritoDoLote>.Empty,
        ReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>>.Empty);
}
