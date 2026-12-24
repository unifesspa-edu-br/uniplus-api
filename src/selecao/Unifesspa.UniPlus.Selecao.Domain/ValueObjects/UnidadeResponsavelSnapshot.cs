namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Cópia por valor (ADR-0061) da unidade que responde por uma <see cref="Entities.FaseCronograma"/> ou que cuida das bancas de uma
/// <see cref="Entities.EtapaProcesso"/>, feita ao definir o cronograma ou as etapas. Guarda o id
/// de origem sem chave estrangeira e a cópia de código, sigla e nome; decisões comparam pelo
/// <see cref="OrigemId"/>, nunca pela sigla (ADR-0129).
/// </summary>
public sealed record UnidadeResponsavelSnapshot
{
    public UnidadeResponsavelSnapshot(Guid origemId, string codigo, string sigla, string nome)
    {
        if (origemId == Guid.Empty)
        {
            throw new ArgumentException("O id de origem da unidade responsável é obrigatório.", nameof(origemId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(sigla);
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);

        OrigemId = origemId;
        Codigo = codigo;
        Sigla = sigla.Trim();
        Nome = nome.Trim();
    }

    private UnidadeResponsavelSnapshot() { }

    public Guid OrigemId { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public string Sigla { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;

    /// <summary>Outra instância com os mesmos valores: cada dono guarda a sua, e o mapeamento não aceita a mesma em dois donos.</summary>
    internal UnidadeResponsavelSnapshot NovaCopia() => new(OrigemId, Codigo, Sigla, Nome);
}
