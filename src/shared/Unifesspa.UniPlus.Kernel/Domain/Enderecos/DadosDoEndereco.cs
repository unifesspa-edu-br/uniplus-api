namespace Unifesspa.UniPlus.Kernel.Domain.Enderecos;

/// <summary>
/// Os dados do endereço como chegam do pedido, antes da conferência: textos e números que podem faltar.
/// <see cref="ReferenciaEnderecoGeo.Criar"/> confere cada campo, recusa o que está errado e guarda o resto já normalizado.
/// </summary>
public sealed record DadosDoEndereco
{
    public string? Cep { get; init; }
    public string? Logradouro { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Distrito { get; init; }
    public string? CidadeCodigoIbge { get; init; }
    public string? CidadeNome { get; init; }
    public string? CidadeUf { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public string? NivelResolucao { get; init; }
    public string? Origem { get; init; }
}
