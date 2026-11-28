namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// A identidade do processo com os cinco campos presentes: quem lê um processo conferido a recebe de
/// <see cref="IdentidadeDoProcessoDeclarada.Conferida"/>, sem precisar tratar ausência campo a campo.
/// </summary>
public sealed record IdentidadeDoProcessoConferida
{
    internal IdentidadeDoProcessoConferida(
        string nome,
        OrigemCandidatos origemCandidatos,
        IdentificadorLegivel identificadorLegivel,
        TipoProcessoSnapshot tipoProcesso,
        UnidadeAdministradoraSnapshot unidadeAdministradora)
    {
        Nome = nome;
        OrigemCandidatos = origemCandidatos;
        IdentificadorLegivel = identificadorLegivel;
        TipoProcesso = tipoProcesso;
        UnidadeAdministradora = unidadeAdministradora;
    }

    public string Nome { get; }

    public OrigemCandidatos OrigemCandidatos { get; }

    public IdentificadorLegivel IdentificadorLegivel { get; }

    public TipoProcessoSnapshot TipoProcesso { get; }

    public UnidadeAdministradoraSnapshot UnidadeAdministradora { get; }
}
