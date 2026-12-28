namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>Os dados de uma portaria.</summary>
/// <param name="Numero">Número da portaria, único no processo.</param>
/// <param name="Data">Data da portaria, até hoje.</param>
/// <param name="Analises">As análises a que a portaria se aplica, pelo identificador da banca declarada no edital.</param>
public sealed record PortariaRequest(string? Numero, DateOnly? Data, IReadOnlyList<Guid>? Analises)
{
    public DadosDaPortaria ParaDados() => new(Numero, Data, Analises ?? []);
}
